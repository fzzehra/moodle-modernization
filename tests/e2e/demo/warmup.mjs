// Isınma: pencereler ve video açılmadan önce demodaki sayfalar iki sistemde de senaryonun kullanıcısıyla arka planda bir kez açılır.
// Yalnız okur; giriş ve çıkışın oturum/log kayıtları dışında veri değiştirmez.
import { chromium } from '@playwright/test';
import config from './demo.config.mjs';
import { demoCourse } from './hazirlik.mjs';
import { moodleReady, turuKapat } from './moodle.mjs';
import { blazorReady } from './ortak.mjs';

const course = 'Programlamaya Giriş';
const assignment = 'SENG101 Ödev 1';
const seconds = since => ((Date.now() - since) / 1000).toFixed(1);

const startHelp = {
  eski: 'WSL (Ubuntu) içinde: cd ~/moodle-lab/moodle-docker && bin/moodle-docker-compose up -d   ("down" ÇALIŞTIRMAYIN, veritabanını siler)',
  yeni: "Depo kökünde (PowerShell): $env:SEED_SAMPLE_DATA='true'; docker compose -f docker/docker-compose.yml up -d",
};

async function reachable({ key, title, url, login }) {
  const response = await fetch(url + login, { redirect: 'manual', signal: AbortSignal.timeout(config.warmupTimeout) })
    .catch(error => error);
  if (response.status === 200) return;
  const reason = response.status ? `HTTP ${response.status}` : response.cause?.code ?? response.message;
  throw new Error(`${title} kapalı ya da hazır değil (${url + login}: ${reason}).\nBaşlatmak için: ${startHelp[key]}`);
}

// Bağlantının adresine gider; demodaki tıklamanın açacağı sayfayla aynıdır.
async function follow(page, link) {
  await link.first().waitFor({ state: 'attached' });
  await page.goto(await link.first().evaluate(a => a.href));
}

async function eskiGiris(page, visit, user) {
  await visit('giriş', async () => {
    await page.goto('/login/index.php');
    await moodleReady(page, config.warmupTimeout);
    await page.locator('#username').fill(user);
    await page.locator('#password').fill(user);
    await page.locator('#loginbtn').click();
    await page.waitForURL(/\/my\//);
  });
}

async function yeniGiris(page, visit, user) {
  await visit('giriş', async () => {
    // Blazor formu etkileşimli olmadan doldurulursa yazılan silinir.
    const ready = blazorReady(page, config.warmupTimeout);
    await page.goto('/login');
    await ready;
    await page.getByLabel('Username', { exact: true }).fill(user);
    await page.getByLabel('Password', { exact: true }).fill(user);
    await page.getByRole('button', { name: 'Log in', exact: true }).click();
    await page.waitForURL(/:\d+\/$/);
  });
}

const eskiCikis = async (page, visit) => {
  await visit('çıkış', () => follow(page, page.locator('a[href*="/login/logout.php"]')));
  await visit('giriş formu', () => page.goto('/login/index.php'));
};

// Senaryo numarasına göre ziyaretler.
const visits = {
  1: {
    async eski(page, visit) {
      await eskiGiris(page, visit, 'ogrenci1');
      await visit('ders', () => follow(page, page.locator('#region-main').getByRole('link', { name: course })));
      await visit('ödev', () => follow(page, page.locator('#region-main').getByRole('link', { name: assignment })));
      await visit('not listesi', () => page.goto('/grade/report/overview/index.php'));
      await visit('ders notları', () => follow(page, page.locator('#region-main').getByRole('link', { name: course })));
      await eskiCikis(page, visit);
    },
    async yeni(page, visit) {
      await yeniGiris(page, visit, 'ogrenci1');
      await visit('ders listesi', () => page.goto('/courses'));
      await visit('ders', () => follow(page, page.getByRole('table').getByRole('link', { name: course, exact: true })));
      await visit('ödev listesi', () => follow(page, page.getByRole('link', { name: 'Assignments', exact: true })));
      await visit('ödev', () => follow(page, page.getByRole('link', { name: assignment, exact: true })));
      await visit('teslim', () => follow(page, page.getByRole('link', { name: 'Open my submission', exact: true })));
      await visit('not listesi', () => page.goto('/grades'));
      await visit('ders notları', () => follow(page, page.getByRole('row', { name: new RegExp(course) }).getByRole('link', { name: /my grades/i })));
      await visit('çıkış', () => page.goto('/logout'));
    },
  },
  2: {
    async eski(page, visit) {
      await eskiGiris(page, visit, 'ogrenci7');
      await visit('demo dersi', () => follow(page, page.locator('#region-main').getByRole('link', { name: demoCourse.fullName })));
      await visit('demo ödevi', () => follow(page, page.locator('#region-main').getByRole('link', { name: demoCourse.assignment })));
      // Düzenleyici ağırdır; teslim formu açılır, hiçbir şey kaydedilmez.
      await visit('teslim formu', async () => {
        await page.goto(`${page.url()}&action=editsubmission`);
        await page.locator('#id_onlinetext_editor_ifr').waitFor();
      });
      await eskiCikis(page, visit);
    },
    async yeni(page, visit) {
      await yeniGiris(page, visit, 'ogrenci7');
      await visit('ders listesi', () => page.goto('/courses'));
      await visit('demo dersi', () => follow(page, page.getByRole('table').getByRole('link', { name: demoCourse.fullName, exact: true })));
      await visit('ödev listesi', () => follow(page, page.getByRole('link', { name: 'Assignments', exact: true })));
      await visit('demo ödevi', () => follow(page, page.getByRole('link', { name: demoCourse.assignment, exact: true })));
      await visit('teslim formu', () => follow(page, page.getByRole('link', { name: 'Open my submission', exact: true })));
      await visit('çıkış', () => page.goto('/logout'));
    },
  },
  // Teslime bağlı ayrıntı sayfası açılmaz: "hepsi"de teslim ısınmadan sonra oluşur. Hiçbir şey kaydedilmez.
  3: {
    async eski(page, visit) {
      await eskiGiris(page, visit, 'ogretmen1');
      await visit('demo dersi (öğretmen)', () => follow(page, page.locator('#region-main').getByRole('link', { name: demoCourse.fullName })));
      await visit('demo ödevi (öğretmen)', () => follow(page, page.locator('#region-main').getByRole('link', { name: demoCourse.assignment })));
      await visit('not ekranı', async () => {
        await follow(page, page.locator('#region-main').getByRole('link', { name: 'Grade', exact: true }));
        await page.locator('#id_grade').waitFor();
      });
      // Kullanıcı değişimi çerez silerek yapılır (not ekranında kullanıcı menüsü yoktur).
      // Açık sayfa çerez silinince kendini giriş sayfasına yönlendirip sonraki girişle yarışır.
      await page.goto('about:blank');
      await page.context().clearCookies();
      await eskiGiris(page, visit, 'ogrenci7');
      await visit('not listesi', () => page.goto('/grade/report/overview/index.php'));
      await visit('demo notları', () => follow(page, page.locator('#region-main').getByRole('link', { name: demoCourse.fullName })));
    },
    async yeni(page, visit) {
      await yeniGiris(page, visit, 'ogretmen1');
      await visit('ders listesi', () => page.goto('/courses'));
      await visit('demo dersi', () => follow(page, page.getByRole('table').getByRole('link', { name: demoCourse.fullName, exact: true })));
      const courseUrl = page.url();
      await visit('ödev listesi', () => follow(page, page.getByRole('link', { name: 'Assignments', exact: true })));
      await visit('demo ödevi', () => follow(page, page.getByRole('link', { name: demoCourse.assignment, exact: true })));
      await visit('teslim listesi', () => follow(page, page.getByRole('link', { name: 'Submissions', exact: true })));
      await visit('not defteri', async () => {
        await page.goto(courseUrl);
        await follow(page, page.getByRole('link', { name: 'Gradebook', exact: true }));
      });
      await visit('not ekranı', async () => {
        await follow(page, page.getByRole('link', { name: /Öğrenci 7, Demo Ödevi/ }));
        await page.getByLabel(/^Grade \(/).waitFor();
      });
      await page.context().clearCookies();
      await yeniGiris(page, visit, 'ogrenci7');
      await visit('demo notları', async () => {
        await page.goto(`${courseUrl}/my-grades`);
        await page.locator('.grd-score').waitFor();
      });
    },
  },
};

async function warm(browser, system, scenarios) {
  const started = Date.now();
  for (const scenario of scenarios) {
    const context = await browser.newContext({ baseURL: system.url, locale: 'en-US' });
    context.setDefaultTimeout(config.warmupTimeout);
    context.setDefaultNavigationTimeout(config.warmupTimeout);
    let current = '';
    try {
      if (system === config.systems.old) await turuKapat(context);
      const page = await context.newPage();
      await visits[scenario][system.key](page, async (name, open) => {
        current = name;
        const from = Date.now();
        await open();
        console.log(`  [${system.key}] ${name}: ${seconds(from)} sn`);
      });
    } catch (error) {
      throw new Error(`Isınma başarısız: ${system.title}, "${current}" sayfası.\n${error.message}`);
    } finally {
      await context.close();
    }
  }
  console.log(`  [${system.key}] hazır, toplam ${seconds(started)} sn`);
}

export async function requireReachable() {
  console.log('Isınma: iki sistem denetleniyor…');
  await Promise.all(Object.values(config.systems).map(reachable));
}

export async function warmup(scenarios) {
  const systems = Object.values(config.systems);
  console.log('Isınma: demodaki sayfalar arka planda açılıyor (soğuk sistemde birkaç dakika sürebilir)…');
  // channel 'chromium': ayrı headless-shell indirmesi gerektirmez.
  const browser = await chromium.launch({ channel: 'chromium', headless: true });
  try {
    const results = await Promise.allSettled(systems.map(system => warm(browser, system, scenarios)));
    const failures = results.filter(result => result.status === 'rejected');
    if (failures.length) throw new Error(failures.map(result => result.reason.message).join('\n\n'));
  } finally {
    await browser.close();
  }
}
