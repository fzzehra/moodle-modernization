"""New paired browser5VU formal series; never pools previous4CPU runs."""
import importlib.util
import json
from pathlib import Path
import subprocess
import sys
import time
HERE=Path(__file__).resolve().parent
ROOT=HERE.parents[2]
OUT=HERE/'evidence'
PRIVATE=ROOT/'coverage/wbs6-current5-browser6-private'
def module(name,path):
 s=importlib.util.spec_from_file_location(name,path);v=importlib.util.module_from_spec(s);s.loader.exec_module(v);return v
def main():
 PRIVATE.mkdir(parents=True,exist_ok=True)
 profile=json.loads((ROOT/'ortam/testler/wbs6-profile/evidence/profile-manifest.json').read_text())
 assert profile['selected_business_tables_unchanged'],'Fixture changed during profile'
 assert not (OUT/'run-manifest.json').exists(),'Use a new output directory'
 setup=module('setup_browser6',ROOT/'ortam/testler/wbs6-profile/profile.py')
 driver=module('load_browser6',HERE/'load_driver.py')
 assert not setup.docker('ps','-q'),'Stop profiler and all tests/loads first'
 manifest={'application_commit':'12096949a23b07edc14f6a33c6c7f69a28ad816c','vus':5,'formal_runs':40,'layer':'browser','generator_cpus':6,'generator_memory_bytes':3*1024**3,'started_utc':setup.iso(),'images':{n:setup.inspect(n)['Image'] for n in ['wbs6-old','wbs6-new']},'protocol':'4targets*2systems*5repeats15s;10swarmup,5sgap,1sthink. Fresh old/new6CPU, no4CPUcontrolreuse; capacity gates predeclared in PROTOKOL.md.'}
 try:
  for system in ['old','new']:
   inactive='wbs6-'+('new' if system=='old' else 'old');setup.stop(inactive,inactive+'-db')
   setup.database_ready('wbs6-'+system+'-db');setup.start('wbs6-'+system);setup.app_ready(system)
   for target in ['list','course','assignment','grades']:
    driver.measure('browser',system,target,5,'warmup',10);time.sleep(5)
    for repeat in range(1,6):driver.measure('browser',system,target,5,str(repeat),15);time.sleep(5)
 finally:setup.stop('wbs6-old','wbs6-old-db','wbs6-new','wbs6-new-db')
 manifest['finished_utc']=setup.iso();(OUT/'run-manifest.json').write_text(json.dumps(manifest,indent=2)+'\n')
 for script in ['summarize.py','verify_raw.py','capacity.py']:
  command=[sys.executable,'-B',str(HERE/script)]
  if script=='verify_raw.py':command+=['--output',str(OUT/'raw-verification.json')]
  subprocess.run(command,check=True)
if __name__=='__main__':main()
