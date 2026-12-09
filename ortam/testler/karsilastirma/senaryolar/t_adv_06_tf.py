"""T-ADV-06-TF / ADV-FR-06, ADV-BR-03 (K, tasarım farkı): kontenjan neyi sayar?

WBS-1 T-ADV-E01'in (tarihsel) ek bulgusu: Moodle self-enrolment kontenjanı (`enrol/self/lib.php:334-339`) yalnızca aynı
self örneğine kayıtlı kullanıcıları sayar; elle kayıtlı öğrenciler sayılmaz (ADV-BUG-04). Yeni sistemde kontenjan
dersteki kontenjandan sayılan Student kayıtlarının toplamıdır (K2, sözleşme §5.2/§6; WBS-4 §0 tek kayıt yöntemi).
Bu senaryo aynı girdiyi iki sisteme verir: geçici `TADV06T` dersinde kontenjan 1, `ogrenci8` yönetici tarafından elle
öğrenci olarak kayıtlı; `ogrenci7` kendi kaydını yapar. Sonuçlar `fark` gözlemi olarak kaydedilir.
Moodle'a yazar: yalnızca izole kopyada çalışır; ders sonra silinir.
"""
from __future__ import annotations

from karsilastirma import Baglam, Bekliyor, Gozlem, Senaryo
from senaryolar import _adv as a
from senaryolar import _crs as c

KIMLIK = 'T-ADV-06-TF'
KISA, TAM = 'TADV06T', 'T-ADV-06 Tasarım Farkı Dersi'
ELLE, KENDI = 'ogrenci8', 'ogrenci7'
ISLEM = 'kontenjan 1, bir elle kayıtlı öğrenci varken öğrencinin kendi kaydı'


def eski(baglam: Baglam) -> list[Gozlem]:
    istemci, ders, g = c.m_hazirla(baglam, KIMLIK, KISA, TAM)
    try:
        cid = ders['id']
        a.m_kontenjan_ayarla(istemci, cid, 1)
        c.m_kaydet(istemci, cid, ELLE)
        elle = a.m_kayitlar(cid, ELLE)
        if not elle:
            raise Bekliyor('Moodle elle kayıt yapılamadı')
        g.append(Gozlem(KIMLIK, 'moodle', 'hazırlık', c.YONETICI, 'kontenjan 1; ogrenci8 elle öğrenci kaydı',
                        sonra={'ogrenci8': elle, 'self_örneği': a.m_self_ornegi(cid)}))
        once = a.m_kayitlar(cid, KENDI)
        r = a.m_kendi_kaydi(baglam, KENDI, cid)
        sonra = a.m_kayitlar(cid, KENDI)
        sonuc = 'kabul (kayıt oluştu)' if sonra else 'ret (kayıt oluşmadı)'
        g.append(a.fark_gozlemi(KIMLIK, 'moodle', KENDI, ISLEM, sonuc, http=r['http'], son_url=r['son_url'],
                                mesaj='; '.join(r['uyarılar'])[:300] or None, önce=once,
                                sonra={'ogrenci7': sonra, 'düğme_vardı': r['düğme_vardı']}, değişmedi=once == sonra))
    finally:
        g.append(c.m_temizle(istemci, KIMLIK, KISA))
    return g


def yeni(baglam: Baglam) -> list[Gozlem]:
    istemci, ders, g = c.y_hazirla(baglam, KIMLIK, KISA, TAM)
    try:
        cid = ders['id']
        a.y_kontenjan_ayarla(istemci, cid, 1)
        yanit = a.y_elle_kayit_dene(istemci, cid, ELLE)
        elle = a.y_kayitlar(cid, ELLE)
        if yanit.kod != 201 or not elle:
            raise Bekliyor(f'Yeni sistemde elle kayıt yapılamadı: HTTP {yanit.kod}')
        g.append(Gozlem(KIMLIK, 'yeni', 'hazırlık', c.YONETICI, 'kontenjan 1; ogrenci8 elle öğrenci kaydı',
                        http=yanit.kod, sonra={'ogrenci8': elle}))
        once = a.y_kayitlar(cid, KENDI)
        r = a.y_talep(baglam, KENDI, cid)
        sonra = a.y_kayitlar(cid, KENDI)
        sonuc = 'kabul (kayıt oluştu)' if sonra else 'ret (kayıt oluşmadı)'
        g.append(a.fark_gozlemi(KIMLIK, 'yeni', KENDI, ISLEM, sonuc, http=r['http'], hata_kodu=r['hata_kodu'],
                                mesaj=r['mesaj'], önce=once,
                                sonra={'ogrenci7': sonra, 'canSubmit': r['canSubmit'], 'kontenjan': r['kontenjan']},
                                değişmedi=once == sonra))
    finally:
        g.extend(a.y_temizle(istemci, KIMLIK, KISA))
    return g


def karar(eski_g: list[Gozlem], yeni_g: list[Gozlem]) -> tuple[str, str]:
    e = [g for g in eski_g if g.tür == a.FARK]
    y = [g for g in yeni_g if g.tür == a.FARK]
    if len(e) != 1 or len(y) != 1:
        return 'Bekliyor', 'Tasarım farkı gözlemi eksik.'
    m, n = e[0].sonra['sonuç'], y[0].sonra['sonuç']
    if m == n:
        return 'Aynı', f'İki sistemde de {m}.'
    return 'Fark', (f'Bilinçli tasarım farkı: Moodle {m} (self kontenjanı yalnızca kendi örneğini sayar, elle kayıt '
                    f'sayılmaz), yeni sistem {n} (kontenjan dersteki bütün Student kayıtlarını sayar, K2).')


SENARYO = Senaryo(
    kimlik=KIMLIK, gereksinim='ADV-FR-06, ADV-BR-03 (tasarım farkı)', sinif='K',
    baslangic=f'İzole Moodle kopyası ve yeni sistem; `{KISA}` geçici dersinde kontenjan 1 ve `ogrenci8` yönetici '
              'tarafından elle öğrenci olarak kayıtlı. `ogrenci7` kendi kaydını yapar (Moodle self-enrolment, yeni '
              'sistemde kayıt talebi); ders sonra silinir.',
    beklenen='Bilinçli farkın ölçümü: Moodle elle kaydı self kontenjanına saymaz (kayıt kabul edilir, T-ADV-E01 ek '
             'bulgusu); yeni sistem dersteki bütün öğrencileri sayar (talep reddedilir).',
    eski=eski, yeni=yeni, karar=karar)
