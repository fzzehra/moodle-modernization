"""T-CRS-02 / CRS-FR-04 (K): yönetici mevcut dersin tam adını günceller; yeni ad kaydedilir, kısa ad korunur.

Moodle'a yazar: yalnızca izole kopyada çalışır. Güncelleme `TCRS02` geçici dersinde yapılır; ders sonra silinir.
"""
from __future__ import annotations

from karsilastirma import Baglam, Gozlem, Senaryo
from senaryolar import _crs as c

KIMLIK = 'T-CRS-02'
KISA, TAM, YENI_AD = 'TCRS02', 'T-CRS-02 Deneme Dersi', 'T-CRS-02 Deneme Dersi (güncellendi)'


def eski(baglam: Baglam) -> list[Gozlem]:
    istemci, ders, g = c.m_hazirla(baglam, KIMLIK, KISA, TAM)
    try:
        yanit, hata = c.m_ders_guncelle(istemci, ders['id'], YENI_AD)
        sonra = c.m_ders(KISA)
        g.append(Gozlem(KIMLIK, 'moodle', 'kabul', c.YONETICI, f"POST /course/edit.php?id={ders['id']} (tam ad)",
                        http=yanit.kod, mesaj=hata, önce=ders, sonra=sonra, değişmedi=sonra == ders,
                        korunan_içerik_döndü=bool(sonra and sonra['tam_ad'] == YENI_AD and sonra['kısa_ad'] == KISA)))
    finally:
        g.append(c.m_temizle(istemci, KIMLIK, KISA))
    return g


def yeni(baglam: Baglam) -> list[Gozlem]:
    istemci, ders, g = c.y_hazirla(baglam, KIMLIK, KISA, TAM)
    try:
        yanit = istemci.istek('PATCH', f"/api/v1/courses/{ders['id']}", {'fullName': YENI_AD})
        sonra = c.y_ders(istemci, KISA)
        g.append(Gozlem(KIMLIK, 'yeni', 'kabul', c.YONETICI, f"PATCH /api/v1/courses/{ders['id']} (fullName)",
                        http=yanit.kod, hata_kodu=c.y_hata(yanit)[0], önce=ders, sonra=sonra, değişmedi=sonra == ders,
                        korunan_içerik_döndü=bool(yanit.kod == 200 and sonra and sonra['fullName'] == YENI_AD
                                                  and sonra['shortName'] == KISA)))
    finally:
        g.append(c.y_temizle(istemci, KIMLIK, KISA))
    return g


SENARYO = Senaryo(
    kimlik=KIMLIK, gereksinim='CRS-FR-04', sinif='K',
    baslangic=f'İzole Moodle kopyası ve yeni sistem; `yonetici1` `{KISA}` geçici dersini oluşturur ve tam adını '
              'değiştirir; ders sonra silinir.',
    beklenen='Tam ad güncellenir; kısa ad ve kategori korunur.',
    eski=eski, yeni=yeni, karar=c.kabul_karari('İki sistemde de tam ad güncellendi; kısa ad korundu.'))
