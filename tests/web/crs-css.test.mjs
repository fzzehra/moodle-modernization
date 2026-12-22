// UI aşama 8: crs.css renkleri yalnız tema değişkenlerinden alır, yalnız bu sayfalara eklenen sınıflara bağlıdır
// ve dokuz CRS/ADV 1 sayfası tarafından bağlanır.
import test from 'node:test';
import assert from 'node:assert/strict';
import { readFileSync, existsSync } from 'node:fs';

const web = new URL('../../src/Moodle.Web/', import.meta.url);
const read = path => readFileSync(new URL(path, web), 'utf8');
const css = () => read('wwwroot/crs.css').replace(/\/\*[\s\S]*?\*\//g, '');
const pages = ['Courses', 'CourseDetails', 'CourseParticipants', 'CoursePrerequisites', 'CourseCompletions',
  'CourseAdvisingSettings', 'EnrollmentEligibility', 'MyEnrollmentRequests', 'EnrollmentRequestDetail'];

test('crs.css contains no bare colours', () => {
  assert.doesNotMatch(css(), /#[0-9a-fA-F]{3,8}\b/);
  assert.doesNotMatch(css(), /\b(rgb|rgba|hsl|hsla)\(/);
});

test('nine pages link crs.css and the file exists', () => {
  assert.ok(existsSync(new URL('wwwroot/crs.css', web)));
  for (const page of pages) assert.match(read(`Pages/${page}.razor`), /_content\/Moodle\.Web\/crs\.css/, `${page} must link crs.css`);
});

test('shared selectors are not styled bare (no leaks into ASG, FILE, GRD pages)', () => {
  const selectors = css().replace(/\{[^}]*\}/g, '|').split(/[|,]/).map(s => s.trim()).filter(s => s && !s.startsWith('@'));
  for (const selector of selectors) {
    assert.doesNotMatch(selector, /(^|\s)\.crs-(primary|danger|confirm)\b/, selector);
    assert.doesNotMatch(selector, /^\.crs-details(\s|$)/, selector); // yalnız .crs-details.crs-tiles/.crs-rows
    if (selector.includes('.crs-table-wrap')) assert.match(selector, /\.crs-table\b/, selector);
  }
});
