"""Çatının saf yardımcıları için testler (ağ ve Docker gerekmez).

Çalıştırma: python -I -m unittest discover -s ortam/testler/karsilastirma -t ortam/testler/karsilastirma
"""
import tempfile
import unittest
from pathlib import Path

import karsilastirma as k


def g(sistem, **alan):
    taban = dict(senaryo='T', sistem=sistem, tür='ret', kullanıcı='ogrenci1', işlem='x')
    return k.Gozlem(**{**taban, **alan})


IZIN = 'Sorry, but you do not currently have permissions to do that (Update course settings).'


class RetKarariTestleri(unittest.TestCase):
    def test_iki_sistem_de_reddederse_ayni(self):
        eski = [g('moodle', http=404, mesaj=IZIN, korunan_içerik_döndü=False),
                g('moodle', kullanıcı='anonim', http=303, yönlendirme='http://h/login/index.php',
                  korunan_içerik_döndü=False)]
        yeni = [g('yeni', http=403, hata_kodu='forbidden', değişmedi=True, korunan_içerik_döndü=False)]
        self.assertEqual(k.ret_karari(eski, yeni)[0], k.AYNI)

    def test_yigin_izi_karara_girmez(self):
        eski = [g('moodle', http=500, mesaj=IZIN, korunan_içerik_döndü=False, yığın_izi=True)]
        yeni = [g('yeni', http=403, hata_kodu='forbidden', değişmedi=True, korunan_içerik_döndü=False)]
        self.assertEqual(k.ret_karari(eski, yeni)[0], k.AYNI)

    def test_yeni_sistem_veriyi_degistirirse_fark(self):
        eski = [g('moodle', http=404, mesaj=IZIN, korunan_içerik_döndü=False)]
        yeni = [g('yeni', http=403, hata_kodu='forbidden', değişmedi=False, korunan_içerik_döndü=False)]
        self.assertEqual(k.ret_karari(eski, yeni)[0], k.FARK)

    def test_yeni_sistem_kabul_ederse_fark(self):
        eski = [g('moodle', http=404, mesaj=IZIN, korunan_içerik_döndü=False)]
        yeni = [g('yeni', http=200, değişmedi=True, korunan_içerik_döndü=True)]
        self.assertEqual(k.ret_karari(eski, yeni)[0], k.FARK)

    def test_eski_form_dondururse_duzeldi(self):
        eski = [g('moodle', http=200, korunan_içerik_döndü=True)]
        yeni = [g('yeni', http=403, hata_kodu='forbidden', değişmedi=True, korunan_içerik_döndü=False)]
        self.assertEqual(k.ret_karari(eski, yeni)[0], k.DUZELDI)

    def test_yetki_disi_hata_kodu_bekliyor(self):
        eski = [g('moodle', http=404, mesaj=IZIN, korunan_içerik_döndü=False)]
        for kod in ('password_change_required', 'invalid_csrf', 'auth_not_ready', 'validation_failed'):
            yeni = [g('yeni', http=400, hata_kodu=kod, değişmedi=True, korunan_içerik_döndü=False)]
            self.assertEqual(k.ret_karari(eski, yeni)[0], k.BEKLIYOR, kod)

    def test_ret_kaydi_yoksa_bekliyor(self):
        self.assertEqual(k.ret_karari([], [g('yeni', hata_kodu='forbidden')])[0], k.BEKLIYOR)

    def test_beklenen_durum_sinifa_gore(self):
        self.assertEqual(k.beklenen_durum('K'), k.AYNI)
        self.assertEqual(k.beklenen_durum('D'), k.DUZELDI)
        self.assertIsNone(k.beklenen_durum('Y'))


class AyristirmaTestleri(unittest.TestCase):
    def test_yigin_izi(self):
        self.assertTrue(k.yigin_izi_var('Stack trace: 1. x /var/www/html/public/lib/accesslib.php:875'))
        self.assertTrue(k.yigin_izi_var('System.InvalidOperationException: x\n   at Moodle.Api.Foo()'))
        self.assertFalse(k.yigin_izi_var('{"error":{"code":"forbidden","message":"Bu işlem için yetkiniz yok."}}'))

    def test_moodle_mesaji_debug_kapali(self):
        govde = f'<div class="box errorbox"><p class="errormessage">{IZIN}</p></div>'
        self.assertEqual(k.moodle_mesaji(govde), IZIN)

    def test_moodle_mesaji_whoops(self):
        govde = f'<title>Whoops! There was an error.</title><div class="exc-message">\n <span>{IZIN}</span>'
        self.assertEqual(k.moodle_mesaji(govde), IZIN)

    def test_moodle_mesaji_baslik(self):
        self.assertEqual(k.moodle_mesaji('<title>Redirect</title>'), 'başlık: Redirect')


class CiktiDizinTestleri(unittest.TestCase):
    def test_depo_icine_yazmaz(self):
        with self.assertRaises(ValueError):
            k.cikti_dizini(str(k.REPO / 'ortam'))

    def test_depo_disinda_run_dizini_olusturur(self):
        with tempfile.TemporaryDirectory() as ust:
            dizin = k.cikti_dizini(ust)
            self.assertTrue(dizin.is_dir())
            self.assertEqual(dizin.parent, Path(ust).resolve())


class KimlikTestleri(unittest.TestCase):
    def test_asg_grd_dusus_ve_eksik_parola(self):
        import os
        eski = {a: os.environ.pop(a, None) for a in ('KARSILASTIRMA_CREDENTIALS', 'ASG_GRD_CREDENTIALS')}
        try:
            os.environ['ASG_GRD_CREDENTIALS'] = '{"ogrenci1": "p"}'
            kimlik = k.kimlik_bilgileri()
            self.assertEqual(kimlik['moodle'], {'ogrenci1': 'p'})
            self.assertEqual(kimlik['yeni'], {})
            with self.assertRaises(k.Bekliyor):
                k.Baglam(kimlik).yeni('ogrenci1')
        finally:
            for a, d in eski.items():
                os.environ.pop(a, None)
                if d is not None:
                    os.environ[a] = d


if __name__ == '__main__':
    unittest.main()
