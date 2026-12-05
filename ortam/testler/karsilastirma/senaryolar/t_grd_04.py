"""T-GRD-04 / GRD-BR-02 (K): puan kaleminin alt ve üst sınırı uygulanır.

WBS-1: ayrı 0–100 ödevde sırayla 0, −1, 100, 101 gönderilir; 0 ve 100 kaydedilir, −1 ve 101 reddedilir ve
yeniden açılan formda son geçerli değer kalır. Hedef, iki sistemde de henüz puanı olmayan `ogrenci6` ve
SENG101 Ödev 2'dir (deneme 0). Moodle'a yazar: yalnızca izole kopyada (bkz. `_grd.izole_kopya_dogrula`).
Sonda özgün durum (notlandırılmadı) geri yazılır ve doğrulanır.
"""
from __future__ import annotations

from decimal import Decimal

from karsilastirma import Baglam, Gozlem, Senaryo, hata_kodu, hata_mesaji
from senaryolar import _grd as g
from senaryolar.t_grd_03 import _ders_id

KIMLIK = 'T-GRD-04'
ODEV = 'SENG101 Ödev 2'
OGRENCI_ADI, OGRENCI = 'Öğrenci 6', 'ogrenci6'
ADIMLAR = (('0', True), ('-1', False), ('100', True), ('101', False))
# Geri alma karşılaştırmasında kullanılan alanlar. Moodle boş puanla kaydedilen formda değerlendirme satırını
# "notlandırılmadı" (-1) olarak tutar; satırın varlığı ve deneme numarası bu yüzden karşılaştırılmaz.
MOODLE_ALANLAR = ('ödev', 'nihai', 'ham', 'kilitli', 'elle', 'gizli')


def _moodle_ozet(durum: dict) -> dict:
    return {a: durum[a] for a in MOODLE_ALANLAR}


def eski(baglam: Baglam) -> list[Gozlem]:
    g.izole_kopya_dogrula()
    ogretmen = baglam.moodle('ogretmen1')
    odev = g.moodle_odev(ODEV)
    uid = g.moodle_kullanicilar(ogretmen, [OGRENCI_ADI])[OGRENCI_ADI]
    baslangic = g.moodle_durum(odev, [uid])[uid]
    gozlemler = [Gozlem(KIMLIK, 'moodle', 'hazırlık', 'ogretmen1', f'{ODEV}, {OGRENCI} başlangıç durumu (SELECT)',
                        önce=_moodle_ozet(baslangic))]
    try:
        onceki = g.sayi(baslangic['ödev'])
        for puan, kabul in ADIMLAR:
            kod, hata = g.moodle_puan_gonder(ogretmen, odev, uid, puan)
            durum = g.moodle_durum(odev, [uid])[uid]
            form = g.moodle_form_puani(ogretmen, odev, uid)
            sonra = g.sayi(form)
            mesaj = (f'form hatası “{hata}”' if hata else 'form hatasız kaydedildi') + \
                f'; yeniden açılan form {form}, SQL ödev {durum["ödev"]}, defter {durum["nihai"]}'
            gozlemler.append(g.deger_gozlemi(
                KIMLIK, 'moodle', 'ogretmen1', f'puan {puan} gönder', http=kod, mesaj=mesaj, kod=None,
                once=onceki, sonra=sonra, kabul_beklenir=kabul, beklenen=Decimal(puan) if kabul else None,
                kabul_edildi=hata is None and str(durum['ödev']) == g.metin(sonra) == g.metin(Decimal(puan))))
            onceki = sonra
    finally:
        g.moodle_puan_gonder(ogretmen, odev, uid, '' if baslangic['ödev'] == '—' else baslangic['ödev'])
        gozlemler.append(g.geri_alma_dogrula(KIMLIK, 'moodle', _moodle_ozet(baslangic),
                                             _moodle_ozet(g.moodle_durum(odev, [uid])[uid]),
                                             f'{OGRENCI} puanı özgün değere ({baslangic["ödev"]}) geri yazıldı'))
    return gozlemler


def yeni(baglam: Baglam) -> list[Gozlem]:
    ogretmen = baglam.yeni('ogretmen1')
    odev = g.yeni_odev_id(ogretmen, _ders_id(ogretmen), ODEV)
    ogrenci = g.yeni_ogrenci_id(OGRENCI)
    baslangic, _ = g.yeni_puan(ogretmen, odev, ogrenci)
    gozlemler = [Gozlem(KIMLIK, 'yeni', 'hazırlık', 'ogretmen1', f'{ODEV}, {OGRENCI} deneme 0 başlangıç puanı (GET)',
                        önce=g.metin(baslangic))]
    try:
        onceki = baslangic
        for puan, kabul in ADIMLAR:
            yanit = g.yeni_puan_gonder(ogretmen, odev, ogrenci, Decimal(puan))
            sonra, _ = g.yeni_puan(ogretmen, odev, ogrenci)
            defter = g.yeni_defter(odev, ogrenci)['nihai']
            gozlemler.append(g.deger_gozlemi(
                KIMLIK, 'yeni', 'ogretmen1', f'PUT …/attempts/0/grade score={puan}', http=yanit.kod,
                mesaj=f'{hata_mesaji(yanit) or "kaydedildi"}; yeniden okunan puan {g.metin(sonra)}, defter {defter}',
                kod=hata_kodu(yanit), once=onceki, sonra=sonra, kabul_beklenir=kabul,
                beklenen=Decimal(puan) if kabul else None, kabul_edildi=200 <= yanit.kod < 300))
            onceki = sonra
    finally:
        g.yeni_puan_gonder(ogretmen, odev, ogrenci, baslangic)
        gozlemler.append(g.geri_alma_dogrula(KIMLIK, 'yeni', g.metin(baslangic),
                                             g.metin(g.yeni_puan(ogretmen, odev, ogrenci)[0]),
                                             f'{OGRENCI} puanı özgün değere ({g.metin(baslangic)}) geri yazıldı'))
    return gozlemler


SENARYO = Senaryo(
    kimlik=KIMLIK, gereksinim='GRD-BR-02', sinif='K',
    baslangic=f'Ortak örnek veri; {ODEV} 0–100, `{OGRENCI}` notlandırılmamış. `ogretmen1` sırayla 0, −1, 100, '
              '101 gönderir. Moodle izole kopyada çalışır.',
    beklenen='0 ve 100 kaydedilir; −1 ve 101 reddedilir ve son geçerli değer korunur.',
    eski=eski, yeni=yeni, karar=g.uyum_karari)
