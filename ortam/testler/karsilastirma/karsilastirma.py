"""WBS-5 karşılaştırmalı test çatısı: aynı senaryoyu eski Moodle'da ve yeni sistemde çalıştırır.

Yöntem docs/wbs5-grd-karsilastirma.md ve docs/WBS-5-karsilastirmali-test.md §1 ile uyumludur.
Yalnızca Python standart kütüphanesi kullanılır. Parola, çerez ve belirteçler hiçbir çıktıya yazılmaz.
"""
from __future__ import annotations

import dataclasses
import datetime
import html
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
REPO = Path(__file__).resolve().parents[3]

# WBS-5 §1 durumları.
AYNI, DUZELDI, FARK, BEKLIYOR = 'Aynı', 'Düzeldi', 'Fark', 'Bekliyor'
# Yeni sistemde yalnızca bu hata kodları yetki/oturum reddi sayılır; diğerleri (password_change_required,
# invalid_csrf, auth_not_ready, doğrulama hataları) senaryonun ölçtüğü karar değildir.
YENI_RET_KODLARI = frozenset({'forbidden', 'not_authenticated'})

_YIGIN_IZI = re.compile(
    r'stack trace|debuginfo|#\d+ /var/www/|\.php:\d+\]|\bat Moodle\.[\w.]+\(|'
    r'System\.\w+Exception|   at \w[\w.]*\(', re.IGNORECASE)
_MOODLE_IZIN = re.compile(r'do not currently have permissions|nopermissions|required_capability_exception',
                          re.IGNORECASE)


class Bekliyor(Exception):
    """Senaryonun ön koşulu sağlanmadı; sonuç 'Bekliyor' olarak kaydedilir."""


def simdi() -> str:
    return datetime.datetime.now(datetime.timezone.utc).isoformat(timespec='seconds')


def yigin_izi_var(govde: str) -> bool:
    """Yanıt gövdesinde PHP/.NET çağrı yığını veya hata ayıklama bilgisi var mı (K3)."""
    return bool(_YIGIN_IZI.search(govde or ''))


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


@dataclasses.dataclass
class Gozlem:
    """Tek bir denemenin kaydı. Alan adları ortam/testler/legacy-comparison/evidence/k4-*.json ile aynıdır."""
    senaryo: str
    sistem: str  # 'moodle' | 'yeni'
    tür: str  # 'ret' | 'doğrulama' | 'okuma' | 'geri alma'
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

    def giris(self, parola: str) -> None:
        form = self.get('/login/index.php', takip=True).govde
        belirtec = re.search(r'name="logintoken"[^>]*value="([^"]+)"', form)
        if not belirtec:
            raise Bekliyor('Moodle giriş formunda logintoken yok')
        veri = urlencode({'username': self.kullanici, 'password': parola,
                          'logintoken': belirtec.group(1)}).encode()
        yanit = self._ac(Request(self.temel + '/login/index.php', data=veri), takip=True)
        if yanit.kod != 200 or '/login/' in yanit.url:
            raise Bekliyor(f'Moodle girişi başarısız: {self.kullanici}')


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


def beklenen_durum(sinif: str) -> str | None:
    return {'K': AYNI, 'D': DUZELDI}.get(sinif)


def moodle_reddetti(g: Gozlem) -> bool:
    """Moodle reddi: korunan içerik dönmedi ve giriş sayfasına yönlendirme ya da izin hatası var."""
    if g.korunan_içerik_döndü:
        return False
    giris = bool(g.yönlendirme and '/login/' in g.yönlendirme)
    return giris or bool(g.mesaj and _MOODLE_IZIN.search(g.mesaj))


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
            sonuc['notlar'].append(f'{sistem}: {neden}')
    if sonuc['notlar']:
        durum, aciklama = BEKLIYOR, '; '.join(sonuc['notlar'])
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
        if g['tür'] != 'ret':
            continue
        parcalar = [f"{g['kullanıcı']}: HTTP {g['http']}"]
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
