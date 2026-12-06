"""T-CRS-06 / CRS-FR-07 (K): yönetici öğrencinin kayıt durumunu askıya (Suspended) alır.

Moodle'a yazar: yalnızca izole kopyada çalışır. `TCRS06` geçici dersinde yapılır; ders sonra silinir.
"""
from __future__ import annotations

from karsilastirma import Baglam, Gozlem, Senaryo
from senaryolar import _crs as c

KIMLIK = 'T-CRS-06'
KISA, TAM = 'TCRS06', 'T-CRS-06 Kayıt Durumu Dersi'


def eski(baglam: Baglam) -> list[Gozlem]:
    istemci, ders, g = c.m_hazirla(baglam, KIMLIK, KISA, TAM)
    try:
        c.m_kaydet(istemci, ders['id'], c.OGRENCI)
        once = c.m_kayit(ders['id'], c.OGRENCI)
        yanit, hata = c.m_kayit_durumu(istemci, once['kayıt'], askida=True)
        sonra = c.m_kayit(ders['id'], c.OGRENCI)
        g.append(Gozlem(KIMLIK, 'moodle', 'kabul', c.YONETICI, f"POST /enrol/editenrolment.php?ue={once['kayıt']} (status=1)",
                        http=yanit.kod, mesaj=hata, önce=once, sonra=sonra, değişmedi=once == sonra,
                        korunan_içerik_döndü=bool(once['durum'] == 'etkin' and sonra and sonra['durum'] == 'askıda')))
    finally:
        g.append(c.m_temizle(istemci, KIMLIK, KISA))
    return g


def yeni(baglam: Baglam) -> list[Gozlem]:
    istemci, ders, g = c.y_hazirla(baglam, KIMLIK, KISA, TAM)
    try:
        istemci.istek('POST', f"/api/v1/courses/{ders['id']}/enrolments",
                      {'userId': c.y_kullanici(c.OGRENCI), 'role': 'Student'})
        once = c.y_kayit(ders['id'], c.OGRENCI)
        yanit = istemci.istek('PATCH', f"/api/v1/courses/{ders['id']}/enrolments/{once['kayıt']}", {'suspended': True})
        sonra = c.y_kayit(ders['id'], c.OGRENCI)
        g.append(Gozlem(KIMLIK, 'yeni', 'kabul', c.YONETICI,
                        f"PATCH /api/v1/courses/{ders['id']}/enrolments/{once['kayıt']} (suspended=true)",
                        http=yanit.kod, hata_kodu=c.y_hata(yanit)[0], önce=once, sonra=sonra, değişmedi=once == sonra,
                        korunan_içerik_döndü=bool(yanit.kod == 200 and once['durum'] == 'etkin' and sonra
                                                  and sonra['durum'] == 'askıda')))
    finally:
        g.append(c.y_temizle(istemci, KIMLIK, KISA))
    return g


SENARYO = Senaryo(
    kimlik=KIMLIK, gereksinim='CRS-FR-07', sinif='K',
    baslangic=f'İzole Moodle kopyası ve yeni sistem; `yonetici1` `{KISA}` geçici dersine `ogrenci6`\'yı kaydeder ve '
              'kaydı askıya alır; ders sonra silinir.',
    beklenen='Kayıt silinmeden askıda duruma geçer (Moodle `status = 1`, yeni sistem `Suspended = true`).',
    eski=eski, yeni=yeni, karar=c.kabul_karari('İki sistemde de kayıt askıya alındı; kayıt satırı korundu.'))
