// YZ destekli (Claude Code): theme.css'in iki temasında aynı değişkenler tanımlı ve metin/zemin çiftleri en az 4,5:1.
import { test } from 'node:test';
import assert from 'node:assert/strict';
import { readFileSync } from 'node:fs';

const css = readFileSync(new URL('../../src/Moodle.Web/wwwroot/theme.css', import.meta.url), 'utf8');
const block = selector => {
  const start = css.indexOf(`\n${selector} {`);
  assert.ok(start >= 0, selector);
  const body = css.slice(start, css.indexOf('\n}', start)).replace(/url\("[^"]*"\)/g, 'url()').replace(/\/\*.*?\*\//g, '');
  return Object.fromEntries([...body.matchAll(/(--[\w-]+):\s*([^;]+);/g)].map(m => [m[1], m[2].trim()]));
};
const light = block(':root');
const dark = block('[data-theme="dark"]');

const luminance = hex => {
  assert.match(hex, /^#[0-9a-f]{6}$/i);
  const [r, g, b] = [1, 3, 5].map(i => parseInt(hex.slice(i, i + 2), 16) / 255)
    .map(c => (c <= 0.04045 ? c / 12.92 : ((c + 0.055) / 1.055) ** 2.4));
  return 0.2126 * r + 0.7152 * g + 0.0722 * b;
};
const ratio = (a, b) => {
  const [hi, lo] = [luminance(a), luminance(b)].sort((x, y) => y - x);
  return (hi + 0.05) / (lo + 0.05);
};

const pairs = [
  ...['--fg', '--heading', '--muted', '--accent', '--brand', '--warn-fg', '--error-text', '--error-title', '--full-fg', '--bad-fg', '--ok-fg']
    .flatMap(text => [[text, '--bg'], [text, '--card']]),
  ['--fg', '--btn-bg'], ['--fg', '--input-bg'], ['--fg', '--thead-bg'], ['--muted', '--thead-bg'], ['--muted', '--input-bg'],
  ['--primary-fg', '--primary-bg'], ['--login-fg', '--login-bg'], ['--menu-login-fg', '--menu-login-bg'], ['--pill-fg', '--pill-bg'],
  ['--rose-fg', '--rose-bg'], ['--edit-fg', '--edit-bg'], ['--del-fg', '--del-bg'], ['--chip-fg', '--chip-bg'],
  ['--retry-fg', '--retry-bg'], ['--ok-fg', '--ok-bg'], ['--bad-fg', '--bad-bg'], ['--bad-fg', '--badge-bad-bg'],
];

test('both themes define the same variables', () => {
  // Yazı tipi ve köşe değişkenleri temadan bağımsızdır; yalnız açık blokta tanımlanır.
  const themed = Object.keys(light).filter(name => !/^--(font|radius)/.test(name));
  assert.deepEqual(Object.keys(dark).sort(), themed.sort());
});

for (const [name, theme] of [['light', light], ['dark', dark]]) {
  test(`${name} theme text pairs reach 4.5:1`, () => {
    const low = pairs.map(([fg, bg]) => [fg, bg, ratio(theme[fg], theme[bg])]).filter(([, , r]) => r < 4.5)
      .map(([fg, bg, r]) => `${fg} on ${bg}: ${r.toFixed(2)}`);
    assert.deepEqual(low, []);
  });
}

test('font stacks keep a system fallback', () => {
  for (const name of ['--font-body', '--font-display']) assert.match(light[name], /system-ui/);
});
