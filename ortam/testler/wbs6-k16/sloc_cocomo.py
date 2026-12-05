"""WBS-6 K16: proje geneli SLOC ve COCOMO II (Post-Architecture) baştan yazma tahmini.

Satır sayım kuralları WBS-3 §3 "Ölçüm yöntemi" ile aynıdır:
- src/ (üretim) ve tests/ (test) altında, verilen revizyonda git'te izlenen
  .cs .razor .js .mjs .ts .css dosyaları;
- hariç: Migrations/ klasörleri, *.Designer.cs, bin/, obj/, node_modules/;
- boş satırlar ve yalnızca yorum olan satırlar sayılmaz (//, ///, satır başında
  açılan /* */ bloğu; Razor'da ayrıca @* *@ ve <!-- -->). Kodla aynı satırdaki
  yorum kod sayılır.

Dosya listesi ve içerik çalışma ağacından değil, verilen revizyondan okunur
(git ls-tree / git show). COCOMO II yalnız src SLOC'a (toplam KSLOC) uygulanır:
PM = 2,94 × KSLOC^E × EAF, E = 0,91 + 0,01 × ΣSF; beş ölçek faktörü ve bütün efor
çarpanları Nominal (ΣSF = 18,97, EAF = 1,0); 152 saat/kişi-ay.

Kullanım: python sloc_cocomo.py <revizyon> [--repo YOL]
"""

from __future__ import annotations

import argparse
import json
import subprocess
import sys

UZANTILAR = (".cs", ".razor", ".js", ".mjs", ".ts", ".css")
HARIC_KLASORLER = ("Migrations", "bin", "obj", "node_modules")

# COCOMO II.2000 Post-Architecture; bütün faktörler Nominal (varsayım, WBS-6 §5.2).
COCOMO_A = 2.94
COCOMO_B = 0.91
NOMINAL_SF = {"PREC": 3.72, "FLEX": 3.04, "RESL": 4.24, "TEAM": 3.29, "PMAT": 4.68}
EAF = 1.0
SAAT_PER_KISI_AY = 152


def dahil_mi(yol: str) -> bool:
    if not yol.endswith(UZANTILAR):
        return False
    if yol.endswith(".Designer.cs"):
        return False
    parcalar = yol.split("/")
    return not any(p in HARIC_KLASORLER for p in parcalar[:-1])


# Blok yorum açıcı -> kapatıcı. Razor ve HTML yorumları yalnız .razor için.
_BLOK_GENEL = {"/*": "*/"}
_BLOK_RAZOR = {"/*": "*/", "@*": "*@", "<!--": "-->"}


def kod_satiri_say(metin: str, uzanti: str) -> int:
    """Boş ve yalnız yorum olan satırlar hariç satır sayısı."""
    bloklar = _BLOK_RAZOR if uzanti == ".razor" else _BLOK_GENEL
    sayac = 0
    kapatici: str | None = None
    for ham in metin.splitlines():
        satir = ham.strip()
        if kapatici is not None:
            konum = satir.find(kapatici)
            if konum < 0:
                continue
            kalan = satir[konum + len(kapatici):].strip()
            kapatici = None
            if not kalan:
                continue
            satir = kalan
        if not satir or satir.startswith("//"):
            continue
        acildi = False
        for acici, kap in bloklar.items():
            if satir.startswith(acici):
                konum = satir.find(kap, len(acici))
                if konum < 0:
                    kapatici = kap
                    acildi = True
                    break
                kalan = satir[konum + len(kap):].strip()
                if not kalan:
                    acildi = True
                else:
                    satir = kalan
                    acildi = False
                break
        if acildi:
            continue
        sayac += 1
    return sayac


def cocomo2(ksloc: float) -> dict:
    sf_toplam = round(sum(NOMINAL_SF.values()), 2)
    e = COCOMO_B + 0.01 * sf_toplam
    kisi_ay = COCOMO_A * (ksloc ** e) * EAF
    return {
        "model": "COCOMO II.2000 Post-Architecture, baştan yazma, tüm faktörler Nominal",
        "A": COCOMO_A,
        "B": COCOMO_B,
        "olcek_faktorleri": NOMINAL_SF,
        "sf_toplam": sf_toplam,
        "E": round(e, 4),
        "EAF": EAF,
        "saat_per_kisi_ay": SAAT_PER_KISI_AY,
        "ksloc": round(ksloc, 3),
        "kisi_ay": round(kisi_ay, 2),
        "saat": round(kisi_ay * SAAT_PER_KISI_AY, 1),
    }


def _git(repo: str, *args: str) -> bytes:
    return subprocess.run(["git", "-C", repo, *args], check=True,
                          capture_output=True).stdout


def olc(repo: str, rev: str) -> dict:
    tam = _git(repo, "rev-parse", rev).decode().strip()
    dosyalar = _git(repo, "ls-tree", "-r", "--name-only", tam, "--",
                    "src", "tests").decode("utf-8").splitlines()
    sonuc = {"src": [0, 0], "tests": [0, 0]}
    for yol in dosyalar:
        if not dahil_mi(yol):
            continue
        kok = yol.split("/", 1)[0]
        metin = _git(repo, "show", f"{tam}:{yol}").decode("utf-8-sig",
                                                           errors="replace")
        uzanti = "." + yol.rsplit(".", 1)[1]
        sonuc[kok][0] += 1
        sonuc[kok][1] += kod_satiri_say(metin, uzanti)
    return {
        "revizyon": tam,
        "dosya_sayisi": sonuc["src"][0] + sonuc["tests"][0],
        "src_dosya": sonuc["src"][0],
        "tests_dosya": sonuc["tests"][0],
        "src_sloc": sonuc["src"][1],
        "tests_sloc": sonuc["tests"][1],
        "size_basis": "src",
        "cocomo2_bastan_yazma": cocomo2(sonuc["src"][1] / 1000),
    }


def main(argv: list[str] | None = None) -> int:
    p = argparse.ArgumentParser(description=__doc__.splitlines()[0])
    p.add_argument("revizyon")
    p.add_argument("--repo", default=".")
    a = p.parse_args(argv)
    json.dump(olc(a.repo, a.revizyon), sys.stdout, ensure_ascii=False, indent=2)
    print()
    return 0


if __name__ == "__main__":
    raise SystemExit(main())
