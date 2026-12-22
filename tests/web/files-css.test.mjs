// UI aşama 7: dosya ve not sayfalarının CSS dosyaları renkleri yalnız tema değişkenlerinden alır;
// dosya sayfaları files.css'i bağlar.
import test from 'node:test';
import assert from 'node:assert/strict';
import { readFileSync, existsSync } from 'node:fs';

const web = new URL('../../src/Moodle.Web/', import.meta.url);
const read = path => readFileSync(new URL(path, web), 'utf8');

test('files.css, grd.css and adv.css contain no bare colours', () => {
  for (const name of ['files.css', 'grd.css', 'adv.css']) {
    const css = read(`wwwroot/${name}`).replace(/\/\*[\s\S]*?\*\//g, '');
    assert.doesNotMatch(css, /#[0-9a-fA-F]{3,8}\b/, `${name} has a hex colour`);
    assert.doesNotMatch(css, /\b(rgb|rgba|hsl|hsla)\(/, `${name} has a functional colour`);
  }
});

test('file pages link files.css and the file exists', () => {
  assert.ok(existsSync(new URL('wwwroot/files.css', web)));
  for (const page of ['CourseFiles', 'CourseFileTrash', 'AdminFileSettings'])
    assert.match(read(`Pages/${page}.razor`), /_content\/Moodle\.Web\/files\.css/, `${page} must link files.css`);
});

test('file rules stay inside .file-* scopes (shared .crs-primary/.crs-danger are not overridden)', () => {
  const css = read('wwwroot/files.css').replace(/\/\*[\s\S]*?\*\//g, '');
  assert.doesNotMatch(css, /(^|[,{}\s])\.crs-(primary|danger)\b/m);
});
