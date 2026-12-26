// UI aşama 13b: course-art.css renkleri yalnız tema değişkenlerinden alır, kapsamı kendi sınıflarıdır; sayfalar bağlar.
import { test } from 'node:test';
import assert from 'node:assert/strict';
import { readFileSync } from 'node:fs';

const web = new URL('../../src/Moodle.Web/', import.meta.url);
const read = path => readFileSync(new URL(path, web), 'utf8');
const css = read('wwwroot/course-art.css').replace(/\/\*[\s\S]*?\*\//g, '');

test('course-art.css contains no bare colours and no remote urls', () => {
  assert.doesNotMatch(css, /#[0-9a-fA-F]{3,8}\b/);
  assert.doesNotMatch(css, /\b(rgb|rgba|hsl|hsla)\(/);
  assert.doesNotMatch(css, /url\(/);
});

test('every selector is scoped to the illustration classes', () => {
  for (const { 1: selector } of css.matchAll(/([^{}]+)\{[^{}]*\}/g))
    for (const part of selector.split(',').map(s => s.trim()))
      assert.match(part, /\.(course-art|app-course-art|crs-thumb|crs-course-cell)\b/, part);
});

test('illustrations have no animation and the art classes used by the component are styled', () => {
  assert.doesNotMatch(css, /animation|transition|transform/);
  const razor = read('Home/CourseIllustration.razor');
  const used = new Set([...razor.matchAll(/class="(art-[a-z-]+)"/g)].map(m => m[1]));
  for (const name of used) assert.match(css, new RegExp(`\\.course-art \\.${name}\\b`), name);
});

test('the component is decorative: aria-hidden svg without ids or gradients', () => {
  const razor = read('Home/CourseIllustration.razor');
  assert.match(razor, /aria-hidden="true"/);
  assert.doesNotMatch(razor, /\sid="/);
  assert.doesNotMatch(razor, /Gradient|clipPath|<use/);
});

test('Home and Courses link course-art.css', () => {
  for (const page of ['Pages/Home.razor', 'Pages/Courses.razor']) assert.match(read(page), /_content\/Moodle\.Web\/course-art\.css/);
});

test('course list thumbnail keeps the illustration ratio, so nothing is cropped', () => {
  const [, width, height] = read('Home/CourseIllustration.razor').match(/viewBox="0 0 (\d+) (\d+)"/);
  const [, w, h] = css.match(/\.crs-course-cell \.crs-thumb \{[^}]*width: ([\d.]+)rem; height: ([\d.]+)rem/);
  assert.equal(Number(w) / Number(h), Number(width) / Number(height));
});
