// UI aşama 10: plan.css renkleri yalnız tema değişkenlerinden alır; durum kartları nötr kart zemininde kalır
// (önerilen dersin parlak yeşil kartı geri gelmesin); yalnız .plan-* kapsamındadır ve doğru sayfalar bağlar.
import test from 'node:test';
import assert from 'node:assert/strict';
import { readFileSync } from 'node:fs';

const web = new URL('../../src/Moodle.Web/', import.meta.url);
const read = path => readFileSync(new URL(path, web), 'utf8');
const css = () => read('wwwroot/plan.css').replace(/\/\*[\s\S]*?\*\//g, '').replace(/url\([^)]*\)/g, 'url()');
const rules = () => [...css().matchAll(/([^{}]+)\{([^{}]*)\}/g)].map(m => ({ selector: m[1].trim(), body: m[2] }));

test('plan.css contains no bare colours', () => {
  assert.doesNotMatch(css(), /#[0-9a-fA-F]{3,8}\b/);
  assert.doesNotMatch(css(), /\b(rgb|rgba|hsl|hsla)\(/);
});

test('status cards keep the neutral card background (no green or red card fill)', () => {
  for (const { selector, body } of rules().filter(r => /^\.plan-row/.test(r.selector) && !/::before/.test(r.selector)))
    assert.doesNotMatch(body, /--(ok-bg|bad-bg|badge-bad-bg)\b/, `${selector} must not fill the card`);
  const row = rules().find(r => r.selector === '.plan-row');
  assert.match(row.body, /background:\s*var\(--card\)/);
});

test('every selector is scoped to .plan-* (no bare element selectors)', () => {
  for (const { selector } of rules())
    for (const part of selector.split(',').map(s => s.trim())) assert.match(part, /^\.plan-/, part);
});

test('pages that show plan rows link plan.css; the eligibility page does not', () => {
  for (const file of ['Pages/Plan.razor', 'Pages/AdvisorPlan.razor', 'Plan/EnrollmentAlternatives.razor'])
    assert.match(read(file), /_content\/Moodle\.Web\/plan\.css/, file);
  assert.doesNotMatch(read('Pages/EnrollmentEligibility.razor'), /plan\.css/);
});
