"""WBS-5 karşılaştırmalı test çatısı: aynı senaryoyu eski Moodle'da ve yeni sistemde çalıştırır.

Yöntem docs/wbs5-grd-karsilastirma.md ve docs/WBS-5-karsilastirmali-test.md §1 ile uyumludur.
Yalnızca Python standart kütüphanesi kullanılır. Parola, çerez ve belirteçler hiçbir çıktıya yazılmaz.
"""
from __future__ import annotations

import dataclasses
import datetime
import html
from html.parser import HTMLParser
import json
import os
import re
import subprocess
import tempfile
from http.cookiejar import CookieJar
from pathlib import Path
from typing import Any, Callable
from urllib.error import HTTPError
from urllib.parse import urlencode
from urllib.request import HTTPCookieProcessor, HTTPRedirectHandler, Request, build_opener

MOODLE_URL = os.environ.get('MOODLE_URL', 'http://localhost:8000').rstrip('/')
MODERN_URL = os.environ.get('MODERN_URL', 'http://localhost:8080').rstrip('/')
MOODLE_WEB_CONTAINER = os.environ.get('MOODLE_WEB_CONTAINER', 'moodle-docker-webserver-1')
MOODLE_DB_CONTAINER = os.environ.get('MOODLE_DB_CONTAINER', 'moodle-docker-db-1')
MODERN_CONTAINER = os.environ.get('MODERN_CONTAINER', 'docker-modern-1')
MODERN_DB_CONTAINER = os.environ.get('MODERN_DB_CONTAINER', 'docker-modern-db-1')
REPO = Path(__file__).resolve().parents[3]

# WBS-5 §1 durumları.
AYNI, DUZELDI, FARK, BEKLIYOR = 'Aynı', 'Düzeldi', 'Fark', 'Bekliyor'
# Yeni sistemde yalnızca bu hata kodları yetki/oturum reddi sayılır; diğerleri (password_change_required,
# invalid_csrf, auth_not_ready, doğrulama hataları) senaryonun ölçtüğü karar değildir.
YENI_RET_KODLARI = frozenset({'forbidden', 'not_authenticated'})

_YIGIN_IZI = re.compile(
    r'stack trace|debuginfo|#\d+ /var/www/|\.php:\d+\]|\bat Moodle\.[\w.]+\(|'
    r'System\.\w+Exception|   at \w[\w.]*\(', re.IGNORECASE)
# Moodle her sayfanın JS dil tablosuna "debuginfo":"Debug info" ve "stacktrace":"Stack trace" yazar; yığın izi değildir.
_MOODLE_DIL_DIZGISI = re.compile(r'"(?:debuginfo|stacktrace)":"[^"]*"')
_MOODLE_IZIN = re.compile(r'do not currently have permissions|nopermissions|required_capability_exception',
                          re.IGNORECASE)


class Bekliyor(Exception):
    """Senaryonun ön koşulu sağlanmadı; sonuç 'Bekliyor' olarak kaydedilir.

    `gozlemler` o ana kadarki kayıtlardır ve aynı liste nesnesi tutulur: finally'de eklenen
    'geri alma' kaydı da kayda girer.
    """

    def __init__(self, neden: str, gozlemler: list | None = None):
        super().__init__(neden)
        self.gozlemler = gozlemler if gozlemler is not None else []


def simdi() -> str:
    return datetime.datetime.now(datetime.timezone.utc).isoformat(timespec='seconds')


def yigin_izi_var(govde: str) -> bool:
    """Yanıt gövdesinde PHP/.NET çağrı yığını veya hata ayıklama bilgisi var mı (K3)."""
    return bool(_YIGIN_IZI.search(_MOODLE_DIL_DIZGISI.sub('', govde or '')))


def etiketsiz(parca: str) -> str:
    return ' '.join(html.unescape(re.sub(r'<[^>]+>', ' ', parca)).split())


def moodle_mesaji(govde: str) -> str | None:
    """Moodle hata sayfasındaki kullanıcı mesajı, yoksa sayfa başlığı.

    debug=0 iken Moodle `errormessage` öğesini, DEBUG_DEVELOPER iken Whoops sayfasının `exc-message` öğesini basar.
    """
    m = (re.search(r'<(?:div|p)[^>]*class="[^"]*errormessage[^"]*"[^>]*>(.*?)</(?:div|p)>', govde, re.S)
         or re.search(r'<div class="exc-message">\s*<span>(.*?)</span>', govde, re.S))
    if m:
        return etiketsiz(m.group(1))[:300]
    m = re.search(r'<title>(.*?)</title>', govde, re.S)
    return f'başlık: {etiketsiz(m.group(1))}' if m else None


def moodle_giris_mesaji(govde: str) -> str | None:
    """Moodle giriş sayfasındaki hata kutusu (#loginerrormessage) ya da zorunlu parola uyarısı."""
    m = re.search(r'id="loginerrormessage"[^>]*>(.*?)</div>', govde, re.S)
    if m:
        return etiketsiz(m.group(1))[:300]
    m = re.search(r'You must change your password[^<]*', govde)
    return m.group(0).strip() if m else None


def sayfa_basligi(govde: str) -> str | None:
    m = re.search(r'<title>(.*?)</title>', govde, re.S)
    return etiketsiz(m.group(1)) if m else None


def yol(url: str | None) -> str | None:
    """Mutlak adresin yol ve sorgu kısmı."""
    return re.sub(r'^https?://[^/]+', '', url) if url else url


# ---------------------------------------------------------------- Moodle formları

_ATLANAN_INPUT = frozenset({'submit', 'button', 'image', 'reset', 'file'})


class _FormAyristirici(HTMLParser):
    """İlk `form.mform` (method=post) içindeki alanları belge sırasıyla toplar."""

    def __init__(self):
        super().__init__(convert_charrefs=True)
        self.action: str | None = None
        self.alanlar: list[dict[str, Any]] = []
        self._icinde = self._bitti = False
        self._select: dict[str, Any] | None = None
        self._secenek: dict[str, Any] | None = None
        self._textarea: dict[str, Any] | None = None

    def handle_starttag(self, tag, attrs):
        a = {k: (v if v is not None else '') for k, v in attrs}
        if tag == 'form' and not self._icinde and not self._bitti:
            if 'mform' in a.get('class', '').split() and a.get('method', '').lower() == 'post':
                self._icinde, self.action = True, a.get('action')
            return
        if not self._icinde:
            return
        if tag == 'input' and a.get('name'):
            self.alanlar.append({'tür': 'input', 'tip': a.get('type', 'text').lower(), 'ad': a['name'],
                                 'değer': a.get('value', ''), 'işaretli': 'checked' in a,
                                 'devre_dışı': 'disabled' in a})
        elif tag == 'select' and a.get('name'):
            self._select = {'tür': 'select', 'ad': a['name'], 'çoklu': 'multiple' in a,
                            'devre_dışı': 'disabled' in a, 'seçenekler': []}
            self.alanlar.append(self._select)
        elif tag == 'option' and self._select is not None:
            self._secenek = {'değer': a.get('value'), 'metin': '', 'seçili': 'selected' in a}
            self._select['seçenekler'].append(self._secenek)
        elif tag == 'textarea' and a.get('name'):
            self._textarea = {'tür': 'textarea', 'ad': a['name'], 'değer': '', 'devre_dışı': 'disabled' in a}
            self.alanlar.append(self._textarea)

    def handle_endtag(self, tag):
        if tag == 'form' and self._icinde:
            self._icinde, self._bitti = False, True
        elif tag == 'select':
            self._select = self._secenek = None
        elif tag == 'option':
            self._secenek = None
        elif tag == 'textarea':
            self._textarea = None

    def handle_data(self, data):
        if self._textarea is not None:
            self._textarea['değer'] += data  # convert_charrefs: HTML karakterleri çözülmüş gelir
        elif self._secenek is not None:
            self._secenek['metin'] += data


def form_verisi(govde: str, degisiklikler: dict[str, Any],
                gonder: str = 'submitbutton') -> tuple[str | None, list[tuple[str, str]]]:
    """Tarayıcının göndereceği ad–değer çiftleri (belge sırası).

    Kurallar: submit/button/image/reset/file atlanır, yalnızca `gonder` adlı düğme eklenir; işaretsiz
    checkbox/radio ve devre dışı alanlar gönderilmez; tekli select'te seçili yoksa ilk seçenek, çoklu
    select'te yalnızca seçililer. `degisiklikler`: checkbox adı için True/False (işaretle/kaldır), diğer
    alanlar için yeni metin. Aynı adlı gizli alan (Moodle advcheckbox'ın 0 değeri) korunur.
    """
    p = _FormAyristirici()
    p.feed(govde)
    if p.action is None:
        raise ValueError('mform formu bulunamadı')
    ciftler: list[tuple[str, str]] = []
    dugme = None
    for alan in p.alanlar:
        ad = alan['ad']
        if alan.get('devre_dışı'):
            continue
        if alan['tür'] == 'input':
            tip = alan['tip']
            if tip in _ATLANAN_INPUT:
                if ad == gonder and tip == 'submit':
                    dugme = (ad, alan['değer'])
                continue
            if tip in ('checkbox', 'radio'):
                isaretli = alan['işaretli']
                if tip == 'checkbox' and ad in degisiklikler:
                    isaretli = bool(degisiklikler[ad])
                if isaretli:
                    ciftler.append((ad, alan['değer'] or 'on'))
                continue
            if tip != 'hidden' and ad in degisiklikler:
                ciftler.append((ad, str(degisiklikler[ad])))
            else:
                ciftler.append((ad, alan['değer']))
        elif alan['tür'] == 'select':
            secenekler = alan['seçenekler']
            secili = [s for s in secenekler if s['seçili']]
            if not alan['çoklu'] and not secili and secenekler:
                secili = secenekler[:1]
            for s in secili:
                ciftler.append((ad, s['değer'] if s['değer'] is not None else s['metin'].strip()))
        else:
            ciftler.append((ad, str(degisiklikler.get(ad, alan['değer']))))
    if dugme is None:
        raise ValueError(f'{gonder} düğmesi bulunamadı')
    ciftler.append(dugme)
    return p.action, ciftler


def form_hatasi(govde: str) -> str | None:
    """Gönderilen mform yeniden açıldıysa içindeki doğrulama hatası (yalnızca form içinde aranır)."""
    m = re.search(r'<form[^>]*class="[^"]*\bmform\b[^"]*"[^>]*>(.*?)</form>', govde, re.S)
    if not m:
        return None
    hata = re.search(r'<div[^>]*class="[^"]*(?:invalid-feedback|\berror\b)[^"]*"[^>]*>(.*?)</div>', m.group(1), re.S)
    metin = etiketsiz(hata.group(1)) if hata else ''
    return metin[:300] or None


@dataclasses.dataclass
class Gozlem:
    """Tek bir denemenin kaydı. Alan adları ortam/testler/legacy-comparison/evidence/k4-*.json ile aynıdır."""
    senaryo: str
    sistem: str  # 'moodle' | 'yeni'
    tür: str  # 'ret' | 'kabul' | 'doğrulama' | 'okuma' | 'değer' | 'hazırlık' | 'geri alma'
    kullanıcı: str
    işlem: str
    http: int | None = None
    yönlendirme: str | None = None
    son_http: int | None = None
    son_url: str | None = None
    mesaj: str | None = None
    hata_kodu: str | None = None
    önce: Any = None
    sonra: Any = None
    değişmedi: bool | None = None
    korunan_içerik_döndü: bool | None = None
    yığın_izi: bool | None = None
    zaman_utc: str = dataclasses.field(default_factory=simdi)


class _Yanit:
    def __init__(self, kod: int, url: str, konum: str | None, govde: str):
        self.kod, self.url, self.konum, self.govde = kod, url, konum, govde

    def json(self) -> Any:
        try:
            return json.loads(self.govde) if self.govde else None
        except ValueError:
            return None


class _YonlendirmeYok(HTTPRedirectHandler):
    def redirect_request(self, *args, **kwargs):  # noqa: D401 - urllib arayüzü
        return None


class _Istemci:
    def __init__(self, temel: str):
        self.temel = temel
        jar = CookieJar()
        self._opener = build_opener(HTTPCookieProcessor(jar), _YonlendirmeYok())
        self._takip = build_opener(HTTPCookieProcessor(jar))

    def _ac(self, istek: Request, takip: bool) -> _Yanit:
        try:
            yanit = (self._takip if takip else self._opener).open(istek, timeout=30)
        except HTTPError as hata:
            yanit = hata
        with yanit:
            govde = yanit.read().decode('utf-8', errors='replace')
            return _Yanit(yanit.code, yanit.url, yanit.headers.get('Location'), govde)


class MoodleIstemci(_Istemci):
    """Moodle web arayüzü. Yalnızca GET ve giriş formu POST'u yapılır."""

    def __init__(self, kullanici: str = 'anonim'):
        super().__init__(MOODLE_URL)
        self.kullanici = kullanici

    def get(self, yol: str, takip: bool = False) -> _Yanit:
        return self._ac(Request(self.temel + yol), takip)

    def giris_dene(self, parola: str) -> _Yanit:
        """Giriş formunu gönderir ve yönlendirmeleri izler; sonucu yorumlamaz."""
        form = self.get('/login/index.php', takip=True).govde
        belirtec = re.search(r'name="logintoken"[^>]*value="([^"]+)"', form)
        if not belirtec:
            raise Bekliyor('Moodle giriş formunda logintoken yok')
        veri = urlencode({'username': self.kullanici, 'password': parola,
                          'logintoken': belirtec.group(1)}).encode()
        return self._ac(Request(self.temel + '/login/index.php', data=veri), takip=True)

    def giris(self, parola: str) -> None:
        yanit = self.giris_dene(parola)
        if yanit.kod != 200 or '/login/' in yanit.url:
            raise Bekliyor(f'Moodle girişi başarısız: {self.kullanici}')

    def sesskey(self, sayfa: str = '/my/') -> str:
        m = re.search(r'"sesskey":"(\w+)"', self.get(sayfa, takip=True).govde)
        if not m:
            raise Bekliyor(f'Moodle sesskey bulunamadı ({self.kullanici})')
        return m.group(1)

    def durum_degistir(self, yol_: str, sayfa: str = '/admin/user.php') -> _Yanit:
        """Moodle'ın sesskey'li yazma bağlantısını açar (ör. admin/user.php?suspend=ID). VERİ YAZAR:
        yalnızca README'deki kullanıcı durumu senaryoları kullanır."""
        ayrac = '&' if '?' in yol_ else '?'
        return self.get(f'{yol_}{ayrac}sesskey={self.sesskey(sayfa)}', takip=True)

    def form_gonder(self, yol_: str, degisiklikler: dict[str, Any]) -> _Yanit:
        """Formu açar, tarayıcı gibi doldurup gönderir (bkz. form_verisi). VERİ YAZAR: yalnızca README'deki
        kullanıcı durumu senaryoları kullanır. Form yeniden açılırsa doğrulama hatası olarak ValueError."""
        sayfa = self.get(yol_, takip=True)
        hedef, ciftler = form_verisi(sayfa.govde, degisiklikler)
        yanit = self._ac(Request(hedef or (self.temel + yol_), data=urlencode(ciftler).encode()), takip=True)
        hata = form_hatasi(yanit.govde)
        if hata or yol(yanit.url).split('?')[0] == yol_.split('?')[0]:
            raise ValueError(f'Form kaydedilmedi: {hata or yol(yanit.url)}')
        return yanit


class YeniIstemci(_Istemci):
    """Yeni sistemin JSON API'si (/api/v1)."""

    def __init__(self, kullanici: str = 'anonim'):
        super().__init__(MODERN_URL)
        self.kullanici = kullanici
        self._csrf: str | None = None

    def istek(self, yontem: str, yol: str, govde: Any = None) -> _Yanit:
        basliklar = {'Accept': 'application/json'}
        veri = None
        if govde is not None:
            veri = json.dumps(govde).encode()
            basliklar['Content-Type'] = 'application/json'
        if yontem not in ('GET', 'HEAD') and self._csrf:
            basliklar['X-CSRF-TOKEN'] = self._csrf
        return self._ac(Request(self.temel + yol, data=veri, headers=basliklar, method=yontem), takip=False)

    def giris_dene(self, parola: str) -> _Yanit:
        """Giriş isteği; sonucu yorumlamaz. Başarılıysa antiforgery belirteci alınır."""
        yanit = self.istek('POST', '/api/v1/auth/login', {'username': self.kullanici, 'password': parola})
        if yanit.kod == 200 and (yanit.json() or {}).get('authenticated'):
            self._csrf = (self.istek('GET', '/api/v1/antiforgery').json() or {}).get('token')
        return yanit

    def giris(self, parola: str) -> None:
        yanit = self.istek('POST', '/api/v1/auth/login', {'username': self.kullanici, 'password': parola})
        icerik = yanit.json() or {}
        if yanit.kod != 200 or not icerik.get('authenticated'):
            raise Bekliyor(f'Yeni sistem girişi başarısız: {self.kullanici} (HTTP {yanit.kod})')
        if icerik.get('requiresPasswordChange'):
            raise Bekliyor(f'{self.kullanici} için zorunlu parola değişikliği bekliyor')
        # Antiforgery belirteci oturum açıldıktan sonra alınır.
        self._csrf = (self.istek('GET', '/api/v1/antiforgery').json() or {}).get('token')


def hata_kodu(yanit: _Yanit) -> str | None:
    icerik = yanit.json()
    if isinstance(icerik, dict) and isinstance(icerik.get('error'), dict):
        return icerik['error'].get('code')
    return None


def hata_mesaji(yanit: _Yanit) -> str | None:
    icerik = yanit.json()
    if isinstance(icerik, dict) and isinstance(icerik.get('error'), dict):
        return icerik['error'].get('message')
    return None


# ---------------------------------------------------------------- kimlik bilgileri

def kimlik_bilgileri() -> dict[str, dict[str, str]]:
    """KARSILASTIRMA_CREDENTIALS: {"moodle": {...}, "yeni": {...}}; "moodle" yoksa ASG_GRD_CREDENTIALS."""
    ham = os.environ.get('KARSILASTIRMA_CREDENTIALS')
    veri = json.loads(ham) if ham else {}
    if 'moodle' not in veri and os.environ.get('ASG_GRD_CREDENTIALS'):
        veri['moodle'] = json.loads(os.environ['ASG_GRD_CREDENTIALS'])
    return {'moodle': veri.get('moodle', {}), 'yeni': veri.get('yeni', {})}


class Baglam:
    """Senaryoların kullandığı giriş yardımcıları."""

    def __init__(self, kimlik: dict[str, dict[str, str]]):
        self._kimlik = kimlik

    def parola(self, sistem: str, kullanici: str) -> str:
        return self._parola(sistem, kullanici)

    def _parola(self, sistem: str, kullanici: str) -> str:
        try:
            return self._kimlik[sistem][kullanici]
        except KeyError:
            raise Bekliyor(f'{sistem} için {kullanici} parolası tanımlı değil') from None

    def moodle(self, kullanici: str | None = None) -> MoodleIstemci:
        istemci = MoodleIstemci(kullanici or 'anonim')
        if kullanici:
            istemci.giris(self._parola('moodle', kullanici))
        return istemci

    def yeni(self, kullanici: str | None = None) -> YeniIstemci:
        istemci = YeniIstemci(kullanici or 'anonim')
        if kullanici:
            istemci.giris(self._parola('yeni', kullanici))
        return istemci


# ---------------------------------------------------------------- senaryo ve karar

@dataclasses.dataclass
class Senaryo:
    kimlik: str  # T-AUTH-02
    gereksinim: str  # AUTH-FR-02
    sinif: str  # K | D | Y
    baslangic: str
    beklenen: str
    eski: Callable[[Baglam], list[Gozlem]]
    yeni: Callable[[Baglam], list[Gozlem]]
    karar: Callable[[list[Gozlem], list[Gozlem]], tuple[str, str]]
    # Moodle tarafı Bekliyor kalırsa yeni sistemin kendi kabul ölçütüne göre kısa değerlendirmesi.
    yeni_degerlendirme: Callable[[list[Gozlem]], str] | None = None


def beklenen_durum(sinif: str) -> str | None:
    return {'K': AYNI, 'D': DUZELDI}.get(sinif)


def moodle_reddetti(g: Gozlem) -> bool:
    """Moodle reddi: korunan içerik dönmedi ve giriş sayfasına yönlendirme ya da izin hatası var."""
    if g.korunan_içerik_döndü:
        return False
    giris = bool(g.yönlendirme and '/login/' in g.yönlendirme)
    # require_login kayıtsız kullanıcıyı kayıt sayfasına, zorunlu parola değişikliği bekleyeni parola
    # sayfasına gönderir; başarısız giriş giriş formunda kalır.
    hedef = f'{g.yönlendirme or ""} {g.son_url or ""}'
    engel = any(s in hedef for s in ('/enrol/index.php', '/login/change_password.php', '/login/index.php'))
    return giris or engel or bool(g.mesaj and _MOODLE_IZIN.search(g.mesaj))


def yeni_reddetti(g: Gozlem) -> bool | None:
    """Yeni sistem reddi: yalnızca yetki/oturum hata kodu. Başka bir hata kodu ölçülemez (None)."""
    if g.korunan_içerik_döndü:
        return False
    if g.hata_kodu in YENI_RET_KODLARI:
        return True
    return None if g.hata_kodu else False


def ret_karari(eski: list[Gozlem], yeni: list[Gozlem]) -> tuple[str, str]:
    """Yetkisiz işlem senaryoları için ortak karar (K sınıfı: iki sistem de reddeder, veri değişmez).

    HTTP kodlarının aynı olması beklenmez. Yığın izi karara girmez; K3 için ayrı alandır.
    """
    eski_ret = [g for g in eski if g.tür == 'ret']
    yeni_ret = [g for g in yeni if g.tür == 'ret']
    if not eski_ret or not yeni_ret:
        return BEKLIYOR, 'Bir sistemde ret denemesi kaydı yok.'
    olcülemeyen = [g for g in yeni_ret if yeni_reddetti(g) is None]
    if olcülemeyen:
        kodlar = ', '.join(sorted({g.hata_kodu for g in olcülemeyen}))
        return BEKLIYOR, f'Yeni sistem yetki dışı bir hata kodu döndü: {kodlar}.'
    eski_tamam = all(moodle_reddetti(g) and g.değişmedi is not False for g in eski_ret)
    yeni_tamam = all(yeni_reddetti(g) and g.değişmedi is not False for g in yeni_ret)
    if eski_tamam and yeni_tamam:
        return AYNI, 'İki sistem de reddetti; korunan içerik dönmedi, veri değişmedi.'
    if not eski_tamam and yeni_tamam:
        return DUZELDI, 'Eski sistem reddetmedi veya veri değişti; yeni sistem reddetti.'
    return FARK, 'Yeni sistem reddetmedi veya veri değişti.'


def beklenen_karari(yeni_ret_kodlari: frozenset[str] | set[str] = YENI_RET_KODLARI):
    """Gözlem türüne göre karar: 'kabul' izin, 'ret' ret bekler; diğer türler karara girmez.

    Moodle kabulü: son HTTP 200 ve senaryonun işaretlediği korunan içerik döndü. Yeni kabul: 2xx ve korunan
    içerik. Yeni ret: hata kodu `yeni_ret_kodlari` içinde; başka bir hata kodu ölçülemez (Bekliyor).
    """
    kodlar = frozenset(yeni_ret_kodlari)

    def moodle_uydu(g: Gozlem) -> bool:
        if g.tür == 'kabul':
            return g.son_http == 200 and bool(g.korunan_içerik_döndü)
        return moodle_reddetti(g) and g.değişmedi is not False

    def yeni_uydu(g: Gozlem) -> bool | None:
        if g.tür == 'kabul':
            return g.http is not None and 200 <= g.http < 300 and bool(g.korunan_içerik_döndü)
        if g.korunan_içerik_döndü or g.değişmedi is False:
            return False
        if g.hata_kodu in kodlar:
            return True
        return None if g.hata_kodu else False

    def karar(eski: list[Gozlem], yeni: list[Gozlem]) -> tuple[str, str]:
        eski_k = [g for g in eski if g.tür in ('kabul', 'ret')]
        yeni_k = [g for g in yeni if g.tür in ('kabul', 'ret')]
        if not eski_k or not yeni_k:
            return BEKLIYOR, 'Bir sistemde kabul/ret denemesi kaydı yok.'
        yeni_sonuc = [yeni_uydu(g) for g in yeni_k]
        if None in yeni_sonuc:
            olcülemeyen = sorted({g.hata_kodu for g, s in zip(yeni_k, yeni_sonuc) if s is None})
            return BEKLIYOR, f'Yeni sistem beklenmeyen bir hata kodu döndü: {", ".join(olcülemeyen)}.'
        eski_tamam = all(moodle_uydu(g) for g in eski_k)
        yeni_tamam = all(yeni_sonuc)
        if eski_tamam and yeni_tamam:
            return AYNI, 'İki sistemde de izin ve ret kararları beklenene uydu; veri değişmedi.'
        if not eski_tamam and yeni_tamam:
            return DUZELDI, 'Eski sistem beklenene uymadı; yeni sistem uydu.'
        return FARK, 'Yeni sistemde en az bir izin/ret kararı beklenene uymadı.'

    return karar


# ---------------------------------------------------------------- SQL (docker exec, stdin)

def _psql(konteyner: str, sql: str, varsayilan_db: str) -> list[str]:
    cikti = subprocess.run(
        ['docker', 'exec', '-i', konteyner, 'sh', '-c',
         f'psql -X -v ON_ERROR_STOP=1 -Aqt -U "${{POSTGRES_USER:-moodle}}" -d "${{POSTGRES_DB:-{varsayilan_db}}}"'],
        input=sql, capture_output=True, text=True, encoding='utf-8', timeout=60,
        env={**os.environ, 'MSYS_NO_PATHCONV': '1'})
    if cikti.returncode != 0:
        raise RuntimeError(f'psql ({konteyner}) başarısız: {cikti.stderr.strip()[:300]}')
    return [s for s in cikti.stdout.splitlines() if s.strip()]


def moodle_sql(sql: str) -> list[str]:
    """Moodle veritabanında salt okunur sorgu: gövde her zaman BEGIN READ ONLY ... COMMIT içindedir."""
    return _psql(MOODLE_DB_CONTAINER, f'BEGIN READ ONLY;\n{sql.rstrip().rstrip(";")};\nCOMMIT;\n', 'moodle')


def yeni_sql(sql: str) -> list[str]:
    """Yeni sistemin kendi Docker veritabanı (yalnızca test bayraklarını kurup geri almak ve okumak için)."""
    return _psql(MODERN_DB_CONTAINER, sql, 'moodle_modern')


# ---------------------------------------------------------------- ortam bilgisi

def _komut(*arg: str) -> str | None:
    try:
        cikti = subprocess.run(arg, capture_output=True, text=True, timeout=30,
                               env={**os.environ, 'MSYS_NO_PATHCONV': '1'})
    except (OSError, subprocess.TimeoutExpired):
        return None
    return cikti.stdout.strip() if cikti.returncode == 0 else None


def moodle_debug() -> dict[str, str]:
    """Moodle debug ayarı, salt okunur. config.php'deki değer m_config'i geçersiz kılar."""
    sql = ("BEGIN READ ONLY; SELECT name||'='||value FROM m_config "
           "WHERE name IN ('debug','debugdisplay') ORDER BY name; COMMIT;")
    db = _komut('docker', 'exec', MOODLE_DB_CONTAINER, 'sh', '-c',
                f'psql -X -v ON_ERROR_STOP=1 -Aqt -U "${{POSTGRES_USER:-moodle}}" -d "${{POSTGRES_DB:-moodle}}" -c "{sql}"')
    cfg = _komut('docker', 'exec', MOODLE_WEB_CONTAINER, 'grep', '-E',
                 r'^\s*\$CFG->(debug|debugdisplay)\b', '/var/www/html/config.php')
    return {
        'm_config': ' '.join(db.split()) if db else 'doğrulanmadı',
        'config_php': ' | '.join(s.strip() for s in cfg.splitlines()) if cfg else 'yok veya doğrulanmadı',
        'geçerli': 'config.php' if cfg else ('m_config' if db else 'doğrulanmadı'),
    }


def ortam(derlendi: bool) -> dict[str, Any]:
    moodle_rev = _komut('docker', 'exec', MOODLE_WEB_CONTAINER, 'git', '-c', 'safe.directory=/var/www/html',
                        '-C', '/var/www/html', 'rev-parse', 'HEAD')
    head = _komut('git', '-C', str(REPO), 'rev-parse', 'HEAD')
    kirli = _komut('git', '-C', str(REPO), 'status', '--porcelain', '--untracked-files=no')
    imaj = _komut('docker', 'inspect', '--format', '{{.Image}}', MODERN_CONTAINER)
    imaj_zamani = _komut('docker', 'image', 'inspect', '--format', '{{.Created}}', imaj) if imaj else None
    return {
        'zaman_utc': simdi(),
        'moodle': {'url': MOODLE_URL, 'revizyon': moodle_rev or 'doğrulanmadı', 'debug': moodle_debug()},
        'yeni': {
            'url': MODERN_URL,
            'depo_head': head or 'doğrulanmadı',
            'çalışma_ağacı': 'doğrulanmadı' if kirli is None else ('kirli' if kirli else 'temiz'),
            'imaj': imaj or 'doğrulanmadı',
            'imaj_oluşturulma': imaj_zamani or 'doğrulanmadı',
            'imaj_kaynağı': ('imaj bu koşuda HEAD\'den derlendi (beyan)' if derlendi
                             else 'imaj kaynağı doğrulanmadı'),
        },
    }


# ---------------------------------------------------------------- çalıştırma ve çıktı

def cikti_dizini(ust: str | None) -> Path:
    """Ham çıktılar depo dışına yazılır (common.sh ile aynı kural)."""
    varsayilan = Path.home() / 'moodle-lab' / 'karsilastirma-runs'
    if not varsayilan.parent.exists():
        varsayilan = Path(tempfile.gettempdir()) / 'karsilastirma-runs'
    hedef = Path(ust).resolve() if ust else varsayilan.resolve()
    if hedef == REPO or REPO in hedef.parents:
        raise ValueError('Çıktı dizini deponun dışında olmalı')
    hedef.mkdir(parents=True, exist_ok=True)
    return Path(tempfile.mkdtemp(prefix='run.', dir=hedef))


def calistir(senaryo: Senaryo, baglam: Baglam) -> dict[str, Any]:
    sonuc: dict[str, Any] = {'kimlik': senaryo.kimlik, 'gereksinim': senaryo.gereksinim,
                             'sınıf': senaryo.sinif, 'başlangıç': senaryo.baslangic,
                             'beklenen': senaryo.beklenen, 'moodle': [], 'yeni': [], 'notlar': []}
    for sistem, adim in (('moodle', senaryo.eski), ('yeni', senaryo.yeni)):
        try:
            sonuc[sistem] = [dataclasses.asdict(g) for g in adim(baglam)]
        except Bekliyor as neden:
            sonuc[sistem] = [dataclasses.asdict(g) for g in neden.gozlemler]
            sonuc['notlar'].append(f'{sistem}: {neden}')
    if sonuc['notlar']:
        durum, aciklama = BEKLIYOR, '; '.join(sonuc['notlar'])
        if senaryo.yeni_degerlendirme and sonuc['yeni'] and not any(n.startswith('yeni:') for n in sonuc['notlar']):
            aciklama += '; yeni sistem: ' + senaryo.yeni_degerlendirme([Gozlem(**g) for g in sonuc['yeni']])
    else:
        durum, aciklama = senaryo.karar([Gozlem(**g) for g in sonuc['moodle']],
                                        [Gozlem(**g) for g in sonuc['yeni']])
    sonuc['durum'], sonuc['açıklama'] = durum, aciklama
    sonuc['beklenen_durum'] = beklenen_durum(senaryo.sinif)
    return sonuc


def _hucre(gozlemler: list[dict[str, Any]]) -> str:
    satirlar = []
    for g in gozlemler:
        if g['tür'] == 'okuma':  # izinli okuma senaryoları (ör. T-GRD-03): gözlenen içerik mesajda özetlenir.
            satirlar.append(f"{g['kullanıcı']}: HTTP {g['http']}, {g.get('mesaj') or '—'}")
            continue
        if g['tür'] == 'değer':  # değer kontrolleri (T-GRD-01/02/04): işlem, sonuç ve beklenene uyum.
            uyum = 'uydu' if (g.get('sonra') or {}).get('uydu') else '**uymadı**'
            satirlar.append(f"{g['kullanıcı']} ({g['işlem']}): HTTP {g['http'] if g['http'] is not None else '—'}"
                            + (f", `{g['hata_kodu']}`" if g.get('hata_kodu') else '') + f", {g.get('mesaj') or '—'}; {uyum}")
            continue
        if g['tür'] not in ('ret', 'kabul', 'yönlendirme'):
            continue
        parcalar = [f"{g['kullanıcı']} ({g['tür']}, {g['işlem']}): HTTP {g['http']}"]
        if g.get('hata_kodu'):
            parcalar.append(f"`{g['hata_kodu']}`")
        if g.get('yönlendirme'):
            parcalar.append(f"→ {re.sub(r'^https?://[^/]+', '', g['yönlendirme'])}")
        if g.get('mesaj'):
            parcalar.append(f"“{g['mesaj']}”")
        parcalar.append('korunan içerik döndü' if g.get('korunan_içerik_döndü') else 'korunan içerik dönmedi')
        if g.get('değişmedi') is not None:
            parcalar.append('veri değişmedi' if g['değişmedi'] else '**veri değişti**')
        if g.get('yığın_izi'):
            parcalar.append('yığın izi var')
        satirlar.append(', '.join(parcalar))
    return '<br>'.join(satirlar) or '—'


def tablo(sonuclar: list[dict[str, Any]], kanit: str = 'kayit.json') -> str:
    """WBS-5 sonuç tablosu (docs/WBS-5-karsilastirmali-test.md §1)."""
    satirlar = ['| Senaryo ve başlangıç | Beklenen sonuç | Moodle gerçekleşen ve kanıt '
                '| Yeni sistem gerçekleşen ve kanıt | Fark / durum |',
                '| --- | --- | --- | --- | --- |']
    for s in sonuclar:
        tarih = simdi()[:10]
        satirlar.append(
            f"| **{s['kimlik']}** ({s['gereksinim']}, {s['sınıf']}). {s['başlangıç']} | {s['beklenen']} "
            f"| **Yeni koşu ({tarih}):** {_hucre(s['moodle'])} [kayıt]({kanit}) "
            f"| **Yeni koşu ({tarih}):** {_hucre(s['yeni'])} [kayıt]({kanit}) "
            f"| **{s['durum']}.** {s['açıklama']} |")
    return '\n'.join(satirlar) + '\n'
