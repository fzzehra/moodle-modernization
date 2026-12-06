"""Paired6CPU browser calibration. No official50VU five-repeat acceptance is implied."""
import importlib.util
import json
from pathlib import Path
import shutil
import subprocess
import sys
import time

HERE=Path(__file__).resolve().parent
ROOT=HERE.parents[2]
OUT=HERE/'evidence/calibration6cpu'
PRIVATE=ROOT/'coverage/wbs6-profile-private/calibration6cpu'

def module(name,path):
    spec=importlib.util.spec_from_file_location(name,path);value=importlib.util.module_from_spec(spec);spec.loader.exec_module(value);return value

def main():
    OUT.mkdir(parents=True,exist_ok=True);PRIVATE.mkdir(parents=True,exist_ok=True)
    if (OUT/'calibration-manifest.json').exists():raise RuntimeError('Calibration already recorded; use a new directory')
    shutil.copy2(HERE/'evidence/targets.json',OUT/'targets.json')
    setup=module('profile_setup',HERE/'profile.py');driver=module('calibration_load',HERE/'calibration_driver.py')
    assert not setup.docker('ps','-q'),'Stop formal loads/tests/profilers first'
    manifest={'application_commit':'12096949a23b07edc14f6a33c6c7f69a28ad816c','generator_cpus':6,'generator_memory_bytes':3*1024**3,
        'app_cpus':4,'app_memory_bytes':2*1024**3,'db_cpus':2,'db_memory_bytes':1024**3,
        'not_formal_acceptance_runs':True,'plan':'Each paired old/new target:10s warmup then15s calibration. Four browser targets,8 pilots, no control reuse.',
        'gate':'CPU sample peak<540%,0throttle/OOM increment,VMCPU<85%,available memory>=512MiB,>=2window samples',
        'started_utc':setup.iso(),'images':{n:setup.inspect(n)['Image'] for n in ['wbs6-old','wbs6-new']}}
    try:
        for system in ['old','new']:
            inactive='wbs6-'+('new' if system=='old' else 'old');setup.stop(inactive,inactive+'-db')
            setup.database_ready('wbs6-'+system+'-db');setup.start('wbs6-'+system);setup.app_ready(system)
            for target in ['list','course','assignment','grades']:
                driver.measure('browser',system,target,50,'calibration-warmup',10);time.sleep(5)
                driver.measure('browser',system,target,50,'calibration',15);time.sleep(5)
    finally:setup.stop('wbs6-new','wbs6-new-db','wbs6-old','wbs6-old-db')
    manifest['finished_utc']=setup.iso();(OUT/'calibration-manifest.json').write_text(json.dumps(manifest,indent=2)+'\n')
    subprocess.run([sys.executable,'-B',str(ROOT/'ortam/testler/wbs6-current5/capacity.py'),'--evidence',str(OUT),'--quota','6','--vus','50','--label','calibration'],check=True)
    print('8 calibration pilots complete; inspect actual capacity.json before any formal50VU series',flush=True)

if __name__=='__main__':main()
