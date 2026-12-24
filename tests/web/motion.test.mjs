// YZ destekli (Claude Code): js/motion.js (sim izi, düğmesi, sayaç) ve motion.css'in "hareketi azalt" koruması.
import { test } from 'node:test';
import assert from 'node:assert/strict';
import { readFileSync } from 'node:fs';
import { compileScript } from './_load.mjs';

const web = new URL('../../src/Moodle.Web/wwwroot/', import.meta.url);
const script = readFileSync(new URL('js/motion.js', web), 'utf8');
const css = readFileSync(new URL('motion.css', web), 'utf8');

function run({ saved, reduced = false, fine = true, numbers = [], webdriver, optIn = false } = {}) {
  const store = saved ? { 'moodle-trail': saved } : {};
  if (optIn) store['moodle-fx-automation'] = 'on';
  const handlers = {};
  const frames = [];
  const canvases = [];
  let now = 0;
  const context = new Proxy({}, { get: () => () => {}, set: () => true });
  const pressed = { 'aria-pressed': 'true' };
  const button = { getAttribute: n => pressed[n], setAttribute: (n, v) => { pressed[n] = v; } };
  const stats = numbers.map(text => ({ firstChild: { nodeType: 3, nodeValue: text } }));
  let mutated;
  const document = {
    documentElement: {},
    body: { appendChild: canvas => { canvas.isConnected = true; canvases.push(canvas); } },
    createElement: () => ({ setAttribute() {}, getContext: () => context, width: 0, height: 0, isConnected: false }),
    querySelector: () => button,
    querySelectorAll: () => stats,
    addEventListener: (type, handler) => { handlers[type] = handler; },
  };
  const window = {
    navigator: webdriver === undefined ? undefined : { webdriver },
    matchMedia: query => ({ matches: query.includes('reduced') ? reduced : fine, addEventListener() {} }),
    requestAnimationFrame: callback => frames.push(callback),
    getComputedStyle: () => ({ getPropertyValue: () => '#0a4174' }),
    performance: { now: () => now },
    devicePixelRatio: 1, innerWidth: 800, innerHeight: 600,
  };
  const localStorage = { getItem: k => store[k] ?? null, setItem: (k, v) => { store[k] = v; } };
  class MutationObserver { constructor(callback) { mutated = callback; } observe() {} }
  compileScript('js/motion.js', ['window', 'document', 'localStorage', 'MutationObserver'])(window, document, localStorage, MutationObserver);
  return {
    store, frames, canvases, stats, pressed,
    move: (pointerType = 'mouse') => handlers.pointermove({ pointerType, clientX: 10, clientY: 10 }),
    toggle: () => handlers.click({ target: { closest: () => true } }),
    frame: time => { now = time; frames.splice(0).forEach(callback => callback(time)); },
    mutate: () => mutated(),
  };
}

test('the trail is on by default and the loop stops when the particles expire', () => {
  const page = run();
  page.move();
  assert.equal(page.canvases.length, 1);
  assert.equal(page.frames.length, 1);
  page.frame(300);
  assert.equal(page.frames.length, 1);
  page.frame(700);
  assert.equal(page.frames.length, 0);
});

test('many moves schedule a single frame loop', () => {
  const page = run();
  for (let i = 0; i < 200; i++) page.move();
  assert.equal(page.frames.length, 1);
  assert.equal(page.canvases.length, 1);
});

test('a canvas removed by enhanced navigation is put back while the loop is still running', () => {
  const page = run();
  page.move();
  const canvas = page.canvases[0];
  canvas.isConnected = false;
  page.mutate();
  assert.equal(canvas.isConnected, true);
  assert.equal(page.canvases[1], canvas);
  page.move();
  assert.equal(page.frames.length, 1);
});

test('the toggle turns the trail off, saves the choice and survives a server re-render', () => {
  const page = run();
  page.toggle();
  assert.equal(page.store['moodle-trail'], 'off');
  assert.equal(page.pressed['aria-pressed'], 'false');
  page.move();
  assert.equal(page.frames.length, 0);
  page.pressed['aria-pressed'] = 'true';
  page.mutate();
  assert.equal(page.pressed['aria-pressed'], 'false');
});

test('a saved off choice is used', () => {
  const page = run({ saved: 'off' });
  page.move();
  assert.equal(page.canvases.length, 0);
  assert.equal(page.pressed['aria-pressed'], 'false');
});

test('no trail for reduced motion, coarse pointers or touch', () => {
  for (const page of [run({ reduced: true }), run({ fine: false })]) {
    page.move();
    assert.equal(page.canvases.length, 0);
  }
  const page = run();
  page.move('touch');
  assert.equal(page.canvases.length, 0);
});

test('a counter runs once and ends on the original text', () => {
  const page = run({ numbers: [' 12 '] });
  const node = page.stats[0].firstChild;
  assert.equal(node.nodeValue, '0');
  page.frame(300);
  assert.equal(node.nodeValue, '6');
  page.frame(900);
  assert.equal(node.nodeValue, ' 12 ');
  page.mutate();
  assert.equal(node.nodeValue, ' 12 ');
  assert.equal(page.frames.length, 0);
});

test('a counter gives up when the server updates the number', () => {
  const page = run({ numbers: ['12'] });
  const node = page.stats[0].firstChild;
  node.nodeValue = '13';
  page.frame(900);
  assert.equal(node.nodeValue, '13');
  assert.equal(page.frames.length, 0);
});

test('reduced motion leaves numbers alone', () => {
  assert.equal(run({ reduced: true, numbers: ['12'] }).stats[0].firstChild.nodeValue, '12');
});

test('every animation is inside a no-preference media query', () => {
  let rest = css.replace(/\/\*[\s\S]*?\*\//g, '');
  for (let start; (start = rest.indexOf('@media (prefers-reduced-motion:no-preference)')) >= 0;) {
    let depth = 0, end = rest.indexOf('{', start);
    do { depth += rest[end] === '{' ? 1 : rest[end] === '}' ? -1 : 0; end++; } while (depth > 0);
    rest = rest.slice(0, start) + rest.slice(end);
  }
  assert.doesNotMatch(rest, /animation(-[a-z]+)?\s*:/);
});

test('light theme enlarges the purple orb (about 1.9x); the dark theme keeps the original size', () => {
  const base = /\.app-bg-orbit-b\s*\{[^}]*--orb-size:\s*(\d+)vmax/.exec(css);
  const light = /:root:not\(\[data-theme="dark"\]\)\s+\.app-bg-orbit-b\s*\{[^}]*--orb-size:\s*(\d+)vmax/.exec(css);
  assert.ok(base && light, 'both rules exist');
  assert.equal(Number(base[1]), 40);
  assert.ok(Number(light[1]) / Number(base[1]) >= 1.5 && Number(light[1]) / Number(base[1]) <= 2, 'between 1.5x and 2x');
  assert.doesNotMatch(css, /\[data-theme="dark"\]\s+\.app-bg-orbit-b/);
  // Büyütme hareketi azalt tercihinde de çalışan blok içindedir: orb'lar orada zaten gizlidir.
  assert.ok(css.indexOf(light[0]) > css.indexOf('@media (prefers-reduced-motion:no-preference)'));
});

test('automation: no sparkle trail or count-up under webdriver unless opted in; real users keep both', () => {
  const auto = run({ webdriver: true, numbers: ['5'] });
  auto.move();
  assert.equal(auto.canvases.length, 0);
  assert.equal(auto.stats[0].firstChild.nodeValue, '5', 'count-up does not rewrite the number');
  const opted = run({ webdriver: true, optIn: true });
  opted.move();
  assert.equal(opted.canvases.length, 1);
  const real = run({ webdriver: false });
  real.move();
  assert.equal(real.canvases.length, 1);
});
