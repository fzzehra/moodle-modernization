// YZ destekli (Claude Code): js/mascot.js (başarı tepkileri, konfeti, örtmeme, menü tercihi) ve mascot.css.
import { test } from 'node:test';
import assert from 'node:assert/strict';
import { readFileSync } from 'node:fs';
import { compileScript } from './_load.mjs';

const web = new URL('../../src/Moodle.Web/wwwroot/', import.meta.url);
const script = readFileSync(new URL('js/mascot.js', web), 'utf8');
const css = readFileSync(new URL('mascot.css', web), 'utf8');
const razor = readFileSync(new URL('../Layout/Mascot.razor', web), 'utf8');
const menu = readFileSync(new URL('../Layout/EffectsMenu.razor', web), 'utf8');

function notice(text) { return { textContent: text }; }

function run({ store = {}, reduced = false, loading = false, nav = 'navigate', notices = [], interactive = [], focus = false, webdriver, optIn = false } = {}) {
  const handlers = {}, attrs = {}, timers = [], frames = [], observers = [], created = [];
  const classes = new Set();
  const owl = {
    classList: { add: c => classes.add(c), remove: c => classes.delete(c), contains: c => classes.has(c), toggle: (c, on) => { if (on) classes.add(c); else classes.delete(c); } },
    getBoundingClientRect: () => ({ left: 700, top: 500, right: 772, bottom: 572, width: 72, height: 72 }),
    contains: n => n === owl,
  };
  const toggle = { attrs: { 'aria-pressed': 'true' }, getAttribute(n) { return this.attrs[n]; }, setAttribute(n, v) { this.attrs[n] = v; } };
  const context = new Proxy({}, { get: () => () => {}, set: () => true });
  const document = {
    readyState: loading ? 'loading' : 'complete', hidden: false, activeElement: null,
    documentElement: { getAttribute: n => attrs[n] ?? null, setAttribute: (n, v) => { attrs[n] = v; }, removeAttribute: n => { delete attrs[n]; } },
    body: { appendChild: c => { c.parentNode = document.body; } },
    createElement: () => { const c = { setAttribute() {}, getContext: () => context, width: 0, height: 0, parentNode: null }; created.push(c); return c; },
    querySelector: s => s === '.app-mascot' ? owl : s === '[data-mascot-toggle]' ? toggle : null,
    querySelectorAll: s => s.startsWith('p.crs-notice') ? notices : s.startsWith('main a') ? interactive : [],
    elementsFromPoint: () => [],
    addEventListener: (t, h) => { handlers[t] = h; },
  };
  document.body.removeChild = c => { c.parentNode = null; };
  if (focus) document.activeElement = owl;
  if (optIn) store['moodle-fx-automation'] = 'on';
  const win = {
    navigator: webdriver === undefined ? undefined : { webdriver },
    matchMedia: () => ({ matches: reduced }),
    setTimeout: (fn, ms) => { timers.push({ fn, ms }); return timers.length; }, clearTimeout: id => { if (timers[id - 1]) timers[id - 1].fn = null; },
    requestAnimationFrame: cb => frames.push(cb), cancelAnimationFrame: id => { if (frames[id - 1]) frames[id - 1] = null; },
    performance: { getEntriesByType: () => nav ? [{ type: nav }] : [] }, getComputedStyle: () => ({ getPropertyValue: () => '#123456' }),
    innerWidth: 1000, innerHeight: 700, addEventListener: (type, h) => { win[`on_${type}`] = h; },
  };
  const localStorage = { getItem: k => store[k] ?? null, setItem: (k, v) => { store[k] = v; } };
  class MutationObserver { constructor(cb) { observers.push(cb); } observe() {} }
  compileScript('js/mascot.js', ['window', 'document', 'localStorage', 'MutationObserver'])(win, document, localStorage, MutationObserver);
  const page = {
    win, owl, classes, attrs, store, toggle, created, notices, handlers, frames,
    start: () => handlers.DOMContentLoaded?.(),
    reaction: () => ['wave', 'jump', 'thumb', 'cheer'].filter(n => classes.has('is-' + n)),
    mutate() { observers.at(-1)([{ type: 'childList', addedNodes: [{}], removedNodes: [] }]); page.flush(); },
    flush() { const list = frames.splice(0); list.forEach(f => f && f(0)); },
    runTimers() { const list = timers.splice(0); list.forEach(t => t.fn && t.fn()); },
    frame(now) { const f = frames.shift(); if (f) f(now); },
    click: closest => handlers.click({ target: { closest } }),
  };
  return page;
}

test('success notices trigger the matching reaction on a fresh navigation (static SSR post result)', () => {
  const cases = [['Submission sent.', 'jump'], ['Grade saved and transferred to the gradebook.', 'thumb'],
    ['Grade saved. The gradebook is unchanged: it shows the grade of a newer attempt by the student.', 'thumb'], ['Request approved; Ada Lovelace has been enrolled in the course.', 'cheer']];
  for (const [text, reaction] of cases) assert.deepEqual(run({ notices: [notice(text)] }).reaction(), [reaction], text);
  // belge hâlâ yüklenirken script başlar: tarama DOMContentLoaded'da yapılır
  const loading = run({ loading: true, notices: [notice('Submission sent.')] });
  assert.deepEqual(loading.reaction(), []);
  loading.start();
  assert.deepEqual(loading.reaction(), ['jump']);
});

test('other messages and errors never trigger a reaction', () => {
  for (const text of ['Submission saved.', 'Request rejected (Ada).', 'Tick the submit confirmation.', 'Loading requests…'])
    assert.deepEqual(run({ notices: [notice(text)] }).reaction(), [], text);
});

test('a reload or back/forward navigation shows the old message without reacting, and without navigation data nothing reacts', () => {
  for (const nav of ['reload', 'back_forward', '']) {
    const page = run({ nav, notices: [notice('Submission sent.')] });
    assert.deepEqual(page.reaction(), [], nav);
    assert.equal(page.created.length, 0, 'no confetti');
  }
});

test('the same element with the same text reacts once; a changed text or a new element reacts again', () => {
  const first = notice('Grade saved and transferred to the gradebook.');
  const page = run({ nav: 'reload', notices: [first] });
  page.mutate();
  assert.deepEqual(page.reaction(), [], 'old message from the first scan');
  first.textContent = 'Request approved; Ada has been enrolled in the course.';
  page.mutate();
  assert.deepEqual(page.reaction(), ['cheer']);
  page.runTimers();
  page.mutate();
  assert.deepEqual(page.reaction(), [], 'unchanged');
  page.notices.push(notice('Grade saved and transferred to the gradebook.'));
  page.mutate();
  assert.deepEqual(page.reaction(), ['thumb'], 'new element');
});

test('reduced motion and the off preference disable reactions and confetti', () => {
  assert.deepEqual(run({ reduced: true, notices: [notice('Submission sent.')] }).reaction(), []);
  const off = run({ store: { 'moodle-mascot': 'off' }, notices: [notice('Submission sent.')] });
  assert.deepEqual(off.reaction(), []);
  assert.equal(off.attrs['data-mascot'], 'off');
  assert.equal(off.created.length, 0);
});

test('clicking the owl waves; the menu toggle saves the choice and updates the attribute and aria-pressed', () => {
  const page = run();
  page.click(s => s === '[data-mascot]');
  assert.deepEqual(page.reaction(), ['wave']);
  page.click(s => s === '[data-mascot-toggle]');
  assert.equal(page.store['moodle-mascot'], 'off');
  assert.equal(page.attrs['data-mascot'], 'off');
  assert.equal(page.toggle.attrs['aria-pressed'], 'false');
  page.click(s => s === '[data-mascot-toggle]');
  assert.equal(page.store['moodle-mascot'], 'on');
  assert.equal(page.attrs['data-mascot'], undefined);
  assert.equal(page.toggle.attrs['aria-pressed'], 'true');
});

test('confetti uses one canvas, restarts on a second burst, ends after 1.5 s and removes itself', () => {
  const page = run({ notices: [notice('Submission sent.')] });
  assert.equal(page.created.length, 1);
  const canvas = page.created[0];
  assert.equal(canvas.parentNode !== null, true);
  page.frame(1000); page.frame(1200);
  page.click(s => s === '[data-mascot]');
  page.notices.push(notice('Submission sent.'));
  page.mutate(); // ikinci jump: aynı canvas yeniden kullanılır
  assert.equal(page.created.length, 1, 'single canvas');
  page.frame(5000); page.frame(5100);
  assert.equal(canvas.parentNode !== null, true, 'still running at 100 ms');
  page.frame(6700);
  assert.equal(canvas.parentNode, null, 'removed after 1.5 s');
  assert.equal(page.frames.filter(Boolean).length, 0, 'no more frames');
});

test('the owl turns half transparent (never hidden) over content and returns after two clear readings', () => {
  const covered = { getBoundingClientRect: () => ({ left: 710, top: 510, right: 760, bottom: 540, width: 50, height: 30 }) };
  const page = run({ interactive: [covered] });
  page.runTimers();
  assert.equal(page.classes.has('is-over'), true);
  assert.equal(page.classes.has('is-away'), false);
  covered.getBoundingClientRect = () => ({ left: 0, top: 0, right: 10, bottom: 10, width: 10, height: 10 });
  page.mutate(); // kaydırma/DOM değişimi yeniden okumayı başlatır
  page.runTimers(); // ilk temiz okuma
  assert.equal(page.classes.has('is-over'), true, 'hysteresis');
  page.runTimers(); // ikinci temiz okuma
  assert.equal(page.classes.has('is-over'), false);
});

test('while half transparent the owl becomes fully visible when the pointer is over it, and not otherwise', () => {
  const covered = { getBoundingClientRect: () => ({ left: 710, top: 510, right: 760, bottom: 540, width: 50, height: 30 }) };
  const page = run({ interactive: [covered] });
  assert.equal(page.handlers.pointermove === undefined, false);
  page.handlers.pointermove({ clientX: 720, clientY: 520 });
  assert.equal(page.classes.has('is-peek'), false, 'no peek before the owl is half transparent');
  page.runTimers();
  page.handlers.pointermove({ clientX: 720, clientY: 520 });
  assert.equal(page.classes.has('is-peek'), true);
  page.handlers.pointermove({ clientX: 100, clientY: 100 });
  assert.equal(page.classes.has('is-peek'), false);
});

test('peek is cleared when the pointer leaves the window, and a resize triggers a fresh reading', () => {
  const covered = { getBoundingClientRect: () => ({ left: 710, top: 510, right: 760, bottom: 540, width: 50, height: 30 }) };
  const page = run({ interactive: [covered] });
  page.runTimers();
  page.handlers.pointermove({ clientX: 720, clientY: 520 });
  assert.equal(page.classes.has('is-peek'), true);
  page.handlers.pointerout({ relatedTarget: null });
  assert.equal(page.classes.has('is-peek'), false);
  assert.equal(typeof page.win.on_resize, 'function');
  covered.getBoundingClientRect = () => ({ left: 0, top: 0, right: 10, bottom: 10, width: 10, height: 10 });
  page.win.on_resize();
  page.runTimers(); page.runTimers();
  assert.equal(page.classes.has('is-over'), false, 'reading refreshed after resize');
});

test('reactions still run while the owl is over content (every page shows them)', () => {
  const covered = { getBoundingClientRect: () => ({ left: 710, top: 510, right: 760, bottom: 540, width: 50, height: 30 }) };
  const page = run({ interactive: [covered], notices: [notice('Grade saved and transferred to the gradebook.')] });
  assert.deepEqual(page.reaction(), ['thumb'], 'the reaction starts on any page');
  page.runTimers(); // örtme okuması (ve tepkinin sonu)
  assert.equal(page.classes.has('is-over'), true, 'over content: half transparent, not hidden');
  assert.equal(page.classes.has('is-away'), false);
});

test('the owl is a labelled real button with a decorative SVG, and the menu has the toggle', () => {
  assert.match(razor, /<button type="button" class="app-mascot" data-mascot aria-label="Bilge the owl/);
  assert.match(razor, /<svg class="mc"[^>]*aria-hidden="true" focusable="false"/);
  assert.match(menu, /data-mascot-toggle aria-pressed="true"/);
  assert.ok(script.includes('__moodleMascot'));
});

test('css: theme colours only, no animation under reduced motion, hidden on narrow screens and print, confetti never blocks clicks', () => {
  assert.doesNotMatch(css, /#[0-9a-fA-F]{3,8}\b|rgba?\(/);
  assert.match(css, /\.app-mascot\.is-over\s*\{\s*opacity:\s*\.35;\s*pointer-events:\s*none/);
  assert.doesNotMatch(css, /visibility\s*:\s*hidden|is-away/);
  for (const state of ['is-peek', 'focus-visible', 'is-wave', 'is-jump', 'is-thumb', 'is-cheer']) assert.ok(css.includes(state), state);
  assert.match(css, /canvas\.app-confetti\s*\{[^}]*pointer-events:\s*none/);
  assert.match(css, /@media \(max-width:900px\)\s*\{\s*\.app-mascot\s*\{\s*display:none/);
  assert.match(css, /@media print/);
  const outside = css.replace(/@media \(prefers-reduced-motion:no-preference\)\s*\{[\s\S]*?\n\}\n/, '');
  assert.doesNotMatch(outside.replace(/@keyframes[^{]+\{[\s\S]*?\}\s*\}/g, ''), /animation\s*:/);
  const keyframes = [...css.matchAll(/@keyframes[^{]+\{([\s\S]*?)\n(?=@|$)/g)].map(m => m[1]).join('');
  assert.doesNotMatch(keyframes, /\b(top|left|right|bottom|width|height|margin)\s*:/);
});

test('automation: the mascot is off under webdriver (no reactions, hidden), on when opted in, unchanged for real users', () => {
  const auto = run({ webdriver: true, notices: [notice('Submission sent.')] });
  assert.deepEqual(auto.reaction(), []);
  assert.equal(auto.attrs['data-mascot'], 'off');
  auto.click(s => s === '[data-mascot-toggle]');
  assert.equal(auto.attrs['data-mascot'], 'off', 'the menu toggle does not switch it on during automation');
  assert.equal(auto.store['moodle-mascot'], undefined);
  assert.deepEqual(run({ webdriver: true, optIn: true, notices: [notice('Submission sent.')] }).reaction(), ['jump']);
  assert.deepEqual(run({ webdriver: false, notices: [notice('Submission sent.')] }).reaction(), ['jump']);
  assert.equal(run({ webdriver: true, optIn: true, store: { 'moodle-mascot': 'off' } }).attrs['data-mascot'], 'off', 'user choice still wins');
});

test('css: the owl outline, pupils and eye whites use the mascot ink/paper tokens; dark ink is #121116, light values are unchanged', () => {
  const theme = readFileSync(new URL('../../src/Moodle.Web/wwwroot/theme.css', import.meta.url), 'utf8');
  const mascot = readFileSync(new URL('../../src/Moodle.Web/wwwroot/mascot.css', import.meta.url), 'utf8');
  assert.match(mascot, /\.mc \* \{ stroke:var\(--mascot-ink\)/);
  assert.match(mascot, /\.mc-pupil \{ fill:var\(--mascot-ink\)/);
  assert.match(mascot, /\.mc-belly,\.mc \.mc-eye \{ fill:var\(--mascot-paper\)/);
  assert.match(theme.slice(0, theme.indexOf('[data-theme="dark"]')), /--mascot-ink:#001d39; --mascot-paper:#ffffff;/);
  assert.match(theme.slice(theme.indexOf('[data-theme="dark"]')), /--mascot-ink:#121116; --mascot-paper:#f4f2f8;/);
});
