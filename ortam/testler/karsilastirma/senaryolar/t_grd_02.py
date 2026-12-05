"""T-GRD-02 / GRD-FR-02 (K): öğrenci kendi görünür notunu raporda görür; gizli değer açıklanmaz.

WBS-1: `ogrenci1` SENG101 kullanıcı raporunda Ödev 1 için 85'i görür; gizli puan görünmez ve kalem satırı
ders politikasına uyar. Üç adım: (1) görünür 85, (2) yalnızca bu not gizli, (3) kalem gizli. Her adımdan sonra
öğrenci raporu okunur. Moodle'da gizleme öğretmenin not ve kalem formlarıyla yapılır; yeni sistemde arayüz
olmadığından `Hidden` bayrağı test veritabanında kurulur ve `ogrenci1`'in 85'i önce API ile yazılır. Gizli
adımlarda karar yalnızca 85'in açıklanmamasına bakar; satırın görünüp görünmemesi kayda yazılır (Moodle'da
rapor ayarına bağlıdır). Moodle'a yazar: yalnızca izole kopyada. Bütün değişiklikler sonda geri alınır.
"""
from __future__ import annotations

from decimal import Decimal

from karsilastirma import Baglam, Gozlem, Senaryo, hata_kodu
from senaryolar import _grd as g
from senaryolar.t_grd_03 import _ders_id

KIMLIK = 'T-GRD-02'
ODEV = 'SENG101 Ödev 1'
OGRENCI_ADI, OGRENCI = 'Öğrenci 1', 'ogrenci1'
PUAN = Decimal(85)


def _rapor_kontrolu(sistem: str, adim: str, http: int, satir_var: bool, puan: Decimal | None,
                    gorunur_beklenir: bool) -> Gozlem:
    uydu = (satir_var and puan == PUAN) if gorunur_beklenir else puan != PUAN
    return g.kontrol_gozlemi(
        KIMLIK, sistem, OGRENCI, f'öğrenci raporu: {adim}', uydu,
        f'{ODEV} satırı {"var" if satir_var else "yok"}, puan {g.metin(puan)}', http=http,
        ek={'satır': satir_var, 'puan': g.metin(puan), 'görünür_beklenir': gorunur_beklenir})


def eski(baglam: Baglam) -> list[Gozlem]:
    g.izole_kopya_dogrula()
    ogretmen = baglam.moodle('ogretmen1')
    odev = g.moodle_odev(ODEV)
    uid = g.moodle_kullanicilar(ogretmen, [OGRENCI_ADI])[OGRENCI_ADI]
    ogrenci = baglam.moodle(OGRENCI)
    baslangic = (g.moodle_durum(odev, [uid])[uid], g.moodle_kalem_durumu(odev))
    gozlemler = [Gozlem(KIMLIK, 'moodle', 'hazırlık', 'ogretmen1', f'{ODEV}, {OGRENCI} not ve kalem durumu (SELECT)',
                        önce={'not': baslangic[0], 'kalem': baslangic[1]})]
    if g.sayi(baslangic[0]['nihai']) != PUAN or baslangic[0]['gizli'] or baslangic[1]['gizli']:
        raise g.Bekliyor(f'Moodle başlangıç verisi beklenen gibi değil ({OGRENCI} görünür 85)', gozlemler)

    def oku(adim: str, gorunur: bool) -> None:
        yanit = ogrenci.get(f'/grade/report/user/index.php?id={g.MOODLE_DERS_ID}', takip=True)
        hucre = g.moodle_rapor_satiri(yanit.govde, ODEV)
        gozlemler.append(_rapor_kontrolu('moodle', adim, yanit.kod, hucre is not None, g.sayi(hucre), gorunur))

    try:
        oku('görünür not', True)
        g.moodle_not_duzenle(ogretmen, odev, uid, {'hidden': True})
        oku('not gizli', False)
        g.moodle_not_duzenle(ogretmen, odev, uid, {'hidden': False})
        g.moodle_kalem_duzenle(ogretmen, odev, {'hidden': True})
        oku('kalem gizli', False)
    finally:
        if g.moodle_durum(odev, [uid])[uid]['gizli']:
            g.moodle_not_duzenle(ogretmen, odev, uid, {'hidden': False})
        if g.moodle_kalem_durumu(odev)['gizli']:
            g.moodle_kalem_duzenle(ogretmen, odev, {'hidden': False})
        son = (g.moodle_durum(odev, [uid])[uid], g.moodle_kalem_durumu(odev))
        alanlar = ('ödev', 'nihai', 'ham', 'kilitli', 'elle', 'gizli')
        gozlemler.append(g.geri_alma_dogrula(
            KIMLIK, 'moodle', {'not': {a: baslangic[0][a] for a in alanlar}, 'kalem': baslangic[1]},
            {'not': {a: son[0][a] for a in alanlar}, 'kalem': son[1]}, 'not ve kalem görünürlüğü özgün duruma döndü'))
    return gozlemler


def yeni(baglam: Baglam) -> list[Gozlem]:
    ogretmen = baglam.yeni('ogretmen1')
    ders = _ders_id(ogretmen)
    odev = g.yeni_odev_id(ogretmen, ders, ODEV)
    lid = g.yeni_ogrenci_id(OGRENCI)
    baslangic = g.yeni_puan(ogretmen, odev, lid)[0]
    defter_baslangic = g.yeni_defter(odev, lid)
    gozlemler = [Gozlem(KIMLIK, 'yeni', 'hazırlık', 'ogretmen1', f'{ODEV}, {OGRENCI} başlangıç (GET ve test veritabanı)',
                        önce={'puan': g.metin(baslangic), 'defter': defter_baslangic})]
    ogrenci = baglam.yeni(OGRENCI)

    def oku(adim: str, gorunur: bool) -> None:
        yanit = ogrenci.istek('GET', f'/api/v1/courses/{ders}/my-grades')
        satir = next((r for r in (yanit.json() or {}).get('items') or [] if r.get('name') == ODEV), None)
        gozlemler.append(_rapor_kontrolu('yeni', adim, yanit.kod, satir is not None,
                                         g.sayi(satir.get('score')) if satir else None, gorunur))

    try:
        hazirlik = g.yeni_puan_gonder(ogretmen, odev, lid, PUAN)
        if hazirlik.kod != 200:
            raise g.Bekliyor(f'Yeni sistemde {OGRENCI} için 85 yazılamadı (HTTP {hazirlik.kod}, {hata_kodu(hazirlik)})',
                             gozlemler)
        gozlemler.append(Gozlem(KIMLIK, 'yeni', 'hazırlık', 'ogretmen1', f'{OGRENCI} için 85 API ile yazıldı',
                                http=hazirlik.kod, sonra=g.yeni_defter(odev, lid)))
        oku('görünür not', True)
        g.yeni_bayrak(odev, lid, 'Hidden', True)
        oku('not gizli', False)
        g.yeni_bayrak(odev, lid, 'Hidden', False)
        g.yeni_bayrak(odev, None, 'Hidden', True)
        oku('kalem gizli', False)
    finally:
        g.yeni_bayrak(odev, lid, 'Hidden', False)
        g.yeni_bayrak(odev, None, 'Hidden', False)
        g.yeni_puan_gonder(ogretmen, odev, lid, baslangic)
        son = g.yeni_defter(odev, lid)
        alanlar = ('nihai', 'kilitli', 'elle', 'gizli', 'kalem_gizli', 'kalem_kilitli')
        gozlemler.append(g.geri_alma_dogrula(
            KIMLIK, 'yeni', {'puan': g.metin(baslangic), 'defter': {a: defter_baslangic[a] for a in alanlar}},
            {'puan': g.metin(g.yeni_puan(ogretmen, odev, lid)[0]), 'defter': {a: son[a] for a in alanlar}},
            'puan ve gizleme bayrakları özgün duruma döndü'))
    return gozlemler


SENARYO = Senaryo(
    kimlik=KIMLIK, gereksinim='GRD-FR-02', sinif='K',
    baslangic=f'Ortak örnek veri; `{OGRENCI}` {ODEV} için görünür 85. Ardından yalnızca not gizlenir, sonra kalem '
              'gizlenir. Moodle izole kopyada çalışır.',
    beklenen='Görünür 85 raporda okunur; not veya kalem gizliyken 85 açıklanmaz (satır görünümü ders politikasına '
             'bağlı).',
    eski=eski, yeni=yeni, karar=g.uyum_karari)
