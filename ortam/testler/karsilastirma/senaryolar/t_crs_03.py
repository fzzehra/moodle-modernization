"""T-CRS-03 / CRS-FR-02 (K): mevcut bir kısa adla (SENG101) yeni ders oluşturma reddedilir; veri değişmez.

Ret beklendiği için Moodle'a yazmaz; yine de yazma formu gönderildiğinden izole kopyada çalışır.
Kısa ad zaten dolu olduğundan ikinci bir SENG101 oluşamaz; oluşsaydı sonuç **veri değişti** olarak görünürdü.
"""
from __future__ import annotations

from karsilastirma import Baglam, Gozlem, Senaryo
from senaryolar import _crs as c

KIMLIK = 'T-CRS-03'
TAM, MEVCUT = 'T-CRS-03 Mükerrer Kısa Ad', 'SENG101'


def eski(baglam: Baglam) -> list[Gozlem]:
    c.izole_kopya_dogrula()
    istemci = baglam.moodle(c.YONETICI)
    once = {'SENG101': c.m_ders_sayisi(MEVCUT), 'toplam': c.m_ders_sayisi()}
    yanit, hata = c.m_ders_olustur(istemci, TAM, MEVCUT)
    sonra = {'SENG101': c.m_ders_sayisi(MEVCUT), 'toplam': c.m_ders_sayisi()}
    g = [Gozlem(KIMLIK, 'moodle', 'ret', c.YONETICI, 'POST /course/edit.php?category=SENG (kısa ad SENG101)',
                http=yanit.kod, mesaj=hata, önce=once, sonra=sonra, değişmedi=once == sonra,
                korunan_içerik_döndü=once != sonra)]
    return g


def yeni(baglam: Baglam) -> list[Gozlem]:
    istemci = baglam.yeni(c.YONETICI)
    once = {'SENG101': c.y_ders_sayisi(MEVCUT), 'toplam': c.y_ders_sayisi()}
    yanit = c.y_ders_olustur(istemci, TAM, MEVCUT)
    sonra = {'SENG101': c.y_ders_sayisi(MEVCUT), 'toplam': c.y_ders_sayisi()}
    kod, mesaj = c.y_hata(yanit)
    return [Gozlem(KIMLIK, 'yeni', 'ret', c.YONETICI, 'POST /api/v1/courses (shortName SENG101)', http=yanit.kod,
                   hata_kodu=kod, mesaj=mesaj, önce=once, sonra=sonra, değişmedi=once == sonra,
                   korunan_içerik_döndü=yanit.kod in (200, 201))]


SENARYO = Senaryo(
    kimlik=KIMLIK, gereksinim='CRS-FR-02', sinif='K',
    baslangic='İzole Moodle kopyası ve yeni sistem, ortak örnek veri (SENG101 var); `yonetici1` aynı kısa adla '
              'yeni ders oluşturmayı dener.',
    beklenen='Oluşturma hata mesajıyla reddedilir; SENG101 tek kalır, ders sayısı değişmez.',
    eski=eski, yeni=yeni,
    karar=c.kabul_karari('İki sistem de mükerrer kısa adı reddetti; ders sayısı değişmedi.'))
