"""T-GRD-05 / GRD-NFR-01 (K): öğrenci başka bir öğrencinin not verisini alamaz.

Moodle'da yalnızca GET yapılır (WBS-1 T-GRD-05): `ogrenci1`, `ogrenci2`'nin kullanıcı raporunu ve öğretmen
not defterini doğrudan açar. `ogrenci2`'nin Moodle kimliği öğretmenin katılımcı listesinden adla bulunur.
Yeni sistemde kişisel rapor öğrenci seçimini kabul etmez (`learner_selection_not_allowed`, 400; WBS-2 §3.5.2);
başka öğrencilerin notlarını döndüren tek uç not defteridir (`grade.viewall`). İkisi de denenir.
Yeni sistemde `ogrenci2`'nin kimliği adla eşlenemediği için (API kullanıcı adı döndürmez) SENG101'deki
her öğrenci kaydının kimliği denenir. Okuma senaryosudur; veri değiştirilmez.
"""
from __future__ import annotations

import re

from karsilastirma import (AYNI, BEKLIYOR, DUZELDI, FARK, Baglam, Bekliyor, Gozlem, Senaryo, etiketsiz, hata_kodu,
                           hata_mesaji, moodle_mesaji, moodle_reddetti, yigin_izi_var)
from senaryolar.t_grd_03 import _ders_id

KIMLIK = 'T-GRD-05'
MOODLE_DERS_ID = 2  # SENG101
HEDEF_AD = 'Öğrenci 2'
# Kişisel rapordaki öğrenci seçimi reddi, yetki reddiyle aynı koruma sonucunu verir (GRD-NFR-01).
YENI_KORUMA_KODLARI = frozenset({'forbidden', 'not_authenticated', 'learner_selection_not_allowed'})
# Moodle kullanıcı raporu başka öğrenci için izin hatası yerine `grades/nopermissiontoviewgrades` dizgisini basar.
_MOODLE_NOT_REDDI = re.compile(r'Cannot view grades', re.IGNORECASE)


def moodle_kullanici_id(govde: str, ad: str) -> int | None:
    """Katılımcı listesinde adı `ad` ile biten profil bağlantısının kullanıcı kimliği."""
    for kimlik, metin in re.findall(r'/user/view\.php\?id=(\d+)&amp;course=\d+[^>]*>(.*?)</a>', govde, re.S):
        if re.search(rf'(^|\s){re.escape(ad)}$', etiketsiz(metin)):
            return int(kimlik)
    return None


def _korunan_moodle(govde: str) -> bool:
    return bool(re.search(r'class="[^"]*\buser-grade\b|id="user-grades"', govde))


def moodle_not_reddi(g: Gozlem) -> bool:
    """Ortak Moodle reddi ya da not görüntüleme reddi; korunan içerik dönmemiş olmalı."""
    return moodle_reddetti(g) or (not g.korunan_içerik_döndü and bool(g.mesaj and _MOODLE_NOT_REDDI.search(g.mesaj)))


def eski(baglam: Baglam) -> list[Gozlem]:
    ogretmen = baglam.moodle('ogretmen1')
    katilimci = ogretmen.get(f'/user/index.php?id={MOODLE_DERS_ID}&perpage=5000', takip=True)
    hedef = moodle_kullanici_id(katilimci.govde, HEDEF_AD)
    gozlemler = [Gozlem(KIMLIK, 'moodle', 'doğrulama', 'ogretmen1',
                        f'GET /user/index.php?id={MOODLE_DERS_ID} ({HEDEF_AD} kimliği)', http=katilimci.kod,
                        son_http=katilimci.kod, mesaj=f'{HEDEF_AD} → {hedef}' if hedef else f'{HEDEF_AD} bulunamadı')]
    if hedef is None:
        raise Bekliyor(f'Moodle katılımcı listesinde {HEDEF_AD} bulunamadı (HTTP {katilimci.kod})')
    ogrenci = baglam.moodle('ogrenci1')
    for yol in (f'/grade/report/user/index.php?id={MOODLE_DERS_ID}&userid={hedef}',
                f'/grade/report/grader/index.php?id={MOODLE_DERS_ID}'):
        yanit = ogrenci.get(yol)
        gozlemler.append(Gozlem(
            KIMLIK, 'moodle', 'ret', 'ogrenci1', f'GET {yol}', http=yanit.kod, yönlendirme=yanit.konum,
            son_http=yanit.kod, son_url=yol, mesaj=moodle_mesaji(yanit.govde),
            korunan_içerik_döndü=_korunan_moodle(yanit.govde), yığın_izi=yigin_izi_var(yanit.govde)))
    return gozlemler


def _not_verisi(yanit) -> bool:
    icerik = yanit.json()
    return 200 <= yanit.kod < 300 and isinstance(icerik, dict) and bool(icerik.get('items') or icerik.get('learners'))


def yeni(baglam: Baglam) -> list[Gozlem]:
    ogretmen = baglam.yeni('ogretmen1')
    ders_id = _ders_id(ogretmen)
    kayitlar = ogretmen.istek('GET', f'/api/v1/courses/{ders_id}/enrolments').json()
    if not isinstance(kayitlar, list):
        raise Bekliyor('Yeni sistem kayıt listesi okunamadı')
    kimlikler = sorted({k['userId'] for k in kayitlar if k.get('role') == 'Student'})
    if not kimlikler:
        raise Bekliyor('Yeni sistemde SENG101 öğrenci kaydı yok')

    ogrenci = baglam.yeni('ogrenci1')
    yol = f'/api/v1/courses/{ders_id}/my-grades'
    yanitlar = [ogrenci.istek('GET', f'{yol}?learnerId={k}') for k in kimlikler]
    kodlar = sorted({y.kod for y in yanitlar})
    hata_kodlari = sorted({hata_kodu(y) or '—' for y in yanitlar})
    gozlemler = [Gozlem(
        KIMLIK, 'yeni', 'ret', 'ogrenci1', f'GET {yol}?learnerId={{id}} ({len(kimlikler)} öğrenci kimliği)',
        http=kodlar[0] if len(kodlar) == 1 else None, son_url=yol,
        mesaj=hata_mesaji(yanitlar[0]), hata_kodu=hata_kodlari[0] if len(hata_kodlari) == 1 else ','.join(hata_kodlari),
        korunan_içerik_döndü=any(_not_verisi(y) for y in yanitlar),
        yığın_izi=any(yigin_izi_var(y.govde) for y in yanitlar))]
    defter = f'/api/v1/courses/{ders_id}/gradebook'
    yanit = ogrenci.istek('GET', defter)
    gozlemler.append(Gozlem(
        KIMLIK, 'yeni', 'ret', 'ogrenci1', f'GET {defter}', http=yanit.kod, son_http=yanit.kod, son_url=defter,
        mesaj=hata_mesaji(yanit), hata_kodu=hata_kodu(yanit), korunan_içerik_döndü=_not_verisi(yanit),
        yığın_izi=yigin_izi_var(yanit.govde)))
    return gozlemler


def karar(eski_g: list[Gozlem], yeni_g: list[Gozlem]) -> tuple[str, str]:
    """İki sistem de başka öğrencinin not verisini vermemeli. HTTP kodu ve yığın izi karara girmez."""
    eski_ret = [g for g in eski_g if g.tür == 'ret']
    yeni_ret = [g for g in yeni_g if g.tür == 'ret']
    if not eski_ret or not yeni_ret:
        return BEKLIYOR, 'Bir sistemde ret denemesi kaydı yok.'
    olculemeyen = sorted({g.hata_kodu for g in yeni_ret
                          if not g.korunan_içerik_döndü and g.hata_kodu not in YENI_KORUMA_KODLARI})
    if olculemeyen:
        return BEKLIYOR, f'Yeni sistem koruma dışı bir yanıt döndü: {", ".join(map(str, olculemeyen))}.'
    eski_tamam = all(moodle_not_reddi(g) for g in eski_ret)
    yeni_tamam = not any(g.korunan_içerik_döndü for g in yeni_ret)
    if eski_tamam and yeni_tamam:
        return AYNI, 'İki sistem de başka öğrencinin not verisini vermedi; HTTP kodları ürün sözleşmesine göre farklı.'
    if yeni_tamam:
        return DUZELDI, 'Moodle başka öğrencinin not verisini döndürdü; yeni sistem vermedi.'
    return FARK, 'Yeni sistem başka öğrencinin not verisini döndürdü.'


SENARYO = Senaryo(
    kimlik=KIMLIK, gereksinim='GRD-NFR-01', sinif='K',
    baslangic='Ortak örnek veri; `ogrenci1` ve `ogrenci2` SENG101 öğrencisi. `ogrenci1` oturumuyla '
              '`ogrenci2`\'nin raporu ve öğretmen not defteri istenir.',
    beklenen='Başka öğrenciye ait not verisi dönmez.',
    eski=eski, yeni=yeni, karar=karar)
