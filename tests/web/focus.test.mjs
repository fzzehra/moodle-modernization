// YZ destekli (Claude Code): js/focus.js son girdi türünü tutar; app.css çerçeveyi yalnız klavye dışında gizler.
import { test } from 'node:test';
import assert from 'node:assert/strict';
import { readFileSync } from 'node:fs';
import { compileScript } from './_load.mjs';

const web = new URL('../../src/Moodle.Web/wwwroot/', import.meta.url);
const script = readFileSync(new URL('js/focus.js', web), 'utf8');

function run() {
  const attributes = {};
  const handlers = {};
  let mutated;
  const body = {};
  const heading = () => ({
    isConnected: true, focused: 0, attributes: {},
    matches: () => true,
    setAttribute(n, v) { this.attributes[n] = v; },
    focus() { this.focused++; document.activeElement = this; },
  });
  let current = heading();
  const document = {
    body, activeElement: body,
    documentElement: { getAttribute: n => attributes[n] ?? null, setAttribute: (n, v) => { attributes[n] = v; } },
    querySelector: () => current,
    addEventListener: (type, handler) => { handlers[type] = handler; },
  };
  class MutationObserver { constructor(callback) { mutated = callback; } observe() {} }
  compileScript('js/focus.js', ['document', 'MutationObserver'])(document, MutationObserver);
  return {
    attributes, document,
    key: () => handlers.keydown({}), pointer: () => handlers.pointerdown({}), mutate: () => mutated(),
    // FocusOnNavigate başlığı odaklar; devre bağlanınca başlık yenisiyle değiştirilir ve odak gövdeye düşer.
    navigate() { current.focus(); handlers.focusin({ target: current }); },
    replaceHeading() { current.isConnected = false; current = heading(); document.activeElement = body; mutated(); return current; },
  };
}

test('the last input type is recorded and survives a server re-render', () => {
  const page = run();
  assert.equal(page.attributes['data-input'], undefined);
  page.pointer();
  assert.equal(page.attributes['data-input'], 'pointer');
  page.key();
  assert.equal(page.attributes['data-input'], 'keyboard');
  delete page.attributes['data-input'];
  page.mutate();
  assert.equal(page.attributes['data-input'], 'keyboard');
});

test('focus returns to the heading when an interactive page redraws it', () => {
  const page = run();
  page.navigate();
  const next = page.replaceHeading();
  assert.equal(next.focused, 1);
  assert.equal(next.attributes.tabindex, '-1');
});

test('focus is not taken back after the user has acted', () => {
  const page = run();
  page.navigate();
  page.pointer();
  assert.equal(page.replaceHeading().focused, 0);
});

test('only the navigation heading loses its outline, and only without the keyboard', () => {
  const css = readFileSync(new URL('app.css', web), 'utf8');
  assert.match(css, /html:not\(\[data-input=keyboard\]\) h1\[tabindex="-1"\]:focus \{ outline:none; \}/);
});
