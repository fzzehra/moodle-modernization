// Senaryo 2 (ogrenci7, geçici demo dersinde): giriş → demo dersi → Demo Ödevi (teslim yok) → metni yaz ve kaydet →
// "teslim edildi" → çıkış. Ders hazirlik.mjs ile açılır ve silinir.
import { demoCourse } from './hazirlik.mjs';
import { click, expect, show, type, typeEditor } from './lib.mjs';
import { cikisAdimi, girisAdimi } from './ortak.mjs';

const { fullName: course, assignment, intro, text } = demoCourse;
const status = page => page.getByRole('row', { name: /Submission status/ });

export default [
  girisAdimi('ogrenci7'),
  {
    title: 'Demo Dersi',
    async old(page) {
      await click(page.locator('#region-main').getByRole('link', { name: course }).first());
      await expect(page.getByRole('heading', { level: 1, name: course })).toBeVisible();
      await show(page.locator('#region-main').getByRole('link', { name: assignment }).first());
    },
    async new(page) {
      await click(page.getByRole('navigation', { name: 'Main menu' }).getByRole('link', { name: 'Courses', exact: true }));
      await click(page.getByRole('table').getByRole('link', { name: course, exact: true }));
      await expect(page.getByRole('heading', { level: 2, name: course })).toBeVisible();
      await show(page.getByRole('link', { name: 'Assignments', exact: true }));
    },
  },
  {
    title: 'Demo Ödevi: henüz teslim yok',
    async old(page) {
      await click(page.locator('#region-main').getByRole('link', { name: assignment }).first());
      await expect(page.getByRole('heading', { level: 1, name: assignment })).toBeVisible();
      await expect(page.getByText(intro, { exact: true })).toBeVisible();
      await expect(status(page)).toContainText('No submissions have been made yet');
      await show(status(page));
    },
    async new(page) {
      await click(page.getByRole('link', { name: 'Assignments', exact: true }));
      await click(page.getByRole('link', { name: assignment, exact: true }));
      await expect(page.getByRole('heading', { level: 2, name: assignment })).toBeVisible();
      await expect(page.getByText(intro, { exact: true })).toBeVisible();
      await click(page.getByRole('link', { name: 'Open my submission', exact: true }));
      await expect(page.locator('.asg-status').first()).toHaveText('Status: Not submitted');
      await expect(page.getByLabel('Submission text')).toHaveValue('');
      await show(page.locator('.asg-status').first());
    },
  },
  {
    // Tek adım: R adımın başındaki sayfaya döner; kayıt olmuşsa "Edit submission" ile aynı metin yeniden yazılır.
    title: 'Teslim metnini yaz ve kaydet',
    async old(page) {
      await click(page.getByRole('button', { name: /^(Add|Edit) submission$/ }));
      await typeEditor(page, '#id_onlinetext_editor_ifr', text);
      await click(page.getByRole('button', { name: 'Save changes', exact: true }));
      await expect(status(page)).toContainText('Submitted for grading');
    },
    async new(page) {
      await type(page.getByLabel('Submission text'), text);
      await click(page.getByRole('button', { name: 'Save', exact: true }));
      await expect(page.getByText('Submission saved.')).toBeVisible();
    },
  },
  {
    title: 'Teslim edildi',
    async old(page) {
      await expect(status(page)).toContainText('Submitted for grading');
      await show(status(page));
      await show(page.getByRole('row', { name: /Online text/ }).getByText(text, { exact: true }));
    },
    async new(page) {
      await expect(page.locator('.asg-status').first()).toHaveText('Status: Submitted');
      await show(page.locator('.asg-status').first());
      await expect(page.getByLabel('Submission text')).toHaveValue(text);
      await show(page.getByLabel('Submission text'));
    },
  },
  cikisAdimi,
];
