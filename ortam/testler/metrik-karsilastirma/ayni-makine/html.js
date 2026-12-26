// WBS-6 K8 HTML protokolü, iki sistem: 50 bağımsız oturum, 10 öğrenci hesabı, 1 sn bekleme. Girişler yükten önce (olc.py).
import http from 'k6/http';
import { sleep } from 'k6';
import exec from 'k6/execution';
import { Rate, Trend } from 'k6/metrics';

const cfg = JSON.parse(open('/private/html.json'))[__ENV.SYSTEM];
const target = cfg.targets[__ENV.TARGET]; // {path, marker, own?}: own = hesaba göre beklenen not
const latency = new Trend('page_response_ms', true), failures = new Rate('page_failure_rate');
export const options = {
  summaryTrendStats: ['avg', 'med', 'p(95)', 'max', 'count'],
  scenarios: { read: { executor: 'constant-vus', vus: 50, duration: __ENV.DURATION, gracefulStop: '15s' } },
};
export default function () {
  const i = exec.vu.idInTest - 1, s = cfg.sessions[i];
  const r = http.get(cfg.base + target.path, { headers: { Cookie: s.cookie, Host: cfg.host }, redirects: 0, timeout: '10s' });
  const own = target.own && target.own[s.user];
  latency.add(r.timings.duration);
  failures.add(!(r.status === 200 && r.body.includes(target.marker) && (!own || r.body.includes(own))));
  sleep(1);
}
export function handleSummary(data) { return { [__ENV.SUMMARY]: JSON.stringify(data, null, 1) + '\n' }; }
