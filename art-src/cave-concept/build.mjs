import { readFileSync, writeFileSync, mkdirSync } from 'node:fs';
import { dirname, resolve } from 'node:path';
import { fileURLToPath } from 'node:url';

const here = dirname(fileURLToPath(import.meta.url));
const out = resolve(here, '../../docs/art/proposals/001-cave-mining.html');
const page = readFileSync(resolve(here, 'page.html'), 'utf8');
const js = readFileSync(resolve(here, 'cave.js'), 'utf8');
mkdirSync(dirname(out), { recursive: true });
writeFileSync(out, page.replace('/*__CAVE_JS__*/', () => js));
console.log(out);
