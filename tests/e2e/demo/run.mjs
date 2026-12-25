// Tek komut: node tests/e2e/demo/run.mjs (depo kökünden). Ayarlar: README.md ve demo.config.mjs.
import path from 'node:path';
import config from './demo.config.mjs';
import { closeSides, mergeVideos, openSides, retried, stepRunner } from './lib.mjs';
import steps from './senaryo1.mjs';
import { warmup } from './warmup.mjs';

const pad = n => String(n).padStart(2, '0');
const now = new Date();
const stamp = `${now.getFullYear()}${pad(now.getMonth() + 1)}${pad(now.getDate())}-${pad(now.getHours())}${pad(now.getMinutes())}${pad(now.getSeconds())}`;
const outputDir = path.join(config.outputRoot, stamp);

try {
  await warmup();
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
} catch (error) {
  console.error(`\n${error.message}`);
  process.exitCode = 1;
}
process.stdin.destroy();
