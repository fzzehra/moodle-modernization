"""T-AUTH-07 / AUTH-FR-07 (K): yetki rol ve ders bağlamına göre değişir.

`ogretmen1` SENG101 ve SENG201'de düzenleyici öğretmen, CENG301'de kayıtsızdır.
Moodle: SENG101/SENG201 ders ayarları formu açılır (kabul); CENG301 ders sayfası kayıt sayfasına yönlendirir ve
ayarlar formu izin hatası verir (ret). Yeni sistem: `course.update` yetkisi SENG101/SENG201'de var (kabul);
CENG301'de not defteri ve kayıt listesi `forbidden` (ret), `course.update` yetkisi listelenmez (okuma).
"""
from __future__ import annotations

from karsilastirma import (Baglam, Bekliyor, Gozlem, Senaryo, beklenen_karari, hata_kodu, moodle_mesaji,
                           yigin_izi_var, yol)
from senaryolar._auth import moodle_ders_kisa_adi, yeni_ders_id

KIMLIK = 'T-AUTH-07'
U = 'ogretmen1'
MOODLE_DERSLER = {'SENG101': 2, 'SENG201': 3, 'CENG301': 4}
YETKILI = ('SENG101', 'SENG201')


def eski(baglam: Baglam) -> list[Gozlem]:
    for kisa, mid in MOODLE_DERSLER.items():
        if moodle_ders_kisa_adi(mid) != kisa:
            raise Bekliyor(f'Moodle ders {mid} {kisa} değil')
    istemci = baglam.moodle(U)
    gozlemler = []
    for kisa, mid in MOODLE_DERSLER.items():
        tur = 'kabul' if kisa in YETKILI else 'ret'
        yollar = [f'/course/edit.php?id={mid}'] + ([] if tur == 'kabul' else [f'/course/view.php?id={mid}'])
        for y in yollar:
            yanit = istemci.get(y)
            son = yanit
            if yanit.konum:
                son = istemci.get(yol(yanit.konum), takip=True)
            gozlemler.append(Gozlem(
                KIMLIK, 'moodle', tur, U, f'GET {y} ({kisa})', http=yanit.kod, yönlendirme=yol(yanit.konum),
                son_http=son.kod, son_url=yol(son.url) if yanit.konum else y,
                mesaj=moodle_mesaji(son.govde),
                korunan_içerik_döndü=('name="fullname"' in yanit.govde) if 'edit.php' in y
                else (yanit.kod == 200 and 'course-content' in yanit.govde),
                yığın_izi=yigin_izi_var(yanit.govde) if tur == 'ret' else None))
    return gozlemler


def yeni(baglam: Baglam) -> list[Gozlem]:
    istemci = baglam.yeni(U)
    gozlemler = []
    for kisa in MOODLE_DERSLER:
        ders_id = yeni_ders_id(istemci, kisa)
        y = f'/api/v1/auth/permissions?courseId={ders_id}&capabilities=course.update'
        yanit = istemci.istek('GET', y)
        izinler = (yanit.json() or {}).get('permissions') or []
        if kisa in YETKILI:
            gozlemler.append(Gozlem(KIMLIK, 'yeni', 'kabul', U, f'GET {y} ({kisa})', http=yanit.kod,
                                    son_http=yanit.kod, son_url=y, hata_kodu=hata_kodu(yanit),
                                    sonra={'permissions': izinler}, korunan_içerik_döndü='course.update' in izinler))
            continue
        gozlemler.append(Gozlem(KIMLIK, 'yeni', 'okuma', U, f'GET {y} ({kisa})', http=yanit.kod,
                                sonra={'permissions': izinler}))
        for y in (f'/api/v1/courses/{ders_id}/gradebook', f'/api/v1/courses/{ders_id}/enrolments'):
            yanit = istemci.istek('GET', y)
            gozlemler.append(Gozlem(KIMLIK, 'yeni', 'ret', U, f'GET {y} ({kisa})', http=yanit.kod,
                                    son_http=yanit.kod, son_url=y, hata_kodu=hata_kodu(yanit),
                                    korunan_içerik_döndü=200 <= yanit.kod < 300,
                                    yığın_izi=yigin_izi_var(yanit.govde)))
    return gozlemler


SENARYO = Senaryo(
    kimlik=KIMLIK, gereksinim='AUTH-FR-07', sinif='K',
    baslangic='Ortak örnek veri; `ogretmen1` SENG101 ve SENG201 düzenleyici öğretmeni, CENG301\'de kaydı yok.',
    beklenen='SENG101/SENG201 ayarlarına erişilir; CENG301 ders içeriği ve ayarlarına erişim reddedilir.',
    eski=eski, yeni=yeni, karar=beklenen_karari())
