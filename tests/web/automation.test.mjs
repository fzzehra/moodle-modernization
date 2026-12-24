// YZ destekli (Claude Code): otomasyonda (navigator.webdriver) süslü efektler varsayılan kapalıdır; açıkça açılınca ve
// gerçek kullanıcıda (webdriver false/yok) aynen çalışır. Gerekçe ve ölçüm: .local/mudblazor-asama16.md.
// Bu dosya yalnız anahtarı ve dört betiğin ortak koşulunu denetler; her betiğin ayrıntılı davranışı kendi test dosyasındadır.
import { test } from 'node:test';
import assert from 'node:assert/strict';
import { readFileSync } from 'node:fs';

const js = name => readFileSync(new URL(`../../src/Moodle.Web/wwwroot/js/${name}`, import.meta.url), 'utf8');

test('all four effect scripts share the same automation condition and opt-in key', () => {
  for (const file of ['seasons.js', 'mascot.js', 'motion.js', 'transitions.js']) {
    const source = js(file);
    assert.match(source, /navigator \|\| \{\}\)\.webdriver === true && localStorage\.getItem\('moodle-fx-automation'\) !== 'on'/, file);
  }
});

test('the e2e specs of the effects switch them on explicitly', () => {
  for (const spec of ['motion-trail', 'seasons', 'view-transition', 'mascot']) {
    const source = readFileSync(new URL(`../e2e/specs/${spec}.spec.mjs`, import.meta.url), 'utf8');
    assert.match(source, /moodle-fx-automation/, spec);
  }
});
