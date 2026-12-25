// Senaryo 1 (ogrenci1, yalnız okuma): giriş → ders listesi → SENG101 → Ödev 1 → teslimim → notlarım → çıkış.
// Beklenen değerler ortam/ornek-veri.feature'dandır. Teslim formunda hiçbir şey yazılmaz ve kaydedilmez.
import config from './demo.config.mjs';
import { click, expect, show, type } from './lib.mjs';

const user = 'ogrenci1';
const courses = ['Programlamaya Giriş', 'Veri Yapıları', 'Veritabanı Sistemleri'];
const [course] = courses;
const assignment = 'SENG101 Ödev 1';
const intro = 'Değişkenler ve döngüler';
const submission = 'Öğrenci 1 teslim metni';

// Blazor giriş formu etkileşimli olmadan yazılan metin silinir; devrenin ilk çizimi beklenir.
function blazorReady(page) {
  const timeout = config.navigationTimeout;
  const ready = page.waitForEvent('websocket', { predicate: ws => ws.url().includes('/_blazor'), timeout })
    .then(ws => ws.waitForEvent('framesent', { predicate: e => Buffer.from(e.payload).includes(Buffer.from('OnRenderCompleted')), timeout }));
  // goto önce hata verirse bekleyen söz sahipsiz kalıp süreci kapatmasın.
  ready.catch(() => { });
  return ready;
}

export default [
  {
    title: 'Öğrenci girişi (ogrenci1)',
    async old(page) {
      await page.goto('/login/index.php');
      await type(page.locator('#username'), user);
      await type(page.locator('#password'), user);
      await click(page.locator('#loginbtn'));
      await expect(page).toHaveURL(/\/my\//);
      await show(page.getByText('Hi, Öğrenci!'));
    },
    async new(page) {
      const ready = blazorReady(page);
      await page.goto('/login');
      await ready;
      await type(page.getByLabel('Username', { exact: true }), user);
      await type(page.getByLabel('Password', { exact: true }), user);
      await click(page.getByRole('button', { name: 'Log in', exact: true }));
      await expect(page).toHaveURL(/:\d+\/$/);
      await show(page.getByRole('heading', { level: 1, name: new RegExp(user) }));
    },
  },
  {
    title: 'Derslerim: üç ders',
    async old(page) {
      for (const name of courses) await expect(page.locator('#region-main').getByRole('link', { name }).first()).toBeVisible();
      await show(page.locator('#region-main').getByRole('link', { name: course }).first());
    },
    async new(page) {
      await click(page.getByRole('navigation', { name: 'Main menu' }).getByRole('link', { name: 'Courses', exact: true }));
      for (const name of courses) await expect(page.getByRole('table').getByRole('link', { name, exact: true })).toBeVisible();
      await show(page.getByRole('table').getByRole('link', { name: course, exact: true }));
    },
  },
  {
    title: 'SENG101 · Programlamaya Giriş dersi',
    async old(page) {
      await click(page.locator('#region-main').getByRole('link', { name: course }).first());
      await expect(page).toHaveURL(/\/course\/view\.php/);
      await expect(page.getByRole('heading', { level: 1, name: course })).toBeVisible();
      await show(page.locator('#region-main').getByRole('link', { name: assignment }).first());
    },
    async new(page) {
      await click(page.getByRole('table').getByRole('link', { name: course, exact: true }));
      await expect(page.getByRole('heading', { level: 2, name: course })).toBeVisible();
      await expect(page.getByRole('region', { name: 'Course information' }).locator('dd').first()).toHaveText('SENG101');
      await show(page.getByRole('link', { name: 'Assignments', exact: true }));
    },
  },
  {
    title: 'Ödev 1',
    async old(page) {
      await click(page.locator('#region-main').getByRole('link', { name: assignment }).first());
      await expect(page.getByRole('heading', { level: 1, name: assignment })).toBeVisible();
      await show(page.getByText(intro, { exact: true }));
    },
    async new(page) {
      await click(page.getByRole('link', { name: 'Assignments', exact: true }));
      await click(page.getByRole('link', { name: assignment, exact: true }));
      await expect(page.getByRole('heading', { level: 2, name: assignment })).toBeVisible();
      await show(page.getByText(intro, { exact: true }));
    },
  },
  {
    title: 'Kendi teslimim',
    async old(page) {
      await expect(page.getByRole('row', { name: /Submission status/ })).toContainText('Submitted for grading');
      await show(page.getByRole('row', { name: /Online text/ }).getByText(submission, { exact: true }));
    },
    async new(page) {
      await click(page.getByRole('link', { name: 'Open my submission', exact: true }));
      await expect(page.locator('.asg-status').first()).toHaveText('Status: Submitted');
      const text = page.getByLabel('Submission text');
      await expect(text).toHaveValue(submission);
      await show(text);
    },
  },
  {
    title: 'Notlarım: Ödev 1 notu 85',
    async old(page) {
      await click(page.locator('#user-menu-toggle'));
      await click(page.locator('#user-action-menu, .usermenu').getByRole('menuitem', { name: 'Grades', exact: true }));
      await click(page.locator('#region-main').getByRole('link', { name: course }));
      const row = page.getByRole('row', { name: new RegExp(assignment) });
      await expect(row.locator('td.column-grade')).toContainText('85.00');
      await show(row);
    },
    async new(page) {
      await click(page.getByRole('navigation', { name: 'Main menu' }).getByRole('link', { name: 'Grades', exact: true }));
      await click(page.getByRole('row', { name: new RegExp(course) }).getByRole('link', { name: /my grades/i }));
      const row = page.getByRole('row', { name: new RegExp(assignment) });
      await expect(row.locator('.grd-score')).toHaveText('85');
      await show(row);
    },
  },
  {
    title: 'Çıkış',
    async old(page) {
      await click(page.locator('#user-menu-toggle'));
      await click(page.locator('#user-action-menu, .usermenu').getByRole('menuitem', { name: 'Log out' }));
      await expect(page.locator('#user-menu-toggle')).toHaveCount(0);
      await show(page.locator('#loginbtn'));
    },
    async new(page) {
      await click(page.locator('details.app-account > summary'));
      await click(page.getByRole('link', { name: 'Log out', exact: true }));
      await expect(page).toHaveURL(/\/login/);
      await show(page.getByRole('button', { name: 'Log in', exact: true }));
    },
  },
];
