// Senaryo 1 (ogrenci1, yalnız okuma): giriş → ders listesi → SENG101 → Ödev 1 → teslimim → notlarım → çıkış.
// Beklenen değerler ortam/ornek-veri.feature'dandır. Teslim formunda hiçbir şey yazılmaz ve kaydedilmez.
import { click, expect, show } from './lib.mjs';
import { cikisAdimi, girisAdimi } from './ortak.mjs';

const user = 'ogrenci1';
const courses = ['Programlamaya Giriş', 'Veri Yapıları', 'Veritabanı Sistemleri'];
const [course] = courses;
const assignment = 'SENG101 Ödev 1';
const intro = 'Değişkenler ve döngüler';
const submission = 'Öğrenci 1 teslim metni';

export default [
  girisAdimi(user),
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
  cikisAdimi,
];
