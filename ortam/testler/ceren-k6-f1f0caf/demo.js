// Presentation smoke only. No credentials or authenticated fixtures.
import http from 'k6/http';
import { check, sleep } from 'k6';

export const options = {
  vus: 1,
  duration: __ENV.DEMO_DURATION || "120s",
  thresholds: { checks: ['rate==1'] },
};

export default function () {
  const response = http.get('http://asg-v2-modern-1:8080/api/v1/health', { redirects: 0 });
  check(response, { 'health 200': r => r.status === 200 });
  sleep(1);
}
