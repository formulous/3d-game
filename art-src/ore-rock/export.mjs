import { readFileSync, writeFileSync, mkdirSync } from 'node:fs';
import { dirname, resolve } from 'node:path';
import { fileURLToPath } from 'node:url';

const here = dirname(fileURLToPath(import.meta.url));
const src = readFileSync(resolve(here, 'ore.js'), 'utf8');
const a = src.indexOf("'use strict';") + "'use strict';".length;
const b = src.indexOf('const VS=`');
const lib = new Function(src.slice(a, b) + ';return {Geo,ORN,MIN,ROCKS,ORE_ORDER,FACES,chunkGrid,dome,prism,setOre,buildPiece,rng,h3,mul,STRIDE,BODY,norm,cross,add};')();
const { Geo, ORN, MIN, ROCKS, ORE_ORDER, FACES, chunkGrid, setOre, buildPiece, rng, h3, mul, STRIDE, BODY, dome, prism, norm, cross, add } = lib;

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
    c.push(r4(arr[i + 13]), r4(arr[i + 15]), arr[i + 14] > 0.75 ? 1 : arr[i + 14] > 0.25 ? 0.5 : 0, warp ? 1 : 0);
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

const fr = (o, n, spin = 0) => {
  n = norm(n);
  let u = norm(cross(n, Math.abs(n[1]) < .9 ? [0, 1, 0] : [1, 0, 0])), v = cross(n, u);
  if (spin) { const c = Math.cos(spin), si = Math.sin(spin), a = add(mul(u, c), mul(v, si)), b = add(mul(u, -si), mul(v, c)); u = a; v = b; }
  return { o, u, v, n };
};
const DIRS = [];
for (let x = -1; x <= 1; x++) for (let y = -1; y <= 1; y++) for (let z = -1; z <= 1; z++) if (x || y || z) DIRS.push([x, y, z]);
const FACE_D = DIRS.filter(d => Math.abs(d[0]) + Math.abs(d[1]) + Math.abs(d[2]) === 1);
const EDGE_D = DIRS.filter(d => Math.abs(d[0]) + Math.abs(d[1]) + Math.abs(d[2]) === 2);
const CORN_D = DIRS.filter(d => Math.abs(d[0]) + Math.abs(d[1]) + Math.abs(d[2]) === 3);
const fib = n => { const out = []; for (let i = 0; i < n; i++) { const y = 1 - (i + .5) / n * 2, r = Math.sqrt(1 - y * y), t = i * 2.39996; out.push([Math.cos(t) * r, y, Math.sin(t) * r]); } return out; };
const cubish = (d, k) => { const m = Math.pow(Math.pow(Math.abs(d[0]), 4) + Math.pow(Math.abs(d[1]), 4) + Math.pow(Math.abs(d[2]), 4), .25); return mul(d, k / m); };
const ball = (g, R, c, r, seg, rings, jit, sq = 1) => {
  g.frame = fr(c, [0, 1, 0], R() * 6); dome(g, [0, 0, 0], r, r * sq, seg, rings, jit, R);
  g.frame = fr(c, [0, -1, 0], R() * 6); dome(g, [0, 0, 0], r, r * sq, seg, rings, jit, R);
};
const cap = (g, R, c, d, r, ht, seg, rings, jit) => { g.frame = fr(c, d, R() * 6); dome(g, [0, 0, -r * .3], r, ht + r * .3, seg, rings, jit, R); };
const bar = (g, c, d, o, spin = 0) => { g.frame = fr(c, d, spin); prism(g, [0, 0, 0], [0, 0, 1], { sink: 0, ...o }); };
const tone = (g, k) => { g.col = [k, k, k]; };

const MASS = {
  copper(g, R) {
    g.smooth = true;
    ball(g, R, [0, 0, 0], .38, 9, 3, .06);
    for (const d of CORN_D) ball(g, R, mul(d, rr(R, .24, .3)), rr(R, .26, .33), 8, 3, .07, rr(R, .8, 1));
    for (const d of FACE_D) ball(g, R, mul(d, rr(R, .34, .4)), rr(R, .2, .26), 8, 3, .07, rr(R, .75, 1));
    g.smooth = false;
  },
  tin(g, R) {
    tone(g, .55); ball(g, R, [0, 0, 0], .4, 8, 2, .05); tone(g, 1);
    for (const d of fib(58)) cap(g, R, cubish(d, rr(R, .4, .46)), d, rr(R, .085, .135), rr(R, .09, .14), 6, 2, .04);
  },
  iron(g, R) {
    const ax = norm([.14, 1, .09]); let y = -.52;
    for (let i = 0; i < 6; i++) { const t = rr(R, .14, .2), w = i % 2 ? rr(R, .62, .66) : rr(R, .7, .75); tone(g, i % 2 ? .78 : 1);
      bar(g, add(mul(ax, y), [rr(R, -.07, .07), 0, rr(R, -.07, .07)]), ax, { sides: 4, rot: Q4, r1: w, r2: w * rr(R, .9, 1), len: t, taper: .93, tip: 'flat' }, rr(R, -.3, .3)); y += t - .01; }
  },
  quartz(g, R) {
    tone(g, .8); ball(g, R, [0, 0, 0], .42, 6, 2, .22); tone(g, 1);
    const one = (d, k, len, r) => { const dd = norm([d[0] + rr(R, -.25, .25), d[1] + rr(R, -.25, .25), d[2] + rr(R, -.25, .25)]); bar(g, mul(dd, .08), dd, { sides: 6, r1: r, len: len * k, taper: .8, tip: 'point', tipLen: r * 1.9 }, R() * 3); };
    for (const d of FACE_D) one(d, 1, rr(R, .34, .44), rr(R, .1, .14));
    for (const d of CORN_D) one(d, 1, rr(R, .44, .58), rr(R, .09, .13));
    for (const d of EDGE_D) one(d, 1, rr(R, .32, .46), rr(R, .07, .1));
  },
  coal(g, R) {
    const ax = norm([.3, 1, -.2]); let y = -.5;
    for (let i = 0; i < 13; i++) { const r = rr(R, .4, .56); tone(g, rr(R, .7, 1.3));
      bar(g, add(mul(ax, y), [rr(R, -.1, .1), 0, rr(R, -.1, .1)]), norm([ax[0] + rr(R, -.28, .28), ax[1], ax[2] + rr(R, -.28, .28)]), { sides: 5, rot: R() * 6, r1: r, r2: r * rr(R, .7, .95), len: rr(R, .07, .1), taper: .86, tip: 'flat' }); y += .078; }
  },
  salt(g, R) {
    const cube = (c, a, d, spin) => bar(g, add(c, mul(norm(d), -a / 2)), d, { sides: 4, rot: Q4, r1: a * .707, len: a, tip: 'flat' }, spin);
    cube([0, 0, 0], .66, [.25, 1, .18], .5);
    for (const d of CORN_D) { tone(g, rr(R, .85, 1.1)); cube(mul(d, rr(R, .24, .3)), rr(R, .3, .44), [rr(R, -.6, .6), 1, rr(R, -.6, .6)], R() * 3); }
    for (const d of FACE_D) { tone(g, rr(R, .85, 1.1)); cube(mul(d, rr(R, .36, .42)), rr(R, .2, .28), [rr(R, -.6, .6), 1, rr(R, -.6, .6)], R() * 3); }
  },
  lead(g, R) {
    const along = norm([1, 0, .35]), side = norm([-.35, 0, 1]); let y = -.5;
    for (let l = 0; l < 3; l++) { const n = 3 - l;
      for (let i = 0; i < n; i++) { const off = (i - (n - 1) / 2) * .36 + rr(R, -.02, .02); tone(g, rr(R, .85, 1.12));
        const c = add(add(mul(side, off), [0, y + .17, 0]), mul(along, -.56 + rr(R, -.05, .05)));
        g.frame = { o: c, u: side, v: [0, 1, 0], n: norm(add(along, mul(side, rr(R, -.06, .06)))) };
        prism(g, [0, 0, 0], [0, 0, 1], { sides: 4, rot: Q4, r1: .25, r2: .235, len: 1.12, sink: 0, taper: .8, tip: 'flat' }); }
      y += .33; }
  },
  silver(g, R) {
    tone(g, .7); ball(g, R, [0, 0, 0], .42, 6, 2, .28); tone(g, 1);
    const arm = (d) => { let p = mul(norm(d), .26), dir = norm(d);
      for (let j = 0; j < 3; j++) { const L = rr(R, .16, .22), r = .075 - j * .018, nd = norm([dir[0] + rr(R, -.5, .5), dir[1] + rr(R, -.5, .5), dir[2] + rr(R, -.5, .5)]);
        bar(g, p, nd, { sides: 4, rot: Q4, r1: r, len: L, taper: .78, tip: j === 2 ? 'point' : 'flat', tipLen: .06 });
        if (j === 1) { const bd = norm([nd[1] + rr(R, -.4, .4), nd[2] + rr(R, -.4, .4), nd[0] + rr(R, -.4, .4)]); bar(g, add(p, mul(nd, L * .5)), bd, { sides: 4, rot: Q4, r1: r * .7, len: .13, taper: .6, tip: 'point', tipLen: .05 }); }
        p = add(p, mul(nd, L * .92)); dir = nd; } };
    for (const d of FACE_D) arm(d); for (const d of CORN_D) arm(d); for (let i = 0; i < 4; i++) arm(EDGE_D[i * 3]);
  },
  gold(g, R) {
    ball(g, R, [0, 0, 0], .34, 5, 1, .3);
    for (const d of CORN_D) ball(g, R, mul(d, rr(R, .22, .3)), rr(R, .22, .3), 5, 1, .32, rr(R, .7, 1.1));
    for (const d of FACE_D) ball(g, R, mul(d, rr(R, .36, .42)), rr(R, .13, .2), 4, 1, .3, rr(R, .8, 1.2));
    for (let i = 0; i < 6; i++) ball(g, R, mul(EDGE_D[i * 2], rr(R, .36, .42)), rr(R, .1, .15), 4, 1, .3);
  },
  jade(g, R) {
    ball(g, R, [0, .03, 0], .6, 9, 3, .1, .86);
    ball(g, R, [.3, -.34, .28], .26, 6, 2, .15, .7); ball(g, R, [-.32, -.36, -.2], .24, 6, 2, .15, .7); ball(g, R, [-.25, -.38, .32], .2, 6, 2, .15, .7); ball(g, R, [.3, -.36, -.3], .2, 6, 2, .15, .7);
  },
  amethyst(g, R) {
    const M = g.mat, E = g.emis; g.mat = 3; g.emis = [0, 0, 0]; tone(g, .32); ball(g, R, [0, 0, 0], .43, 8, 2, .12); g.mat = M; g.emis = E; tone(g, 1);
    for (const d of fib(46)) { const dd = norm([d[0] + rr(R, -.2, .2), d[1] + rr(R, -.2, .2), d[2] + rr(R, -.2, .2)]), r = rr(R, .055, .085); bar(g, cubish(d, .4), dd, { sides: 6, r1: r, len: rr(R, .05, .09), taper: .85, tip: 'point', tipLen: r * rr(R, 1.2, 1.9) }, R() * 3); }
  },
  topaz(g, R) {
    const ax = norm([.28, 1, .16]), f = fr([0, 0, 0], ax, .3);
    for (let i = -1; i <= 1; i++) for (let j = -1; j <= 1; j++) { const c = add(add(mul(f.u, i * .3 + rr(R, -.03, .03)), mul(f.v, j * .3 + rr(R, -.03, .03))), mul(ax, -.56)); tone(g, rr(R, .85, 1.12));
      bar(g, c, norm([ax[0] + rr(R, -.06, .06), ax[1], ax[2] + rr(R, -.06, .06)]), { sides: 6, r1: rr(R, .17, .2), len: (i || j ? rr(R, .55, .95) : 1.05), taper: .94, tip: 'chisel', tipLen: rr(R, .07, .13) }, f.u[0] + R() * .4); }
  },
  obsidian(g, R) {
    ball(g, R, [0, -.05, 0], .46, 5, 1, .35);
    for (let i = 0; i < 11; i++) { const a = i * 2.4, up = rr(R, -.5, 1.2), d = norm([Math.cos(a), up, Math.sin(a)]); tone(g, rr(R, .8, 1.3));
      bar(g, mul(d, .05), d, { sides: 4, rot: Q4, r1: rr(R, .2, .3), r2: rr(R, .035, .05), len: rr(R, .28, .38), taper: .6, tip: 'point', tipLen: rr(R, .14, .24) }, R() * 3); }
  },
  frostsilver(g, R) {
    tone(g, .75); ball(g, R, [0, 0, 0], .42, 6, 2, .25); tone(g, 1);
    for (const d of DIRS) { const dd = norm([d[0] + rr(R, -.2, .2), d[1] + rr(R, -.2, .2), d[2] + rr(R, -.2, .2)]), L = rr(R, .26, .36), sp = R() * 3;
      bar(g, mul(dd, .24), dd, { sides: 3, r1: .11, r2: .035, len: L * .5, taper: .8, tip: 'point', tipLen: L * .7 }, sp);
      const f = fr([0, 0, 0], dd, sp); for (const sd of [1, -1]) bar(g, mul(dd, .24 + L * .45), norm(add(dd, mul(f.u, sd * .9))), { sides: 3, r1: .04, r2: .016, len: .05, taper: .8, tip: 'point', tipLen: .1 }, sp); }
  },
  starwell(g, R) {
    ball(g, R, [0, 0, 0], .4, 8, 3, .04);
    DIRS.forEach((d, i) => { const dd = norm(d); bar(g, mul(dd, .34), dd, { sides: 4, rot: Q4, r1: .075, len: .05, taper: .9, tip: 'point', tipLen: i % 2 ? .14 : .26 }, R() * 3); });
  },
  duskjade(g, R) {
    g.smooth = true; let y = -.5; const rs = [.56, .5, .58, .46, .36];
    for (let i = 0; i < 5; i++) { const c = [rr(R, -.07, .07), y + .1, rr(R, -.07, .07)]; g.frame = fr(c, [rr(R, -.1, .1), 1, rr(R, -.1, .1)], R() * 6); dome(g, [0, 0, 0], rs[i], .13, 10, 2, .03, R); g.frame = fr(c, [0, -1, 0], R() * 6); dome(g, [0, 0, 0], rs[i], .1, 10, 2, .03, R); y += .2; }
    g.smooth = false;
  },
  ringiron(g, R) {
    for (let i = -1; i <= 1; i++) for (let j = -1; j <= 1; j++) { const h = .45 + ((i * 3 + j * 5 + 11) % 7) / 7 * .65; tone(g, rr(R, .85, 1.1)); bar(g, [i * .3, -.52, j * .3], [rr(R, -.03, .03), 1, rr(R, -.03, .03)], { sides: 4, rot: Q4, r1: .2, len: h, taper: .97, tip: 'flat' }, rr(R, -.1, .1)); }
    tone(g, .7); bar(g, [0, -.2, 0], [0, 1, 0], { sides: 4, rot: Q4, r1: .7, len: .1, tip: 'flat' }); tone(g, 1);
  },
  hiddenlight(g, R) {
    const M = g.mat, E = g.emis; g.mat = 3; g.emis = [0, 0, 0]; ball(g, R, [0, 0, 0], .56, 6, 2, .2, .95);
    for (const d of CORN_D) ball(g, R, mul(d, .3), rr(R, .2, .26), 5, 1, .3);
    g.mat = M; g.emis = E;
    for (let k = 0; k < 3; k++) { const ax = norm([rr(R, -1, 1), rr(R, -1, 1), rr(R, -1, 1)]), f = fr([0, 0, 0], ax, R() * 6); let prev = null;
      for (let i = 0; i <= 12; i++) { const a = i / 12 * 6.283, z = (i % 2 ? .1 : -.1), q = add(add(mul(f.u, Math.cos(a) * .53), mul(f.v, Math.sin(a) * .53)), mul(ax, z)); if (prev) { const d = [q[0] - prev[0], q[1] - prev[1], q[2] - prev[2]]; bar(g, prev, d, { sides: 4, rot: Q4, r1: .04, len: Math.hypot(...d), tip: 'flat' }); } prev = q; } }
  },
  nightglass(g, R) {
    tone(g, .6); ball(g, R, [0, -.05, 0], .44, 5, 1, .3); tone(g, 1);
    const ax = norm([.3, 1, .1]), f = fr([0, 0, 0], ax, .5);
    for (let i = -2; i <= 2; i++) { tone(g, rr(R, .8, 1.3)); bar(g, add(mul(f.v, i * .2), mul(ax, -.55)), norm(add(ax, mul(f.v, rr(R, -.08, .08)))), { sides: 4, rot: Q4, r1: rr(R, .6, .7), r2: .11, len: rr(R, .7, 1.0) - Math.abs(i) * .08, taper: .88, tip: 'chisel', tipLen: .12 }, .5); }
  }
};

for (const id of ORE_ORDER) {
  const M = MIN[id], g = new Geo(), R = rng(h3(id.length * 7, id.charCodeAt(0), id.charCodeAt(1)) + 0.0013);
  g.R = R; g.org = [0, 0, 0]; g.warp = null; g.full = true; g.cap = true;
  setOre(g, id, 2); g.crack = 0; g.jit = .1;
  MASS[id](g, R);
  { g.frame = null; g.mat = 3; g.emis = [0, 0, 0]; g.col = [.3, .3, .3]; g.jit = 0; const K = .2, ref = [0, 0, 0];
    for (const F of FACES) { const q = [[-1, -1], [1, -1], [1, 1], [-1, 1]].map(([a, b]) => ({ p: [(F.u[0] * a + F.v[0] * b + F.n[0]) * K, (F.u[1] * a + F.v[1] * b + F.n[1]) * K, (F.u[2] * a + F.v[2] * b + F.n[2]) * K], ao: 1, e: .5, h: 0 })); g.tri(q[0], q[1], q[2], ref); g.tri(q[0], q[2], q[3], ref); } }
  meshes.push(pack('Ore_' + M.shape, g.a, false));
  if (PIECE[id]) {
    const pg = new Geo(), R2 = rng(0.3701);
    pg.R = R2; pg.full = true; pg.cap = true; pg.frame = { o: [0, 0, 0], u: [1, 0, 0], v: [0, 0, -1], n: [0, 1, 0] };
    setOre(pg, id, 2);
    ORN[id](pg, R2, { k: PIECE[id][0], s: PIECE[id][1], sp: .4, c: [0, 0] });
    meshes.push(pack('Piece_' + M.shape, pg.a, false));
  } else meshes.push(pack('Piece_' + M.shape, Array.from(buildPiece('C', id, 'rock', 0.37)), false));
}
meshes.push(pack('Piece_pebble', Array.from(buildPiece('C', null, 'rock', 0.37)), false));

const out = resolve(here, 'out/meshes.json');
mkdirSync(dirname(out), { recursive: true });
writeFileSync(out, JSON.stringify({ meshes }));
for (const m of meshes) console.log(m.name, m.p.length / 9, 'tris');
