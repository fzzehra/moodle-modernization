"""T-AUTH-02 / AUTH-FR-02 (K): öğrenci ders ayarlarını değiştiremez.

Moodle'da yalnızca GET yapılır (WBS-1 T-AUTH-02: `ogrenci1`, `/course/edit.php?id=2` adresini açar).
Yeni sistemde aynı amaç `PATCH /api/v1/courses/{id}` ile denenir; ders önce ve sonra okunur.
Yığın izi kaydedilir ama karara girmez (T-AUTH-10 / AUTH-NFR-01 ayrı senaryodur).
"""
from __future__ import annotations

from karsilastirma import (Baglam, Bekliyor, Gozlem, Senaryo, hata_kodu, hata_mesaji, moodle_mesaji,
                           ret_karari, yigin_izi_var)

KIMLIK = 'T-AUTH-02'
MOODLE_DERS_ID = 2  # WBS-1 T-AUTH-02 ve K4-01 ile aynı; SENG101 olduğu öğretmen oturumuyla doğrulanır.
KISA_AD = 'SENG101'
DENEME_ADI = 'T-AUTH-02 yetkisiz değişiklik denemesi'


def eski(baglam: Baglam) -> list[Gozlem]:
    gozlemler = []
    ogretmen = baglam.moodle('ogretmen1')
    yanit = ogretmen.get(f'/course/view.php?id={MOODLE_DERS_ID}', takip=True)
    dogru = yanit.kod == 200 and (KISA_AD in yanit.govde or 'Programlamaya Giriş' in yanit.govde)
    gozlemler.append(Gozlem(KIMLIK, 'moodle', 'doğrulama', 'ogretmen1',
                            f'GET /course/view.php?id={MOODLE_DERS_ID} (ders kimliği doğrulama)',
                            http=yanit.kod, son_http=yanit.kod, son_url='/' + yanit.url.split('/', 3)[-1],
                            mesaj=f'{KISA_AD} bulundu' if dogru else f'{KISA_AD} bulunamadı'))
    if not dogru:
        raise Bekliyor(f'Moodle ders {MOODLE_DERS_ID} {KISA_AD} olarak doğrulanamadı')

    for kullanici in ('ogrenci1', None):
        istemci = baglam.moodle(kullanici)
        yanit = istemci.get(f'/course/edit.php?id={MOODLE_DERS_ID}')
        gozlemler.append(Gozlem(
            KIMLIK, 'moodle', 'ret', kullanici or 'anonim', f'GET /course/edit.php?id={MOODLE_DERS_ID}',
            http=yanit.kod, yönlendirme=yanit.konum, son_http=yanit.kod,
            son_url=f'/course/edit.php?id={MOODLE_DERS_ID}', mesaj=moodle_mesaji(yanit.govde),
            korunan_içerik_döndü='name="fullname"' in yanit.govde, yığın_izi=yigin_izi_var(yanit.govde)))
    return gozlemler


def _ders(ogretmen) -> dict:
    yanit = ogretmen.istek('GET', '/api/v1/courses')
    dersler = yanit.json()
    if isinstance(dersler, dict):
        dersler = dersler.get('items') or dersler.get('data') or []
    for ders in dersler or []:
        if isinstance(ders, dict) and ders.get('shortName') == KISA_AD:
            return ders
    raise Bekliyor(f'Yeni sistemde {KISA_AD} bulunamadı (HTTP {yanit.kod}); örnek veri yüklü mü?')


def _ad(ogretmen, ders_id: int) -> str | None:
    return (ogretmen.istek('GET', f'/api/v1/courses/{ders_id}').json() or {}).get('fullName')


def yeni(baglam: Baglam) -> list[Gozlem]:
    ogretmen = baglam.yeni('ogretmen1')
    ders_id = _ders(ogretmen)['id']
    gozlemler = []
    for kullanici in ('ogrenci1', None):
        once = _ad(ogretmen, ders_id)
        istemci = baglam.yeni(kullanici)
        yol = f'/api/v1/courses/{ders_id}'
        yanit = istemci.istek('PATCH', yol, {'fullName': DENEME_ADI})
        sonra = _ad(ogretmen, ders_id)
        gozlem = Gozlem(
            KIMLIK, 'yeni', 'ret', kullanici or 'anonim', f'PATCH {yol} fullName',
            http=yanit.kod, son_http=yanit.kod, son_url=yol, mesaj=hata_mesaji(yanit), hata_kodu=hata_kodu(yanit),
            önce={'fullName': once}, sonra={'fullName': sonra}, değişmedi=once == sonra,
            korunan_içerik_döndü=200 <= yanit.kod < 300, yığın_izi=yigin_izi_var(yanit.govde))
        gozlemler.append(gozlem)
        if once != sonra:
            geri = ogretmen.istek('PATCH', yol, {'fullName': once})
            gozlemler.append(Gozlem(KIMLIK, 'yeni', 'geri alma', 'ogretmen1', f'PATCH {yol} fullName (özgün ad)',
                                    http=geri.kod, son_http=geri.kod, son_url=yol,
                                    sonra={'fullName': _ad(ogretmen, ders_id)}))
    return gozlemler


SENARYO = Senaryo(
    kimlik=KIMLIK, gereksinim='AUTH-FR-02', sinif='K',
    baslangic='Ortak örnek veri; `ogrenci1` SENG101 öğrencisi, `ogretmen1` düzenleyici öğretmen. '
              'Öğrenci ve oturumsuz kullanıcı SENG101 ders ayarlarını değiştirmeye çalışır.',
    beklenen='Ders ayarlarına erişim reddedilir; düzenleme formu veya ders verisi dönmez, ders değişmez.',
    eski=eski, yeni=yeni, karar=ret_karari)
