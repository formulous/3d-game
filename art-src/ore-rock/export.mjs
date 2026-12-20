import { readFileSync, writeFileSync, mkdirSync } from 'node:fs';
import { dirname, resolve } from 'node:path';
import { fileURLToPath } from 'node:url';

const here = dirname(fileURLToPath(import.meta.url));
const src = readFileSync(resolve(here, 'ore.js'), 'utf8');
const a = src.indexOf("'use strict';") + "'use strict';".length;
const b = src.indexOf('const VS=`');
const lib = new Function(src.slice(a, b) + ';return {Geo,ORN,MIN,ROCKS,ORE_ORDER,FACES,chunkGrid,dome,prism,setOre,buildPiece,rng,h3,mul,STRIDE,BODY};')();
const { Geo, ORN, MIN, ROCKS, ORE_ORDER, FACES, chunkGrid, setOre, buildPiece, rng, h3, mul, STRIDE, BODY, dome, prism } = lib;

const Q4 = Math.PI / 4;
const EXTRA = {
  frostsilver: { shape: 'frond', mat: 1, gloss: .9, body: .6 },
  starwell: { shape: 'geode', mat: 5, gloss: .7, body: 1 },
  duskjade: { shape: 'pillow', mat: 3, gloss: .6, body: .7 },
  ringiron: { shape: 'chime', mat: 1, gloss: .8, body: .6 },
  hiddenlight: { shape: 'seam', mat: 4, gloss: .8, body: 1, emis: [1, 1, 1] },
  nightglass: { shape: 'pane', mat: 2, gloss: .95, body: 1 }
};
for (const id in EXTRA) { MIN[id] = { name: id, col: [1, 1, 1], host: 'rock', ...EXTRA[id] }; BODY[id] = EXTRA[id].body; ORE_ORDER.push(id); }
const rr = (R, a, b) => a + (b - a) * R();
ORN.frostsilver = (g, R, m) => {
  const n = Math.max(2, Math.round(5 * m.k)), t0 = rr(R, 0, 6.283), o = [m.c[0] + Math.cos(t0 + 3.14) * .2 * m.sp, m.c[1] + Math.sin(t0 + 3.14) * .2 * m.sp];
  for (let i = 0; i < n; i++) { const th = t0 + (i - (n - 1) / 2) * .42, L = rr(R, .26, .4) * m.s * (1 - Math.abs(i - (n - 1) / 2) * .12);
    prism(g, [o[0], o[1], .02], [Math.cos(th), Math.sin(th), .22], { sides: 3, rot: R() * 2, r1: .05 * m.s, r2: .02 * m.s, len: L * .55, taper: .8, tip: 'point', tipLen: L * .45, sink: .02 });
    for (const sd of [1, -1]) prism(g, [o[0] + Math.cos(th) * L * .4, o[1] + Math.sin(th) * L * .4, .04], [Math.cos(th + sd * .9), Math.sin(th + sd * .9), .15], { sides: 3, r1: .025 * m.s, r2: .012 * m.s, len: .05 * m.s, taper: .8, tip: 'point', tipLen: .07 * m.s, sink: .01 }); }
};
ORN.starwell = (g, R, m) => {
  const r = .15 * m.s; dome(g, [m.c[0], m.c[1], -.02], r, r * .6, 8, 2, .05, R);
  const n = Math.max(3, Math.round(8 * m.k)), t0 = R() * 6.283;
  for (let i = 0; i < n; i++) { const th = t0 + i / n * 6.283, d = r * 1.25; prism(g, [m.c[0] + Math.cos(th) * d, m.c[1] + Math.sin(th) * d, 0], [Math.cos(th) * .9, Math.sin(th) * .9, 1], { sides: 4, rot: Q4, r1: .03 * m.s, len: .03 * m.s, taper: .9, tip: 'point', tipLen: (i % 2 ? .07 : .13) * m.s }); }
};
ORN.duskjade = (g, R, m) => {
  const n = Math.max(1, Math.round(3 * m.k)), th = R() * 6.283;
  for (let i = 0; i < n; i++) { const r = (.26 - i * .06) * m.s, d = i * .09 * m.sp; dome(g, [m.c[0] + Math.cos(th + i * 2.2) * d, m.c[1] + Math.sin(th + i * 2.2) * d, -.02 + i * .045 * m.s], r, r * .38, 9, 2, .03, R); }
};
ORN.ringiron = (g, R, m) => {
  const n = Math.max(2, Math.round(4 * m.k)), a = rr(R, -.5, .5), cx = Math.cos(a), sx = Math.sin(a);
  for (let i = 0; i < n; i++) { const off = (i - (n - 1) / 2) * .13 * m.s; prism(g, [m.c[0] + cx * off, m.c[1] + sx * off, 0], [rr(R, -.05, .05), rr(R, -.05, .05), 1], { sides: 4, rot: Q4, spin: a, r1: .045 * m.s, len: (.1 + (i * 37 % n) / n * .2) * m.s, taper: .95, tip: 'flat' }); }
  if (m.k >= 1) prism(g, [m.c[0] - cx * .3 * m.s, m.c[1] - sx * .3 * m.s, .03 * m.s], [cx, sx, 0], { sides: 4, rot: Q4, r1: .03 * m.s, len: .6 * m.s, sink: 0, tip: 'flat' });
};
ORN.hiddenlight = (g, R, m) => {
  const n = m.k < 1 ? 2 : 5; let p = [m.c[0] - .3 * m.sp, m.c[1] + rr(R, -.25, .25) * m.sp], a = rr(R, -.4, .4);
  for (let i = 0; i < n; i++) { const L = rr(R, .12, .17) * m.s, an = a + (i % 2 ? .8 : -.8), q = [Math.max(-.38, Math.min(.38, p[0] + Math.cos(an) * L)), Math.max(-.38, Math.min(.38, p[1] + Math.sin(an) * L))], d = [q[0] - p[0], q[1] - p[1], 0], dl = Math.hypot(d[0], d[1]); if (dl < .03) break;
    prism(g, [p[0], p[1], .012], d, { sides: 3, rot: 1.57, r1: .034 * m.s, r2: .02 * m.s, len: dl + .012, sink: .012, taper: .9, tip: 'flat' });
    if (i % 2 === 0) prism(g, [q[0], q[1], 0], [rr(R, -.3, .3), rr(R, -.3, .3), 1], { sides: 5, r1: .028 * m.s, len: .03 * m.s, taper: .8, tip: 'point', tipLen: .08 * m.s });
    p = q; }
};
ORN.nightglass = (g, R, m) => {
  const n = Math.max(1, Math.round(3 * m.k)), a = rr(R, 0, 3.14), cx = Math.cos(a), sx = Math.sin(a);
  for (let i = 0; i < n; i++) { const off = (i - (n - 1) / 2) * .13 * m.s, w = (.2 - Math.abs(i - (n - 1) / 2) * .04) * m.s; prism(g, [m.c[0] - sx * off, m.c[1] + cx * off, 0], [-sx * .35, cx * .35, 1], { sides: 4, rot: Q4, spin: a, r1: w * 1.3, r2: .022 * m.s, len: (.2 + (i * 53 % 3) * .06) * m.s, taper: .85, tip: 'chisel', tipLen: .06 * m.s }); }
};

for (const k in MIN) MIN[k].lin = [1, 1, 1];
for (const k in ROCKS) ROCKS[k].lin = [1, 1, 1];

const DENSITY = { tin: 0.8, amethyst: 0.85 };
const PIECE = { frostsilver: [.5, .7], starwell: [.35, .6], duskjade: [.4, .4], ringiron: [.5, .5], hiddenlight: [.4, .8], nightglass: [.4, .45] };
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
  if (PIECE[id]) {
    const pg = new Geo(), R = rng(0.3701);
    pg.R = R; pg.full = true; pg.cap = true; pg.frame = { o: [0, 0, 0], u: [1, 0, 0], v: [0, 0, -1], n: [0, 1, 0] };
    setOre(pg, id, 2);
    ORN[id](pg, R, { k: PIECE[id][0], s: PIECE[id][1], sp: .4, c: [0, 0] });
    meshes.push(pack('Piece_' + M.shape, pg.a, false));
  } else meshes.push(pack('Piece_' + M.shape, Array.from(buildPiece('C', id, 'rock', 0.37)), false));
}
meshes.push(pack('Piece_pebble', Array.from(buildPiece('C', null, 'rock', 0.37)), false));

const out = resolve(here, 'out/meshes.json');
mkdirSync(dirname(out), { recursive: true });
writeFileSync(out, JSON.stringify({ meshes }));
for (const m of meshes) console.log(m.name, m.p.length / 9, 'tris');
