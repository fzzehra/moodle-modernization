// wwwroot altındaki betikler ES modülü olarak okunur (yalnız test sürecinde).
import { readFileSync } from 'node:fs';
import { fileURLToPath } from 'node:url';

export async function load(url, context, nextLoad) {
  if (url.includes('/src/Moodle.Web/wwwroot/') && url.endsWith('.js'))
    return { format: 'module', source: readFileSync(fileURLToPath(url), 'utf8'), shortCircuit: true };
  return nextLoad(url, context);
}
