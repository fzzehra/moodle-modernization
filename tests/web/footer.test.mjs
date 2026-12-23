// YZ destekli (Claude Code): alt şerit şeffaftır (arka plan altına kadar sürer), yazı hafif cam zeminle okunaklı kalır.
import { test } from 'node:test';
import assert from 'node:assert/strict';
import { readFileSync } from 'node:fs';

const web = new URL('../../src/Moodle.Web/wwwroot/', import.meta.url);
const css = readFileSync(new URL('app.css', web), 'utf8');
const layout = readFileSync(new URL('../Layout/MainLayout.razor', web), 'utf8');
const rule = name => new RegExp(`^\\${name}\\s*\\{([^}]*)\\}`, 'm').exec(css)?.[1] ?? '';

test('the footer strip is transparent with no border, so the background continues underneath', () => {
  const footer = rule('.app-footer');
  assert.match(footer, /background:\s*transparent/);
  assert.doesNotMatch(footer, /border-top|var\(--card\)/);
});

test('only the footer text has a light glass backdrop (theme variables only)', () => {
  const text = rule('.app-footer-text');
  assert.match(text, /backdrop-filter:\s*blur\(/);
  assert.match(text, /color-mix\(in srgb,var\(--card\)/);
  assert.doesNotMatch(text, /#[0-9a-fA-F]{3,8}\b|rgba?\(/);
  assert.match(layout, /<footer class="app-footer"><span class="app-footer-text">Moodle modernization/);
});
