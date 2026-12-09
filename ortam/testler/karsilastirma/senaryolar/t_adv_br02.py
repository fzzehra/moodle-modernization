"""T-ADV-BR02 / ADV-BR-02 (K): aynı kullanıcı aynı derse bir kez kaydolur.

Kabul ölçütü WBS-5 §7: "Aynı kullanıcı aynı derse bir kez kaydolur." Moodle kaynağı: `lib/db/install.xml:321`
(`user_enrolments`: `enrolid, userid` benzersiz, yani kayıt yöntemi örneği başına bir kayıt). Yeni sistem:
`crs_enrolments` (`CourseId`, `UserId`) benzersiz; tek örtük kayıt yöntemi (WBS-4 §0, CRS-FR-06 sapması).

Karşılaştırma adımları (ölçüt değiştirilmeden, geçici `TADVB2` dersinde):
1. `ogrenci7` kendi kaydını yapar (kabul), sonra aynı yolla ikinci kez dener (ret: ikinci kayıt oluşmaz).
2. `yonetici1` `ogrenci6`'yı elle kaydeder (kabul), sonra aynı yöntemle ikinci kez kaydetmeye çalışır (ret: ikinci kayıt
   oluşmaz).
3. Tasarım farkı (`fark` gözlemi): kendi kaydı olan `ogrenci7`'yi `yonetici1` farklı yöntemle (elle) kaydetmeye çalışır.
   Moodle'da benzersizlik örnek düzeyinde olduğundan ikinci bir kayıt satırı oluşabilir; yeni sistemde ders düzeyindedir.
Karar 1–2'nin kabul/ret gözlemlerinden verilir; 3. adım ayrışırsa sonuç "Kısmen" olarak raporlanır.
Moodle'a yazar: yalnızca izole kopyada çalışır; ders sonra silinir.
"""
from __future__ import annotations

import karsilastirma as k
from karsilastirma import Baglam, Gozlem, Senaryo
from senaryolar import _adv as a
from senaryolar import _crs as c

KIMLIK = 'T-ADV-BR02'
KISA, TAM = 'TADVB2', 'T-ADV-BR02 Tek Kayıt Dersi'
KENDI, ELLE = 'ogrenci7', 'ogrenci6'
FARK_ISLEMI = 'kendi kaydı olan öğrencinin yönetici tarafından elle de kaydedilmesi'


def _ozet(kayitlar):
    return [(r['kayıt'], r['yöntem'] if 'yöntem' in r else r.get('rol')) for r in kayitlar]


def eski(baglam: Baglam) -> list[Gozlem]:
    istemci, ders, g = c.m_hazirla(baglam, KIMLIK, KISA, TAM)
    try:
        cid = ders['id']
        a.m_kontenjan_ayarla(istemci, cid, 0)
        # 1. kendi kaydı ve tekrarı
        r = a.m_kendi_kaydi(baglam, KENDI, cid)
        ilk = a.m_kayitlar(cid, KENDI)
        g.append(Gozlem(KIMLIK, 'moodle', 'kabul', KENDI, '1. kendi kaydı (self-enrolment)', http=r['http'],
                        son_http=r['http'], sonra=ilk, korunan_içerik_döndü=len(ilk) == 1))
        r = a.m_kendi_kaydi(baglam, KENDI, cid)
        tekrar = a.m_kayitlar(cid, KENDI)
        g.append(Gozlem(KIMLIK, 'moodle', 'ret', KENDI, '1. aynı yolla ikinci kendi kaydı', http=r['http'],
                        son_http=r['http'], son_url=r['son_url'], mesaj='; '.join(r['uyarılar'])[:300] or None,
                        önce=_ozet(ilk), sonra={'kayıtlar': _ozet(tekrar), 'düğme_vardı': r['düğme_vardı']},
                        değişmedi=_ozet(ilk) == _ozet(tekrar), korunan_içerik_döndü=len(tekrar) > 1))
        # 2. elle kayıt ve aynı yöntemle tekrarı
        yanit = c.m_kaydet(istemci, cid, ELLE)
        ilk6 = a.m_kayitlar(cid, ELLE)
        g.append(Gozlem(KIMLIK, 'moodle', 'kabul', c.YONETICI, '2. elle kayıt (ogrenci6)', http=yanit.kod,
                        son_http=yanit.kod, sonra=ilk6, korunan_içerik_döndü=len(ilk6) == 1))
        yanit = a.m_elle_kayit_dene(istemci, cid, ELLE)
        tekrar6 = a.m_kayitlar(cid, ELLE)
        g.append(Gozlem(KIMLIK, 'moodle', 'ret', c.YONETICI, '2. aynı yöntemle ikinci elle kayıt (ogrenci6)',
                        http=yanit.kod, son_http=yanit.kod, son_url=k.yol(yanit.url),
                        önce=_ozet(ilk6), sonra=_ozet(tekrar6), değişmedi=_ozet(ilk6) == _ozet(tekrar6),
                        korunan_içerik_döndü=len(tekrar6) > 1))
        # 3. farklı yöntemle ikinci kayıt (tasarım farkı)
        once = a.m_kayitlar(cid, KENDI)
        yanit = a.m_elle_kayit_dene(istemci, cid, KENDI)
        sonra = a.m_kayitlar(cid, KENDI)
        sonuc = f'{len(sonra)} kayıt satırı ({", ".join(r["yöntem"] for r in sonra)})'
        g.append(a.fark_gozlemi(KIMLIK, 'moodle', c.YONETICI, FARK_ISLEMI,
                                'ikinci kayıt oluştu' if len(sonra) > len(once) else 'ikinci kayıt oluşmadı',
                                http=yanit.kod, mesaj=sonuc, önce=once,
                                sonra={'kayıtlar': sonra, 'roller': a.m_roller(cid, KENDI)},
                                değişmedi=once == sonra))
    finally:
        g.append(c.m_temizle(istemci, KIMLIK, KISA))
    return g


def yeni(baglam: Baglam) -> list[Gozlem]:
    istemci, ders, g = c.y_hazirla(baglam, KIMLIK, KISA, TAM)
    try:
        cid = ders['id']
        # 1. kendi kaydı ve tekrarı
        r = a.y_talep(baglam, KENDI, cid)
        ilk = a.y_kayitlar(cid, KENDI)
        g.append(Gozlem(KIMLIK, 'yeni', 'kabul', KENDI, '1. kendi kaydı (kayıt talebi, otomatik onay)', http=r['http'],
                        hata_kodu=r['hata_kodu'], sonra=ilk, korunan_içerik_döndü=r['http'] == 201 and len(ilk) == 1))
        talepler_once = a.y_talepler(cid, KENDI)
        r = a.y_talep(baglam, KENDI, cid)
        tekrar = a.y_kayitlar(cid, KENDI)
        talepler = a.y_talepler(cid, KENDI)
        g.append(Gozlem(KIMLIK, 'yeni', 'ret', KENDI, '1. aynı yolla ikinci kayıt talebi', http=r['http'],
                        hata_kodu=r['hata_kodu'], mesaj=r['mesaj'],
                        önce={'kayıtlar': _ozet(ilk), 'talepler': talepler_once},
                        sonra={'kayıtlar': _ozet(tekrar), 'talepler': talepler, 'canSubmit': r['canSubmit']},
                        değişmedi=_ozet(ilk) == _ozet(tekrar) and talepler_once == talepler,
                        korunan_içerik_döndü=len(tekrar) > 1))
        # 2. elle kayıt ve aynı yöntemle tekrarı
        yanit = a.y_elle_kayit_dene(istemci, cid, ELLE)
        ilk6 = a.y_kayitlar(cid, ELLE)
        g.append(Gozlem(KIMLIK, 'yeni', 'kabul', c.YONETICI, '2. elle kayıt (ogrenci6)', http=yanit.kod,
                        hata_kodu=c.y_hata(yanit)[0], sonra=ilk6, korunan_içerik_döndü=yanit.kod == 201 and len(ilk6) == 1))
        yanit = a.y_elle_kayit_dene(istemci, cid, ELLE)
        tekrar6 = a.y_kayitlar(cid, ELLE)
        g.append(Gozlem(KIMLIK, 'yeni', 'ret', c.YONETICI, '2. aynı yöntemle ikinci elle kayıt (ogrenci6)',
                        http=yanit.kod, hata_kodu=c.y_hata(yanit)[0], mesaj=c.y_hata(yanit)[1],
                        önce=_ozet(ilk6), sonra=_ozet(tekrar6), değişmedi=_ozet(ilk6) == _ozet(tekrar6),
                        korunan_içerik_döndü=len(tekrar6) > 1))
        # 3. farklı yöntemle ikinci kayıt (tasarım farkı): yeni sistemde tek yöntem olduğundan aynı elle kayıt ucu.
        once = a.y_kayitlar(cid, KENDI)
        yanit = a.y_elle_kayit_dene(istemci, cid, KENDI)
        sonra = a.y_kayitlar(cid, KENDI)
        g.append(a.fark_gozlemi(KIMLIK, 'yeni', c.YONETICI, FARK_ISLEMI,
                                'ikinci kayıt oluştu' if len(sonra) > len(once) else 'ikinci kayıt oluşmadı',
                                http=yanit.kod, hata_kodu=c.y_hata(yanit)[0], mesaj=c.y_hata(yanit)[1],
                                önce=once, sonra={'kayıtlar': sonra}, değişmedi=once == sonra))
    finally:
        g.extend(a.y_temizle(istemci, KIMLIK, KISA))
    return g


SENARYO = Senaryo(
    kimlik=KIMLIK, gereksinim='ADV-BR-02', sinif='K',
    baslangic=f'İzole Moodle kopyası ve yeni sistem; `{KISA}` geçici dersi. (1) `ogrenci7` kendi kaydını yapar ve aynı '
              'yolla tekrar dener; (2) `yonetici1` `ogrenci6`\'yı elle kaydeder ve aynı yöntemle tekrar dener; '
              '(3, tasarım farkı) `yonetici1` kendi kaydı olan `ogrenci7`\'yi elle de kaydetmeye çalışır; ders sonra silinir.',
    beklenen='1. ve 2. adımda ilk kayıt yapılır, ikinci deneme yeni kayıt oluşturmaz (kullanıcı derste tek kayıtla '
             'kalır). 3. adım bilinçli farkın ölçümüdür: Moodle benzersizliği kayıt yöntemi örneği başına, yeni sistem '
             'ders başına uygular.',
    eski=eski, yeni=yeni,
    karar=a.karar_fonksiyonu('Aynı yol ve aynı yöntemle yapılan ikinci denemeler iki sistemde de yeni kayıt oluşturmadı.',
                             'Moodle benzersizliği kayıt yöntemi örneği başına, yeni sistem ders başına uygular; '
                             'WBS-4 §0 tek kayıt yöntemi'))
