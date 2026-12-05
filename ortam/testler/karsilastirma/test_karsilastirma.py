"""Çatının saf yardımcıları için testler (ağ ve Docker gerekmez).

Çalıştırma: python -I -m unittest discover -s ortam/testler/karsilastirma -t ortam/testler/karsilastirma
"""
import dataclasses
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


FORM = '''<form class="navbar-form"><input name="disari" value="x"></form>
<form action="http://m/user/editadvanced.php" method="post" class="mform" id="mform1">
<input type="hidden" name="sesskey" value="abc">
<input type="hidden" name="pref" value="0"><input type="checkbox" name="pref" value="1">
<input type="checkbox" name="isaretli" value="1" checked>
<input type="radio" name="r" value="a"><input type="radio" name="r" value="b" checked>
<input type="text" name="ad" value="Öğrenci &amp; 10">
<input type="text" name="kapali" value="z" disabled>
<select name="ulke"><option value="">Seçin</option><option value="TR">Türkiye</option></select>
<select name="dil"><option value="en">en</option><option value="tr" selected>tr</option></select>
<select name="ilgi[]" multiple><option value="a" selected>a</option><option value="b">b</option>
<option value="c" selected>c</option></select>
<textarea name="aciklama">&lt;p&gt;merhaba&lt;/p&gt;</textarea>
<input type="submit" name="submitbutton" value="Kaydet"><input type="submit" name="cancel" value="İptal">
<input type="file" name="dosya"><input type="button" name="dugme" value="d"><input type="reset" name="sifirla">
</form>'''


class FormTestleri(unittest.TestCase):
    def ciftler(self, degisiklik=None):
        hedef, c = k.form_verisi(FORM, degisiklik or {})
        self.assertEqual(hedef, 'http://m/user/editadvanced.php')
        return c

    def test_yalniz_mform_alanlari_ve_belge_sirasi(self):
        c = self.ciftler()
        self.assertNotIn('disari', dict(c))
        self.assertEqual(c[0], ('sesskey', 'abc'))
        self.assertEqual(c[-1], ('submitbutton', 'Kaydet'))

    def test_iptal_ve_diger_dugmeler_gonderilmez(self):
        adlar = [a for a, _ in self.ciftler()]
        for ad in ('cancel', 'dosya', 'dugme', 'sifirla'):
            self.assertNotIn(ad, adlar)

    def test_advcheckbox_isaretle_ve_kaldir(self):
        self.assertEqual([v for a, v in self.ciftler({'pref': True}) if a == 'pref'], ['0', '1'])
        self.assertEqual([v for a, v in self.ciftler({'pref': False}) if a == 'pref'], ['0'])
        self.assertEqual([v for a, v in self.ciftler() if a == 'pref'], ['0'])

    def test_isaretli_checkbox_ve_radio(self):
        c = self.ciftler()
        self.assertIn(('isaretli', '1'), c)
        self.assertEqual([v for a, v in c if a == 'r'], ['b'])
        self.assertNotIn(('isaretli', '1'), self.ciftler({'isaretli': False}))

    def test_devre_disi_atlanir(self):
        self.assertNotIn('kapali', dict(self.ciftler()))

    def test_select_kurallari(self):
        c = self.ciftler()
        self.assertIn(('ulke', ''), c)  # seçili yoksa ilk seçenek
        self.assertIn(('dil', 'tr'), c)
        self.assertEqual([v for a, v in c if a == 'ilgi[]'], ['a', 'c'])

    def test_html_karakterleri_cozulur_ve_metin_degisir(self):
        c = dict(self.ciftler())
        self.assertEqual(c['ad'], 'Öğrenci & 10')
        self.assertEqual(c['aciklama'], '<p>merhaba</p>')
        self.assertEqual(dict(self.ciftler({'ad': 'Yeni'}))['ad'], 'Yeni')

    def test_form_yoksa_hata(self):
        with self.assertRaises(ValueError):
            k.form_verisi('<form method="post"></form>', {})

    def test_form_hatasi_yalniz_form_icinde(self):
        self.assertIsNone(k.form_hatasi('<div class="error">şablon</div><form class="mform"><p>x</p></form>'))
        self.assertEqual(k.form_hatasi('<form class="mform"><div class="invalid-feedback">Zorunlu</div></form>'),
                         'Zorunlu')
        self.assertIsNone(k.form_hatasi('<form class="mform"><div class="invalid-feedback"> </div></form>'))


class BeklenenKarariTestleri(unittest.TestCase):
    def setUp(self):
        self.karar = k.beklenen_karari({'invalid_credentials'})

    def test_kabul_ve_giris_reddi_ayni(self):
        eski = [g('moodle', tür='kabul', son_http=200, korunan_içerik_döndü=True),
                g('moodle', son_url='/login/index.php?loginredirect=1', korunan_içerik_döndü=False)]
        yeni = [g('yeni', tür='kabul', http=200, korunan_içerik_döndü=True),
                g('yeni', http=401, hata_kodu='invalid_credentials', korunan_içerik_döndü=False)]
        self.assertEqual(self.karar(eski, yeni)[0], k.AYNI)

    def test_moodle_uymaz_yeni_uyarsa_duzeldi(self):
        eski = [g('moodle', son_url='/my/', korunan_içerik_döndü=True)]
        yeni = [g('yeni', http=401, hata_kodu='invalid_credentials', korunan_içerik_döndü=False)]
        self.assertEqual(self.karar(eski, yeni)[0], k.DUZELDI)

    def test_yeni_kabul_etmezse_fark(self):
        eski = [g('moodle', tür='kabul', son_http=200, korunan_içerik_döndü=True)]
        yeni = [g('yeni', tür='kabul', http=200, korunan_içerik_döndü=False)]
        self.assertEqual(self.karar(eski, yeni)[0], k.FARK)

    def test_beklenmeyen_kod_bekliyor(self):
        eski = [g('moodle', yönlendirme='/login/index.php')]
        yeni = [g('yeni', http=403, hata_kodu='forbidden', korunan_içerik_döndü=False)]
        self.assertEqual(self.karar(eski, yeni)[0], k.BEKLIYOR)

    def test_diger_turler_karara_girmez(self):
        eski = [g('moodle', tür='okuma'), g('moodle', yönlendirme='/enrol/index.php?id=4')]
        yeni = [g('yeni', tür='geri alma', değişmedi=False),
                g('yeni', http=401, hata_kodu='invalid_credentials', korunan_içerik_döndü=False)]
        self.assertEqual(self.karar(eski, yeni)[0], k.AYNI)

    def test_moodle_engel_yonlendirmeleri(self):
        for hedef in ('/enrol/index.php?id=4', '/login/change_password.php'):
            self.assertTrue(k.moodle_reddetti(g('moodle', yönlendirme=hedef)))
        self.assertFalse(k.moodle_reddetti(g('moodle', son_url='/my/')))


class BekliyorVeCalistirTestleri(unittest.TestCase):
    def test_kismi_gozlemler_ve_finally_kaydi_saklanir(self):
        def eski(_):
            gozlemler = [g('moodle', tür='okuma')]
            try:
                raise k.Bekliyor('ön koşul yok', gozlemler)
            finally:
                gozlemler.append(g('moodle', tür='geri alma'))

        senaryo = k.Senaryo('T', 'R', 'K', 'b', 'e', eski, lambda _: [g('yeni', tür='okuma')], k.ret_karari,
                            yeni_degerlendirme=lambda _: 'ölçüt sağlandı')
        sonuc = k.calistir(senaryo, None)
        self.assertEqual([x['tür'] for x in sonuc['moodle']], ['okuma', 'geri alma'])
        self.assertEqual(sonuc['durum'], k.BEKLIYOR)
        self.assertIn('yeni sistem: ölçüt sağlandı', sonuc['açıklama'])

    def test_tek_argumanli_bekliyor(self):
        self.assertEqual(k.Bekliyor('x').gozlemler, [])

    def test_hucre_kabul_satirini_gosterir(self):
        hucre = k._hucre([dataclasses.asdict(g('moodle', tür='kabul', http=200, korunan_içerik_döndü=True))])
        self.assertIn('kabul', hucre)


class GraderTestleri(unittest.TestCase):
    def test_kullanici_kimlikleri(self):
        import senaryolar.t_grd_03 as t
        govde = ('<a href="http://m/user/view.php?id=8&amp;course=2">Ö1</a>'
                 '<a href="http://m/user/view.php?id=8&amp;course=2">x</a>'
                 '<a href="http://m/user/view.php?id=17&amp;course=2">y</a>'
                 '<a href="http://m/user/view.php?id=5&amp;course=21">z</a>')
        self.assertEqual(t.grader_kullanici_kimlikleri(govde, 2), [8, 17])
