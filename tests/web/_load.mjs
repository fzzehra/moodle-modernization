// YZ destekli (Claude Code): tarayıcı betiklerini gerçek dosya adıyla yükler; böylece node'un V8 kapsam raporu
// (--experimental-test-coverage, lcov) bu dosyalara satır eşlemesi yapabilir. Üretim koduna dokunmaz.
import { register } from 'node:module';
import vm from 'node:vm';
import { readFileSync } from 'node:fs';

const root = new URL('../../src/Moodle.Web/wwwroot/', import.meta.url);

// `export` içeren wwwroot/*.js dosyaları (paket türü bildirilmediği için CommonJS sayılır) ES modülü olarak yüklenir.
register('./_module-hook.mjs', import.meta.url);
export const loadModule = relative => import(new URL(relative, root).href);

// Betik gövdesini parametreli işlev olarak derler; dosya adı gerçek dosya URL'sidir.
export function compileScript(relative, params) {
  const url = new URL(relative, root);
  return vm.compileFunction(readFileSync(url, 'utf8'), params, { filename: url.href });
}

// Betiği verilen bağlamda çalıştırır (vm.runInNewContext karşılığı).
export function runScript(relative, context) {
  const url = new URL(relative, root);
  return vm.runInNewContext(readFileSync(url, 'utf8'), context, { filename: url.href });
}
