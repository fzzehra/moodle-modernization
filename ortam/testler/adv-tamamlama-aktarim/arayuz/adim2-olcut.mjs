// Adım 2 (öğretmen, web arayüzü): "Manual completion by others" ölçütünde Teacher rolünü seç ve kaydet; rapor bağlantılarını listele.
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
  await page.goto(`${BASE}/course/completion.php?id=${course}`);
  const box = page.locator('input[name="criteria_role[3]"]');
  if (!(await box.isVisible())) {
    const all = page.getByRole('link', { name: /Expand all/i });
    if (await all.count()) await all.first().click();
    if (!(await box.isVisible())) await page.locator('#id_roles .ftoggler a, [data-bs-target="#id_rolescontainer"], #collapseElement-roles').first().click().catch(() => {});
  }
  await box.check();
  await Promise.all([page.waitForLoadState('load'), page.click('#id_submitbutton')]);
  console.log(course, 'ölçüt kaydedildi:', page.url());

  await page.goto(`${BASE}/report/completion/index.php?course=${course}`);
  const links = await page.$$eval('a[href*="togglecompletion"], a[href*="rolec"]', as => as.map(a => a.getAttribute('href')));
  console.log(course, 'rapor işaretleme bağlantıları:', links.length, links.slice(0, 12).map(h => h.replace(/sesskey=[^&]+/, 'sesskey=…')).join('\n  '));
}
await browser.close();
