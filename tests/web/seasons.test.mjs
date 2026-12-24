// YZ destekli (Claude Code): js/seasons.js (mevsim seçimi, varsayılanlar, döngünün CPU davranışı, menü) ve effects.css.
import { test } from 'node:test';
import assert from 'node:assert/strict';
import { readFileSync } from 'node:fs';
import { compileScript } from './_load.mjs';

const web = new URL('../../src/Moodle.Web/wwwroot/', import.meta.url);
const script = readFileSync(new URL('js/seasons.js', web), 'utf8');

const css = readFileSync(new URL('effects.css', web), 'utf8');
const theme = readFileSync(new URL('theme.css', web), 'utf8');
const razor = readFileSync(new URL('../Layout/EffectsMenu.razor', web), 'utf8');

function run({ date = '2026-07-10T12:00:00', store = {}, reduced = false, coarse = false, hidden = false, textRect = null, webdriver, optIn = false } = {}) {
  const handlers = {}, attrs = {}, frames = [], canvases = [], win = {};
  let now = 0, mediaHandlers = [];
  const drawn = { arc: 0 };
  const context = new Proxy({}, { get: (_, n) => () => { if (n === 'arc' || n === 'ellipse') drawn.arc++; }, set: () => true });
  const toggle = { attrs: { 'aria-pressed': 'true' }, getAttribute(n) { return this.attrs[n]; }, setAttribute(n, v) { this.attrs[n] = v; } };
  const select = { value: 'auto' };
  const details = { open: false, removeAttribute(n) { if (n === 'open') this.open = false; }, contains: () => false,
    querySelector: () => ({ focus() { details.focused = true; } }), querySelectorAll: () => [] };
  const document = {
    hidden, readyState: 'complete',
    documentElement: { getAttribute: n => attrs[n] ?? null, setAttribute: (n, v) => { attrs[n] = v; }, removeAttribute: n => { delete attrs[n]; } },
    body: { appendChild: c => { c.isConnected = true; canvases.push(c); } },
    createElement: () => ({ setAttribute() {}, getContext: () => context, width: 0, height: 0, isConnected: false }),
    querySelector: s => s === '[data-season-toggle]' ? toggle : s === '[data-season-select]' ? select : s === 'details.app-effects' ? details : null,
    querySelectorAll: () => textRect ? [{ firstChild: { nodeType: 3, nodeValue: 'x', }, }] : [],
    createRange: () => ({ selectNodeContents() {}, getBoundingClientRect: () => textRect }),
    addEventListener: (t, h) => { handlers[t] = h; },
  };
  if (optIn) store['moodle-fx-automation'] = 'on';
  Object.assign(win, {
    navigator: webdriver === undefined ? undefined : { webdriver },
    matchMedia: q => ({ matches: q.includes('reduced') ? reduced : coarse, addEventListener: (_, h) => mediaHandlers.push(h) }),
    requestAnimationFrame: cb => frames.push(cb), performance: { now: () => now },
    getComputedStyle: () => ({ getPropertyValue: () => '#abcdef' }), innerWidth: 800, innerHeight: 600,
    addEventListener: (t, h) => { win[`on_${t}`] = h; },
  });
  const localStorage = { getItem: k => store[k] ?? null, setItem: (k, v) => { store[k] = v; } };
  class MutationObserver { constructor() {} observe() {} }
  const RealDate = Date;
  class FakeDate extends RealDate { constructor(...a) { super(...(a.length ? a : [date])); } }
  compileScript('js/seasons.js', ['window', 'document', 'localStorage', 'MutationObserver', 'Date'])(win, document, localStorage, MutationObserver, FakeDate);
  return { drawn, attrs, store, frames, canvases, handlers, toggle, select, details, win, advance: ms => { now += ms; },
    step() { const f = frames.shift(); if (f) f(now); }, media: () => mediaHandlers };
}

test('months map to seasons: Dec–Feb winter, Mar–May spring, Jun–Aug summer, Sep–Nov autumn', () => {
  const expected = ['winter', 'winter', 'spring', 'spring', 'spring', 'summer', 'summer', 'summer', 'autumn', 'autumn', 'autumn', 'winter'];
  expected.forEach((season, month) => {
    const m = String(month + 1).padStart(2, '0');
    assert.equal(run({ date: `2026-${m}-15T12:00:00` }).attrs['data-season'], season, `month ${m}`);
  });
});

test('the saved season wins over the date and the choice is stored', () => {
  assert.equal(run({ store: { 'moodle-season': 'autumn' } }).attrs['data-season'], 'autumn');
  const page = run();
  page.select.value = 'winter';
  page.handlers.change({ target: { closest: () => page.select } });
  assert.equal(page.store['moodle-season'], 'winter');
  assert.equal(page.attrs['data-season'], 'winter');
});

test('touch devices default to off; a saved on choice keeps it on; off removes the attribute and decorations', () => {
  assert.equal(run({ coarse: true }).attrs['data-season'], undefined);
  assert.equal(run({ coarse: true, store: { 'moodle-season-fx': 'on' } }).attrs['data-season'], 'summer');
  const page = run({ store: { 'moodle-season-fx': 'off' } });
  assert.equal(page.attrs['data-season'], undefined);
  assert.equal(page.frames.length, 0);
});

test('the toggle flips the effect, saves it and updates aria-pressed', () => {
  const page = run();
  page.handlers.click({ target: { closest: s => s === '[data-season-toggle]' } });
  assert.equal(page.store['moodle-season-fx'], 'off');
  assert.equal(page.toggle.attrs['aria-pressed'], 'false');
  assert.equal(page.attrs['data-season'], undefined);
  page.handlers.click({ target: { closest: s => s === '[data-season-toggle]' } });
  assert.equal(page.store['moodle-season-fx'], 'on');
  assert.equal(page.attrs['data-season'], 'summer');
});

test('the loop only runs while on, visible, motion is allowed and the user was recently active', () => {
  const idle = run({ reduced: true });
  assert.equal(idle.attrs['data-season'], 'summer', 'static art stays under reduced motion');
  idle.win.on_resize?.();
  assert.equal(idle.frames.length, 0, 'reduced motion: no frames');
  assert.equal(run({ hidden: true }).frames.length, 0, 'hidden tab: no frames');

  const page = run();
  page.handlers.pointermove();
  assert.equal(page.frames.length, 1);
  page.handlers.pointermove();
  assert.equal(page.frames.length, 1, 'no double loop');
  page.advance(100); page.step();
  assert.equal(page.canvases.length, 1);
  assert.equal(page.frames.length, 1, 'keeps going while active');
  page.advance(31000); page.step();
  assert.equal(page.frames.length, 0, 'stops after 30 s without activity');
  page.handlers.pointermove();
  assert.equal(page.frames.length, 1, 'restarts on activity');
});

test('Escape closes the menu and returns focus to the summary', () => {
  const page = run();
  page.details.open = true;
  page.handlers.keydown({ key: 'Escape', target: {} });
  assert.equal(page.details.open, false);
  assert.equal(page.details.focused, true);
});

test('the menu markup keeps the old selectors and the season controls', () => {
  for (const needle of ['data-theme-toggle', 'data-trail-toggle', 'data-season-toggle', 'data-season-select', 'role="group"', 'aria-label="Effects menu"'])
    assert.ok(razor.includes(needle), needle);
  for (const v of ['auto', 'winter', 'spring', 'summer', 'autumn']) assert.ok(razor.includes(`value="${v}"`), v);
});

test('the canvas stays behind the content, never blocks clicks and uses theme colours only', () => {
  assert.match(css, /canvas\.app-season\s*\{[^}]*pointer-events:\s*none/);
  assert.match(css, /canvas\.app-season\s*\{[^}]*z-index:\s*-1/);
  assert.match(css, /\.app-season-art\s*\{[^}]*pointer-events:\s*none/);
  assert.doesNotMatch(css, /#[0-9a-fA-F]{3,8}\b|rgba?\(/);
  assert.doesNotMatch(css, /transition|animation/);
});

test('season colours exist in both themes with the same names', () => {
  const names = block => new Set([...block.matchAll(/--season-[a-z-]+/g)].map(m => m[0]));
  const light = theme.slice(theme.indexOf(':root {'), theme.indexOf('[data-theme="dark"]'));
  const dark = theme.slice(theme.indexOf('[data-theme="dark"]'));
  const l = names(light), d = names(dark);
  assert.ok(l.size >= 10);
  assert.deepEqual([...l].sort(), [...d].filter(n => l.has(n)).sort());
});

test('script only uses transform-free canvas drawing and the trail row hides when the trail cannot run', () => {
  const motion = readFileSync(new URL('motion.css', web), 'utf8');
  assert.match(motion, /\.app-fx-trail[^{]*\{\s*display:\s*none/);
  assert.match(motion, /\.app-fx-row\.app-fx-trail\s*\{\s*display:\s*flex/);
  assert.doesNotMatch(css, /\.app-fx-trail\s*\{/);
  assert.ok(script.includes('__moodleSeasons'));
  assert.ok(script.includes("passive: true"));
});

test('particles are not drawn over text rectangles, so text contrast is unaffected', () => {
  const frame = options => { const page = run({ date: '2026-01-15T12:00:00', ...options }); page.handlers.pointermove(); page.advance(100); page.step(); return page.drawn.arc; };
  assert.ok(frame({}) > 0, 'drawn without text');
  assert.equal(frame({ textRect: { left: -50, top: -50, right: 900, bottom: 700, width: 950, height: 750 } }), 0, 'skipped over text');
});

test('automation: season effects are off by default under webdriver, on when opted in, and unchanged for real users', () => {
  assert.equal(run({ webdriver: true }).attrs['data-season'], undefined);
  assert.equal(run({ webdriver: true }).frames.length, 0);
  assert.equal(run({ webdriver: true, optIn: true }).attrs['data-season'], 'summer');
  assert.equal(run({ webdriver: false }).attrs['data-season'], 'summer');
  assert.equal(run().attrs['data-season'], 'summer');
  // gerçek kullanıcının kendi kapatması her zaman geçerlidir
  assert.equal(run({ webdriver: true, optIn: true, store: { 'moodle-season-fx': 'off' } }).attrs['data-season'], undefined);
});

test('performance: the canvas is half resolution and a frame is drawn at most every 66 ms (15 fps)', () => {
  const page = run();
  page.advance(100); page.step();
  assert.equal(page.canvases[0].width, 400);
  assert.equal(page.canvases[0].height, 300);
  const before = page.drawn.arc;
  page.advance(20); page.step(); // 20 ms later: skipped
  assert.equal(page.drawn.arc, before);
  page.advance(60); page.step(); // 80 ms after the last drawn frame
  assert.ok(page.drawn.arc > before);
});
