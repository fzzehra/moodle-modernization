import http from 'k6/http';
import {check,sleep} from 'k6';
import crypto from 'k6/crypto';
import {Trend,Rate,Counter} from 'k6/metrics';
const cfg=JSON.parse(open('/private/perf-sessions.json'))[__ENV.SYSTEM];
const latency=new Trend('file_ms',true),errors=new Rate('file_errors'),count=new Counter('file_requests');
export const options={vus:50,duration:__ENV.DURATION||'30s',summaryTrendStats:['avg','med','p(95)','p(99)'],discardResponseBodies:false};
export default function(){
 const r=http.get(cfg.url,{headers:{Cookie:cfg.sessions[__VU-1],Host:cfg.host},responseType:'binary',redirects:0});
 const good=r.status===200 && r.body.byteLength===1048576 && crypto.sha256(r.body,'hex')===cfg.sha256;
 latency.add(r.timings.duration);errors.add(!good);count.add(1);check(r,{'1MiB and SHA256':()=>good});sleep(1);
}
export function handleSummary(data){delete data.setup_data;return {[__ENV.SUMMARY]:JSON.stringify(data,null,2)};}
