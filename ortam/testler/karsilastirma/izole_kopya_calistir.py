"""T-ASG-01 ve T-ASG-04'ü izole Moodle kopyasına karşı çalıştırır (yazma gerektirdikleri için
`calistir.py`'nin SENARYOLAR sözlüğüne eklenmediler, bkz. `senaryolar/_asg_izole.py`).

Kullanım (depo kökünden, webserver `local.yml` ile izole kopyaya yönlendirilmişken):

    ASG_IZOLE_DB=moodle_asg_test python -I ortam/testler/karsilastirma/izole_kopya_calistir.py [--cikti DIR] [SENARYO...]

Bu betik izole kopyayı KURMAZ ve webserver'ı yönlendirmez/geri almaz — bunlar WBS-5 §4.1'de belgelenen
elle adımlardır (DB kopyalama, `local.yml`, `bin/moodle-docker-compose up -d webserver`). Betik yalnızca
`ASG_IZOLE_DB` ayarlıyken senaryoyu çalıştırır ve `calistir.py` ile aynı `kayit.json`/`tablo.md` çıktısını
üretir.
"""
from __future__ import annotations

import argparse
import importlib
import json
import os
import sys
from pathlib import Path

sys.path.insert(0, str(Path(__file__).resolve().parent))

import karsilastirma as k  # noqa: E402
from karsilastirma import Bekliyor  # noqa: E402
from senaryolar._asg_izole import IZOLE_DB_ORTAM_DEGISKENI, izole_db_adi  # noqa: E402

SENARYOLAR = {'T-ASG-01': 'senaryolar.t_asg_01', 'T-ASG-04': 'senaryolar.t_asg_04'}


def main() -> int:
    ap = argparse.ArgumentParser()
    ap.add_argument('senaryo', nargs='*', default=list(SENARYOLAR))
    ap.add_argument('--cikti', help='Depo dışındaki çıktı üst dizini')
    arg = ap.parse_args()
    sys.stdout.reconfigure(encoding='utf-8')

    try:
        ad = izole_db_adi()
    except Bekliyor as neden:
        print(f'Durduruldu: {neden}', file=sys.stderr)
        return 1
    print(f'İzole kopya: {ad} ({IZOLE_DB_ORTAM_DEGISKENI})')

    dizin = k.cikti_dizini(arg.cikti)
    baglam = k.Baglam(k.kimlik_bilgileri())
    sonuclar = [k.calistir(importlib.import_module(SENARYOLAR[s]).SENARYO, baglam) for s in arg.senaryo]
    kayit = {'ortam': k.ortam(False) | {'izole_kopya': ad}, 'senaryolar': sonuclar}
    (dizin / 'kayit.json').write_text(json.dumps(kayit, ensure_ascii=False, indent=1), encoding='utf-8')
    (dizin / 'tablo.md').write_text(k.tablo(sonuclar), encoding='utf-8')
    print(f'Çıktı: {dizin}')
    for s in sonuclar:
        print(f"{s['kimlik']}: {s['durum']} (beklenen: {s['beklenen_durum'] or '—'}) {s['açıklama']}")
    return 0 if all(s['durum'] == s['beklenen_durum'] for s in sonuclar if s['beklenen_durum']) else 1


if __name__ == '__main__':
    sys.exit(main())
