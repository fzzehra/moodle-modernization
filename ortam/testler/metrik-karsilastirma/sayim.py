"""Metrik tablosu sayımları. Kullanım: python -I sayim.py <kök> <dosya-listesi> <lizard.csv>

Dosya listesi quality/scripts/scope.py çıktısıdır. C# tür sayısı, yorum ve metinler çıkarıldıktan sonra
bildirimlerin sayımıdır (yaklaşık; partial parçaları ayrı sayılır). PHP için sinif.php kullanılır.
"""
import collections
import csv
import json
import re
import statistics
import sys
from pathlib import Path

YORUM_METIN = re.compile(
    r'"""[\s\S]*?"""|//[^\n]*|/\*[\s\S]*?\*/|@"(?:""|[^"])*"|"(?:\\.|[^"\\\n])*"|\'(?:\\.|[^\'\\\n])+\'')
TUR = re.compile(
    r"(?m)(?:^|[\s;{}\]])(?:(?:public|internal|private|protected|static|sealed|abstract|partial|readonly|file|ref)\s+)*"
    r"(class|interface|enum|record(?:\s+(?:struct|class))?|struct)\s+[A-Z_]\w*\s*(?=[<({:;\s])")


def karmasiklik(yol, uzanti):
    satirlar = [s for s in csv.reader(open(yol, encoding="utf-8")) if len(s) > 10 and s[6].endswith(uzanti)]
    if not satirlar:
        return None
    cc = [int(s[1]) for s in satirlar]
    en_yuksek = sorted(satirlar, key=lambda s: -int(s[1]))[:5]
    return {
        "fonksiyon": len(cc),
        "ortalama_cc": round(statistics.mean(cc), 2),
        "medyan_cc": statistics.median(cc),
        "en_yuksek_cc": max(cc),
        "cc_10_ustu": sum(c > 10 for c in cc),
        "cc_15_ustu": sum(c > 15 for c in cc),
        "ortalama_uzunluk": round(statistics.mean(int(s[0]) for s in satirlar), 1),
        "en_karmasik_5": [f"{s[1]} {s[7]} ({s[6]})" for s in en_yuksek],
    }


def main():
    kok, liste, lizard = Path(sys.argv[1]), Path(sys.argv[2]), sys.argv[3]
    dosyalar = liste.read_text(encoding="utf-8").split("\n")
    turler = collections.Counter()
    for ad in dosyalar:
        if ad.endswith(".cs"):
            metin = YORUM_METIN.sub('""', (kok / ad).read_text(encoding="utf-8-sig"))
            turler.update(m[1] for m in TUR.finditer(metin))
    sonuc = {
        "dosya": dict(collections.Counter(Path(a).suffix for a in dosyalar if a)),
        "csharp_turleri": dict(turler),
        "karmasiklik": {u: k for u in (".php", ".cs", ".js") if (k := karmasiklik(lizard, u))},
    }
    print(json.dumps(sonuc, ensure_ascii=False, indent=2))


main()
