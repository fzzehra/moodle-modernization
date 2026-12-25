// İki pencere, adım şeridi, vurgu ve eşzamanlı adım yürütücüsü. Uygulama koduna dokunmaz.
import { chromium, expect as baseExpect } from '@playwright/test';
import { spawnSync } from 'node:child_process';
import { mkdir, rm } from 'node:fs/promises';
import path from 'node:path';
import { createInterface } from 'node:readline';
import config from './demo.config.mjs';
import { moodleReady, turuKapat } from './moodle.mjs';

export const expect = baseExpect.configure({ timeout: config.expectTimeout });
const sleep = ms => new Promise(resolve => setTimeout(resolve, ms));
const BANNER = 56;

// Her belgede çalışır. Şerit üstte sabittir; sayfa şerit kadar aşağı itilir, böylece içerik kapanmaz.
function installBanner({ title, height, accent }) {
  if (window.top !== window) return;
  // Yeni sistemde süs efektleri otomasyonda varsayılan kapalıdır; demo gerçek kullanıcı gibi açar.
  try { localStorage.setItem('moodle-fx-automation', 'on'); } catch { }
  const css = `
    #demo-banner { position:fixed; inset:0 0 auto 0; height:${height}px; z-index:2147483647; display:flex; align-items:center;
      gap:12px; padding:0 14px; box-sizing:border-box; background:${accent}; color:#fff; font:600 15px/1.2 "Segoe UI",sans-serif;
      box-shadow:0 2px 6px rgba(0,0,0,.35); overflow:hidden; white-space:nowrap; }
    #demo-banner b { font-size:17px; }
    #demo-banner span { margin-left:auto; font-size:16px; overflow:hidden; text-overflow:ellipsis; }
    html:not(:has(.navbar.fixed-top)) { padding-top:${height}px !important; }
    /* Moodle: üst menü ve çekmeceler sabit konumludur, sayfa gövdesi kendi içinde kayar. */
    .navbar.fixed-top { top:${height}px !important; }
    body:has(.navbar.fixed-top) #page.drawers { margin-top:${60 + height}px !important; height:calc(100vh - ${60 + height}px) !important; }
    body:has(.navbar.fixed-top):not(:has(#page.drawers)) { padding-top:${60 + height}px !important; }
    body:has(.navbar.fixed-top) .drawer { top:${60 + height}px !important; height:calc(100vh - ${60 + height}px) !important; }`;
  const read = () => { try { return sessionStorage.getItem('demo-step') || ''; } catch { return ''; } };
  const ensure = () => {
    const root = document.documentElement;
    if (!root || !document.body) return;
    if (!document.getElementById('demo-banner-style')) {
      const style = document.createElement('style');
      style.id = 'demo-banner-style';
      style.textContent = css;
      root.appendChild(style);
    }
    if (!document.getElementById('demo-banner')) {
      const bar = document.createElement('div');
      bar.id = 'demo-banner';
      bar.setAttribute('aria-hidden', 'true');
      const name = document.createElement('b');
      name.textContent = title;
      const step = document.createElement('span');
      step.textContent = read();
      bar.append(name, step);
      root.appendChild(bar);
    }
  };
  window.__demoStep = text => {
    try { sessionStorage.setItem('demo-step', text); } catch { }
    ensure();
    const step = document.querySelector('#demo-banner span');
    if (step) step.textContent = text;
  };
  new MutationObserver(ensure).observe(document, { childList: true, subtree: true });
  document.addEventListener('DOMContentLoaded', ensure);
  ensure();
}

async function launch(system, index) {
  const width = Math.floor(config.screen.width / 2);
  const height = config.screen.height;
  const browser = await chromium.launch({
    headless: false,
    args: [`--window-position=${index * width},0`, `--window-size=${width},${height}`, '--force-device-scale-factor=1'],
    ignoreDefaultArgs: ['--enable-automation'],
  });
  // Video boyutu pencerenin gerçek iç boyutudur (çift sayı: mp4 için gerekli).
  const probe = await browser.newContext({ viewport: null });
  const inner = await (await probe.newPage()).evaluate(() => ({ width: innerWidth, height: innerHeight }));
  await probe.close();
  return { browser, size: { width: inner.width & ~1, height: inner.height & ~1 } };
}

export async function openSides(outputDir) {
  await mkdir(path.join(outputDir, 'ekran'), { recursive: true });
  const entries = await Promise.all(Object.values(config.systems).map(async (system, index) => {
    const { browser, size } = await launch(system, index);
    const context = await browser.newContext({
      viewport: null, baseURL: system.url, locale: 'en-US',
      recordVideo: { dir: path.join(outputDir, 'ham'), size },
    });
    if (system === config.systems.old) await turuKapat(context);
    await context.addInitScript(installBanner, { title: system.title, height: BANNER, accent: index === 0 ? '#9a4d00' : '#1d4ed8' });
    await context.tracing.start({ screenshots: false, snapshots: true });
    const page = await context.newPage();
    const videoStart = Date.now();
    page.setDefaultTimeout(config.expectTimeout);
    page.setDefaultNavigationTimeout(config.navigationTimeout);
    const side = { system, browser, context, page, videoStart, label: '' };
    page.on('domcontentloaded', () => page.evaluate(text => window.__demoStep?.(text), side.label).catch(() => { }));
    return side;
  }));
  return { old: entries[0], new: entries[1] };
}

// İki pencere birlikte kapanır; dönen her video için "trim", geç başlayan kayda göre fazladan baştaki süredir (sn).
export async function closeSides(sides, outputDir) {
  const latest = Math.max(...Object.values(sides).map(side => side.videoStart));
  await Promise.all(Object.values(sides).map(side =>
    side.context.tracing.stop({ path: path.join(outputDir, `${side.system.key}-trace.zip`) })));
  const videos = Object.values(sides).map(side => side.page.video());
  await Promise.all(Object.values(sides).map(side => side.context.close()));
  const files = await Promise.all(Object.values(sides).map(async (side, index) => {
    const file = path.join(outputDir, `${side.system.key}.webm`);
    await videos[index].saveAs(file);
    await side.browser.close();
    return { file, trim: (latest - side.videoStart) / 1000 };
  }));
  await rm(path.join(outputDir, 'ham'), { recursive: true, force: true });
  return files;
}

// ffmpeg PATH'te varsa iki videoyu yan yana birleştirir; yoksa null döner (kurulmaz).
export function mergeVideos(videos, outputDir) {
  if (spawnSync('ffmpeg', ['-version']).status !== 0) return null;
  const file = path.join(outputDir, 'yan-yana.mp4');
  const inputs = videos.flatMap(video => ['-ss', String(video.trim), '-i', video.file]);
  const result = spawnSync('ffmpeg', ['-y', '-loglevel', 'error', ...inputs,
    '-filter_complex', '[0:v][1:v]hstack=inputs=2[v]', '-map', '[v]', '-pix_fmt', 'yuv420p', file], { stdio: 'inherit' });
  return result.status === 0 ? file : null;
}

async function highlight(locator) {
  // Moodle bazı alanları yüklemeden sonra yeniden çizer (ör. parola alanı); kopan öğe yeniden bulunur.
  for (let attempt = 1; ; attempt++) {
    try {
      await locator.scrollIntoViewIfNeeded();
      await locator.evaluate((element, ms) => {
        const before = element.getAttribute('style');
        element.style.outline = '4px solid #ff2d75';
        element.style.outlineOffset = '3px';
        element.style.boxShadow = '0 0 0 9px rgba(255,45,117,.28)';
        setTimeout(() => before === null ? element.removeAttribute('style') : element.setAttribute('style', before), ms);
      }, config.speed.highlight);
      break;
    } catch (error) {
      if (attempt === 3 || !/not attached/i.test(error.message)) throw error;
      await sleep(200);
    }
  }
  await sleep(config.speed.highlight);
}

// Yalnız eski sistemde: form doldurma ve tıklamadan önce sayfanın hazır olması beklenir.
async function ready(page) {
  if (page.url().startsWith(config.systems.old.url)) await moodleReady(page, config.navigationTimeout);
}

export async function click(locator) {
  await ready(locator.page());
  await expect(locator).toBeVisible();
  await highlight(locator);
  // Tıklama sayfa açıyorsa yüklenmesi sayfa açılışı sınırıyla beklenir; expect süreleri değişmez.
  await locator.click({ timeout: config.navigationTimeout });
  await locator.page().waitForLoadState('load', { timeout: config.navigationTimeout });
}

export async function type(locator, text) {
  await ready(locator.page());
  await expect(locator).toBeEditable();
  await highlight(locator);
  // R ile tekrar denemede alan dolu olabilir; metin iki kez yazılmaz.
  await locator.fill('');
  await locator.pressSequentially(text, { delay: config.speed.typeDelay });
  await expect(locator).toHaveValue(text);
}

// Moodle'ın zengin metin düzenleyicisi (TinyMCE, iframe). Otomatik taslak geri gelebileceği için önce silinir.
export async function typeEditor(page, frame, text) {
  await ready(page);
  const body = page.frameLocator(frame).locator('body');
  await expect(body).toBeVisible();
  await highlight(page.locator(frame));
  await body.click();
  await body.press('ControlOrMeta+a');
  await body.press('Delete');
  await body.pressSequentially(text, { delay: config.speed.typeDelay });
  await expect(body).toHaveText(text);
}

// Doğrulanan öğeyi ekrana getirip vurgular.
export async function show(locator) {
  await expect(locator).toBeVisible();
  await highlight(locator);
}

let lines;
function readLine(prompt) {
  lines ??= createInterface({ input: process.stdin })[Symbol.asyncIterator]();
  process.stdout.write(prompt);
  return lines.next();
}

async function askRetry() {
  for (;;) {
    const { done, value } = await readLine('   R: adımı tekrar dene, Q: çık > ');
    const answer = done ? 'q' : value.trim().toLowerCase();
    if (answer === 'r' || answer === 'q') return answer === 'r';
  }
}

// Hatanın terminale sığan kısa nedeni: ilk satır ve varsa doğrulamanın beklenen/gelen değerleri.
function shortReason(message) {
  const [first, ...rest] = message.replace(/\u001b\[[0-9;]*m/g, '').split('\n');
  return [first, ...rest.filter(line => /^(Locator|Expected|Received|Error):/.test(line))].join(' | ');
}

// R ile yeniden denenen adımlar; geçse bile demo sonunda listelenir.
export const retried = [];

export function stepRunner(sides, outputDir, total) {
  let number = 0;
  return async (title, actions) => {
    number++;
    const label = `Adım ${number}/${total} · ${title}`;
    console.log(label);
    const names = Object.keys(sides);
    for (const side of Object.values(sides)) {
      side.label = label;
      await side.page.evaluate(text => window.__demoStep?.(text), label).catch(() => { });
    }
    // Tekrar denemede tarafın adımın başındaki sayfasına ve çerezlerine dönülür.
    const before = {};
    for (const name of names)
      before[name] = { url: sides[name].page.url(), cookies: await sides[name].context.cookies() };

    let pending = names;
    let retrying = false;
    while (pending.length) {
      // İki taraf birlikte başlar; ikisi de bitmeden sonraki adıma geçilmez.
      const results = await Promise.allSettled(pending.map(async name => {
        const { page, context } = sides[name];
        if (retrying) {
          await context.clearCookies();
          await context.addCookies(before[name].cookies);
          await page.goto(before[name].url);
        }
        await actions[name](page);
      }));
      for (const side of Object.values(sides))
        await side.page.screenshot({ path: path.join(outputDir, 'ekran', `${String(number).padStart(2, '0')}-${side.system.key}.png`) }).catch(() => { });
      const failed = results.flatMap((result, index) => result.status === 'rejected'
        ? [{ name: pending[index], message: String(result.reason?.message ?? result.reason) }] : []);
      if (!failed.length) break;
      const report = failed.map(f => `FARK [${sides[f.name].system.title}] ${label}\n${f.message}`).join('\n\n');
      // Sorulacak kimse yoksa (stdin terminal değil) hatayla çıkılır.
      if (!process.stdin.isTTY) throw new Error(report);
      const reasons = failed.map(f => `[${sides[f.name].system.title}] ${shortReason(f.message)}`);
      console.error(reasons.map(reason => `\nFARK ${reason}`).join(''));
      if (!await askRetry()) throw new Error(`Adım ${number} hatasından sonra çıkıldı.\n\n${report}`);
      retried.push(...reasons.map(reason => `${label} ${reason}`));
      pending = failed.map(f => f.name);
      retrying = true;
    }
    await sleep(config.speed.pause);
  };
}
