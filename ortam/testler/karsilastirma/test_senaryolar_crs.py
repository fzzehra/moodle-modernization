"""CRS senaryolarının saf yardımcıları ve kararı (ağ ve Docker gerekmez)."""
import os
import unittest
from unittest import mock

import karsilastirma as k
from senaryolar import _crs


def g(sistem, tur, dogru, degismedi=False):
    return k.Gozlem('T-CRS-0X', sistem, tur, 'yonetici1', 'x', korunan_içerik_döndü=dogru, değişmedi=degismedi)


class AlanHatasiTestleri(unittest.TestCase):
    def test_bos_kutular_atlanir_dolu_ilk_hata_alinir(self):
        govde = ('<form class="mform"><div class="form-control-feedback invalid-feedback" id="id_error_fullname"> </div>'
                 '<div class="form-control-feedback invalid-feedback" id="id_error_shortname" style="display: block;">'
                 '  Short name is already used for another course (Programlamaya Giriş) </div></form>')
        self.assertEqual(_crs.alan_hatasi(govde), 'Short name is already used for another course (Programlamaya Giriş)')

    def test_hata_yoksa_none(self):
        self.assertIsNone(_crs.alan_hatasi('<div class="invalid-feedback"></div>'))


class KararTestleri(unittest.TestCase):
    karar = staticmethod(_crs.kabul_karari('ok'))

    def test_iki_sistem_de_uyarsa_ayni(self):
        self.assertEqual(self.karar([g('moodle', 'kabul', True)], [g('yeni', 'kabul', True)])[0], k.AYNI)

    def test_ret_veri_degisirse_uymaz(self):
        self.assertEqual(self.karar([g('moodle', 'ret', False, True)], [g('yeni', 'ret', False, False)])[0], k.FARK)

    def test_yalniz_yeni_uyarsa_duzeldi(self):
        self.assertEqual(self.karar([g('moodle', 'kabul', False)], [g('yeni', 'kabul', True)])[0], k.DUZELDI)

    def test_hazirlik_ve_geri_alma_karara_girmez(self):
        eski = [g('moodle', 'hazırlık', None), g('moodle', 'kabul', True), g('moodle', 'geri alma', None)]
        self.assertEqual(self.karar(eski, [g('yeni', 'kabul', True)])[0], k.AYNI)


class IzoleKopyaTestleri(unittest.TestCase):
    def test_paylasilan_kurulumda_yazmadan_bekliyor(self):
        with mock.patch.dict(os.environ, {'MOODLE_IZOLE_KOPYA': ''}), mock.patch.object(k, 'MOODLE_URL', 'http://localhost:8000'):
            with self.assertRaises(k.Bekliyor):
                _crs.m_hazirla(None, 'T-CRS-02', 'TCRS02', 'x')


if __name__ == '__main__':
    unittest.main()
