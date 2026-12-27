// YZ destekli (Claude Code): görsel regresyon (açık ve koyu tema, 1440x900). Referanslar yalnız
// mcr.microsoft.com/playwright:v1.56.1-noble konteynerinde üretilir; yenileme: sh tests/e2e/update-visual.sh (bkz. README).
// Kendi kategori/ders/ödev verisini kurar ve siler. Değişen metinler (rastgele fixture adları, tarih, kimlik numarası)
// görüntüden hemen önce sayfada sabit metinle değiştirilir; bildirim zilinin yanıtları sabittir.
import { test, expect } from '@playwright/test';
import { existsSync } from 'node:fs';
import { readFile } from 'node:fs/promises';

const fixturePath = process.env.E2E_ADMIN_FIXTURE;
test.skip(!fixturePath, 'Requires isolated E2E_ADMIN_FIXTURE');
// Yazı tipi çizimi işletim sistemine göre değişir; referanslar yalnız Linux konteynerinindir.
test.skip(process.platform !== 'linux', 'Visual baselines exist only for the Playwright Linux container');

const baseURL = process.env.E2E_BASE_URL || 'http://localhost:8080';
const CATEGORY = 'Visual regression';
const contextOptions = {
  baseURL, viewport: { width: 1440, height: 900 }, deviceScaleFactor: 1,
  locale: 'en-US', timezoneId: 'UTC', reducedMotion: 'reduce',
};
const SHOT = { animations: 'disabled', caret: 'hide', threshold: 0.1, maxDiffPixels: 50, timeout: 15_000 };

let credentials, adminContext, adminHeaders, data, studentState, teacherState;

async function login(page, user) {
  const ready = page.waitForEvent('websocket', { predicate: ws => ws.url().includes('/_blazor') })
    .then(ws => ws.waitForEvent('framesent', { predicate: e => Buffer.from(e.payload).includes(Buffer.from('OnRenderCompleted')) }));
  await page.goto('/login');
  await ready;
  await page.getByLabel('Username', { exact: true }).fill(user);
  await page.getByLabel('Password', { exact: true }).fill(credentials.password);
  await page.getByRole('button', { name: 'Log in', exact: true }).click();
  await expect(page).toHaveURL(/\/$/, { timeout: 30_000 });
  const response = await page.request.get('/api/v1/antiforgery');
  expect(response.ok()).toBeTruthy();
  return { 'X-CSRF-TOKEN': (await response.json()).token };
}

async function send(request, headers, method, path, body, status = [200, 201, 204]) {
  const response = await request.fetch('/api/v1/' + path, { method, headers, data: body });
  expect(status, `${method} ${path}`).toContain(response.status());
  return response.status() === 204 ? null : response.json();
}

// Önceki (yarıda kalmış) koşunun verisi dahil, bu dosyanın kategorisini ve derslerini siler.
async function removeData() {
  const api = adminContext.request;
  const categories = await send(api, adminHeaders, 'GET', 'categories');
  for (const category of categories.filter(c => c.name === CATEGORY)) {
    const courses = await send(api, adminHeaders, 'GET', 'courses');
    for (const course of courses.filter(c => c.categoryId === category.id)) {
      const removed = await api.delete('/api/v1/courses/' + course.id, { headers: adminHeaders });
      expect([204, 202]).toContain(removed.status());
      if (removed.status() === 202)
        await expect.poll(async () => (await api.get('/api/v1/courses/' + course.id)).status(), { timeout: 30_000 }).toBe(404);
    }
    await send(api, adminHeaders, 'DELETE', 'categories/' + category.id);
  }
}

async function session(browser, user, work) {
  const context = await browser.newContext(contextOptions);
  try {
    const page = await context.newPage();
    const headers = await login(page, user);
    if (work) await work(context.request, headers);
    return await context.storageState();
  } finally { await context.close(); }
}

test.beforeAll(async ({ browser }) => {
  test.setTimeout(120_000);
  credentials = JSON.parse(await readFile(fixturePath, 'utf8'));
  adminContext = await browser.newContext(contextOptions);
  adminHeaders = await login(await adminContext.newPage(), credentials.username);
  await removeData();
  const create = (path, body) => send(adminContext.request, adminHeaders, 'POST', path, body, [201]);
  const category = await create('categories', { name: CATEGORY });
  const course = await create('courses', { categoryId: category.id, fullName: 'Visual Regression Studio', shortName: 'VIS-101', visible: true });
  await create(`courses/${course.id}/enrolments`, { userId: credentials.teacherId, role: 'EditingTeacher' });
  // learner2'yi başka hiçbir spec oturum açarak kullanmaz; talep ve teslim geçmişi yoktur.
  await create(`courses/${course.id}/enrolments`, { userId: credentials.learner2Id, role: 'Student' });
  const section = await create(`courses/${course.id}/sections`, { name: 'Week 1' });

  const assignments = [];
  teacherState = await session(browser, credentials.teacherUsername, async (api, headers) => {
    for (const [title, dueAt] of [['Design review essay', '2031-03-10T12:00:00Z'], ['Layout critique', '2031-04-14T12:00:00Z']]) {
      assignments.push(await send(api, headers, 'POST', `courses/${course.id}/assignments`,
        { sectionId: section.id, title, instructions: 'Write a short text.', dueAt, requiresConfirmation: true, enabledSubmissionTypes: ['text'] }, [201]));
    }
  });
  studentState = await session(browser, credentials.learner2Username, async (api, headers) => {
    const path = `assignments/${assignments[0].id}/my-submission`;
    await send(api, headers, 'PUT', path, { text: 'Fixed submission text.', version: 0 });
    const mine = await send(api, headers, 'GET', path);
    await send(api, headers, 'POST', path + '/submit', { version: mine.submission.version });
  });
  await session(browser, credentials.teacherUsername, async (api, headers) => {
    await send(api, headers, 'PUT', `assignments/${assignments[0].id}/learners/${credentials.learner2Id}/attempts/0/grade`,
      { score: 85, feedback: 'Clear structure and good examples.', version: 0 });
  });
  data = { courseId: course.id, categoryId: category.id, assignmentId: assignments[0].id };
});

test.afterAll(async () => {
  if (!adminContext) return;
  try { await removeData(); } finally { await adminContext.close(); }
});

// Zil her sayfada sayacı ister; gerçek sayaç başka testlerin ve bu koşunun olaylarına bağlıdır.
async function stubNotifications(context) {
  await context.route(/\/api\/v1\/notifications(\/|\?|$)/, route => route.fulfill({
    json: route.request().url().includes('/unread-count') ? { count: 2 } : {
      items: [
        { id: 2, url: '/', title: 'Your assignment was graded', createdAt: '2026-01-15T10:30:00Z', read: false },
        { id: 1, url: '/', title: 'New assignment: Layout critique', createdAt: '2026-01-14T09:00:00Z', read: false },
      ],
      nextCursor: null,
    },
  }));
}

/** Değişen metinleri sabitler. Kutuyla örtmek yerine metin değişir: rastgele adın genişliği de yerleşimi etkilemez. */
async function normalise(page) {
  const names = [
    [credentials.learner2Username, 'Test Student'],
    [credentials.teacherUsername, 'Test Teacher'],
  ];
  await page.evaluate(({ names }) => {
    const replace = text => names.reduce((value, [from, to]) => value.split(from).join(to), text)
      .replace(/Assignment #\d+/g, 'Assignment #1')
      .replace(/Course #\d+/g, 'Course #1');
    const walker = document.createTreeWalker(document.body, NodeFilter.SHOW_TEXT);
    for (let node = walker.nextNode(); node; node = walker.nextNode()) {
      const next = replace(node.nodeValue);
      if (next !== node.nodeValue) node.nodeValue = next;
    }
    // "Assignment #" ile numara ayrı metin düğümleri olabilir; paragraf bütün olarak sabitlenir.
    document.querySelectorAll('.crs-heading p').forEach(p => {
      if (p.textContent.includes('Assignment #')) p.textContent = replace(p.textContent);
    });
    const set = (selector, text) => document.querySelectorAll(selector).forEach(el => { el.textContent = text; });
    set('.app-home-date', 'Monday, January 1');
    const greeting = document.querySelector('.app-home-hero h1');
    if (greeting && /^Good /.test(greeting.textContent.trim())) greeting.textContent = 'Good morning, Test Student';
    set('.app-due-chip', 'In 30 days');
    document.querySelectorAll('.app-stat-note').forEach(el => { if (el.textContent.startsWith('Next due')) el.textContent = 'Next due in 30 days'; });
    document.querySelectorAll('.crs-details dt').forEach(dt => {
      if (dt.textContent.trim() === 'Last graded') dt.nextElementSibling.textContent = 'Jan 1, 2026, 10:00 · Graded by Test Teacher';
    });
    window.scrollTo(0, 0);
  }, { names });
}

async function shoot(page, name) {
  await page.waitForLoadState('networkidle');
  const fonts = await page.evaluate(async () => {
    const loaded = await document.fonts.load('650 16px Fraunces');
    await document.fonts.ready;
    return loaded.length;
  });
  expect(fonts, 'local Fraunces font').toBeGreaterThan(0);
  await normalise(page);
  // Arka plan süsleri (bulanık dalgalar, noktalar, ışık lekeleri) kapalı: referansları ~13 MB'a çıkarıyor ve
  // bulanıklık çizimi makineye duyarlı. Zemin rengi ve sayfa içeriği karşılaştırmada kalır.
  await page.addStyleTag({ content: '.app-bg > * { display: none !important; }' });
  await page.mouse.move(0, 0);
  const file = name + '.png';
  const info = test.info();
  // Eksik referans sessizce üretilmez: yalnız --update-snapshots ile yazılır.
  if (['missing', 'none'].includes(info.config.updateSnapshots) && !existsSync(info.snapshotPath(file, { kind: 'screenshot' }))) {
    expect.soft(false, `Missing visual baseline ${file}; run tests/e2e/update-visual.sh`).toBeTruthy();
    return;
  }
  await expect.soft(page).toHaveScreenshot(file, SHOT);
}

for (const theme of ['light', 'dark']) {
  test(`visual regression: ${theme} theme`, async ({ browser }) => {
    test.setTimeout(240_000);
    const contexts = [];
    async function open(storageState) {
      const context = await browser.newContext({ ...contextOptions, storageState });
      contexts.push(context);
      await context.addInitScript(value => localStorage.setItem('moodle-theme', value), theme);
      await stubNotifications(context);
      return context.newPage();
    }
    const shot = async (page, name, signedIn = true) => {
      await expect(page.locator('html')).toHaveAttribute('data-theme', theme);
      if (signedIn) await expect(page.locator('.app-bell-count')).toHaveText('2');
      await shoot(page, `${theme}-${name}`);
    };
    const heading = (page, name) => expect(page.getByRole('heading', { level: 1, name, exact: true })).toBeVisible();
    const course = `/courses/${data.courseId}`;
    try {
      const anonymous = await open(undefined);
      await anonymous.goto('/login');
      await expect(anonymous.getByRole('button', { name: 'Log in', exact: true })).toBeEnabled();
      await shot(anonymous, 'login', false);

      const student = await open(studentState);
      await student.goto('/');
      await expect(student.getByText('Loading your dashboard')).toHaveCount(0);
      await expect(student.getByTestId('stats')).toBeVisible();
      await expect(student.getByTestId('my-courses')).toBeVisible();
      await expect(student.getByTestId('requests')).toHaveCount(0);
      // Önerilen dersler sitedeki diğer derslere bağlıdır; görsel kapsam dışıdır.
      await student.evaluate(() => document.querySelector('section[aria-labelledby="dash-plan"]')?.remove());
      await shot(student, 'home');

      await student.goto('/courses');
      await student.locator('#category-filter').selectOption(String(data.categoryId));
      await expect(student.locator('tr[data-course-id]')).toHaveCount(1);
      await student.evaluate(id => document.querySelectorAll('#category-filter option')
        .forEach(o => { if (o.value !== '0' && o.value !== id) o.remove(); }), String(data.categoryId));
      await shot(student, 'courses');

      await student.goto(course);
      await expect(student.getByRole('link', { name: 'My grades', exact: true })).toBeVisible();
      await shot(student, 'course');

      await student.locator('#app-bell summary').click();
      await expect(student.locator('#app-bell li a')).toHaveCount(2);
      await shot(student, 'bell-open');

      await student.goto(course + '/assignments');
      await expect(student.locator('.asg-assignment-list li')).toHaveCount(2);
      await expect(student.locator('.asg-assignment-list')).not.toContainText('Section ID');
      await shot(student, 'assignments');

      await student.goto(course + '/my-grades');
      await expect(student.getByTestId('course-link')).toBeVisible();
      await expect(student.locator('.grd-table caption')).toContainText('Visual Regression Studio');
      await shot(student, 'my-grades');

      const missing = await student.goto('/no-such-page');
      expect(missing.status()).toBe(404);
      await heading(student, 'Page not found');
      await shot(student, 'not-found');

      const teacher = await open(teacherState);
      await teacher.goto(course + '/gradebook');
      await expect(teacher.getByTestId('course-link')).toBeVisible();
      await expect(teacher.locator('tr[data-learner-id]')).toHaveCount(1);
      await shot(teacher, 'gradebook');

      await teacher.goto(`/assignments/${data.assignmentId}/learners/${credentials.learner2Id}/grade?courseId=${data.courseId}`);
      await expect(teacher.getByTestId('current-score')).toHaveText('85');
      await shot(teacher, 'grade-editor');
    } finally {
      for (const context of contexts) await context.close();
    }
  });
}
