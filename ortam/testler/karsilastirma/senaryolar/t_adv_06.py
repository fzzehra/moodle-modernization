"""T-ADV-06 / ADV-FR-06, ADV-BR-03 (K): kontenjan dolunca yeni kayıt reddedilir, mevcut kayıt etkilenmez.

Eşdeğer koşul: geçici `TADV06` dersinde kontenjan 1 ve dersin başka öğrencisi yok. `ogrenci7` kendi kaydını yapar
(Moodle self-enrolment, yeni sistemde kayıt talebi → otomatik onay), sonra `ogrenci6` dener. Moodle tarafı WBS-1
T-ADV-E01'in (CENG301, tarihsel) yeni koşusudur; ortak örnek veriye dokunmamak için geçici derste yapılır.
Moodle'a yazar: yalnızca izole kopyada çalışır; ders sonra silinir.
"""
from __future__ import annotations

from karsilastirma import Baglam, Gozlem, Senaryo
from senaryolar import _adv as a
from senaryolar import _crs as c

KIMLIK = 'T-ADV-06'
KISA, TAM = 'TADV06', 'T-ADV-06 Kontenjan Dersi'
DOLDURAN, YENI_OGR = 'ogrenci7', 'ogrenci6'


def eski(baglam: Baglam) -> list[Gozlem]:
    istemci, ders, g = c.m_hazirla(baglam, KIMLIK, KISA, TAM)
    try:
        cid = ders['id']
        ornek = a.m_kontenjan_ayarla(istemci, cid, 1)
        g.append(Gozlem(KIMLIK, 'moodle', 'hazırlık', c.YONETICI, 'self-enrolment etkin, kontenjan (customint3) 1',
                        sonra=ornek))
        once7 = a.m_kayitlar(cid, DOLDURAN)
        r7 = a.m_kendi_kaydi(baglam, DOLDURAN, cid)
        sonra7 = a.m_kayitlar(cid, DOLDURAN)
        g.append(Gozlem(KIMLIK, 'moodle', 'kabul', DOLDURAN, 'GET /enrol/index.php?action=enrol (kontenjan 1, boş)',
                        http=r7['http'], son_http=r7['http'], son_url=r7['son_url'], önce=once7, sonra=sonra7,
                        değişmedi=once7 == sonra7,
                        korunan_içerik_döndü=len(sonra7) == 1 and sonra7[0]['durum'] == 'etkin'
                        and a.m_roller(cid, DOLDURAN) == ['student']))
        once6 = a.m_kayitlar(cid, YENI_OGR)
        r6 = a.m_kendi_kaydi(baglam, YENI_OGR, cid)
        sonra6, sonra7b = a.m_kayitlar(cid, YENI_OGR), a.m_kayitlar(cid, DOLDURAN)
        g.append(Gozlem(KIMLIK, 'moodle', 'ret', YENI_OGR, 'GET /enrol/index.php?action=enrol (kontenjan dolu)',
                        http=r6['http'], son_http=r6['http'], son_url=r6['son_url'],
                        mesaj='; '.join(r6['sayfa_uyarıları'] + r6['uyarılar'])[:300] or None,
                        önce={'ogrenci6': once6, 'ogrenci7': sonra7},
                        sonra={'ogrenci6': sonra6, 'ogrenci7': sonra7b, 'düğme_vardı': r6['düğme_vardı']},
                        değişmedi=once6 == sonra6 == [] and sonra7b == sonra7,
                        korunan_içerik_döndü=bool(sonra6)))
    finally:
        g.append(c.m_temizle(istemci, KIMLIK, KISA))
    return g


def yeni(baglam: Baglam) -> list[Gozlem]:
    istemci, ders, g = c.y_hazirla(baglam, KIMLIK, KISA, TAM)
    try:
        cid = ders['id']
        ayar = a.y_kontenjan_ayarla(istemci, cid, 1)
        g.append(Gozlem(KIMLIK, 'yeni', 'hazırlık', c.YONETICI, 'PUT advising-settings (maxActiveStudents 1)', sonra=ayar))
        once7 = a.y_kayitlar(cid, DOLDURAN)
        r7 = a.y_talep(baglam, DOLDURAN, cid)
        sonra7 = a.y_kayitlar(cid, DOLDURAN)
        g.append(Gozlem(KIMLIK, 'yeni', 'kabul', DOLDURAN, f'POST /api/v1/courses/{cid}/enrollment-requests (kontenjan 1, boş)',
                        http=r7['http'], hata_kodu=r7['hata_kodu'], önce=once7,
                        sonra={'kayıt': sonra7, 'talep_durumu': r7['talep_durumu'], 'canSubmit': r7['canSubmit']},
                        değişmedi=once7 == sonra7,
                        korunan_içerik_döndü=r7['http'] == 201 and len(sonra7) == 1 and sonra7[0]['durum'] == 'etkin'
                        and sonra7[0]['rol'] == 'Student'))
        once6 = a.y_kayitlar(cid, YENI_OGR)
        r6 = a.y_talep(baglam, YENI_OGR, cid)
        sonra6, sonra7b = a.y_kayitlar(cid, YENI_OGR), a.y_kayitlar(cid, DOLDURAN)
        talepler6 = a.y_talepler(cid, YENI_OGR)
        g.append(Gozlem(KIMLIK, 'yeni', 'ret', YENI_OGR, f'POST /api/v1/courses/{cid}/enrollment-requests (kontenjan dolu)',
                        http=r6['http'], hata_kodu=r6['hata_kodu'], mesaj=r6['mesaj'],
                        önce={'ogrenci6': once6, 'ogrenci7': sonra7},
                        sonra={'ogrenci6': sonra6, 'ogrenci6_talepleri': talepler6, 'ogrenci7': sonra7b,
                               'canSubmit': r6['canSubmit'], 'kontenjan': r6['kontenjan']},
                        değişmedi=once6 == sonra6 == [] and talepler6 == [] and sonra7b == sonra7,
                        korunan_içerik_döndü=bool(sonra6)))
    finally:
        g.extend(a.y_temizle(istemci, KIMLIK, KISA))
    return g


SENARYO = Senaryo(
    kimlik=KIMLIK, gereksinim='ADV-FR-06, ADV-BR-03', sinif='K',
    baslangic=f'İzole Moodle kopyası ve yeni sistem; `{KISA}` geçici dersinde kontenjan 1 (Moodle self-enrolment '
              '`customint3`, yeni sistem `maxActiveStudents`), derste başka öğrenci yok. `ogrenci7` kendi kaydını yapar '
              '(Moodle self-enrolment, yeni sistemde kayıt talebi), sonra `ogrenci6` dener; ders sonra silinir.',
    beklenen='`ogrenci7` kaydolur; `ogrenci6`\'nın kaydı reddedilir ve kayıt oluşmaz; `ogrenci7`\'nin kaydı değişmez.',
    eski=eski, yeni=yeni,
    karar=a.karar_fonksiyonu('İki sistemde de ilk öğrenci kaydoldu, kontenjan dolunca ikincisi reddedildi, '
                             'ilk kayıt değişmedi.'))
