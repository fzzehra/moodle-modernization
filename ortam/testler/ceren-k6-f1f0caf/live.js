const users = Number(__ENV.USERS || 50);
if (!Number.isSafeInteger(users) || users < 1) throw new Error('Invalid USERS');
import http from 'k6/http';
import { check, sleep } from 'k6';
import { Counter, Rate } from 'k6/metrics';

const old = __ENV.SYSTEM === 'old';
const port = Number(__ENV.PORT || (old ? 8000 : 8080));
if (!['old', 'new'].includes(__ENV.SYSTEM) || !Number.isInteger(port) || port < 1 || port > 65535)
    throw new Error('Specify SYSTEM=old or new and a valid local port.');
const base = 'http://localhost:' + port;
const headers = { Host: __ENV.DEMO_HOST || 'localhost:' + port };
const sessions = new Counter('signed_in_sessions');
const errors = new Rate('page_errors');
const pages = old ? [
    ['list', '/course/index.php', 'page-course-index'],
    ['course', '/course/view.php?id=2', 'page-course-view-', 'SENG101'],
    ['assignment', '/mod/assign/view.php?id=1', 'page-mod-assign-view', 'SENG101'],
    ['grades', '/grade/report/user/index.php?id=2', 'page-grade-report-user-index'],
] : [
    ['list', '/courses', /<title>(Courses|Dersler) · Moodle/],
    ['course', '/courses/1', /<title>(Course details|Ders detayı) · Moodle/],
    ['assignment', '/assignments/1', /<h[12][^>]*>SENG101 (Ö|&#xD6;)dev 1/],
    ['grades', '/courses/1/my-grades', /<title>(My grades|Notlarım) · Moodle/],
];

export const options = {
    scenarios: { demo: { executor: 'ramping-vus', startVUs: 0, stages: [{ duration: '30s', target: users }, { duration: '60s', target: users }, { duration: '30s', target: 0 }],
    gracefulRampDown: '0s', gracefulStop: '0s' } }, noCookiesReset: true,
    maxRedirects: 0, systemTags: ['name', 'status', 'method', 'scenario', 'expected_response'],
    thresholds: { signed_in_sessions: ['count==' + users], page_errors: ['rate==0'], checks: ['rate==1'] },
};

function params(name) {
    return { headers, tags: { name }, timeout: '10s', redirects: 0 };
}

function login() {
    const username = 'ogrenci' + (1 + ((__VU - 1) % 10));
    const password = username; // Only the synthetic lab fixture described in ortam/README.md.
    if (old) {
        const url = base + '/login/index.php';
        const form = http.get(url, params('login_form'));
        const token = form.status === 200 && form.html().find('input[name="logintoken"]').attr('value');
        if (!token) return false;
        const r = http.post(url, { username, password, logintoken: token }, params('login'));
        return [302, 303].includes(r.status) && !!r.cookies.MoodleSession &&
            !/login\/index\.php\?[^#]*error/.test(r.headers.Location || '');
    }
    const r = http.post(base + '/api/v1/auth/login', JSON.stringify({ username, password }),
        { ...params('login'), headers: { ...headers, 'Content-Type': 'application/json' } });
    if (r.status !== 200) return false;
    const session = http.get(base + '/api/v1/auth/session', params('session'));
    return session.status === 200 && session.json('authenticated') && session.json('username') === username;
}

function hasData(name, path) {
    const r = http.get(base + '/api/v1' + path, params(name + '_data'));
    if (r.status !== 200) return false;
    const data = r.json();
    if (name === 'list') return data.some(c => c.id === 1 && c.shortName === 'SENG101');
    if (name === 'course') return data.id === 1 && data.shortName === 'SENG101';
    return data.courseId === 1 && Array.isArray(data.items);
}

function visit([name, path, marker, extra]) {
    const r = http.get(base + path, params(name));
    const body = r.body;
    if (r.status !== 200 || !body || !body.includes(old ? '/login/logout.php' : 'href="/logout"')) return false;
    if (old) return body.includes(marker) && (!extra || body.includes(extra));
    return marker.test(body) && !body.includes('class="crs-notice crs-error"') &&
        (name === 'assignment' || hasData(name, path));
}

let signedIn = false;
export default function () {
    if (__ITER === 0) {
        signedIn = check(login(), { 'independent login': ok => ok });
        if (signedIn) sessions.add(1);
    }
    if (!signedIn) { sleep(1); return; }
    for (const page of pages) {
        let ok = false;
        try { ok = visit(page); } catch (_) { /* Invalid JSON or a non-page response. */ }
        check(ok, { [page[0]]: valid => valid });
        errors.add(!ok, { page: page[0] });
        sleep(1);
    }
}
