import { readFileSync, writeFileSync, mkdirSync } from 'node:fs';
import { dirname, resolve } from 'node:path';
import { fileURLToPath } from 'node:url';

const here = dirname(fileURLToPath(import.meta.url));
const out = resolve(here, '../../docs/art/proposals/012-ore-rock.html');
const page = readFileSync(resolve(here, 'page.html'), 'utf8');
const js = readFileSync(resolve(here, 'ore.js'), 'utf8');
mkdirSync(dirname(out), { recursive: true });
writeFileSync(out, page.replace('/*__ORE_JS__*/', () => js));
console.log(out);
