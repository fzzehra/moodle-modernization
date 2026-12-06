"""T-CRS-07 / CRS-FR-08 (D): yönetici öğrenciyi dersten çıkarır; kayıt ve ders rolü kalmaz.

Moodle'a yazar: yalnızca izole kopyada çalışır. `TCRS07` geçici dersinde yapılır; ders sonra silinir.
"""
from __future__ import annotations

from karsilastirma import Baglam, Gozlem, Senaryo
from senaryolar import _crs as c

KIMLIK = 'T-CRS-07'
KISA, TAM = 'TCRS07', 'T-CRS-07 Kayıt Silme Dersi'


def eski(baglam: Baglam) -> list[Gozlem]:
    istemci, ders, g = c.m_hazirla(baglam, KIMLIK, KISA, TAM)
    try:
        c.m_kaydet(istemci, ders['id'], c.OGRENCI)
        once = c.m_kayit(ders['id'], c.OGRENCI)
        yanit = c.m_kaydi_sil(istemci, once['kayıt'], ders['id'])
        sonra = c.m_kayit(ders['id'], c.OGRENCI)
        g.append(Gozlem(KIMLIK, 'moodle', 'kabul', c.YONETICI,
                        f"GET /enrol/unenroluser.php?ue={once['kayıt']}&confirm=1&sesskey=…", http=yanit.kod,
                        önce=once, sonra=sonra, değişmedi=once == sonra,
                        korunan_içerik_döndü=bool(once and once.get('kayıt')) and sonra is None))
    finally:
        g.append(c.m_temizle(istemci, KIMLIK, KISA))
    return g


def yeni(baglam: Baglam) -> list[Gozlem]:
    istemci, ders, g = c.y_hazirla(baglam, KIMLIK, KISA, TAM)
    try:
        istemci.istek('POST', f"/api/v1/courses/{ders['id']}/enrolments",
                      {'userId': c.y_kullanici(c.OGRENCI), 'role': 'Student'})
        once = c.y_kayit(ders['id'], c.OGRENCI)
        yanit = istemci.istek('DELETE', f"/api/v1/courses/{ders['id']}/enrolments/{once['kayıt']}")
        sonra = c.y_kayit(ders['id'], c.OGRENCI)
        g.append(Gozlem(KIMLIK, 'yeni', 'kabul', c.YONETICI,
                        f"DELETE /api/v1/courses/{ders['id']}/enrolments/{once['kayıt']}", http=yanit.kod,
                        hata_kodu=c.y_hata(yanit)[0], önce=once, sonra=sonra, değişmedi=once == sonra,
                        korunan_içerik_döndü=bool(yanit.kod in (200, 204) and once) and sonra is None))
    finally:
        g.append(c.y_temizle(istemci, KIMLIK, KISA))
    return g


SENARYO = Senaryo(
    kimlik=KIMLIK, gereksinim='CRS-FR-08', sinif='D',
    baslangic=f'İzole Moodle kopyası ve yeni sistem; `yonetici1` `{KISA}` geçici dersine `ogrenci6`\'yı kaydeder ve '
              'dersten çıkarır; ders sonra silinir.',
    beklenen='Kayıt silinir; öğrencinin ders bağlamındaki rolü de kalmaz.',
    eski=eski, yeni=yeni, karar=c.kabul_karari('İki sistemde de kayıt ve ders rolü silindi.'))
