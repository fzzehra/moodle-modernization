"""Separate diagnostic window. Run only after formal loads have completely finished."""
import datetime as dt
import http.client
import hashlib
import importlib.util
import json
import os
from pathlib import Path
import subprocess
import threading
import time

ROOT=Path(__file__).resolve().parents[3]
HERE=Path(__file__).resolve().parent
OUT=HERE/'evidence'
PRIVATE=ROOT/'coverage/wbs6-profile-private'
OWNER_ROOT=ROOT.parents[1]  # benchmark lives in an isolated repository worktree under coverage
def iso():return dt.datetime.now(dt.timezone.utc).isoformat()
def docker(*args):return subprocess.check_output(['docker',*args],text=True).strip()
def inspect(name):return json.loads(docker('inspect',name))[0]
def stop(*names):
    for name in names:subprocess.run(['docker','stop',name],check=True,stdout=subprocess.DEVNULL)
def start(name):subprocess.run(['docker','start',name],check=True,stdout=subprocess.DEVNULL)
def database_ready(name):
    start(name)
    for _ in range(90):
        if subprocess.run(['docker','exec',name,'pg_isready','-U','moodle'],capture_output=True).returncode==0:return
        time.sleep(.5)
    raise RuntimeError('Isolated DB readiness timeout')
def app_ready(system):
    for _ in range(90):
        try:
            connection=http.client.HTTPConnection('127.0.0.1',8280 if system=='old' else 8380,timeout=2)
            connection.request('GET','/login/index.php' if system=='old' else '/api/v1/health',headers={'Host':'wbs6-old' if system=='old' else 'wbs6-new:8080'})
            response=connection.getresponse();response.read();connection.close()
            if response.status==200:return
        except OSError:pass
        time.sleep(1)
    raise RuntimeError('Isolated application readiness timeout')

def sample_database(name):
    query="""BEGIN READ ONLY;
      SELECT json_build_object(
        'client_states',(SELECT coalesce(json_agg(x),'[]'::json) FROM
          (SELECT coalesce(state,'unknown') state,count(*) connections FROM pg_stat_activity
           WHERE datname=current_database() AND pid<>pg_backend_pid() AND backend_type='client backend'
           GROUP BY state ORDER BY state) x),
        'settings',(SELECT json_agg(x) FROM
          (SELECT name,setting,unit FROM pg_settings WHERE name IN ('shared_buffers','work_mem','max_connections') ORDER BY name) x),
        'database_bytes',pg_database_size(current_database()));
      COMMIT;"""
    result=subprocess.run(['docker','exec','-i',name,'psql','-X','-v','ON_ERROR_STOP=1','-Aqt','-U','moodle','-d','moodle'],input=query,text=True,capture_output=True,timeout=10)
    if result.returncode:raise RuntimeError('Read-only profile query failed; private details suppressed')
    return json.loads(result.stdout)
def cgroup(name):
    result=subprocess.run(['docker','exec',name,'cat','/sys/fs/cgroup/memory.current','/sys/fs/cgroup/memory.stat','/sys/fs/cgroup/cpu.stat'],capture_output=True,text=True,timeout=10)
    if result.returncode:return {'unavailable':True}
    lines=result.stdout.splitlines();return {'memory_current_bytes':int(lines[0]),'fields':{p[0]:int(p[1]) for line in lines[1:] if len(p:=line.split())==2}}

def business_fingerprint(system):
    tables=(["m_assign","m_assign_submission","m_assign_user_flags","m_assign_grades","m_grade_items","m_grade_grades"] if system=='old'
        else ["Assignments","Submissions","SubmissionRules","grd_assignment_grades","grd_categories","grd_items","grd_grades","file_blob","file_entry"])
    hashes={}
    for table in tables:
        # Fixed module table list; no user identifier or value is interpolated.
        query=f'''BEGIN READ ONLY; SELECT coalesce(jsonb_agg(row_value ORDER BY row_value::text),'[]'::jsonb)::text FROM (SELECT to_jsonb(t) row_value FROM "{table}" t) q; COMMIT;'''
        result=subprocess.run(['docker','exec','-i','wbs6-'+system+'-db','psql','-X','-v','ON_ERROR_STOP=1','-Aqt','-U','moodle','-d','moodle'],input=query,text=True,capture_output=True,timeout=10)
        if result.returncode:raise RuntimeError('Read-only fixture fingerprint failed; details suppressed')
        hashes[table]=hashlib.sha256(result.stdout.encode()).hexdigest()
    return hashes

def profile_system(system,driver):
    app='wbs6-'+system;database=app+'-db'
    stop('wbs6-new','wbs6-old','wbs6-new-db','wbs6-old-db')
    database_ready(database)
    collector=None;collector_log=None
    if system=='new':
        # Shared private Unix diagnostic socket avoids host PID access or extra capabilities.
        diagnostic=PRIVATE/'diagnostic';diagnostic.mkdir(exist_ok=True);diagnostic.chmod(0o700)
        collector_log=(PRIVATE/'counters.log').open('w')
        collector=subprocess.Popen(['docker','run','--rm','--name','ceren-wbs6-counters','--cpus','1','--memory','512m',
            '-e','TZ=UTC','-e','DOTNET_ROOT=/usr/share/dotnet','-v','ceren-diagnostics-tools:/tools:ro',
            '-v',str(diagnostic)+':/diag','-v',str(OUT)+':/results','mcr.microsoft.com/dotnet/sdk:10.0',
            '/tools/dotnet-counters','collect','--diagnostic-port','/diag/counters.sock,listen','--counters','System.Runtime',
            '--refresh-interval','1','--format','csv','--duration','00:08:00','--output','/results/runtime-default.csv'],stdout=collector_log,stderr=subprocess.STDOUT)
    start(app);app_ready(system)
    before=business_fingerprint(system)
    current={'phase':'baseline'};done=threading.Event();errors=[]
    path=OUT/(system+'-profile.jsonl')
    if path.exists():raise RuntimeError('Profile exists; use a distinct directory')
    def sampler():
        with path.open('w') as output:
            while not done.is_set():
                try:
                    record={'time':iso(),'phase':current['phase'],'app':cgroup(app),'db':cgroup(database),'postgres':sample_database(database)}
                    output.write(json.dumps(record)+'\n');output.flush()
                except Exception as error:errors.append(type(error).__name__)
                done.wait(2)
    thread=threading.Thread(target=sampler);thread.start()
    phases=[{'phase':'baseline','time':iso()}]
    try:
        time.sleep(15)
        current['phase']='load_with_setup';phases.append({'phase':current['phase'],'time':iso()})
        driver.measure('html',system,'assignment',50,'profile-default',30)
        current['phase']='quiescent';phases.append({'phase':current['phase'],'time':iso()})
        # Paired first60s; additional new-only interval observes idle pool retention/pruning.
        until=time.monotonic()+(360 if system=='new' else 60)
        while time.monotonic()<until:time.sleep(2)
    finally:
        done.set();thread.join();stop(app)
        after=business_fingerprint(system)
        stop(database)
        if collector is not None:
            # Stopping the target lets dotnet-counters flush aggregates without dumping heap contents.
            try:collector.wait(timeout=20)
            except subprocess.TimeoutExpired:
                subprocess.run(['docker','stop','ceren-wbs6-counters'],capture_output=True);collector.wait(timeout=20)
            collector_log.close()
    return {'system':system,'phases':phases,'finished_utc':iso(),'sampler_errors':errors,'collector_exit':None if collector is None else collector.returncode,
        'selected_business_tables_before':before,'selected_business_tables_after':after,'selected_business_tables_unchanged':before==after}

def create_diagnostic_clone():
    old=inspect('wbs6-new');assert not old['State']['Running']
    preserved='wbs6-new-main1205-preserved'
    assert subprocess.run(['docker','inspect',preserved],capture_output=True).returncode!=0
    docker('rename','wbs6-new',preserved)
    values=[v for v in old['Config']['Env'] if not v.startswith(('DOTNET_DiagnosticPorts=','DOTNET_EnableDiagnostics='))]
    values+=['DOTNET_DiagnosticPorts=/diag/counters.sock,nosuspend','DOTNET_EnableDiagnostics=1']
    assert all('\n' not in value for value in values)
    env=PRIVATE/'diagnostic.env';env.write_text('\n'.join(values)+'\n');env.chmod(0o600)
    diagnostic=PRIVATE/'diagnostic';diagnostic.mkdir(exist_ok=True);diagnostic.chmod(0o700)
    command=['docker','create','--name','wbs6-new','--network','wbs6-net','--cpus','4','--memory','2g','--env-file',str(env),'-v',str(diagnostic)+':/diag']
    for port,bindings in old['HostConfig']['PortBindings'].items():
        for binding in bindings:
            assert binding['HostIp']=='127.0.0.1'
            command+=['-p',binding['HostIp']+':'+binding['HostPort']+':'+port.split('/')[0]]
    for mount in old['Mounts']:
        assert mount['Type']=='bind' and Path(mount['Source']).resolve()==(OWNER_ROOT/'coverage/night-perf-private/new-files').resolve()
        command+=['-v',mount['Source']+':'+mount['Destination']+('' if mount['RW'] else ':ro')]
    command+=[old['Image']];subprocess.run(command,check=True,stdout=subprocess.DEVNULL)
    return preserved

def main():
    OUT.mkdir(exist_ok=True);PRIVATE.mkdir(exist_ok=True);PRIVATE.chmod(0o700)
    assert not (OUT/'profile-manifest.json').exists()
    active=docker('ps','--format','{{.Names}}').splitlines()
    assert not active,'Stop all load/tests before profiling'
    spec=importlib.util.spec_from_file_location('profile_load',HERE/'load_driver.py');driver=importlib.util.module_from_spec(spec);spec.loader.exec_module(driver)
    runs=[]
    runs.append(profile_system('old',driver))
    preserved=create_diagnostic_clone()
    try:runs.append(profile_system('new',driver))
    finally:
        stop('wbs6-new','wbs6-new-db')
        docker('rename','wbs6-new','ceren-wbs6-profile-diagnostic-preserved')
        docker('rename',preserved,'wbs6-new')
    manifest={'application_commit':'12096949a23b07edc14f6a33c6c7f69a28ad816c','profiling_not_acceptance_run':True,
        'tool':'dotnet-counters10.0.750501','new_config_delta':['private Unix diagnostic port','diagnostics enabled for profile only'],
        'selected_business_tables_unchanged':all(r['selected_business_tables_unchanged'] for r in runs),'queries_read_only':True,'pooling_configuration_changed':False,
        'old_quiescence_seconds':60,'new_quiescence_seconds':360,'runs':runs,
        'limitations':'Collector overhead; first60s paired, new-only extension diagnostic. cgroup current includes page cache; not identical to Docker working-set RAM or managed heap. No leak absence proof.'}
    (OUT/'profile-manifest.json').write_text(json.dumps(manifest,indent=2)+'\n');print(json.dumps(manifest),flush=True)

if __name__=='__main__':main()
