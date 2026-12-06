"""Summarize per-run data; exact permutation Mann-Whitney U on five run-level p95s."""
import datetime as dt,itertools,json,math,pathlib,re,statistics as st
ROOT=pathlib.Path(__file__).resolve().parents[3];OUT=ROOT/'ortam/testler/wbs6-current-latest/evidence'
def stamp(s):return dt.datetime.fromisoformat(s.replace('Z','+00:00'))
def mib(s):
    match=re.fullmatch(r'([0-9.]+)\s*(B|KiB|MiB|GiB)',s.strip());assert match,s
    value,unit=match.groups();return float(value)*{'B':1/1048576,'KiB':1/1024,'MiB':1,'GiB':1024}[unit]
def pct(new,old):return (new/old-1)*100 if old else None
def mw(a,b):
    n,m=len(a),len(b);pool=a+b
    ranks=[sum(v<x for v in pool)+(sum(v==x for v in pool)+1)/2 for x in pool]
    u=sum(ranks[:n])-n*(n+1)/2;center=n*m/2;dist=abs(u-center)
    values=[abs(sum(ranks[i] for i in indices)-n*(n+1)/2-center) for indices in itertools.combinations(range(n+m),n)]
    return {'U_new':u,'p_exact_two_sided':sum(v>=dist-1e-9 for v in values)/len(values),'n_new':n,'n_old':m,'rank_biserial_faster_positive':1-2*u/(n*m)}
def read(mode,system,target,vus,repeat):
    prefix=f'{mode}-{system}-{target}-{vus}-{repeat}';path=OUT/(prefix+'.summary.json')
    if not path.exists():return None
    data=json.loads(path.read_text(encoding='utf-8-sig'))
    if not (OUT/(prefix+'.execution.json')).exists():return None
    execution=json.loads((OUT/(prefix+'.execution.json')).read_text())
    if execution['returncode']!=0:return None
    if mode=='html':
        metrics=data['metrics']
        if 'page_response_ms' not in metrics:return None
        t=metrics['page_response_ms']['values'];count=metrics['page_requests']['values']['count'];error=100*metrics['page_failure_rate']['values']['rate']
        result={'mean_ms':t['avg'],'median_ms':t['med'],'p95_ms':t['p(95)'],'requests':count,'rps':count/15,'error_pct':error}
        times=[]
        with (OUT/(prefix+'.points.json')).open() as f:
            for line in f:
                x=json.loads(line)
                if x['type']=='Point' and x['metric']=='page_requests':times.append(stamp(x['data']['time']))
    else:
        if 'setup_failure' in data:return None
        result={k:data[k] for k in ['mean_ms','median_ms','p95_ms','requests','rps','error_pct']}
        times=[stamp(x['time']) for line in (OUT/(prefix+'.points.jsonl')).read_text().splitlines() if (x:=json.loads(line))]
    if not times:return None
    lower=min(times) if mode=='html' else stamp(data['started_at'])
    upper=max(times)
    samples={}
    for line in (OUT/(prefix+'.stats.jsonl')).read_text().splitlines():
        x=json.loads(line)
        if lower<=stamp(x['time'])<=upper:
            samples.setdefault(x['Name'],[]).append((float(x['CPUPerc'].rstrip('%')),mib(x['MemUsage'].split(' / ')[0])))
    result['successful_requests']=round(result['requests']*(1-result['error_pct']/100))
    result['successful_rps']=result['successful_requests']/15
    result['latency_censored']=result['error_pct']>0
    result['resources']={name:{'cpu_mean':st.mean(x[0] for x in points),'cpu_peak':max(x[0] for x in points),'ram_mean':st.mean(x[1] for x in points),'ram_peak':max(x[1] for x in points),'samples':len(points)} for name,points in samples.items()}
    return result
results={};comparisons=[]
for mode in ['html','browser']:
 for target in ['list','course','assignment','grades']:
  for vus in [50]:
   pair={}
   for system in ['old','new']:
    runs=[read(mode,system,target,vus,r) for r in range(1,6)];runs=[r for r in runs if r]
    key=f'{mode}-{system}-{target}-{vus}'
    if len(runs)!=5:results[key]={'complete':False,'runs':len(runs)};continue
    agg={'complete':True,'runs':runs,'mean_ms':st.mean(x['mean_ms'] for x in runs),'median_ms':st.median(x['median_ms'] for x in runs),'p95_ms':st.median(x['p95_ms'] for x in runs),'requests':sum(x['requests'] for x in runs),'rps':st.mean(x['rps'] for x in runs),'error_pct':sum(x['requests']*x['error_pct'] for x in runs)/sum(x['requests'] for x in runs)}
    resources={}
    for suffix in ['','-db']:
     name='wbs6-'+system+suffix;rows=[x['resources'][name] for x in runs if name in x['resources']]
     if len(rows)==5:
      resources['app' if not suffix else 'db']={metric:sum(x[metric]*x['samples'] for x in rows)/sum(x['samples'] for x in rows) if metric.endswith('mean') else max(x[metric] for x in rows) for metric in ['cpu_mean','cpu_peak','ram_mean','ram_peak']}
    agg['successful_requests']=sum(x['successful_requests'] for x in runs)
    agg['successful_rps']=agg['successful_requests']/75
    agg['latency_censored']=any(x['latency_censored'] for x in runs)
    agg['resources']=resources;results[key]=agg;pair[system]=agg
   if len(pair)==2:
    old,new=pair['old'],pair['new'];comparison={'mode':mode,'target':target,'vus':vus,'p95_change_pct':pct(new['p95_ms'],old['p95_ms']),'K8_latency':new['p95_ms']<=old['p95_ms'] and (vus!=50 or new['p95_ms']<=1000),'K9_errors':new['error_pct']<1,'resources':{},'mw':mw([r['p95_ms'] for r in new['runs']],[r['p95_ms'] for r in old['runs']]) if not(old['latency_censored'] or new['latency_censored']) else {'not_evaluated':'errors/timeouts: data-ready latency is censored','n_new':5,'n_old':5}}
    if mode=='browser' and (old['latency_censored'] or new['latency_censored']):comparison['p95_change_pct']=None
    comparison['K8_relative_p95']=None if old['latency_censored'] or new['latency_censored'] else new['p95_ms']<=old['p95_ms']
    comparison['K8_50vu_absolute']=None if vus!=50 or new['latency_censored'] else new['p95_ms']<=1000
    if mode=='browser' and (old['latency_censored'] or new['latency_censored']):
        comparison['K8_latency']=False if comparison['K8_50vu_absolute'] is False else None
    comparison['changes_pct']={metric:pct(new[metric],old[metric]) for metric in ['mean_ms','median_ms','p95_ms','requests','rps','error_pct']}
    if mode=='browser' and (old['latency_censored'] or new['latency_censored']):
     for metric in ['mean_ms','median_ms','p95_ms']:comparison['changes_pct'][metric]=None
    comparison['error_change_percentage_points']=new['error_pct']-old['error_pct']
    for component in ['app','db']:
     if component in old['resources'] and component in new['resources']:
      comparison['resources'][component]={metric:{'old':old['resources'][component][metric],'new':new['resources'][component][metric],'change_pct':pct(new['resources'][component][metric],old['resources'][component][metric]),'pass':new['resources'][component][metric]<=old['resources'][component][metric]} for metric in ['cpu_mean','cpu_peak','ram_mean','ram_peak']}
    comparison['K10_resources']=None if len(comparison['resources'])!=2 else all(m['pass'] for c in comparison['resources'].values() for m in c.values());comparisons.append(comparison)
# Holm adjustment across the available planned comparisons; no request-level pseudo-replication.
sorted_tests=sorted([c for c in comparisons if 'p_exact_two_sided' in c['mw']],key=lambda x:x['mw']['p_exact_two_sided']);prior=0
for index,c in enumerate(sorted_tests):prior=max(prior,min(1,c['mw']['p_exact_two_sided']*(8-index)));c['mw']['p_holm']=prior
(OUT/'comparison.json').write_text(json.dumps({'results':results,'comparisons':comparisons,'planned_comparisons':8,'available_comparisons':len(comparisons)},indent=2)+'\n')
lines=['# Gerçek ölçüm tabloları','', 'Browser satırlarında hata varsa süreler tamamlanan denemelerin duvar saatidir; gerçek veri-hazır dağılımı sansürlüdür. Başarılı istek/sn ayrı tabloda verilir. CPU yüzde, RAM MiB; peak değerler örneklenmiş tepelerdir. True=geçti, False=geçmedi, None=yeterli veri/karşılaştırma yok.','', 'Eksik beşli tekrarlar sonuçlandırılmaz. p95 ve medyan beş koşunun medyanı; ortalama koşu ortalamalarının ortalaması; hata istek sayısıyla ağırlıklı.','']
for mode in ['html','browser']:
 lines+=['## '+mode,'','| Hedef | VU | Sistem | Ort. ms | Medyan ms | p95 ms | İstek | Deneme/sn | Hata % | Sansür/hata |','|---|---:|---|---:|---:|---:|---:|---:|---:|---|']
 for target in ['list','course','assignment','grades']:
  for vus in [50]:
   for system in ['old','new']:
    r=results[f'{mode}-{system}-{target}-{vus}']
    if not r['complete']:lines.append(f'| {target} | {vus} | {system} | Tamamlanmadı ({r["runs"]}/5) | — | — | — | — | — | eksik |');continue
    lines.append(f'| {target} | {vus} | {system} | '+ ' | '.join(f'{r[k]:.2f}' for k in ['mean_ms','median_ms','p95_ms','requests','rps','error_pct'])+(' | evet |' if r['latency_censored'] else ' | hayır |'))
 lines+=['','| Hedef | VU | p95 değişim % | K8* | K9 | K10 | U | p exact | p Holm |','|---|---:|---:|---|---|---|---:|---:|---:|']
 for c in [x for x in comparisons if x['mode']==mode]:lines.append('| {} | {} | {} | {} | {} | {} | {} | {} | {} |'.format(c['target'],c['vus'],format(c['p95_change_pct'],'.2f') if c['p95_change_pct'] is not None else 'sansürlü',c['K8_latency'],c['K9_errors'],c['K10_resources'],c['mw'].get('U_new','—'),c['mw'].get('p_exact_two_sided','—'),c['mw'].get('p_holm','—')))
 lines+=['','| Hedef | VU | Bileşen | Ölçüt | Eski | Yeni | Değişim % |','|---|---:|---|---|---:|---:|---:|']
 for c in [x for x in comparisons if x['mode']==mode]:
  for component,metrics in c['resources'].items():
   for metric,r in metrics.items():lines.append(f'| {c["target"]} | {c["vus"]} | {component} | {metric} | {r["old"]:.2f} | {r["new"]:.2f} | '+(f'{r["change_pct"]:.2f}' if r['change_pct'] is not None else 'tanımsız')+' |')
 lines+=['','| Hedef | VU | Ort. değişim % | Medyan değişim % | İstek/sn değişim % | Hata farkı yüzde puan |','|---|---:|---:|---:|---:|---:|']
 for c in [x for x in comparisons if x['mode']==mode]:
  values=[c['changes_pct'][k] for k in ['mean_ms','median_ms','rps']]
  lines.append(f'| {c["target"]} | {c["vus"]} | '+' | '.join(f'{v:.2f}' if v is not None else 'tanımsız' for v in values)+f' | {c["error_change_percentage_points"]:.2f} |')
 lines+=['','| Hedef | VU | Sistem | Başarılı istek | Başarılı istek/sn | Gecikmede hata/sansür |','|---|---:|---|---:|---:|---|']
 for target in ['list','course','assignment','grades']:
  for vus in [50]:
   for system in ['old','new']:
    r=results[f'{mode}-{system}-{target}-{vus}']
    if r['complete']:lines.append('| {} | {} | {} | {} | {:.2f} | {} |'.format(target,vus,system,r['successful_requests'],r['successful_rps'],r['latency_censored']))
 lines+=['','* K8 HTML yalnız ilk yanıt kapsamındadır; browser tablosu ayrı veri-hazır metriğidir. True/False aynı protokol için eşik hesabıdır; katmanlar birbirine karıştırılmaz.','']
(OUT/'TABLES.md').write_text('\n'.join(lines).rstrip()+'\n');print('Complete comparisons:',len(comparisons),'/8')
