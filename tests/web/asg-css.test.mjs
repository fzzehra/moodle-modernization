// UI aşama 9: asg.css renkleri yalnız tema değişkenlerinden alır, yalnız .asg-page kapsamındadır, motion.css'teki
// animasyon/geçişleri ezmez ve altı statik ASG sayfası tarafından bağlanır.
import test from 'node:test';
import assert from 'node:assert/strict';
import { readFileSync, existsSync } from 'node:fs';

const web = new URL('../../src/Moodle.Web/', import.meta.url);
const read = path => readFileSync(new URL(path, web), 'utf8');
const css = () => read('wwwroot/asg.css').replace(/\/\*[\s\S]*?\*\//g, '');
const pages = ['CourseAssignments', 'AssignmentPage', 'CreateAssignmentPage', 'SubmissionForm', 'SubmissionList', 'SubmissionDetail'];

test('asg.css contains no bare colours', () => {
  assert.doesNotMatch(css(), /#[0-9a-fA-F]{3,8}\b/);
  assert.doesNotMatch(css(), /\b(rgb|rgba|hsl|hsla)\(/);
});

test('six pages link asg.css and the file exists', () => {
  assert.ok(existsSync(new URL('wwwroot/asg.css', web)));
  for (const page of pages) assert.match(read(`Pages/${page}.razor`), /_content\/Moodle\.Web\/asg\.css/, `${page} must link asg.css`);
});

test('selectors stay inside .asg-page / .asg-* scopes and shared button colours are not overridden', () => {
  const selectors = css().replace(/\{[^}]*\}/g, '|').split(/[|,]/).map(s => s.replace(/^[}\s]+/, '').trim()).filter(s => s && !s.startsWith('@'));
  for (const selector of selectors) {
    assert.match(selector, /\.asg-/, selector);
    assert.doesNotMatch(selector, /\.crs-(primary|danger|confirm)\b/, selector);
  }
});

test('asg.css does not rewrite the stage 3 animation, transition shorthand or transform', () => {
  assert.doesNotMatch(css(), /\banimation\s*:/);
  assert.doesNotMatch(css(), /\btransition\s*:/);
  assert.doesNotMatch(css(), /\btransform\s*:/);
});
