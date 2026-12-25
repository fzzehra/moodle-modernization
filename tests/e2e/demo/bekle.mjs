// Hazırlık ve ısınmadan sonra, pencereler açılmadan önce tek bekleme. Beklerken sistemler soğumasın diye
// dakikada bir birkaç demo sayfası arka planda yalnız okunur; sistem yanıt vermezse uyarılır.
import { chromium } from '@playwright/test';
import { setTimeout as sleep } from 'node:timers/promises';
import config from './demo.config.mjs';
import { demoCourse } from './hazirlik.mjs';
import { readLine } from './lib.mjs';
import { moodleReady, turuKapat } from './moodle.mjs';
import { blazorReady } from './ortak.mjs';

const interval = 60_000;
const probeTimeout = 20_000;
const clock = () => new Date().toLocaleTimeString('tr-TR');

const login = {
  async eski(page, user) {
    await page.goto('/login/index.php');
    await moodleReady(page, config.navigationTimeout);
    await page.locator('#username').fill(user);
    await page.locator('#password').fill(user);
    await page.locator('#loginbtn').click();
    await page.waitForURL(/\/my\//);
  },
  async yeni(page, user) {
    const ready = blazorReady(page);
    await page.goto('/login');
    await ready;
    await page.getByLabel('Username', { exact: true }).fill(user);
    await page.getByLabel('Password', { exact: true }).fill(user);
    await page.getByRole('button', { name: 'Log in', exact: true }).click();
    await page.waitForURL(/:\d+\/$/);
  },
};

// Girişten sonra bir kez bulunan ders adresi ile sabit sayfalar.
const pages = {
  async eski(page, course) {
    const link = page.locator('#region-main').getByRole('link', { name: course }).first();
    return ['/my/', await link.evaluate(a => a.href), '/grade/report/overview/index.php'];
  },
  async yeni(page, course) {
    await page.goto('/courses');
    const link = page.getByRole('table').getByRole('link', { name: course, exact: true });
    return ['/', '/courses', await link.evaluate(a => a.href), '/grades'];
  },
};

async function keepWarm(browser, system, user, course, signal) {
  let session = null;
  let down = false;
  const open = async () => {
    const context = await browser.newContext({ baseURL: system.url, locale: 'en-US' });
    context.setDefaultTimeout(interval);
    context.setDefaultNavigationTimeout(interval);
    if (system === config.systems.old) await turuKapat(context);
    const page = await context.newPage();
    await login[system.key](page, user);
    return { context, page, urls: await pages[system.key](page, course) };
  };
  while (!signal.aborted) {
    const problem = await fetch(system.url + system.login, {
      redirect: 'manual', signal: AbortSignal.any([signal, AbortSignal.timeout(probeTimeout)]),
    }).then(response => response.status === 200 ? null : `HTTP ${response.status}`, error => error.cause?.code ?? error.message);
    if (signal.aborted) break;
    if (problem && !down) console.log(`\nUYARI ${clock()}: ${system.title} yanıt vermiyor (${problem}). Enter'a basmadan önce düzeltin.`);
    if (!problem && down) console.log(`\n${clock()}: ${system.title} yeniden yanıt veriyor.`);
    down = Boolean(problem);
    if (!down) {
      try {
        session ??= await open();
        for (const url of session.urls) await session.page.goto(url);
      } catch {
        // Uyarı yalnız yukarıdaki yoklamadan gelir; oturum bir sonraki turda yeniden açılır.
        await session?.context.close().catch(() => { });
        session = null;
      }
    }
    await sleep(interval, undefined, { signal }).catch(() => { });
  }
}

// true: demo başlasın; false: kullanıcı Q ya da Ctrl+C ile çıktı.
export async function hazirBekle(scenarios) {
  if (!process.stdin.isTTY) return true;
  const stop = new AbortController();
  // Ctrl+C temizliği atlamasın; bu dinleyici silme bitene kadar kalır. Tarayıcı Playwright'ın kendi çıkışını kurmaz.
  const interrupted = new Promise(resolve => process.on('SIGINT', () => resolve({ done: true })));
  const browser = await chromium.launch({
    channel: 'chromium', headless: true, handleSIGINT: false, handleSIGTERM: false, handleSIGHUP: false,
  });
  const usesDemoCourse = scenarios.some(n => n > 1);
  const [user, course] = usesDemoCourse ? ['ogrenci7', demoCourse.fullName] : ['ogrenci1', 'Programlamaya Giriş'];
  const loops = Object.values(config.systems).map(system => keepWarm(browser, system, user, course, stop.signal));
  try {
    for (;;) {
      const answer = await Promise.race([
        readLine("\nHAZIR. Başlatmak için Enter'a bas. (Çıkmak için Q yazıp Enter)\n"), interrupted]);
      if (answer.done || answer.value.trim().toLowerCase() === 'q') return false;
      if (answer.value.trim() === '') return true;
    }
  } finally {
    stop.abort();
    await browser.close();
    await Promise.allSettled(loops);
  }
}
