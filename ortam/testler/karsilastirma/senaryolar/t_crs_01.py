"""T-CRS-01 / CRS-FR-01 (K): yönetici geçerli kategori altında yeni ders oluşturur; ders kaydedilir ve açılır.

Moodle'a yazar: yalnızca izole kopyada çalışır (bkz. `_crs.py`). Oluşturulan geçici ders `finally` içinde silinir.
"""
from __future__ import annotations

from karsilastirma import Baglam, Gozlem, Senaryo
from senaryolar import _crs as c

KIMLIK = 'T-CRS-01'
KISA, TAM = 'TCRS01', 'T-CRS-01 Deneme Dersi'


def eski(baglam: Baglam) -> list[Gozlem]:
    c.izole_kopya_dogrula()
    istemci = baglam.moodle(c.YONETICI)
    once = c.m_ders_sayisi()
    try:
        yanit, hata = c.m_ders_olustur(istemci, TAM, KISA)
        ders = c.m_ders(KISA)
        sayfa = istemci.get(f"/course/view.php?id={ders['id']}", takip=True) if ders else None
        dogru = bool(ders and ders['kategori'] == c.KATEGORI_MOODLE and ders['tam_ad'] == TAM
                     and sayfa and sayfa.kod == 200 and TAM in sayfa.govde)
        g = [Gozlem(KIMLIK, 'moodle', 'kabul', c.YONETICI, 'POST /course/edit.php?category=SENG (yeni ders)',
                    http=yanit.kod, son_url=yanit.url, mesaj=hata or (f'ders sayfası HTTP {sayfa.kod}' if sayfa else None),
                    önce={'ders_sayısı': once}, sonra={'ders_sayısı': c.m_ders_sayisi(), 'ders': ders},
                    değişmedi=False, korunan_içerik_döndü=dogru)]
    finally:
        temizlik = c.m_temizle(istemci, KIMLIK, KISA)
    return g + [temizlik]


def yeni(baglam: Baglam) -> list[Gozlem]:
    istemci = baglam.yeni(c.YONETICI)
    once = c.y_ders_sayisi()
    try:
        yanit = c.y_ders_olustur(istemci, TAM, KISA)
        ders = c.y_ders(istemci, KISA)
        oku = istemci.istek('GET', f"/api/v1/courses/{ders['id']}") if ders else None
        dogru = bool(yanit.kod == 201 and ders and ders['categoryId'] == c.y_kategori(istemci)
                     and ders['fullName'] == TAM and oku and oku.kod == 200)
        g = [Gozlem(KIMLIK, 'yeni', 'kabul', c.YONETICI, 'POST /api/v1/courses (yeni ders)', http=yanit.kod,
                    hata_kodu=c.y_hata(yanit)[0], önce={'ders_sayısı': once},
                    sonra={'ders_sayısı': c.y_ders_sayisi(), 'ders': ders}, değişmedi=False, korunan_içerik_döndü=dogru)]
    finally:
        temizlik = c.y_temizle(istemci, KIMLIK, KISA)
    return g + [temizlik]


SENARYO = Senaryo(
    kimlik=KIMLIK, gereksinim='CRS-FR-01', sinif='K',
    baslangic='İzole Moodle kopyası ve yeni sistem, ortak örnek veri; `yonetici1` (manager) Yazılım Mühendisliği '
              f'(SENG) kategorisinde `{KISA}` kısa adlı geçici ders oluşturur; ders sonra silinir.',
    beklenen='Ders seçilen kategoride oluşturulur ve açılır; ders sayısı bir artar.',
    eski=eski, yeni=yeni,
    karar=c.kabul_karari('İki sistemde de ders SENG kategorisinde oluşturuldu ve açıldı; ders sayısı bir arttı.'))
