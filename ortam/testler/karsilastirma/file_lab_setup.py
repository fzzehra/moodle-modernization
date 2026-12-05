"""Create isolated FILE comparison lab; refuses pre-existing names. Source DB must be stopped."""
import json,pathlib,subprocess,os
ROOT=pathlib.Path(__file__).resolve().parents[3]; PRIVATE=ROOT/'coverage/wbs5-file-private'
def d(*a):return subprocess.check_output(['docker',*a],stderr=subprocess.STDOUT).decode().strip()
def inspect(n):return json.loads(d('inspect',n))[0]
if __name__=='__main__':
 assert os.environ.get('FILE_LAB_CREATE')=='YES','Explicit FILE_LAB_CREATE=YES required'
 assert not PRIVATE.exists(),'Preserve existing lab; no overwrite'
 source=inspect('moodle-docker-db-1');assert not source['State']['Running'],'Cold copy requires stopped source'
 assert not any(n.startswith('ceren-file-') for n in d('ps','-a','--format','{{.Names}}').splitlines()),'Existing lab'
 PRIVATE.mkdir(parents=True)
 for n in ['old-db','new-db','clam-data']:d('volume','create','ceren-file-'+n)
 d('network','create','ceren-file-net')
 volume=next(m['Name'] for m in source['Mounts'] if m['Destination']=='/var/lib/postgresql/data')
 d('run','--rm','-v',volume+':/from:ro','-v','ceren-file-old-db:/to','postgres:17','sh','-c','cp -a /from/. /to/')
 d('cp','moodle-docker-webserver-1:/var/www/moodledata',str(PRIVATE/'old-data'))
 env=dict(x.split('=',1) for x in source['Config']['Env'] if '=' in x)
 config="""<?php
unset($CFG);global $CFG;$CFG=new stdClass();
$CFG->dbtype='pgsql';$CFG->dblibrary='native';$CFG->dbhost='ceren-file-old-db';$CFG->dbname='moodle';$CFG->dbuser='moodle';$CFG->dbpass=getenv('OLD_DB_PASSWORD');$CFG->prefix='m_';
$CFG->wwwroot='http://localhost:8480';$CFG->dataroot='/var/www/moodledata';$CFG->admin='admin';$CFG->directorypermissions=0777;$CFG->debug=0;$CFG->debugdisplay=0;$CFG->passwordpolicy=0;$CFG->cronclionly=1;
require_once(__DIR__.'/lib/setup.php');
"""
 (PRIVATE/'config.php').write_text(config)
 for name,db,pw in [('old','moodle',env['POSTGRES_PASSWORD']),('new','moodle','isolated_file_lab_only')]:
  d('run','-d','--name','ceren-file-'+name+'-db','--network','ceren-file-net','--cpus','2','--memory','1g','-e','POSTGRES_USER=moodle','-e','POSTGRES_DB='+db,'-e','POSTGRES_PASSWORD='+pw,'-v','ceren-file-'+name+'-db:/var/lib/postgresql/data','postgres:17')
 d('run','--rm','-v','wbs6-clamav-data:/from:ro','-v','ceren-file-clam-data:/to','postgres:17','sh','-c','cp -a /from/. /to/')
 d('run','-d','--name','ceren-file-clam','--network','ceren-file-net','-v','ceren-file-clam-data:/var/lib/clamav','clamav/clamav:stable')
 d('run','-d','--name','ceren-file-old','--network','ceren-file-net','--cpus','4','--memory','2g','-p','127.0.0.1:8480:80','-e','OLD_DB_PASSWORD='+env['POSTGRES_PASSWORD'],'-v',str(ROOT.parent/'moodle-lab/moodle')+':/var/www/html:ro','-v',str(PRIVATE/'config.php')+':/var/www/html/config.php:ro','-v',str(PRIVATE/'old-data')+':/var/www/moodledata','moodlehq/moodle-php-apache:8.3')
 d('exec','ceren-file-old','chown','-R','www-data:www-data','/var/www/moodledata')
 # Build output is private: never dump container environments or credentials.
 with (PRIVATE/'build.log').open('w') as f:subprocess.run(['docker','build','-t','ceren-file-modern:558a2ff','-f','docker/Dockerfile','.'],cwd=ROOT,stdout=f,stderr=subprocess.STDOUT,check=True)
 (PRIVATE/'new-files').mkdir();(PRIVATE/'keys').mkdir()
 d('run','-d','--name','ceren-file-new','--network','ceren-file-net','--cpus','4','--memory','2g','-p','127.0.0.1:8580:8080','-v',str(PRIVATE/'new-files')+':/var/moodle-files','-v',str(PRIVATE/'keys')+':/var/moodle-keys','-e','FILES_ROOT=/var/moodle-files','-e','DataProtection__KeysPath=/var/moodle-keys','-e','SEED_SAMPLE_DATA=true','-e','ASG_SEED_SAMPLE=true','-e','Database__Initialize=true','-e','ASPNETCORE_ENVIRONMENT=Development','-e','Files__CleanupEnabled=false','-e','ClamAv__Host=ceren-file-clam','-e','AsgApi__BaseUrl=http://ceren-file-new:8080','-e','Development__SiteAdmin__Username=fileadmin','-e','Development__SiteAdmin__Password=FileLabOnly!2026','-e','ConnectionStrings__Default=Host=ceren-file-new-db;Database=moodle;Username=moodle;Password=isolated_file_lab_only','ceren-file-modern:558a2ff')
 d('cp',str(ROOT/'ortam/testler/karsilastirma/file_legacy.php'),'ceren-file-old:/tmp/file_legacy.php')
 print('Isolated lab created; readiness, fixture and AV verification still required')
