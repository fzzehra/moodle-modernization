// WBS-6 K8 HTML protokolünün yeni sistem ayağı (wbs6-current-latest/html.js): 50 bağımsız oturum, 10 hesap, 1 sn bekleme.
// Fark: işaretler İngilizce arayüze göre; not verisi ön denetimi yok (örnek veride yayımlanmış not yok).
import http from 'k6/http';
import { sleep } from 'k6';
import exec from 'k6/execution';
import { Rate, Trend } from 'k6/metrics';

const base = __ENV.BASE, vus = 50;
const targets = {
  list: ['/courses', '<title>Courses · Moodle'],
  course: ['/courses/1', '<title>Course details · Moodle'],
  assignment: ['/assignments/1', 'id="asg-page-title">Assignment'],
  grades: ['/courses/1/my-grades', '<title>My grades · Moodle'],
};
const sessions = JSON.parse(open('/private/html-sessions.json')); // girişler yükten önce, run.py içinde
const [path, marker] = targets[__ENV.TARGET];
const latency = new Trend('page_response_ms', true), failures = new Rate('page_failure_rate');
export const options = {
  summaryTrendStats: ['avg', 'med', 'p(95)', 'max', 'count'],
  scenarios: { read: { executor: 'constant-vus', vus, duration: __ENV.SECONDS_PER_RUN + 's', gracefulStop: '15s' } },
};
export default function () {
  const r = http.get(base + path, { headers: { Cookie: sessions[exec.vu.idInTest - 1] }, redirects: 0, timeout: '10s' });
  latency.add(r.timings.duration);
  failures.add(!(r.status === 200 && r.body.includes(marker)));
  sleep(1);
}
export function handleSummary(data) { return { [__ENV.SUMMARY]: JSON.stringify(data, null, 1) + '\n' }; }
