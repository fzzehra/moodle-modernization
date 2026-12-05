"""sloc_cocomo.py birim testleri: python -m unittest test_sloc_cocomo"""

import os
import subprocess
import tempfile
import unittest

import sloc_cocomo as s


class SayimKurallari(unittest.TestCase):
    def test_bos_ve_tek_satir_yorum_sayilmaz(self):
        metin = "\n  \n// a\n/// b\nint x = 1;\n"
        self.assertEqual(s.kod_satiri_say(metin, ".cs"), 1)

    def test_kodla_ayni_satirdaki_yorum_kod_sayilir(self):
        self.assertEqual(s.kod_satiri_say("int x; // not\n", ".cs"), 1)

    def test_cok_satirli_blok_yorum(self):
        metin = "/* bas\n orta\n son */\nvar y = 2;\n/* tek */\n"
        self.assertEqual(s.kod_satiri_say(metin, ".js"), 1)

    def test_blok_kapanisindan_sonra_kod_sayilir(self):
        self.assertEqual(s.kod_satiri_say("/* a\n b */ int z;\n", ".cs"), 1)

    def test_razor_yorumlari(self):
        metin = "@* a\n b *@\n<!-- c -->\n<p>x</p>\n@code {\n}\n"
        self.assertEqual(s.kod_satiri_say(metin, ".razor"), 3)

    def test_razor_disinda_html_yorumu_kod_sayilir(self):
        self.assertEqual(s.kod_satiri_say("<!-- x -->\n", ".js"), 1)

    def test_dahil_kurallari(self):
        self.assertTrue(s.dahil_mi("src/A/B.cs"))
        self.assertFalse(s.dahil_mi("src/A/Migrations/X.cs"))
        self.assertFalse(s.dahil_mi("src/A/X.Designer.cs"))
        self.assertFalse(s.dahil_mi("src/A/obj/X.cs"))
        self.assertFalse(s.dahil_mi("src/A/appsettings.json"))


class Cocomo2(unittest.TestCase):
    def test_nominal_us_ve_bir_ksloc(self):
        c = s.cocomo2(1.0)
        self.assertAlmostEqual(c["sf_toplam"], 18.97)
        self.assertAlmostEqual(c["E"], 1.0997)
        self.assertEqual(c["EAF"], 1.0)
        self.assertAlmostEqual(c["kisi_ay"], 2.94)
        self.assertAlmostEqual(c["saat"], 446.9)

    def test_bilinen_deger(self):
        # 10 KSLOC: 10^1,0997 = 12,5820 -> 2,94 * 12,5820 = 36,99 kişi-ay
        self.assertAlmostEqual(s.cocomo2(10.0)["kisi_ay"], 36.99, places=2)


class RevizyonaBagli(unittest.TestCase):
    """Dosya listesi çalışma ağacından değil verilen revizyondan okunur."""

    def test_eski_revizyon_sonraki_dosyayi_gormez(self):
        with tempfile.TemporaryDirectory() as d:
            def git(*a):
                subprocess.run(["git", "-C", d, *a], check=True,
                               capture_output=True)
            git("init", "-q")
            git("config", "user.email", "t@example.invalid")
            git("config", "user.name", "t")
            os.makedirs(os.path.join(d, "src"))
            with open(os.path.join(d, "src", "a.cs"), "w", encoding="utf-8") as f:
                f.write("﻿int a;\n// y\n")
            git("add", "-A")
            git("commit", "-qm", "1")
            ilk = subprocess.run(["git", "-C", d, "rev-parse", "HEAD"],
                                 check=True, capture_output=True,
                                 text=True).stdout.strip()
            with open(os.path.join(d, "src", "b.cs"), "w", encoding="utf-8") as f:
                f.write("int b;\nint c;\n")
            git("add", "-A")
            git("commit", "-qm", "2")
            # çalışma ağacında izlenmeyen dosya sayılmamalı
            with open(os.path.join(d, "src", "c.cs"), "w", encoding="utf-8") as f:
                f.write("int d;\n")
            r1 = s.olc(d, ilk)
            r2 = s.olc(d, "HEAD")
            self.assertEqual((r1["src_dosya"], r1["src_sloc"]), (1, 1))
            self.assertEqual((r2["src_dosya"], r2["src_sloc"]), (2, 3))
            self.assertEqual(r2["size_basis"], "src")


if __name__ == "__main__":
    unittest.main()
