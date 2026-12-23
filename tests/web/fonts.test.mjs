// UI aşama 13a: Fraunces yerel barındırılır (harici istek yok), Red Hat Display/Text kalktı, lisans dosyaları var.
import { test } from 'node:test';
import assert from 'node:assert/strict';
import { readFileSync, existsSync } from 'node:fs';

const wwwroot = new URL('../../src/Moodle.Web/wwwroot/', import.meta.url);
const theme = readFileSync(new URL('theme.css', wwwroot), 'utf8');
const faces = [...theme.matchAll(/@font-face\s*\{([^}]*)\}/g)].map(m => m[1]);

test('Fraunces is declared as a variable font (wght 100 900) from local woff2 files', () => {
  const fraunces = faces.filter(f => /font-family:\s*'Fraunces'/.test(f));
  assert.equal(fraunces.length, 2);
  for (const face of fraunces) {
    assert.match(face, /font-weight:\s*100 900/);
    const src = /url\('(fonts\/[^']+\.woff2)'\)/.exec(face);
    assert.ok(src, 'local url');
    assert.ok(existsSync(new URL(src[1], wwwroot)), src[1]);
    assert.match(face, /unicode-range:/);
  }
});

test('no remote font request and no Red Hat Display/Text remain', () => {
  for (const face of faces) assert.doesNotMatch(face, /https?:\/\//);
  assert.doesNotMatch(theme, /Red Hat (Display|Text)/);
  for (const face of faces) assert.doesNotMatch(face, /url\((?!'fonts\/)/);
});

test('body and display fonts are Fraunces with a system fallback; mono stays Red Hat Mono', () => {
  assert.match(theme, /--font-body:\s*"Fraunces",[^;]*system-ui/);
  assert.match(theme, /--font-display:\s*"Fraunces",[^;]*system-ui/);
  assert.match(theme, /--font-mono:\s*"Red Hat Mono"/);
});

test('licence files ship with the fonts', () => {
  assert.match(readFileSync(new URL('fonts/OFL-Fraunces.txt', wwwroot), 'utf8'), /Fraunces Project Authors/);
  assert.ok(existsSync(new URL('fonts/OFL.txt', wwwroot)));
});
