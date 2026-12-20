import { readFileSync, writeFileSync, mkdirSync } from 'node:fs';
import { dirname, resolve } from 'node:path';
import { fileURLToPath } from 'node:url';

const here = dirname(fileURLToPath(import.meta.url));
const src = readFileSync(resolve(here, 'ore.js'), 'utf8');
const a = src.indexOf("'use strict';") + "'use strict';".length;
const b = src.indexOf('const VS=`');
const lib = new Function(src.slice(a, b) + ';return {Geo,ORN,MIN,ROCKS,ORE_ORDER,FACES,chunkGrid,dome,prism,setOre,buildPiece,rng,h3,mul,STRIDE,BODY};')();
const { Geo, ORN, MIN, ROCKS, ORE_ORDER, FACES, chunkGrid, setOre, buildPiece, rng, h3, mul, STRIDE, BODY } = lib;

for (const k in MIN) MIN[k].lin = [1, 1, 1];
for (const k in ROCKS) ROCKS[k].lin = [1, 1, 1];

const DENSITY = { tin: 0.8, amethyst: 0.85 };
const r4 = x => Math.round(x * 10000) / 10000;

function pack(name, arr, warp) {
  const p = [], n = [], c = [], uv = [];
  for (let i = 0; i < arr.length; i += STRIDE) {
    p.push(r4(arr[i]), r4(arr[i + 1]), r4(arr[i + 2]));
    n.push(r4(arr[i + 3]), r4(arr[i + 4]), r4(arr[i + 5]));
    c.push(r4(arr[i + 13]), r4(arr[i + 15]), arr[i + 14] > 0.5 ? 1 : 0, warp ? 1 : 0);
    uv.push(r4(arr[i + 6]), arr[i + 12] === 4 ? 1 : 0);
  }
  return { name, p, n, c, uv };
}

function body(g, tint, seed) {
  g.R = rng(seed);
  g.org = [0, 0, 0]; g.frame = null; g.warp = null; g.full = false; g.cap = false; g.smooth = false;
  g.mat = 0; g.col = [tint, tint, tint]; g.jit = 0.07; g.emis = [0, 0, 0];
  chunkGrid(g, [false, false, false, false, false, false], 4, () => 1);
}

const meshes = [];
{
  const g = new Geo();
  body(g, 1, 0.137);
  meshes.push(pack('RockChunk', g.a, true));
}
for (const id of ORE_ORDER) {
  const M = MIN[id], g = new Geo();
  body(g, id === 'coal' || id === 'obsidian' ? 1 : BODY[id], 0.251);
  for (let f = 0; f < 6; f++) {
    const F = FACES[f];
    g.frame = { o: mul(F.n, 0.5), u: F.u, v: F.v, n: F.n };
    const R = rng(h3(f * 13 + 5, id.length * 7, id.charCodeAt(0)) + 0.0007);
    g.R = R;
    setOre(g, id, 2);
    g.crack = 0;
    ORN[id](g, R, { k: DENSITY[id] || 1, s: 1.25, sp: 1.2, c: [(R() - 0.5) * 0.06, (R() - 0.5) * 0.06] });
  }
  meshes.push(pack('Ore_' + M.shape, g.a, true));
  meshes.push(pack('Piece_' + M.shape, Array.from(buildPiece('C', id, 'rock', 0.37)), false));
}
meshes.push(pack('Piece_pebble', Array.from(buildPiece('C', null, 'rock', 0.37)), false));

const out = resolve(here, 'out/meshes.json');
mkdirSync(dirname(out), { recursive: true });
writeFileSync(out, JSON.stringify({ meshes }));
for (const m of meshes) console.log(m.name, m.p.length / 9, 'tris');
