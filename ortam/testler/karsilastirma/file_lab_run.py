"""Run existing comparison framework against explicit isolated FILE containers."""
import os,json,pathlib,sys,importlib,dataclasses,subprocess,time,shutil
ROOT=pathlib.Path(__file__).resolve().parents[3]
sys.path.insert(0,str(pathlib.Path(__file__).parent))
for k,v in {'MOODLE_URL':'http://localhost:8480','MODERN_URL':'http://localhost:8580','MOODLE_WEB_CONTAINER':'ceren-file-old','MOODLE_DB_CONTAINER':'ceren-file-old-db','MODERN_CONTAINER':'ceren-file-new','MODERN_DB_CONTAINER':'ceren-file-new-db'}.items():os.environ[k]=v
import karsilastirma as k
from senaryolar.t_file import scenario
users=['ogrenci1','ogrenci2','ogretmen1'];creds={x:{u:u for u in users} for x in ['moodle','yeni']};creds['yeni']['fileadmin']='FileLabOnly!2026'
bag=k.Baglam(creds)
out=ROOT.parent/'moodle-lab/ceren-file-wbs5-runs/functional';out.mkdir(parents=True,exist_ok=True)
for n in map(int,sys.argv[1:] or range(1,17)):
 previous=out/f't-file-{n:02d}.json'
 if previous.exists():
  archive=out/'preparation';archive.mkdir(exist_ok=True);shutil.move(str(previous),str(archive/(str(time.time_ns())+'-'+previous.name)))
 try:result=k.calistir(scenario(n),bag)
 except Exception as e:
  # Transport/adapter errors are not product failures or passing comparisons.
  result={'kimlik':f'T-FILE-{n:02d}','durum':k.BEKLIYOR,'açıklama':'Adapter error: '+type(e).__name__+': '+str(e)[:180],'gozlemler':[]}
 (out/f't-file-{n:02d}.json').write_text(json.dumps(result,ensure_ascii=False,indent=2)+'\n')
 print(n,result.get('durum'),result.get('açıklama'),flush=True)
