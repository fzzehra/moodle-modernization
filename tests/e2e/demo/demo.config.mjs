// Yan yana demonun ayarları. playwright.config.mjs'den bağımsızdır; CI bu klasörü çalıştırmaz.
import { fileURLToPath } from 'node:url';

const speeds = {
  yavas: { typeDelay: 140, highlight: 900, pause: 3000 },
  normal: { typeDelay: 80, highlight: 550, pause: 1500 },
  hizli: { typeDelay: 25, highlight: 200, pause: 400 },
};

// "yavaş" ve "hızlı" Türkçe harflerle de yazılabilir.
const speedName = (process.env.DEMO_SPEED || 'normal').toLocaleLowerCase('tr-TR').replaceAll('ı', 'i').replaceAll('ş', 's');
if (!speeds[speedName]) throw new Error(`DEMO_SPEED yavaş, normal ya da hızlı olmalı (verilen: ${process.env.DEMO_SPEED}).`);

const screen = /^(\d+)x(\d+)$/.exec(process.env.DEMO_SCREEN || '1920x1080');
if (!screen) throw new Error(`DEMO_SCREEN GENİŞLİKxYÜKSEKLİK olmalı, ör. 1920x1080 (verilen: ${process.env.DEMO_SCREEN}).`);

export default {
  screen: { width: Number(screen[1]), height: Number(screen[2]) },
  speed: speeds[speedName],
  speedName,
  // Dört pencereli sahne (senaryo 3): yakınlık ve görev çubuğu payı (ekran pikseli).
  quadZoom: Number(process.env.DEMO_ZOOM ?? 0.75),
  taskbar: 60,
  quadVideo: process.env.DEMO_VIDEO === '1',
  expectTimeout: 20_000,
  warmupTimeout: 180_000,
  navigationTimeout: 120_000,
  outputRoot: fileURLToPath(new URL('../../../coverage/demo/', import.meta.url)),
  systems: {
    old: { key: 'eski', title: 'Eski: Moodle 5.3.1 · PHP', url: process.env.DEMO_OLD_URL || 'http://localhost:8000', login: '/login/index.php' },
    new: { key: 'yeni', title: 'Yeni: .NET 10 · Blazor', url: process.env.DEMO_NEW_URL || 'http://localhost:8080', login: '/login' },
  },
};
