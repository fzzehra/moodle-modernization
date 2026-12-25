// node tests/e2e/demo/run.mjs [1|2|hepsi] (depo kökünden; argümansız senaryo 1). Ayarlar: README.md ve demo.config.mjs.
import path from 'node:path';
import config from './demo.config.mjs';
import { dersAc, temizle } from './hazirlik.mjs';
import { closeSides, mergeVideos, openSides, retried, stepRunner } from './lib.mjs';
import senaryo1 from './senaryo1.mjs';
import senaryo2 from './senaryo2.mjs';
import { requireReachable, warmup } from './warmup.mjs';

const pad = n => String(n).padStart(2, '0');
const now = new Date();
const stamp = `${now.getFullYear()}${pad(now.getMonth() + 1)}${pad(now.getDate())}-${pad(now.getHours())}${pad(now.getMinutes())}${pad(now.getSeconds())}`;
const outputDir = path.join(config.outputRoot, stamp);

async function play(steps) {
  const sides = await openSides(outputDir);
  const started = Date.now();
  try {
    const step = stepRunner(sides, outputDir, steps.length);
    for (const { title, ...actions } of steps) await step(title, actions);
    console.log(`\nDemo tamamlandı: ${((Date.now() - started) / 1000).toFixed(1)} sn (hız: ${config.speedName}).`);
  } finally {
    if (retried.length) console.log(`\nYeniden denenen adımlar (ilk denemede hata verdi):\n- ${retried.join('\n- ')}\n`);
    const videos = await closeSides(sides, outputDir);
    const merged = mergeVideos(videos, outputDir);
    console.log(`Video: ${videos.map(video => `${video.file} (baştan kırpma ${video.trim.toFixed(1)} sn)`).join('\n       ')}`);
    console.log(merged ? `Yan yana: ${merged}` : 'Yan yana mp4 üretilmedi (ffmpeg PATH\'te yok ya da hata verdi).');
    console.log(`Trace ve ekran görüntüleri: ${outputDir}`);
  }
}

const choices = { 1: [1], 2: [2], hepsi: [1, 2] };
const scenarios = choices[process.argv[2] ?? '1'];
const steps = { 1: senaryo1, 2: senaryo2 };

try {
  if (!scenarios) throw new Error('Kullanım: node tests/e2e/demo/run.mjs [1|2|hepsi]');
  await requireReachable();
  try {
    // Yarıda kalmış koşulardan kalan geçici dersler önce silinir.
    await temizle();
    if (scenarios.includes(2)) await dersAc();
    await warmup(scenarios);
    await play(scenarios.flatMap(n => steps[n]));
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
