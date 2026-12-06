"""T-CRS-04 / CRS-FR-05 (D): yönetici dersi siler; ders ve dersin kayıtları kalmaz.

Moodle'a yazar: yalnızca izole kopyada çalışır. Silinen ders, bu senaryonun oluşturduğu `TCRS04` geçici
dersidir (içinde `ogrenci6` öğrenci kaydı vardır). Silme başarısız olursa ders `finally` içinde yine silinir.
"""
from __future__ import annotations

from karsilastirma import Baglam, Gozlem, Senaryo
from senaryolar import _crs as c

KIMLIK = 'T-CRS-04'
KISA, TAM = 'TCRS04', 'T-CRS-04 Silinecek Ders'


def eski(baglam: Baglam) -> list[Gozlem]:
    istemci, ders, g = c.m_hazirla(baglam, KIMLIK, KISA, TAM)
    try:
        c.m_kaydet(istemci, ders['id'], c.OGRENCI)
        once = c.m_ders_izleri(ders['id']) | {'ogrenci6_kaydı': c.m_kayit(ders['id'], c.OGRENCI)}
        yanit = c.m_ders_sil(istemci, ders['id'])
        sonra = c.m_ders_izleri(ders['id'])
        g.append(Gozlem(KIMLIK, 'moodle', 'kabul', c.YONETICI, f"GET /course/delete.php?id={ders['id']}&delete=…&sesskey=…",
                        http=yanit.kod, önce=once, sonra=sonra, değişmedi=False,
                        korunan_içerik_döndü=bool(once['ogrenci6_kaydı']) and not any(sonra.values())))
    finally:
        g.append(c.m_temizle(istemci, KIMLIK, KISA))
    return g


def yeni(baglam: Baglam) -> list[Gozlem]:
    istemci, ders, g = c.y_hazirla(baglam, KIMLIK, KISA, TAM)
    try:
        istemci.istek('POST', f"/api/v1/courses/{ders['id']}/enrolments",
                      {'userId': c.y_kullanici(c.OGRENCI), 'role': 'Student'})
        once = c.y_ders_izleri(ders['id']) | {'ogrenci6_kaydı': c.y_kayit(ders['id'], c.OGRENCI)}
        yanit = c.y_ders_sil(istemci, ders['id'])
        sonra = c.y_ders_izleri(ders['id'])
        oku = istemci.istek('GET', f"/api/v1/courses/{ders['id']}")
        g.append(Gozlem(KIMLIK, 'yeni', 'kabul', c.YONETICI, f"DELETE /api/v1/courses/{ders['id']}", http=yanit.kod,
                        hata_kodu=c.y_hata(yanit)[0], mesaj=f'silme sonrası GET HTTP {oku.kod}', önce=once,
                        sonra=sonra, değişmedi=False,
                        korunan_içerik_döndü=bool(once['ogrenci6_kaydı']) and not any(sonra.values())
                        and oku.kod == 404))
    finally:
        g.append(c.y_temizle(istemci, KIMLIK, KISA))
    return g


SENARYO = Senaryo(
    kimlik=KIMLIK, gereksinim='CRS-FR-05', sinif='D',
    baslangic=f'İzole Moodle kopyası ve yeni sistem; `yonetici1` `{KISA}` geçici dersini oluşturur, `ogrenci6`\'yı '
              'öğrenci olarak kaydeder ve dersi siler.',
    beklenen='Ders silinir; ders satırı ve dersin kullanıcı kayıtları kalmaz.',
    eski=eski, yeni=yeni,
    karar=c.kabul_karari('İki sistemde de ders silindi; ders satırı ve kayıtları kalmadı.'))
