"""GRD senaryolarının saf yardımcıları ve kararları (ağ ve Docker gerekmez)."""
import datetime
import os
import unittest
from decimal import Decimal
from unittest import mock

import karsilastirma as k
from senaryolar import _grd, t_grd_03, t_grd_05

AN = datetime.datetime(2026, 12, 5, tzinfo=datetime.timezone.utc)
IZIN = 'Sorry, but you do not currently have permissions to do that (View grader report).'


def okuma(sistem, sonra):
    return k.Gozlem('T-GRD-03', sistem, 'okuma', 'ogretmen1', 'x', http=200, sonra=sonra)


def eski_03(**fark):
    return okuma('moodle', {'öğrenci_numaraları': list(range(1, 11)), 'öğrenci_dışı': [],
                            'beklenen_öğrenci_sayısı': 10, 'ödev1': True, **fark})


def yeni_03(**fark):
    return okuma('yeni', {'satırlar': [6, 7, 8], 'etkin_öğrenciler': [6, 7, 8], 'öğrenci_dışı': [],
                          'kalemler': ['Vize'], 'yinelenen': False, **fark})


class TGrd03Testleri(unittest.TestCase):
    def test_moodle_tablosu_gezinme_adini_disarida_birakir(self):
        govde = ('<nav>Ayşe Yılmaz</nav><table class="gradereport-grader-table" id="user-grades">'
                 '<tr><th>SENG101 Ödev 1</th></tr><tr><th><a>Öğrenci 1</a></th></tr>'
                 '<tr><th><a>Öğrenci 10</a></th></tr></table>')
        tablo = t_grd_03.moodle_tablosu(govde)
        self.assertEqual(t_grd_03.moodle_satirlari(tablo), ({1, 10}, []))
        self.assertIsNone(t_grd_03.moodle_tablosu('<table id="x"></table>'))

    def test_moodle_tablosunda_asistan_ogrenci_disi_sayilir(self):
        self.assertEqual(t_grd_03.moodle_satirlari('Öğrenci 1 Elif Kaya')[1], ['Elif Kaya'])

    def test_etkin_kayitlar_aski_ve_tarih_disini_cikarir(self):
        kayitlar = [{'userId': 6, 'role': 'Student'},
                    {'userId': 2, 'role': 'EditingTeacher'},
                    {'userId': 7, 'role': 'Student', 'suspended': True},
                    {'userId': 8, 'role': 'Student', 'startsAt': '2027-01-01T00:00:00Z'},
                    {'userId': 9, 'role': 'Student', 'endsAt': '2026-12-01T00:00:00+00:00'}]
        self.assertEqual(t_grd_03.etkin_kayitlar(kayitlar, AN), {6: 'Student', 2: 'EditingTeacher'})

    def test_yalniz_ogrenci_satirlari_ayni(self):
        self.assertEqual(t_grd_03.karar([eski_03()], [yeni_03()])[0], k.AYNI)

    def test_ogretmen_satiri_fark(self):
        """WBS-5 ilk koşusundaki T-GRD-03 bulgusu: öğretmen ve asistan satır olarak döndü."""
        yeni = yeni_03(satırlar=[2, 4, 6, 7, 8], öğrenci_dışı=[2, 4])
        self.assertEqual(t_grd_03.karar([eski_03()], [yeni])[0], k.FARK)

    def test_eksik_ogrenci_fark(self):
        self.assertEqual(t_grd_03.karar([eski_03()], [yeni_03(satırlar=[6, 7])])[0], k.FARK)

    def test_kalem_yoksa_kalem_farki(self):
        """2026-12-05 canlı koşusu: yeni sistemde not kalemi ilk puan kaydına kadar oluşmuyor."""
        durum, aciklama = t_grd_03.karar([eski_03()], [yeni_03(kalemler=[])])
        self.assertEqual(durum, k.FARK)
        self.assertIn('Kalem farkı', aciklama)

    def test_kayit_yoksa_bekliyor(self):
        self.assertEqual(t_grd_03.karar([], [yeni_03()])[0], k.BEKLIYOR)


def ret(sistem, **alan):
    return k.Gozlem('T-GRD-05', sistem, 'ret', 'ogrenci1', 'x', **alan)


class TGrd05Testleri(unittest.TestCase):
    def test_katilimci_listesinden_ad_ile_kimlik(self):
        govde = ('<a href="http://h/user/view.php?id=5&amp;course=2" class="aabtn"><span>Ö1</span>Öğrenci 1</a>'
                 '<a href="http://h/user/view.php?id=6&amp;course=2"><span>Ö2</span>Öğrenci 2</a>')
        self.assertEqual(t_grd_05.moodle_kullanici_id(govde, 'Öğrenci 2'), 6)
        self.assertIsNone(t_grd_05.moodle_kullanici_id(govde, 'Öğrenci 3'))

    def test_ogrenci_secimi_reddi_koruma_sayilir(self):
        eski = [ret('moodle', http=404, mesaj=IZIN, korunan_içerik_döndü=False)]
        yeni = [ret('yeni', http=400, hata_kodu='learner_selection_not_allowed', korunan_içerik_döndü=False),
                ret('yeni', http=403, hata_kodu='forbidden', korunan_içerik_döndü=False)]
        self.assertEqual(t_grd_05.karar(eski, yeni)[0], k.AYNI)

    def test_moodle_not_goruntuleme_reddi_ret_sayilir(self):
        """2026-12-05 canlı koşusu: Moodle kullanıcı raporu başka öğrenci için 'Cannot view grades.' bastı."""
        eski = [ret('moodle', http=500, mesaj='Cannot view grades.', korunan_içerik_döndü=False, yığın_izi=True)]
        yeni = [ret('yeni', http=403, hata_kodu='forbidden', korunan_içerik_döndü=False)]
        self.assertEqual(t_grd_05.karar(eski, yeni)[0], k.AYNI)
        eski = [ret('moodle', http=200, mesaj='Cannot view grades.', korunan_içerik_döndü=True)]
        self.assertEqual(t_grd_05.karar(eski, yeni)[0], k.DUZELDI)

    def test_yeni_sistem_not_verisi_dondururse_fark(self):
        eski = [ret('moodle', http=404, mesaj=IZIN, korunan_içerik_döndü=False)]
        yeni = [ret('yeni', http=200, korunan_içerik_döndü=True)]
        self.assertEqual(t_grd_05.karar(eski, yeni)[0], k.FARK)

    def test_koruma_disi_hata_kodu_bekliyor(self):
        eski = [ret('moodle', http=404, mesaj=IZIN, korunan_içerik_döndü=False)]
        yeni = [ret('yeni', http=403, hata_kodu='password_change_required', korunan_içerik_döndü=False)]
        self.assertEqual(t_grd_05.karar(eski, yeni)[0], k.BEKLIYOR)


def deger(sistem, kabul_beklenir, kabul_edildi, once, sonra, beklenen=None):
    return _grd.deger_gozlemi('T-GRD-04', sistem, 'ogretmen1', 'x', http=200, mesaj=None, kod=None,
                              once=once, sonra=sonra, kabul_beklenir=kabul_beklenir, beklenen=beklenen,
                              kabul_edildi=kabul_edildi)


class GrdYazmaTestleri(unittest.TestCase):
    def test_sayi_bos_tire_ve_eksi_biri_notlandirilmadi_sayar(self):
        self.assertEqual(_grd.sayi('85.00000'), Decimal(85))
        self.assertEqual(_grd.metin(_grd.sayi('100.00')), '100')
        self.assertEqual(_grd.metin(_grd.sayi('0.00')), '0')
        for bos in (None, '', '-', '-1.00000'):
            self.assertIsNone(_grd.sayi(bos))

    def test_ret_beklenen_deneme_yalnizca_onceki_deger_korunursa_uyar(self):
        self.assertTrue(deger('moodle', False, False, Decimal(0), Decimal(0)).sonra['uydu'])
        self.assertFalse(deger('moodle', False, False, Decimal(0), Decimal(-1)).sonra['uydu'])
        self.assertFalse(deger('moodle', False, True, Decimal(100), Decimal(100)).sonra['uydu'])

    def test_kabul_beklenen_deneme_beklenen_deger_yazilirsa_uyar(self):
        self.assertTrue(deger('yeni', True, True, None, Decimal(100), Decimal(100)).sonra['uydu'])
        self.assertFalse(deger('yeni', True, True, None, Decimal(99), Decimal(100)).sonra['uydu'])
        self.assertFalse(deger('yeni', True, False, None, None, Decimal(100)).sonra['uydu'])

    def test_uyum_karari(self):
        iyi_e, iyi_y = deger('moodle', True, True, None, Decimal(0), Decimal(0)), deger('yeni', True, True, None, Decimal(0), Decimal(0))
        kotu_e, kotu_y = deger('moodle', False, True, None, Decimal(101)), deger('yeni', False, True, None, Decimal(101))
        self.assertEqual(_grd.uyum_karari([iyi_e], [iyi_y])[0], k.AYNI)
        self.assertEqual(_grd.uyum_karari([kotu_e], [iyi_y])[0], k.DUZELDI)
        self.assertEqual(_grd.uyum_karari([iyi_e], [kotu_y])[0], k.FARK)
        self.assertEqual(_grd.uyum_karari([], [iyi_y])[0], k.BEKLIYOR)

    def test_geri_alma_dogrulanamazsa_kos_kirmizi_biter(self):
        self.assertTrue(_grd.geri_alma_dogrula('T-GRD-04', 'moodle', {'a': 1}, {'a': 1}, 'x').değişmedi)
        with self.assertRaises(RuntimeError):
            _grd.geri_alma_dogrula('T-GRD-04', 'moodle', {'a': 1}, {'a': 2}, 'x')

    def test_izole_kopya_korumasi_paylasilan_kurulumu_reddeder(self):
        with mock.patch.dict(os.environ, {'MOODLE_IZOLE_KOPYA': '1'}),                 mock.patch.object(k, 'MOODLE_URL', 'http://localhost:8000'):
            with self.assertRaises(k.Bekliyor):
                _grd.izole_kopya_dogrula()
        with mock.patch.dict(os.environ, {'MOODLE_IZOLE_KOPYA': '1'}),                 mock.patch.object(k, 'MOODLE_URL', 'http://localhost:8188'),                 mock.patch.object(k, 'MOODLE_DB_CONTAINER', 'moodle-docker-db-1'):
            with self.assertRaises(k.Bekliyor):
                _grd.izole_kopya_dogrula()
        with mock.patch.dict(os.environ, {}, clear=True), mock.patch.object(k, 'MOODLE_URL', 'http://localhost:8188'):
            with self.assertRaises(k.Bekliyor):
                _grd.izole_kopya_dogrula()

    def test_izole_kopya_korumasi_yayinlanan_portu_ister(self):
        ortam = {'MOODLE_IZOLE_KOPYA': '1'}
        with mock.patch.dict(os.environ, ortam), mock.patch.object(k, 'MOODLE_URL', 'http://localhost:8188'),                 mock.patch.object(k, 'MOODLE_DB_CONTAINER', 'kopya-db'),                 mock.patch.object(k, 'MOODLE_WEB_CONTAINER', 'kopya-web'):
            with mock.patch.object(k, '_komut', return_value='127.0.0.1:8188'):
                _grd.izole_kopya_dogrula()
            with mock.patch.object(k, '_komut', return_value='127.0.0.1:8000'):
                with self.assertRaises(k.Bekliyor):
                    _grd.izole_kopya_dogrula()

    def test_moodle_rapor_satiri_kalem_hucresini_okur(self):
        govde = ('<table><tr><th class="column-itemname"><a>SENG101 Ödev 1</a></th>'
                 '<td class="column-grade"><div class="d-flex"><div>85.00</div><div>ikon</div></div></td></tr>'
                 '<tr><th class="column-itemname"><a>SENG101 Ödev 10</a></th>'
                 '<td class="column-grade"><div>-</div></td></tr></table>')
        self.assertEqual(_grd.moodle_rapor_satiri(govde, 'SENG101 Ödev 1'), '85.00')
        self.assertEqual(_grd.moodle_rapor_satiri(govde, 'SENG101 Ödev 10'), '-')
        self.assertIsNone(_grd.moodle_rapor_satiri(govde, 'SENG101 Ödev 2'))

    def test_deger_kaydi_hucrede_uyumla_gorunur(self):
        g = deger('yeni', False, False, Decimal(0), Decimal(0))
        g.hata_kodu = 'validation_error'
        hucre = k._hucre([vars(g)])
        self.assertIn('`validation_error`', hucre)
        self.assertIn('uydu', hucre)


class TabloTestleri(unittest.TestCase):
    def test_okuma_kaydi_hucrede_gorunur(self):
        g = k.Gozlem('T-GRD-03', 'moodle', 'okuma', 'ogretmen1', 'x', http=200, mesaj='10 öğrenci satırı')
        self.assertIn('ogretmen1: HTTP 200, 10 öğrenci satırı', k._hucre([vars(g)]))


if __name__ == '__main__':
    unittest.main()
