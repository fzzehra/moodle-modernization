"""T-AUTH-06, T-AUTH-10 ve gecici_ayar.py yardımcıları (ağ ve Docker gerekmez; dış çağrılar taklit edilir)."""
import unittest
from unittest import mock

import gecici_ayar as ga
import karsilastirma as k
from senaryolar import t_auth_06, t_auth_10

CONFIG = (b"<?php  // Moodle configuration file\r\n"
          b"$CFG->dbpass = 'gizli';\n"
          b"$CFG->debug = (E_ALL); // DEBUG_DEVELOPER\n"
          b"$CFG->debugdisplay = 1;\r\n"
          b"$CFG->debugstringids = 1;\n")


class Auth10Testleri(unittest.TestCase):
    def test_debug_kapali_config_php_degerlerini_okur(self):
        acik = {'geçerli': 'config.php', 'config_php': '$CFG->debug = (E_ALL); // DEBUG_DEVELOPER | '
                                                     '$CFG->debugdisplay = 1;'}
        kapali = {'geçerli': 'config.php', 'config_php': '$CFG->debug = 0; | $CFG->debugdisplay = 0;'}
        yarim = {'geçerli': 'config.php', 'config_php': '$CFG->debug = 0;'}
        self.assertFalse(t_auth_10.debug_kapali(acik))
        self.assertTrue(t_auth_10.debug_kapali(kapali))
        self.assertFalse(t_auth_10.debug_kapali(yarim))
        self.assertTrue(t_auth_10.debug_kapali({'geçerli': 'm_config', 'm_config': 'debug=0 debugdisplay=0'}))
        self.assertFalse(t_auth_10.debug_kapali({'geçerli': 'doğrulanmadı'}))

    def test_k3_kaniti_yalnizca_dosya_satir_yazar(self):
        govde = ('<div class="exc-message"><span>x</span></div><pre>Stack trace:\n'
                 '  1. core\\exception\\required_capability_exception->() /var/www/html/public/lib/accesslib.php:875\n'
                 '  2. require_capability() /var/www/html/public/course/edit.php:79\n'
                 '"sesskey":"abc"</pre>')
        kanit = t_auth_10.k3_kaniti(govde)
        self.assertIn('Whoops', kanit['sayfa_türü'])
        self.assertEqual(kanit['yığın_izi_satırları'], ['/var/www/html/public/lib/accesslib.php:875',
                                                        '/var/www/html/public/course/edit.php:79'])
        self.assertNotIn('abc', str(kanit))
        self.assertEqual(t_auth_10.k3_kaniti('<div class="errormessage">x</div>'),
                         {'sayfa_türü': 'Moodle hata sayfası (errormessage)', 'yığın_izi_satırları': []})


class Auth06Testleri(unittest.TestCase):
    def test_esik_wbs1_degilse_bekliyor(self):
        with mock.patch.object(t_auth_06, 'moodle_sql', return_value=['lockoutthreshold=0']):
            with self.assertRaises(k.Bekliyor) as hata:
                t_auth_06.eski(mock.Mock())
        self.assertIn('lockoutthreshold=0', str(hata.exception))
        self.assertEqual(hata.exception.gozlemler[0].tür, 'okuma')

    def test_kilit_acilamazsa_runtimeerror(self):
        tercihler = iter([{}, {'login_lockout': '1'}, {'login_lockout': '1', 'login_failed_count': '3'}])
        yanit = mock.Mock(kod=200, url='http://x/login/index.php', govde='')
        istemci = mock.Mock(**{'giris_dene.return_value': yanit})
        with mock.patch.object(t_auth_06, 'moodle_sql', return_value=['lockoutthreshold=3']), \
                mock.patch.object(t_auth_06, 'moodle_kullanici_id', return_value=15), \
                mock.patch.object(t_auth_06, 'moodle_tercihleri', side_effect=lambda uid: next(tercihler)), \
                mock.patch.object(t_auth_06, 'moodle_yonetici', return_value=mock.Mock()), \
                mock.patch.object(t_auth_06, 'MoodleIstemci', return_value=istemci):
            with self.assertRaises(RuntimeError):
                t_auth_06.eski(mock.Mock(**{'parola.return_value': 'p'}))
        self.assertEqual(istemci.giris_dene.call_count, 4)  # 3 yanlış + 1 doğru

    def test_basarili_kosu_kilidi_acar_ve_yan_etkiyi_yazar(self):
        tercihler = iter([{'login_failed_count_since_success': '2'}, {'login_lockout': '1'},
                          {'login_failed_count_since_success': '5', 'login_lockout_secret': '(var; değer yazılmadı)'}])
        yanit = mock.Mock(kod=200, url='http://x/login/index.php', govde='')
        yonetici = mock.Mock()
        with mock.patch.object(t_auth_06, 'moodle_sql', return_value=['lockoutthreshold=3']), \
                mock.patch.object(t_auth_06, 'moodle_kullanici_id', return_value=15), \
                mock.patch.object(t_auth_06, 'moodle_tercihleri', side_effect=lambda uid: next(tercihler)), \
                mock.patch.object(t_auth_06, 'moodle_yonetici', return_value=yonetici), \
                mock.patch.object(t_auth_06, 'MoodleIstemci', return_value=mock.Mock(**{'giris_dene.return_value': yanit})):
            gozlemler = t_auth_06.eski(mock.Mock(**{'parola.return_value': 'p'}))
        yonetici.durum_degistir.assert_called_once_with('/admin/user.php?unlock=15')
        self.assertEqual([g.tür for g in gozlemler if g.tür == 'ret'], ['ret'] * 4)
        geri = gozlemler[-1]
        self.assertEqual((geri.tür, geri.değişmedi), ('geri alma', True))
        self.assertIn('since_success', geri.mesaj)

    def test_karar_esik_farkini_aciklar(self):
        ret = k.Gozlem('T-AUTH-06', 'moodle', 'ret', 'ogrenci10', 'x', son_url='/login/index.php',
                       korunan_içerik_döndü=False)
        yeni = [k.Gozlem('T-AUTH-06', 'yeni', 'ret', 'ogrenci10', 'x', hata_kodu=c)
                for c in t_auth_06.BEKLENEN_KODLAR]
        durum, aciklama = t_auth_06.karar([ret] * 4, yeni)
        self.assertEqual(durum, k.AYNI)
        self.assertIn('Moodle 3', aciklama)
        kabul = k.Gozlem('T-AUTH-06', 'moodle', 'ret', 'ogrenci10', 'x', son_url='/my/', korunan_içerik_döndü=True)
        self.assertNotEqual(t_auth_06.karar([ret] * 3 + [kabul], yeni)[0], k.AYNI)


class GeciciAyarTestleri(unittest.TestCase):
    def test_debug_kapat_yalnizca_iki_satiri_degistirir_satir_sonlarini_korur(self):
        yeni = ga.debug_kapat(CONFIG)
        self.assertEqual(yeni, CONFIG.replace(b'$CFG->debug = (E_ALL); // DEBUG_DEVELOPER', b'$CFG->debug = 0;')
                         .replace(b'$CFG->debugdisplay = 1;', b'$CFG->debugdisplay = 0;'))
        self.assertIn(b'0;\r\n$CFG->debugstringids', yeni)
        self.assertEqual(ga.debug_satirlari(yeni), ['$CFG->debug = 0;', '$CFG->debugdisplay = 0;'])

    def test_debug_satiri_yoksa_hata(self):
        with self.assertRaises(ValueError):
            ga.debug_kapat(b"<?php\n$CFG->debugdisplay = 1;\n")

    def test_m_config_farki(self):
        self.assertEqual(ga.m_config_farki({'a': '01', 'b': '02'}, {'a': '01', 'b': '03', 'c': ''}), ['b', 'c'])

    def test_site_ayari_geri_alinamazsa_runtimeerror(self):
        anliklar = iter([{'lockoutthreshold': b'0'.hex()}, {'lockoutthreshold': b'3'.hex()},
                         {'lockoutthreshold': b'3'.hex()}])
        with mock.patch.object(ga, 'm_config', side_effect=lambda: next(anliklar)), \
                mock.patch.object(ga, 'ayar_gonder', return_value=200) as gonder, \
                mock.patch.object(ga.k, 'Baglam'):
            with self.assertRaises(RuntimeError):
                ga.site_ayari('lockoutthreshold', '3', lambda: 'sonuç')
        self.assertEqual([c.args[1:] for c in gonder.call_args_list],
                         [('lockoutthreshold', '3'), ('lockoutthreshold', '0')])

    def test_site_ayari_hedef_disi_farkta_senaryo_kosmaz(self):
        anliklar = iter([{'lockoutthreshold': b'0'.hex(), 'x': '01'}, {'lockoutthreshold': b'3'.hex(), 'x': '02'},
                         {'lockoutthreshold': b'0'.hex(), 'x': '01'}])
        kos = mock.Mock()
        with mock.patch.object(ga, 'm_config', side_effect=lambda: next(anliklar)), \
                mock.patch.object(ga, 'ayar_gonder', return_value=200), \
                mock.patch.object(ga, '_gizli_yaz') as yaz, \
                mock.patch.object(ga, 'yedek_dizini', return_value=ga.Path('.')), \
                mock.patch.object(ga.k, 'Baglam'):
            with self.assertRaises(RuntimeError):
                ga.site_ayari('lockoutthreshold', '3', kos)
        kos.assert_not_called()
        yaz.assert_called_once()

    def test_desteklenmeyen_ayar_reddedilir(self):
        with self.assertRaises(SystemExit):
            ga.site_ayari('smtppass', 'x', lambda: None)


if __name__ == '__main__':
    unittest.main()
