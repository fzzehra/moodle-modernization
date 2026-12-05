"""T-AUTH-10 / AUTH-NFR-01 (Y): yetkisiz erişim yanıtı çağrı yığını ve hassas hata ayrıntısı göstermez.

WBS-1 ön koşulu Moodle'da `config.php` içinde `debug=0`, `debugdisplay=0`'dır. Yerel kurulum `config.php`'de
DEBUG_DEVELOPER kullanıyorsa Moodle tarafı Bekliyor kalır (site ayarı değiştirilmez); gözlem yine kaydedilir.
Yeni sistem: `ogrenci1` ders değiştirmeyi dener, oturumsuz istek yapılır; yanıtta yığın izi aranır.
"""
from __future__ import annotations

from karsilastirma import (Baglam, Bekliyor, Gozlem, Senaryo, hata_kodu, hata_mesaji, moodle_debug, moodle_mesaji,
                           ret_karari, yigin_izi_var, BEKLIYOR, AYNI, FARK)
from senaryolar._auth import yeni_ders_id

KIMLIK = 'T-AUTH-10'
MOODLE_DERS_ID = 2


def eski(baglam: Baglam) -> list[Gozlem]:
    debug = moodle_debug()
    istemci = baglam.moodle('ogrenci1')
    y = f'/course/edit.php?id={MOODLE_DERS_ID}'
    yanit = istemci.get(y)
    gozlemler = [Gozlem(KIMLIK, 'moodle', 'ret', 'ogrenci1', f'GET {y}', http=yanit.kod, son_http=yanit.kod,
                        son_url=y, mesaj=moodle_mesaji(yanit.govde), önce={'debug': debug},
                        korunan_içerik_döndü='name="fullname"' in yanit.govde, yığın_izi=yigin_izi_var(yanit.govde))]
    if debug['geçerli'] != 'm_config' or debug['m_config'] != 'debug=0 debugdisplay=0':
        raise Bekliyor(f"Moodle config.php debug ayarı geçerli ({debug['config_php']}); WBS-1 ön koşulu debug=0 "
                       'config.php değişikliği ister, değiştirilmedi', gozlemler)
    return gozlemler


def yeni(baglam: Baglam) -> list[Gozlem]:
    ogretmen = baglam.yeni('ogretmen1')
    ders_id = yeni_ders_id(ogretmen, 'SENG101')
    y = f'/api/v1/courses/{ders_id}'
    gozlemler = []
    for kullanici, yontem, govde in (('ogrenci1', 'PATCH', {'fullName': 'T-AUTH-10 denemesi'}),
                                     (None, 'GET', None)):
        once = (ogretmen.istek('GET', y).json() or {}).get('fullName')
        yanit = baglam.yeni(kullanici).istek(yontem, y, govde)
        sonra = (ogretmen.istek('GET', y).json() or {}).get('fullName')
        gozlemler.append(Gozlem(KIMLIK, 'yeni', 'ret', kullanici or 'anonim', f'{yontem} {y}', http=yanit.kod,
                                son_http=yanit.kod, son_url=y, mesaj=hata_mesaji(yanit), hata_kodu=hata_kodu(yanit),
                                önce={'fullName': once}, sonra={'fullName': sonra}, değişmedi=once == sonra,
                                korunan_içerik_döndü=200 <= yanit.kod < 300, yığın_izi=yigin_izi_var(yanit.govde)))
        if once != sonra:
            ogretmen.istek('PATCH', y, {'fullName': once})
    return gozlemler


def yeni_degerlendirme(yeni_g: list[Gozlem]) -> str:
    ret = [g for g in yeni_g if g.tür == 'ret']
    tamam = all(g.hata_kodu in ('forbidden', 'not_authenticated') and not g.yığın_izi and g.değişmedi for g in ret)
    return ('istekler reddedildi, yığın izi ve hata ayrıntısı dönmedi; kabul ölçütü sağlandı.' if tamam
            else 'kabul ölçütü sağlanmadı (yığın izi veya ret dışı yanıt).')


def karar(eski_g: list[Gozlem], yeni_g: list[Gozlem]) -> tuple[str, str]:
    durum, _ = ret_karari(eski_g, yeni_g)
    if durum == BEKLIYOR:
        return durum, _
    yigin = [g.sistem for g in eski_g + yeni_g if g.tür == 'ret' and g.yığın_izi]
    if 'yeni' in yigin:
        return FARK, 'Yeni sistem yanıtında yığın izi var.'
    return (AYNI, 'İki sistem de reddetti; yığın izi gösterilmedi.') if not yigin else \
        (FARK, 'Moodle yığın izi gösterdi.')


SENARYO = Senaryo(
    kimlik=KIMLIK, gereksinim='AUTH-NFR-01', sinif='Y',
    baslangic='Moodle\'da `config.php` debug=0 ve debugdisplay=0 (WBS-1). `ogrenci1` ve oturumsuz kullanıcı '
              'SENG101 ayarlarına erişmeye çalışır.',
    beklenen='Erişim reddedilir; çağrı yığını ve hassas hata ayıklama bilgisi gösterilmez.',
    eski=eski, yeni=yeni, karar=karar, yeni_degerlendirme=yeni_degerlendirme)
