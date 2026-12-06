"""T-CRS-05 / CRS-FR-06, CRS-FR-09 (D): yönetici öğrenciyi derse Student rolüyle kaydeder; etkin kayıt ve ders
rolü oluşur.

Moodle'a yazar: yalnızca izole kopyada çalışır. Kayıt `TCRS05` geçici dersinde yapılır; ders sonra silinir.
Moodle'da elle kayıt (`enrol/manual/manage.php`), yeni sistemde tek örtük elle kayıt yöntemi kullanılır.
"""
from __future__ import annotations

from karsilastirma import Baglam, Gozlem, Senaryo
from senaryolar import _crs as c

KIMLIK = 'T-CRS-05'
KISA, TAM = 'TCRS05', 'T-CRS-05 Kayıt Dersi'


def eski(baglam: Baglam) -> list[Gozlem]:
    istemci, ders, g = c.m_hazirla(baglam, KIMLIK, KISA, TAM)
    try:
        once = c.m_kayit(ders['id'], c.OGRENCI)
        yanit = c.m_kaydet(istemci, ders['id'], c.OGRENCI)
        sonra = c.m_kayit(ders['id'], c.OGRENCI)
        g.append(Gozlem(KIMLIK, 'moodle', 'kabul', c.YONETICI, 'POST /enrol/manual/manage.php (ogrenci6, student)',
                        http=yanit.kod, önce=once, sonra=sonra, değişmedi=once == sonra,
                        korunan_içerik_döndü=bool(sonra and sonra.get('durum') == 'etkin'
                                                  and sonra['roller'] == ['student'])))
    finally:
        g.append(c.m_temizle(istemci, KIMLIK, KISA))
    return g


def yeni(baglam: Baglam) -> list[Gozlem]:
    istemci, ders, g = c.y_hazirla(baglam, KIMLIK, KISA, TAM)
    try:
        once = c.y_kayit(ders['id'], c.OGRENCI)
        yanit = istemci.istek('POST', f"/api/v1/courses/{ders['id']}/enrolments",
                              {'userId': c.y_kullanici(c.OGRENCI), 'role': 'Student'})
        sonra = c.y_kayit(ders['id'], c.OGRENCI)
        g.append(Gozlem(KIMLIK, 'yeni', 'kabul', c.YONETICI,
                        f"POST /api/v1/courses/{ders['id']}/enrolments (ogrenci6, Student)", http=yanit.kod,
                        hata_kodu=c.y_hata(yanit)[0], önce=once, sonra=sonra, değişmedi=once == sonra,
                        korunan_içerik_döndü=bool(yanit.kod == 201 and sonra and sonra['durum'] == 'etkin'
                                                  and sonra['roller'] == ['student'])))
    finally:
        g.append(c.y_temizle(istemci, KIMLIK, KISA))
    return g


SENARYO = Senaryo(
    kimlik=KIMLIK, gereksinim='CRS-FR-06', sinif='D',
    baslangic=f'İzole Moodle kopyası ve yeni sistem; `yonetici1` `{KISA}` geçici dersini oluşturur ve `ogrenci6`\'yı '
              'öğrenci rolüyle kaydeder; ders sonra silinir.',
    beklenen='Etkin bir kayıt oluşur ve öğrenci ders bağlamında Student rolünü alır.',
    eski=eski, yeni=yeni,
    karar=c.kabul_karari('İki sistemde de etkin kayıt ve Student rolü oluştu.'))
