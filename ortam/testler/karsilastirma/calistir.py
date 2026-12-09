"""Karşılaştırmalı senaryoları çalıştırır: python -I ortam/testler/karsilastirma/calistir.py [--cikti DIR] [--derlendi] [SENARYO...]"""
from __future__ import annotations

import argparse
import importlib
import json
import sys
from pathlib import Path

sys.path.insert(0, str(Path(__file__).resolve().parent))  # -I bayrağı betik klasörünü sys.path'e eklemez.

import karsilastirma as k  # noqa: E402

SENARYOLAR = {f'T-AUTH-{n:02d}': f'senaryolar.t_auth_{n:02d}' for n in range(1, 11)}
SENARYOLAR.update({f'T-GRD-{n:02d}': f'senaryolar.t_grd_{n:02d}' for n in (1, 2, 3, 4, 5)})
SENARYOLAR.update({'T-ASG-02': 'senaryolar.t_asg_02', 'T-ASG-03': 'senaryolar.t_asg_03',
                   'T-ASG-05': 'senaryolar.t_asg_05'})


SENARYOLAR.update({f'T-FILE-{n:02d}': f'senaryolar.t_file_{n:02d}' for n in range(1,17)})
# T-CRS-01–07 Moodle'a yazar; izole kopya ve MOODLE_IZOLE_KOPYA=1 olmadan Bekliyor döner (senaryolar/_crs.py).
SENARYOLAR.update({f'T-CRS-{n:02d}': f'senaryolar.t_crs_{n:02d}' for n in range(1, 8)})
# ADV K sınıfı karşılaştırmaları Moodle'a yazar; izole kopya ve MOODLE_IZOLE_KOPYA=1 olmadan Bekliyor döner (senaryolar/_adv.py).
SENARYOLAR.update({'T-ADV-06': 'senaryolar.t_adv_06', 'T-ADV-06-TF': 'senaryolar.t_adv_06_tf',
                   'T-ADV-BR01': 'senaryolar.t_adv_br01', 'T-ADV-BR02': 'senaryolar.t_adv_br02',
                   'T-ADV-BR04': 'senaryolar.t_adv_br04'})

def main() -> int:
    ap = argparse.ArgumentParser()
    ap.add_argument('senaryo', nargs='*', default=list(SENARYOLAR))
    ap.add_argument('--cikti', help='Depo dışındaki çıktı üst dizini')
    ap.add_argument('--derlendi', action='store_true', help='Yeni sistem imajı bu koşuda --build ile derlendi (beyan)')
    arg = ap.parse_args()
    sys.stdout.reconfigure(encoding='utf-8')
    dizin = k.cikti_dizini(arg.cikti)
    baglam = k.Baglam(k.kimlik_bilgileri())
    sonuclar = [k.calistir(importlib.import_module(SENARYOLAR[s]).SENARYO, baglam) for s in arg.senaryo]
    kayit = {'ortam': k.ortam(arg.derlendi), 'senaryolar': sonuclar}
    (dizin / 'kayit.json').write_text(json.dumps(kayit, ensure_ascii=False, indent=1), encoding='utf-8')
    (dizin / 'tablo.md').write_text(k.tablo(sonuclar), encoding='utf-8')
    print(f'Çıktı: {dizin}')
    for s in sonuclar:
        print(f"{s['kimlik']}: {s['durum']} (beklenen: {s['beklenen_durum'] or '—'}) {s['açıklama']}")
    return 0 if all(s['durum'] == s['beklenen_durum'] for s in sonuclar if s['beklenen_durum']) else 1


if __name__ == '__main__':
    sys.exit(main())
