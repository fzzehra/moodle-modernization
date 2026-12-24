"""SchemaSpy SVG'sini tek dosya yapar: simgeleri gömer, HTML sayfa bağlantılarını kaldırır.

Kullanım: python -I svg_gom.py <kaynak.svg> <hedef.svg>
"""
import base64
import re
import sys
from pathlib import Path

kaynak, hedef = Path(sys.argv[1]), Path(sys.argv[2])


def gom(m):
    veri = base64.b64encode((kaynak.parent / m[1]).read_bytes()).decode()
    return f'xlink:href="data:image/png;base64,{veri}"'


svg = re.sub(r'xlink:href="([^"]+\.png)"', gom, kaynak.read_text(encoding="utf-8"))
hedef.write_text(re.sub(r"<a [^>]*>|</a>", "", svg), encoding="utf-8")
