"""Sequential measurements; never runs old/new or HTML/browser load concurrently."""
import http.client
import argparse,datetime as dt,json,pathlib,subprocess,threading,time
ROOT=pathlib.Path(__file__).resolve().parents[3]; OUT=ROOT/'ortam/testler/wbs6-current5/evidence'; PRIVATE=ROOT/'coverage/wbs6-current5-private'
parser=argparse.ArgumentParser();parser.add_argument('--pilot',action='store_true');parser.add_argument('--mode',choices=['html','browser','all'],default='all');args=parser.parse_args()
IMAGE='mcr.microsoft.com/playwright:v1.56.1-noble'
def iso():return dt.datetime.now(dt.timezone.utc).isoformat()
def docker(*cmd):subprocess.run(['docker',*cmd],check=True,stdout=subprocess.DEVNULL)
def measure(mode,system,target,vus,label,seconds):
    prefix=f'{mode}-{system}-{target}-{vus}-{label}'
    if (OUT/(prefix+'.summary.json')).exists():
        execution=OUT/(prefix+'.execution.json')
        summary=json.loads((OUT/(prefix+'.summary.json')).read_text())
        error=summary.get('error_pct',summary.get('metrics',{}).get('page_failure_rate',{}).get('values',{}).get('rate',100))
        if execution.exists() and json.loads(execution.read_text())['returncode']==0 and (not args.pilot or error==0):
            print('EXISTS',prefix,flush=True);return
        failed=OUT/'failures';failed.mkdir(exist_ok=True)
        for old in OUT.glob(prefix+'.*'):
            dest=failed/old.name
            if dest.exists():dest=failed/(str(time.time_ns())+'-'+old.name)
            old.rename(dest)
    stop=threading.Event();app='wbs6-'+('old' if system=='old' else 'new');names=[app,app+'-db','wbs6-generator']
    def sample():
        with (OUT/(prefix+'.stats.jsonl')).open('w') as f, (OUT/(prefix+'.generator.jsonl')).open('w') as g:
            while not stop.is_set():
                stamp=iso();p=subprocess.run(['docker','stats','--no-stream','--format','{{json .}}',*names],capture_output=True,text=True)
                for line in p.stdout.splitlines():
                    try: row=json.loads(line);row['time']=stamp;f.write(json.dumps(row)+'\n');f.flush()
                    except ValueError:pass
                pressure=subprocess.run(['docker','exec','wbs6-generator','cat','/sys/fs/cgroup/cpu.stat','/sys/fs/cgroup/memory.events','/proc/stat','/proc/meminfo'],capture_output=True,text=True)
                if pressure.returncode==0:
                    record={'time':iso(),'cpu_stat':{},'memory_events':{}}
                    for line in pressure.stdout.splitlines():
                        pieces=line.split()
                        if not pieces:continue
                        key=pieces[0]
                        if key in ['usage_usec','user_usec','system_usec','nr_periods','nr_throttled','throttled_usec','nr_bursts','burst_usec']:
                            record['cpu_stat'][key]=int(pieces[1])
                        elif key in ['low','high','max','oom','oom_kill','oom_group_kill']:
                            record['memory_events'][key]=int(pieces[1])
                        elif key=='cpu':record['host_cpu_counters']=[int(x) for x in pieces[1:9]]
                        elif key=='MemAvailable:':record['host_mem_available_kib']=int(pieces[1])
                    g.write(json.dumps(record)+'\n');g.flush()
                stop.wait(1)
    thread=threading.Thread(target=sample);thread.start()
    command=['docker','run','--rm','--name','wbs6-generator','--network','wbs6-net','--cpus','4','--memory','3g','--shm-size','1g','-v',str(ROOT)+':/source:ro','-v',str(OUT)+':/results','-v','/home/asl_ceren_can/moodle-lab/bin/k6:/tools/k6:ro']
    env={'SYSTEM':system,'TARGET':target,'VUS':str(vus),'SECONDS_PER_RUN':str(seconds),'SUMMARY':'/results/'+prefix+'.summary.json','POINTS':'/results/'+prefix+'.points.jsonl'}
    for k,v in env.items():command+=['-e',k+'='+v]
    command+=[IMAGE]
    if mode=='html':command+=['/tools/k6','run','--quiet','--no-usage-report','--system-tags=status,method,scenario,expected_response','--out','json=/results/'+prefix+'.points.json','/source/ortam/testler/wbs6-current5/html.js']
    else:command+=['node','/source/ortam/testler/wbs6-current5/browser.cjs']
    started=iso()
    try:
        with (PRIVATE/(prefix+'.log')).open('w') as log:p=subprocess.run(command,stdout=log,stderr=subprocess.STDOUT,timeout=480)
        status={'returncode':p.returncode,'start':started,'end':iso()}
    except subprocess.TimeoutExpired:
        subprocess.run(['docker','stop','wbs6-generator'],stdout=subprocess.DEVNULL);status={'returncode':124,'start':started,'end':iso(),'error':'480s execution timeout'}
    finally:stop.set();thread.join()
    (OUT/(prefix+'.execution.json')).write_text(json.dumps(status,indent=2)+'\n')
    if status['returncode']:print('FAILED',prefix,status,flush=True);raise RuntimeError(prefix+' failed; see private log')
    if args.pilot:
        data=json.loads((OUT/(prefix+'.summary.json')).read_text())
        error=data.get('error_pct',100*data.get('metrics',{}).get('page_failure_rate',{}).get('values',{}).get('rate',1))
        if error:raise RuntimeError(prefix+' pilot content/navigation errors; inspect summary before load runs')
    print('DONE',prefix,flush=True)
for mode in (['html','browser'] if args.mode=='all' else [args.mode]):
    for system in ['old','new']:
        active='wbs6-'+system;inactive='wbs6-'+('new' if system=='old' else 'old')
        for name in [inactive,inactive+'-db']:
            docker('stop',name)
        docker('start',active+'-db');docker('start',active)
        for attempt in range(90):
            try:
                port=8280 if system=='old' else 8380
                connection=http.client.HTTPConnection('127.0.0.1',port,timeout=2)
                connection.request('GET','/login/index.php' if system=='old' else '/api/v1/health',headers={'Host':'wbs6-old' if system=='old' else 'wbs6-new:8080'})
                response=connection.getresponse();response.read();connection.close()
                if response.status==200:break
            except OSError:pass
            time.sleep(1)
        else:raise RuntimeError('App readiness failed '+system)
        for target in ['list','course','assignment','grades']:
            for vus in ([5] if args.pilot else [5]):
                if not args.pilot:
                    prefixes=[f'{mode}-{system}-{target}-{vus}-{label}' for label in ['warmup','1','2','3','4','5']]
                    if all((OUT/(p+'.summary.json')).exists() and (OUT/(p+'.execution.json')).exists() and json.loads((OUT/(p+'.execution.json')).read_text())['returncode']==0 for p in prefixes):
                        print('GROUP ALREADY RECORDED',mode,system,target,vus,flush=True);continue
                if args.pilot:measure(mode,system,target,vus,'pilot',3);continue
                measure(mode,system,target,vus,'warmup',10);time.sleep(5)
                for repeat in range(1,6):
                    measure(mode,system,target,vus,str(repeat),15);time.sleep(5)
print('SUITE COMPLETE',iso(),flush=True)
