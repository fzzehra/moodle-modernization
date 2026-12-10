// Adım 3 (öğretmen, web arayüzü): tamamlama raporunda Teacher sütunundaki bağlantıyla öğrencileri tamamlandı işaretle.
// SENG101 (2): ogrenci1 (8), ogrenci2 (9); SENG201 (3): ogrenci3 (10). Diğer öğrencilere dokunulmaz.
import { createRequire } from 'node:module';
const require = createRequire(process.argv[2] + '/package.json');
const { chromium } = require('playwright');

const BASE = 'http://localhost:8193';
const user = process.env.MOODLE_OGRETMEN_KULLANICI; // ogretmen1 (SENG101/SENG201 editingteacher)
const targets = [[2, 8], [2, 9], [3, 10]];
const browser = await chromium.launch();
const page = await browser.newPage();
page.setDefaultTimeout(90000);
await page.goto(`${BASE}/login/index.php`);
await page.fill('#username', user);
await page.fill('#password', process.env.MOODLE_OGRETMEN_PAROLA); // ortamdan okunur, dosyaya yazılmaz
await Promise.all([page.waitForLoadState('load'), page.click('#loginbtn')]);

for (const [course, student] of targets) {
  await page.goto(`${BASE}/report/completion/index.php?course=${course}`);
  const link = page.locator(`a[href*="togglecompletion.php?user=${student}&course=${course}&"]`);
  if ((await link.count()) !== 1) throw new Error(`bağlantı bulunamadı: ders ${course}, kullanıcı ${student}`);
  const at = new Date().toISOString();
  await Promise.all([page.waitForLoadState('load'), link.click()]);
  // Onay sayfası varsa onayla.
  const confirm = page.locator('form button[type=submit], form input[type=submit]').filter({ hasText: /Yes|Continue|Evet/i });
  if (await confirm.count()) await Promise.all([page.waitForLoadState('load'), confirm.first().click()]);
  console.log(JSON.stringify({ course, student, tiklama_utc: at, sonra: page.url().replace(/sesskey=[^&]+/, 'sesskey=…') }));
}
await browser.close();
