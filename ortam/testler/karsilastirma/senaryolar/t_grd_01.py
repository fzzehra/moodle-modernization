"""T-GRD-01 / GRD-FR-01, GRD-BR-01 (K): öğretmen geçerli puanı kaydeder; korunan defter değeri ezilmez.

WBS-1: (1) geçerli puan kaydedilir, değerlendirme ekranı yeniden açıldığında ve öğrenci raporunda görünür,
puan teslimin denemesiyle eşleşir; (2) aktarımda kilitli not 85 ve elle değiştirilmiş not 72 olarak kalır,
korumasız not 90'dan 88'e güncellenir.
(1) `ogrenci5`, SENG101 Ödev 1, 100. (2) `ogrenci1` 85 kilitli, `ogrenci2` 72 elle değiştirilmiş, `ogrenci3`
90 korumasız; üçüne de 88 gönderilir. Moodle'da koruma not defteri formuyla kurulur; puan formu korunan notta
puan alanı göstermediği için 88 alanı istek gövdesine eklenir (sunucu tarafı koruma sınanır). Yeni sistemde
bu üç öğrencinin puanı yoktur: 85/72/90 önce API ile yazılır, kilit ve elle değiştirme bayrakları test
veritabanında kurulur. Moodle'a yazar: yalnızca izole kopyada. Bütün değişiklikler sonda geri alınır.
"""
from __future__ import annotations

from decimal import Decimal

from karsilastirma import Baglam, Gozlem, Senaryo, hata_kodu, hata_mesaji
from senaryolar import _grd as g
from senaryolar.t_grd_03 import _ders_id

KIMLIK = 'T-GRD-01'
ODEV = 'SENG101 Ödev 1'
YENI_PUAN = Decimal(100)
HEDEF = ('Öğrenci 5', 'ogrenci5')
# (ad, kullanıcı adı, başlangıç puanı, koruma, kabul beklenir mi)
KORUMA = (('Öğrenci 1', 'ogrenci1', Decimal(85), 'kilitli', False),
          ('Öğrenci 2', 'ogrenci2', Decimal(72), 'elle', False),
          ('Öğrenci 3', 'ogrenci3', Decimal(90), None, True))
AKTARIM_PUANI = Decimal(88)
MOODLE_ALANLAR = ('ödev', 'nihai', 'ham', 'kilitli', 'elle', 'gizli')


def _ozet(durum: dict) -> dict:
    return {u: {a: d[a] for a in MOODLE_ALANLAR} for u, d in durum.items()}


def _moodle_deneme(odev: dict, uid: int) -> int | None:
    satir = g.k.moodle_sql(f'SELECT MAX(attemptnumber) FROM m_assign_submission '
                           f'WHERE assignment={odev["ödev"]} AND userid={uid}')
    return int(satir[0]) if satir and satir[0] else None


def eski(baglam: Baglam) -> list[Gozlem]:
    g.izole_kopya_dogrula()
    ogretmen = baglam.moodle('ogretmen1')
    odev = g.moodle_odev(ODEV)
    ids = g.moodle_kullanicilar(ogretmen, [HEDEF[0]] + [a for a, *_ in KORUMA])
    hedef = ids[HEDEF[0]]
    baslangic = g.moodle_durum(odev, list(ids.values()))
    gozlemler = [Gozlem(KIMLIK, 'moodle', 'hazırlık', 'ogretmen1', f'{ODEV} başlangıç durumu (SELECT)',
                        önce={ad: _ozet(baslangic)[i] for ad, i in ids.items()})]
    for ad, _, puan, _, _ in KORUMA:
        if g.sayi(baslangic[ids[ad]]['nihai']) != puan:
            raise g.Bekliyor(f'Moodle başlangıç verisi beklenen gibi değil: {ad} {baslangic[ids[ad]]["nihai"]}',
                             gozlemler)
    try:
        # (1) Geçerli puan, yeniden açılan ekran, öğrenci raporu, deneme eşleşmesi.
        kod, hata = g.moodle_puan_gonder(ogretmen, odev, hedef, str(YENI_PUAN))
        durum = g.moodle_durum(odev, [hedef])[hedef]
        form = g.moodle_form_puani(ogretmen, odev, hedef)
        gozlemler.append(g.deger_gozlemi(
            KIMLIK, 'moodle', 'ogretmen1', f'{HEDEF[1]} için {YENI_PUAN} kaydet ve formu yeniden aç', http=kod,
            mesaj=(f'form hatası “{hata}”; ' if hata else '') + f'yeniden açılan form {form}, defter {durum["nihai"]}',
            kod=None, once=g.sayi(baslangic[hedef]['ödev']), sonra=g.sayi(form), kabul_beklenir=True,
            beklenen=YENI_PUAN, kabul_edildi=hata is None))
        rapor = baglam.moodle(HEDEF[1]).get(f'/grade/report/user/index.php?id={g.MOODLE_DERS_ID}', takip=True)
        hucre = g.moodle_rapor_satiri(rapor.govde, ODEV)
        gozlemler.append(g.kontrol_gozlemi(
            KIMLIK, 'moodle', HEDEF[1], 'öğrenci kullanıcı raporu', g.sayi(hucre) == YENI_PUAN,
            f'{ODEV} satırı: {hucre if hucre is not None else "yok"}', http=rapor.kod))
        teslim = _moodle_deneme(odev, hedef)
        gozlemler.append(g.kontrol_gozlemi(
            KIMLIK, 'moodle', 'ogretmen1', 'puan–teslim deneme eşleşmesi (SELECT)',
            durum['deneme'] == (teslim if teslim is not None else 0) and durum['ödev'] == g.metin(YENI_PUAN),
            f'değerlendirme denemesi {durum["deneme"]}, teslim denemesi {teslim}, puan {durum["ödev"]}'))

        # (2) Kilitli ve elle değiştirilmiş not korunur, korumasız not güncellenir.
        for ad, kullanici, puan, koruma, _ in KORUMA:
            if koruma == 'kilitli':
                g.moodle_not_duzenle(ogretmen, odev, ids[ad], {'locked': True})
            elif koruma == 'elle':
                g.moodle_not_duzenle(ogretmen, odev, ids[ad], {'overridden': True, 'finalgrade': f'{puan:.2f}'})
        kurulan = g.moodle_durum(odev, [ids[a] for a, *_ in KORUMA])
        gozlemler.append(Gozlem(KIMLIK, 'moodle', 'hazırlık', 'ogretmen1', 'kilit ve elle değiştirme kuruldu (SELECT)',
                                sonra={ad: _ozet(kurulan)[ids[ad]] for ad, *_ in KORUMA}))
        for ad, kullanici, puan, koruma, kabul in KORUMA:
            form_once = g.moodle_form_puani(ogretmen, odev, ids[ad])
            kod, hata = g.moodle_puan_gonder(ogretmen, odev, ids[ad], str(AKTARIM_PUANI), zorla=True)
            durum = g.moodle_durum(odev, [ids[ad]])[ids[ad]]
            sonra = g.sayi(durum['nihai'])
            gozlemler.append(g.deger_gozlemi(
                KIMLIK, 'moodle', 'ogretmen1', f'{kullanici} ({koruma or "korumasız"}) için {AKTARIM_PUANI} gönder',
                http=kod, mesaj=f'form öncesi puan alanı: {form_once}; defter {durum["nihai"]}, ödev {durum["ödev"]}'
                                + (f'; form hatası “{hata}”' if hata else ''),
                kod=None, once=puan, sonra=sonra, kabul_beklenir=kabul, beklenen=AKTARIM_PUANI if kabul else None,
                kabul_edildi=sonra == AKTARIM_PUANI))
    finally:
        for ad, _, _, koruma, _ in KORUMA:
            if koruma == 'kilitli':
                g.moodle_not_duzenle(ogretmen, odev, ids[ad], {'locked': False})
            elif koruma == 'elle':
                g.moodle_not_duzenle(ogretmen, odev, ids[ad], {'overridden': False})
        for ad, i in ids.items():
            ozgun = baslangic[i]['ödev']
            if g.moodle_durum(odev, [i])[i]['ödev'] != ozgun:
                g.moodle_puan_gonder(ogretmen, odev, i, '' if ozgun == '—' else ozgun)
        son = g.moodle_durum(odev, list(ids.values()))
        gozlemler.append(g.geri_alma_dogrula(
            KIMLIK, 'moodle', {ad: _ozet(baslangic)[i] for ad, i in ids.items()},
            {ad: _ozet(son)[i] for ad, i in ids.items()}, 'puanlar, kilit ve elle değiştirme özgün duruma döndü'))
    return gozlemler


def yeni(baglam: Baglam) -> list[Gozlem]:
    ogretmen = baglam.yeni('ogretmen1')
    ders = _ders_id(ogretmen)
    odev = g.yeni_odev_id(ogretmen, ders, ODEV)
    ids = {k: g.yeni_ogrenci_id(k) for k in [HEDEF[1]] + [k for _, k, *_ in KORUMA]}
    baslangic = {k: g.metin(g.yeni_puan(ogretmen, odev, i)[0]) for k, i in ids.items()}
    gozlemler = [Gozlem(KIMLIK, 'yeni', 'hazırlık', 'ogretmen1', f'{ODEV} deneme 0 başlangıç puanları (GET)',
                        önce=baslangic)]

    def defter_ozeti() -> dict:
        return {k: g.yeni_defter(odev, i) for k, i in ids.items()}

    defter_baslangic = defter_ozeti()
    try:
        hedef = ids[HEDEF[1]]
        yanit = g.yeni_puan_gonder(ogretmen, odev, hedef, YENI_PUAN)
        sonra, _ = g.yeni_puan(ogretmen, odev, hedef)
        gozlemler.append(g.deger_gozlemi(
            KIMLIK, 'yeni', 'ogretmen1', f'{HEDEF[1]} için {YENI_PUAN} kaydet ve ekranı yeniden oku', http=yanit.kod,
            mesaj=f'{hata_mesaji(yanit) or "kaydedildi"}; yeniden okunan {g.metin(sonra)}, '
                  f'defter {g.yeni_defter(odev, hedef)["nihai"]}',
            kod=hata_kodu(yanit), once=g.sayi(baslangic[HEDEF[1]]), sonra=sonra, kabul_beklenir=True,
            beklenen=YENI_PUAN, kabul_edildi=200 <= yanit.kod < 300))
        ogrenci = baglam.yeni(HEDEF[1])
        rapor = ogrenci.istek('GET', f'/api/v1/courses/{ders}/my-grades')
        satir = next((r for r in (rapor.json() or {}).get('items') or [] if r.get('name') == ODEV), None)
        gozlemler.append(g.kontrol_gozlemi(
            KIMLIK, 'yeni', HEDEF[1], 'GET …/my-grades', satir is not None and g.sayi(satir.get('score')) == YENI_PUAN,
            f'{ODEV} satırı: {g.metin(g.sayi(satir.get("score"))) if satir else "yok"}', http=rapor.kod))
        denemeler = g.k.yeni_sql(f'SELECT "Attempt"||\'|\'||COALESCE("Score"::text,\'\') FROM grd_assignment_grades '
                                 f'WHERE "AssignmentId"={odev} AND "LearnerId"={hedef} ORDER BY "Attempt";')
        gozlemler.append(g.kontrol_gozlemi(
            KIMLIK, 'yeni', 'ogretmen1', 'puan–deneme eşleşmesi (test veritabanı)',
            [d.split('|')[0] for d in denemeler] == ['0'] and g.sayi(denemeler[0].split('|')[1]) == YENI_PUAN,
            f'değerlendirme satırları (deneme|puan): {", ".join(denemeler) or "yok"}; istek denemesi 0'))

        for _, kullanici, puan, _, _ in KORUMA:
            hazirlik = g.yeni_puan_gonder(ogretmen, odev, ids[kullanici], puan)
            if hazirlik.kod != 200:
                raise g.Bekliyor(f'Yeni sistemde {kullanici} için {puan} hazırlık puanı yazılamadı '
                                 f'(HTTP {hazirlik.kod}, {hata_kodu(hazirlik)})', gozlemler)
        for _, kullanici, _, koruma, _ in KORUMA:
            if koruma:
                g.yeni_bayrak(odev, ids[kullanici], 'Locked' if koruma == 'kilitli' else 'Overridden', True)
        gozlemler.append(Gozlem(KIMLIK, 'yeni', 'hazırlık', 'ogretmen1',
                                '85/72/90 API ile yazıldı; kilit ve elle değiştirme test veritabanında kuruldu',
                                sonra={k: g.yeni_defter(odev, ids[k]) for _, k, *_ in KORUMA}))
        for _, kullanici, puan, koruma, kabul in KORUMA:
            yanit = g.yeni_puan_gonder(ogretmen, odev, ids[kullanici], AKTARIM_PUANI)
            defter = g.yeni_defter(odev, ids[kullanici])
            sonra = g.sayi(defter['nihai'])
            gozlemler.append(g.deger_gozlemi(
                KIMLIK, 'yeni', 'ogretmen1', f'{kullanici} ({koruma or "korumasız"}) için {AKTARIM_PUANI} gönder',
                http=yanit.kod, mesaj=f'{hata_mesaji(yanit) or "kaydedildi"}; defter {defter["nihai"]}',
                kod=hata_kodu(yanit), once=puan, sonra=sonra, kabul_beklenir=kabul,
                beklenen=AKTARIM_PUANI if kabul else None, kabul_edildi=200 <= yanit.kod < 300))
    finally:
        for _, kullanici, _, koruma, _ in KORUMA:
            if koruma:
                g.yeni_bayrak(odev, ids[kullanici], 'Locked' if koruma == 'kilitli' else 'Overridden', False)
        for k, i in ids.items():
            g.yeni_puan_gonder(ogretmen, odev, i, g.sayi(baslangic[k]))
        son = {k: g.metin(g.yeni_puan(ogretmen, odev, i)[0]) for k, i in ids.items()}
        son_defter = defter_ozeti()
        # İlk puan kaydı not kalemini oluşturur (bkz. T-GRD-03 bulgusu); geri alma puanları "notlandırılmadı"ya
        # ve bayrakları kapalıya döndürür, kalem ve boş not satırları kalır.
        karsilastir = lambda d: {k: {a: v[a] for a in ('nihai', 'kilitli', 'elle', 'gizli')} for k, v in d.items()}
        gozlemler.append(g.geri_alma_dogrula(
            KIMLIK, 'yeni', {'puan': baslangic, 'defter': karsilastir(defter_baslangic)},
            {'puan': son, 'defter': karsilastir(son_defter)}, 'puanlar ve bayraklar özgün duruma döndü'))
    return gozlemler


SENARYO = Senaryo(
    kimlik=KIMLIK, gereksinim='GRD-FR-01, GRD-BR-01', sinif='K',
    baslangic=f'Ortak örnek veri; {ODEV}. `ogrenci5` notlandırılmamış; `ogrenci1` 85 (kilitlenir), `ogrenci2` 72 '
              '(elle değiştirilir), `ogrenci3` 90. Moodle izole kopyada çalışır.',
    beklenen='100 doğru denemede kaydolur, yeniden açılan ekranda ve öğrenci raporunda görünür. 88 aktarımında '
             'kilitli 85 ve elle değiştirilmiş 72 korunur, korumasız not 88 olur.',
    eski=eski, yeni=yeni, karar=g.uyum_karari)
