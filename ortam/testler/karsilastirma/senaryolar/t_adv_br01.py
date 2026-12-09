"""T-ADV-BR01 / ADV-BR-01 (K): kaydı yapan kişi ve kayıt zamanı ayrı ayrı tutulur.

Moodle `enrol_user()` kaydı yapanı `m_user_enrolments.modifierid`, zamanı `timecreated` alanına yazar
(`lib/enrollib.php:2113`). Yeni sistem karşılığı `crs_enrolments.EnrolledBy` ve `EnrolledAt` (sunucu tarafında yazılır).
Geçici `TADVB1` dersinde iki yol ölçülür:
1. Öğrencinin kendi kaydı: `ogrenci7` (Moodle self-enrolment; yeni sistemde kayıt talebi → otomatik onay).
2. Yöneticinin elle kaydı: `yonetici1`, `ogrenci6`'yı öğrenci olarak kaydeder.
Beklenen: kaydeden alanı işlemi yapan kullanıcıdır (2. yolda kayıtlı kullanıcıdan farklı), zaman işlem anındadır.
WBS-5'te istemcinin bu alanları gönderemediği `CrsEnrolmentAuditPostgresTests` ile yeni koşuda doğrulandı; tekrarlanmaz.
Moodle'a yazar: yalnızca izole kopyada çalışır; ders sonra silinir.
"""
from __future__ import annotations

from karsilastirma import Baglam, Gozlem, Senaryo
from senaryolar import _adv as a
from senaryolar import _crs as c

KIMLIK = 'T-ADV-BR01'
KISA, TAM = 'TADVB1', 'T-ADV-BR01 Kayıt İzi Dersi'
KENDI, ELLE = 'ogrenci7', 'ogrenci6'


def _uydu(kayitlar, kaydeden, once, sonra) -> bool:
    return (len(kayitlar) == 1 and kayitlar[0]['kaydeden'] == kaydeden
            and a.zaman_uydu(kayitlar[0]['zaman_epoch'], once, sonra))


def eski(baglam: Baglam) -> list[Gozlem]:
    istemci, ders, g = c.m_hazirla(baglam, KIMLIK, KISA, TAM)
    try:
        cid = ders['id']
        a.m_kontenjan_ayarla(istemci, cid, 0)  # 0: sınırsız
        t0 = a.simdi_epoch()
        r = a.m_kendi_kaydi(baglam, KENDI, cid)
        t1 = a.simdi_epoch()
        kayit = a.m_kayitlar(cid, KENDI)
        g.append(Gozlem(KIMLIK, 'moodle', 'kabul', KENDI, 'kendi kaydı (self-enrolment): modifierid, timecreated',
                        http=r['http'], son_http=r['http'], sonra={'kayıt': kayit, 'pencere_epoch': [int(t0), int(t1)]},
                        korunan_içerik_döndü=_uydu(kayit, KENDI, t0, t1)))
        t0 = a.simdi_epoch()
        yanit = c.m_kaydet(istemci, cid, ELLE)
        t1 = a.simdi_epoch()
        kayit = a.m_kayitlar(cid, ELLE)
        g.append(Gozlem(KIMLIK, 'moodle', 'kabul', c.YONETICI, 'elle kayıt (ogrenci6): modifierid, timecreated',
                        http=yanit.kod, son_http=yanit.kod,
                        sonra={'kayıt': kayit, 'pencere_epoch': [int(t0), int(t1)]},
                        korunan_içerik_döndü=_uydu(kayit, c.YONETICI, t0, t1)))
    finally:
        g.append(c.m_temizle(istemci, KIMLIK, KISA))
    return g


def yeni(baglam: Baglam) -> list[Gozlem]:
    istemci, ders, g = c.y_hazirla(baglam, KIMLIK, KISA, TAM)
    try:
        cid = ders['id']
        t0 = a.simdi_epoch()
        r = a.y_talep(baglam, KENDI, cid)
        t1 = a.simdi_epoch()
        kayit = a.y_kayitlar(cid, KENDI)
        g.append(Gozlem(KIMLIK, 'yeni', 'kabul', KENDI, 'kendi kaydı (kayıt talebi, otomatik onay): EnrolledBy, EnrolledAt',
                        http=r['http'], hata_kodu=r['hata_kodu'],
                        sonra={'kayıt': kayit, 'talep_durumu': r['talep_durumu'], 'pencere_epoch': [int(t0), int(t1)]},
                        korunan_içerik_döndü=r['http'] == 201 and _uydu(kayit, KENDI, t0, t1)))
        t0 = a.simdi_epoch()
        yanit = a.y_elle_kayit_dene(istemci, cid, ELLE)
        t1 = a.simdi_epoch()
        kayit = a.y_kayitlar(cid, ELLE)
        g.append(Gozlem(KIMLIK, 'yeni', 'kabul', c.YONETICI, 'elle kayıt (ogrenci6): EnrolledBy, EnrolledAt',
                        http=yanit.kod, hata_kodu=c.y_hata(yanit)[0],
                        sonra={'kayıt': kayit, 'pencere_epoch': [int(t0), int(t1)]},
                        korunan_içerik_döndü=yanit.kod == 201 and _uydu(kayit, c.YONETICI, t0, t1)))
    finally:
        g.extend(a.y_temizle(istemci, KIMLIK, KISA))
    return g


SENARYO = Senaryo(
    kimlik=KIMLIK, gereksinim='ADV-BR-01', sinif='K',
    baslangic=f'İzole Moodle kopyası ve yeni sistem; `{KISA}` geçici dersi. `ogrenci7` kendi kaydını yapar (Moodle '
              'self-enrolment, yeni sistemde kayıt talebi); `yonetici1` `ogrenci6`\'yı elle öğrenci olarak kaydeder; '
              'ders sonra silinir.',
    beklenen='Her kayıtta kaydeden (Moodle `modifierid`, yeni `EnrolledBy`) işlemi yapan kullanıcıdır, kayıtlı '
             'kullanıcıdan ayrı tutulur; kayıt zamanı (Moodle `timecreated`, yeni `EnrolledAt`) işlem anındadır.',
    eski=eski, yeni=yeni,
    karar=a.karar_fonksiyonu('İki sistemde de kaydeden ve kayıt zamanı ayrı alanlarda, işlemi yapan kullanıcı ve '
                             'işlem anıyla yazıldı.'))
