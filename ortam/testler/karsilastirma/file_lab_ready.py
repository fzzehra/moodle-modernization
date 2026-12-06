"""Verify isolated runtime and set synthetic fixture preconditions; never shared containers."""
import pathlib,subprocess,time,urllib.request,sys,os
ROOT=pathlib.Path(__file__).resolve().parents[3]
for _ in range(90):
 try:
  with urllib.request.urlopen('http://localhost:8580/api/v1/health',timeout=2) as f:
   if f.status==200:break
 except OSError:time.sleep(1)
else:raise SystemExit('Isolated new app not ready; inspect private logs')
subprocess.run(['docker','exec','ceren-file-clam','clamdscan','--ping=1'],check=True)
subprocess.run(['docker','cp',str(ROOT/'ortam/testler/karsilastirma/file_legacy.php'),'ceren-file-old:/tmp/file_legacy.php'],check=True)
subprocess.run(['docker','exec','-i','ceren-file-new-db','psql','-X','-v','ON_ERROR_STOP=1','-U','moodle','-d','moodle'],input='UPDATE "AspNetUsers" SET "RequirePasswordChange"=false WHERE "UserName"=\'fileadmin\';',text=True,check=True,stdout=subprocess.DEVNULL)
print('Isolated health, real clamd and synthetic SiteAdmin preconditions ready')
