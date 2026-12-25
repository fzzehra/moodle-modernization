// node tests/e2e/demo/run.mjs [1 2 3 | hepsi] (depo kökünden; argümansız senaryo 1). Ayarlar: README.md ve demo.config.mjs.
import path from 'node:path';
import { hazirBekle } from './bekle.mjs';
import config from './demo.config.mjs';
import { dersAc, temizle, yeniGorunurluk } from './hazirlik.mjs';
import { closeSides, dortPencere, ikiPencere, mergeVideos, openSides, retried, stepRunner } from './lib.mjs';
import senaryo1 from './senaryo1.mjs';
import senaryo2 from './senaryo2.mjs';
import senaryo3 from './senaryo3.mjs';
import { requireReachable, warmup } from './warmup.mjs';

const pad = n => String(n).padStart(2, '0');
const now = new Date();
const stamp = `${now.getFullYear()}${pad(now.getMonth() + 1)}${pad(now.getDate())}-${pad(now.getHours())}${pad(now.getMinutes())}${pad(now.getSeconds())}`;
const outputDir = path.join(config.outputRoot, stamp);

// Enter'a basıldığı an; ilk pencereler açılınca geçen süre bir kez yazılır.
let startedByUser = 0;

// Bir sahne: aynı pencerelerde art arda oynayan senaryolar. "after" senaryonun ardından pencereler açıkken çalışır.
async function play(windows, parts, dir) {
  const sides = await openSides(dir, windows);
  if (startedByUser) console.log(`Pencereler Enter'dan ${((Date.now() - startedByUser) / 1000).toFixed(1)} sn sonra hazır.`);
  startedByUser = 0;
  const started = Date.now();
  try {
    const step = stepRunner(sides, dir, parts.reduce((total, part) => total + part.steps.length, 0));
    for (const { steps, after } of parts) {
      for (const { title, ...actions } of steps) await step(title, actions);
      await after?.();
    }
    console.log(`\nDemo tamamlandı: ${((Date.now() - started) / 1000).toFixed(1)} sn (hız: ${config.speedName}).`);
  } finally {
    if (retried.length) console.log(`\nYeniden denenen adımlar (ilk denemede hata verdi):\n- ${retried.join('\n- ')}\n`);
    retried.length = 0;
    const videos = await closeSides(sides, dir);
    if (videos.length) {
      const merged = mergeVideos(videos, dir);
      console.log(`Video: ${videos.map(video => `${video.file} (baştan kırpma ${video.trim.toFixed(1)} sn)`).join('\n       ')}`);
      console.log(merged ? `Yan yana: ${merged}` : 'Yan yana mp4 üretilmedi (ffmpeg PATH\'te yok ya da hata verdi).');
    } else console.log('Video kaydedilmedi (dört pencerede DEMO_VIDEO=1 ile açılır).');
    console.log(`Trace ve ekran görüntüleri: ${dir}`);
  }
}

// Numaralar birlikte verilebilir ("2 3"); her zaman küçükten büyüğe oynar, tek ısınma ve tek bekleme olur.
function parse(args) {
  if (!args.length) return [1];
  if (args.length === 1 && args[0] === 'hepsi') return [1, 2, 3];
  return args.every(arg => /^[123]$/.test(arg)) ? [...new Set(args.map(Number))].sort() : null;
}
const scenarios = parse(process.argv.slice(2));

// Hazırlık, ısınma ve bekleme bittikten sonraki gösterim.
async function show(course) {
  // Senaryo 1'in ders listesinde geçici ders görünmesin (eski tarafta ogrenci1 zaten kayıtlı değil).
  const hidden = scenarios.includes(1) && course;
  if (hidden) await yeniGorunurluk(course, false);

  const pair = [];
  if (scenarios.includes(1)) pair.push({ steps: senaryo1, after: hidden ? () => yeniGorunurluk(course, true) : undefined });
  if (scenarios.includes(2)) pair.push({ steps: senaryo2 });
  const both = pair.length && scenarios.includes(3);
  if (pair.length) await play(ikiPencere(), pair, both ? path.join(outputDir, '2pencere') : outputDir);
  if (scenarios.includes(3)) await play(dortPencere(), [{ steps: senaryo3 }], both ? path.join(outputDir, '4pencere') : outputDir);
}

try {
  if (!scenarios) throw new Error('Kullanım: node tests/e2e/demo/run.mjs [1 2 3 | hepsi]');
  await requireReachable();
  try {
    // Yarıda kalmış koşulardan kalan geçici dersler önce silinir.
    await temizle();
    // Senaryo 2 seçili değilse senaryo 3'ün teslimini hazırlık yapar; seçiliyse 2'nin teslimiyle devam eder.
    const course = scenarios.some(n => n > 1) ? await dersAc({ teslim: !scenarios.includes(2) && scenarios.includes(3) }) : null;
    await warmup(scenarios);
    if (await hazirBekle(scenarios)) {
      if (process.stdin.isTTY) startedByUser = Date.now();
      await show(course);
    } else console.log('\nDemo başlatılmadı; geçici ders siliniyor.');
  } finally {
    // Hata ve Q dahil her çıkışta silinir; temizlik hatası asıl hatayı ezmez.
    await temizle().catch(error => {
      console.error(`\n${error.message}`);
      process.exitCode = 1;
    });
  }
} catch (error) {
  console.error(`\n${error.message}`);
  process.exitCode = 1;
}
process.stdin.destroy();
