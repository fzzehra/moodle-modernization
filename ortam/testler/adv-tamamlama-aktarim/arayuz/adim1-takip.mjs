// Adım 1 (öğretmen, web arayüzü): SENG101 (2) ve SENG201 (3) derslerinde tamamlama takibini aç; ölçüt formunu listele.
import { createRequire } from 'node:module';
const require = createRequire(process.argv[2] + '/package.json');
const { chromium } = require('playwright');

const BASE = 'http://localhost:8193';
const user = process.env.MOODLE_OGRETMEN_KULLANICI; // ogretmen1 (SENG101/SENG201 editingteacher)
const browser = await chromium.launch();
const page = await browser.newPage();
page.setDefaultTimeout(90000);
await page.goto(`${BASE}/login/index.php`);
await page.fill('#username', user);
await page.fill('#password', process.env.MOODLE_OGRETMEN_PAROLA); // ortamdan okunur, dosyaya yazılmaz
await Promise.all([page.waitForLoadState('load'), page.click('#loginbtn')]);

for (const course of [2, 3]) {
  await page.goto(`${BASE}/course/edit.php?id=${course}`);
  const expand = await page.$('a.collapseexpand, [data-toggle-all="expand"], .collapsible-actions a');
  if (expand) await expand.click().catch(() => {});
  await page.selectOption('select[name="enablecompletion"]', '1', { force: true });
  await Promise.all([page.waitForLoadState('load'), page.click('#id_saveanddisplay')]);
  console.log(course, 'ders ayarı kaydedildi:', page.url());

  await page.goto(`${BASE}/course/completion.php?id=${course}`);
  const fields = await page.$$eval('form input[type=checkbox], form select', es =>
    es.map(e => `${e.name}${e.type === 'checkbox' ? (e.checked ? '[x]' : '[ ]') : '=' + e.value}`).filter(n => !n.startsWith('_')));
  console.log(course, 'ölçüt formu alanları:', fields.join(' '));
  const labels = await page.$$eval('label', ls => ls.map(l => l.textContent.trim().replace(/\s+/g, ' ')).filter(t => /Teacher|Manual|manually|Self/i.test(t)));
  console.log(course, 'ilgili etiketler:', labels.join(' | '));
}
await browser.close();
