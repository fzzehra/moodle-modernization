"""Create isolated WBS-6 copies. Never deletes existing containers or volumes."""
import json,os,pathlib,subprocess,time,sys
ROOT=pathlib.Path(__file__).resolve().parents[3]
PRIVATE=ROOT/'coverage/wbs6-private'; PRIVATE.mkdir(parents=True,exist_ok=True)
OUT=ROOT/'ortam/testler/wbs6/evidence'; OUT.mkdir(exist_ok=True)
def run(*args,**kw):
    p=subprocess.run(args,stdout=subprocess.PIPE,stderr=subprocess.PIPE,**kw)
    if p.returncode:
        # Do not echo command arguments: Docker environment may contain the source test DB password.
        raise RuntimeError('Setup command failed; inspect isolated Docker logs; credentials omitted')
    return p.stdout.decode().strip()
def docker(*args): return run('docker',*args)
def ready(name):
    for _ in range(90):
        if subprocess.run(['docker','exec',name,'pg_isready','-U','moodle'],stdout=subprocess.DEVNULL,stderr=subprocess.DEVNULL).returncode==0:return
        time.sleep(1)
    raise RuntimeError('DB readiness failed '+name)
def provision():
    if docker('ps','-aq','--filter','name=^wbs6-'): raise SystemExit('wbs6 containers already exist: inspect manually; no automatic deletion')
    source=json.loads(docker('inspect','moodle-docker-db-1'))[0]
    assert not source['State']['Running'],'Source DB must be stopped for cold copy'
    env=dict(x.split('=',1) for x in source['Config']['Env'] if '=' in x)
    volume=next(x['Name'] for x in source['Mounts'] if x['Destination']=='/var/lib/postgresql/data')
    for name in ['wbs6-old-db','wbs6-new-db']:
        if name in docker('volume','ls','-q').splitlines(): raise SystemExit('Existing volume '+name)
        docker('volume','create',name)
    docker('network','create','wbs6-net')
    docker('run','--rm','-v',volume+':/from:ro','-v','wbs6-old-db:/to','--entrypoint','sh','postgres:17','-c','cp -a /from/. /to/')
    docker('cp','moodle-docker-webserver-1:/var/www/moodledata',str(PRIVATE/'old-data'))
    config="""<?php
    unset($CFG); global $CFG; $CFG=new stdClass();
    $CFG->dbtype='pgsql'; $CFG->dblibrary='native'; $CFG->dbhost='wbs6-old-db';
    $CFG->dbname='moodle'; $CFG->dbuser='moodle'; $CFG->dbpass=getenv('OLD_DB_PASSWORD'); $CFG->prefix='m_';
    $CFG->wwwroot='http://wbs6-old'; $CFG->dataroot='/var/www/moodledata'; $CFG->admin='admin';
    $CFG->directorypermissions=0777; $CFG->debug=E_ALL; $CFG->debugdisplay=1; $CFG->debugstringids=1;
    $CFG->perfdebug=15; $CFG->debugpageinfo=1; $CFG->passwordpolicy=0; $CFG->cronclionly=1;
    require_once(__DIR__.'/lib/setup.php');
    """
    (PRIVATE/'config.php').write_text(config)
    for name,vol,password in [('wbs6-old-db','wbs6-old-db',env['POSTGRES_PASSWORD']),('wbs6-new-db','wbs6-new-db','wbs6_isolated_only')]:
        docker('run','-d','--name',name,'--network','wbs6-net','--cpus','2','--memory','1g','-e','POSTGRES_USER=moodle','-e','POSTGRES_DB=moodle','-e','POSTGRES_PASSWORD='+password,'-v',vol+':/var/lib/postgresql/data','postgres:17'); ready(name)
    lab=ROOT.parent/'moodle-lab/moodle'
    docker('run','-d','--name','wbs6-old','--network','wbs6-net','--cpus','4','--memory','2g','-p','127.0.0.1:8280:80','-e','OLD_DB_PASSWORD='+env['POSTGRES_PASSWORD'],'-v',str(lab)+':/var/www/html:ro','-v',str(PRIVATE/'config.php')+':/var/www/html/config.php:ro','-v',str(PRIVATE/'old-data')+':/var/www/moodledata','moodlehq/moodle-php-apache:8.3')
if '--resume' not in sys.argv: provision()
source=json.loads(docker('inspect','moodle-docker-db-1'))[0]
env=dict(x.split('=',1) for x in source['Config']['Env'] if '=' in x)
docker('exec','wbs6-old','chown','-R','33:33','/var/www/moodledata')
# Password changes apply ONLY to cloned synthetic accounts.
for i in range(1,11):
    docker('exec','-u','www-data','wbs6-old','php','/var/www/html/admin/cli/reset_password.php','--username=ogrenci'+str(i),'--password=ogrenci'+str(i),'--ignore-password-policy')
# Build exact current source; application production code is unchanged.
subprocess.run(['docker','build','-f',str(ROOT/'docker/Dockerfile'),'-t','wbs6-modern:9b99f11',str(ROOT)],check=True,stdout=open(PRIVATE/'build.log','w'),stderr=subprocess.STDOUT)
if 'wbs6-clamav' not in docker('ps','-a','--format','{{.Names}}').splitlines():
    docker('volume','create','wbs6-clamav-data')
    docker('run','--rm','-v','asg-v2_clamav-data:/from:ro','-v','wbs6-clamav-data:/to','--entrypoint','sh','postgres:17','-c','cp -a /from/. /to/')
    docker('run','-d','--name','wbs6-clamav','--network','wbs6-net','--memory','1g','-v','wbs6-clamav-data:/var/lib/clamav','clamav/clamav:stable')
for _ in range(120):
    if subprocess.run(['docker','exec','wbs6-clamav','clamdscan','--ping=1'],stdout=subprocess.DEVNULL,stderr=subprocess.DEVNULL).returncode==0:break
    time.sleep(1)
else:raise RuntimeError('ClamAV readiness failed')
if 'wbs6-new' in docker('ps','-a','--format','{{.Names}}').splitlines():
    assert json.loads(docker('inspect','wbs6-new'))[0]['State']['Running']==False
    docker('rm','wbs6-new') # failed test container only; isolated DB volume is retained
docker('run','-d','--name','wbs6-new','--network','wbs6-net','--cpus','4','--memory','2g','-p','127.0.0.1:8380:8080','-e','ClamAv__Host=wbs6-clamav','-e','ASPNETCORE_ENVIRONMENT=Development','-e','Database__Initialize=true','-e','SEED_SAMPLE_DATA=true','-e','ASG_SEED_SAMPLE=true','-e','Files__CleanupEnabled=false','-e','AsgApi__BaseUrl=http://wbs6-new:8080','-e','ConnectionStrings__Default=Host=wbs6-new-db;Database=moodle;Username=moodle;Password=wbs6_isolated_only','wbs6-modern:9b99f11')
metadata={'commit':run('git','-C',str(ROOT),'rev-parse','HEAD'),'date_utc':run('date','-u','+%FT%TZ'),'host':run('uname','-a'),'cpu':run('lscpu'),'docker':json.loads(docker('info','--format','{{json .}}'))['NCPU'],'memory_bytes':docker('info','--format','{{.MemTotal}}'),'limits':{'app_cpus':4,'app_memory':'2GiB','db_cpus':2,'db_memory':'1GiB'},'source_db_copied_read_only':True,'generator':'playwright:v1.56.1-noble with k6 2.4.0; same generator for both systems','mode':'Development/debug settings recorded, not production tuning'}
(OUT/'environment.json').write_text(json.dumps(metadata,indent=2)+'\n')
print('Isolated environments created; readiness/data validation still required.')
