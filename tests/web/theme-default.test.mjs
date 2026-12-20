// YZ destekli (Claude Code): App.razor'daki tema betiği. Kayıtlı tercih yoksa koyu (sistem tercihi ne olursa olsun);
// kayıtlı tercih korunur; düğme seçimi kaydeder.
import { test } from 'node:test';
import assert from 'node:assert/strict';
import { readFileSync } from 'node:fs';

const razor = readFileSync(new URL('../../src/Moodle.Web/App.razor', import.meta.url), 'utf8');
const script = razor.match(/<script>([\s\S]*?moodle-theme[\s\S]*?)<\/script>/)[1];

function run(saved) {
  const attributes = { 'data-theme': 'dark' };
  const store = saved ? { 'moodle-theme': saved } : {};
  let click;
  const document = {
    documentElement: { getAttribute: n => attributes[n], setAttribute: (n, v) => { attributes[n] = v; } },
    querySelector: () => null,
    addEventListener: (type, handler) => { if (type === 'click') click = handler; },
  };
  const window = { matchMedia: () => ({ matches: false, addEventListener() {} }) };
  const localStorage = { getItem: k => store[k] ?? null, setItem: (k, v) => { store[k] = v; } };
  class MutationObserver { observe() {} }
  new Function('window', 'document', 'localStorage', 'MutationObserver', script)(window, document, localStorage, MutationObserver);
  return { theme: () => attributes['data-theme'], store, toggle: () => click({ target: { closest: () => true } }) };
}

test('without a saved choice the theme is dark even when the system prefers light', () => {
  assert.equal(run().theme(), 'dark');
});

test('a saved choice is used', () => {
  assert.equal(run('light').theme(), 'light');
  assert.equal(run('dark').theme(), 'dark');
});

test('the toggle switches and saves the choice', () => {
  const page = run();
  page.toggle();
  assert.equal(page.theme(), 'light');
  assert.equal(page.store['moodle-theme'], 'light');
});

test('the server sends the dark theme before any script runs', () => {
  assert.match(razor, /<html lang="en" data-theme="dark">/);
});
