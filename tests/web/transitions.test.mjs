// UI aşama 12: js/transitions.js (View Transitions ile sayfa geçişi) ve transitions.css kuralları.
import { test } from 'node:test';
import assert from 'node:assert/strict';
import { readFileSync } from 'node:fs';
import { runScript } from './_load.mjs';

const web = new URL('../../src/Moodle.Web/', import.meta.url);
const script = readFileSync(new URL('wwwroot/js/transitions.js', web), 'utf8');
const css = readFileSync(new URL('wwwroot/transitions.css', web), 'utf8').replace(/\/\*[\s\S]*?\*\//g, '');

function run({ supported = true, reduced = false, blazor = true, path = '/', webdriver, optIn = false } = {}) {
  const listeners = {}, blazorListeners = {}, calls = [];
  const classes = new Set();
  const root = { classList: { add: c => classes.add(c), remove: c => classes.delete(c), contains: c => classes.has(c) } };
  const location = { pathname: path, href: 'http://app.test' + path, origin: 'http://app.test' };
  const document = {
    documentElement: root,
    addEventListener: (n, f) => { (listeners[n] ||= []).push(f); },
    querySelector: () => null,
    startViewTransition: supported ? cb => { let resolveFinished; const finished = new Promise(res => { resolveFinished = res; }); const r = { cb, finished, resolveFinished }; calls.push(r); return r; } : undefined,
  };
  const localStorage = { getItem: k => (k === 'moodle-fx-automation' && optIn ? 'on' : null) };
  const window = { navigator: webdriver === undefined ? undefined : { webdriver }, matchMedia: () => ({ matches: reduced }), Blazor: blazor ? { addEventListener: (n, f) => { (blazorListeners[n] ||= []).push(f); } } : undefined };
  const context = { localStorage, document, window, location, Blazor: window.Blazor, URL, Date, setTimeout, clearTimeout, Promise, MutationObserver: class { observe() {} disconnect() {} } };
  runScript('js/transitions.js', context);
  const click = (href) => (listeners.click || []).forEach(f => f({ target: { closest: () => ({ href, target: '', hasAttribute: () => false, closest: () => null }) }, defaultPrevented: false, button: 0 }));
  const fire = (name) => (blazorListeners[name] || []).forEach(f => f({}));
  return { listeners, blazorListeners, calls, classes, click, fire, location };
}

test('does nothing without View Transitions support', () => {
  const env = run({ supported: false });
  assert.deepEqual(Object.keys(env.blazorListeners), []);
});

test('listens to Blazor enhanced navigation when supported', () => {
  const env = run();
  assert.ok(env.blazorListeners.enhancednavigationstart && env.blazorListeners.enhancednavigationend);
});

test('prefers-reduced-motion skips the transition (checked on every navigation)', () => {
  const env = run({ reduced: true });
  env.click('http://app.test/courses');
  env.fire('enhancednavigationstart');
  assert.equal(env.calls.length, 0);
});

test('navigation to the same path or an external origin does not start a transition', () => {
  const env = run({ path: '/courses' });
  env.click('http://app.test/courses?x=1');
  env.fire('enhancednavigationstart');
  env.click('http://other.test/courses');
  env.fire('enhancednavigationstart');
  assert.equal(env.calls.length, 0);
});

test('a path change starts one transition and adds vt-active', () => {
  const env = run({ path: '/' });
  env.click('http://app.test/courses');
  env.fire('enhancednavigationstart');
  assert.equal(env.calls.length, 1);
  assert.ok(env.classes.has('vt-active'));
});

test('the update callback resolves even when enhancednavigationend fired before it ran', async () => {
  const env = run({ path: '/' });
  env.click('http://app.test/courses');
  env.fire('enhancednavigationstart');
  env.fire('enhancednavigationend'); // yarış: olay, geri çağrıdan önce geldi
  const result = await Promise.race([env.calls[0].cb(), new Promise(r => setTimeout(() => r('hung'), 500))]);
  assert.notEqual(result, 'hung');
});

test('cleanup removes vt-active once the transition finishes', async () => {
  const env = run({ path: '/' });
  env.click('http://app.test/courses');
  env.fire('enhancednavigationstart');
  env.calls[0].resolveFinished();
  await new Promise(r => setTimeout(r, 10));
  assert.equal(env.classes.has('vt-active'), false);
});

test('every animation duration is between 200 and 350 ms', () => {
  const durations = [...css.matchAll(/(\d+(?:\.\d+)?)ms/g)].map(m => Number(m[1]));
  assert.ok(durations.length >= 4);
  for (const d of durations) assert.ok(d >= 200 && d <= 350, `${d}ms`);
  assert.doesNotMatch(css, /\d+(?:\.\d+)?s\b(?<!m)/);
});

test('transitions.css animates only opacity/transform, uses no bare colours and is gated by reduced motion', () => {
  for (const frames of css.matchAll(/@keyframes[^{]+\{([\s\S]*?\}\s*)\}/g))
    for (const prop of frames[1].matchAll(/([a-z-]+)\s*:/g)) assert.ok(['opacity', 'transform'].includes(prop[1]), prop[1]);
  assert.doesNotMatch(css, /#[0-9a-fA-F]{3,8}\b|\brgba?\(|\bhsla?\(/);
  const gated = css.slice(css.indexOf('@media (prefers-reduced-motion: no-preference)'));
  assert.ok(gated.includes('view-transition-name'), 'names must live inside the no-preference block');
  assert.equal([...css.matchAll(/view-transition-name/g)].length, [...gated.matchAll(/view-transition-name/g)].length);
});

test('view-transition-name is given only during a transition (html.vt-active)', () => {
  assert.match(css, /:root\.vt-active main\.app-main\s*\{\s*view-transition-name:\s*app-main/);
});

test('App.razor loads transitions.css and loads transitions.js after blazor.web.js', () => {
  const app = readFileSync(new URL('App.razor', web), 'utf8');
  assert.match(app, /_content\/Moodle\.Web\/transitions\.css/);
  assert.ok(app.indexOf('_framework/blazor.web.js') < app.indexOf('js/transitions.js'));
});

test('automation: no page transition under webdriver unless opted in; real users keep it', () => {
  assert.deepEqual(Object.keys(run({ webdriver: true }).blazorListeners), []);
  assert.ok(run({ webdriver: true, optIn: true }).blazorListeners.enhancednavigationstart);
  assert.ok(run({ webdriver: false }).blazorListeners.enhancednavigationstart);
});
