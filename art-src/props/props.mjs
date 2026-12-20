import { writeFileSync, mkdirSync } from 'node:fs';
import { dirname, resolve } from 'node:path';
import { fileURLToPath } from 'node:url';

const here = dirname(fileURLToPath(import.meta.url));
const sub = (a, b) => [a[0] - b[0], a[1] - b[1], a[2] - b[2]];
const add = (a, b) => [a[0] + b[0], a[1] + b[1], a[2] + b[2]];
const mul = (a, k) => [a[0] * k, a[1] * k, a[2] * k];
const dot = (a, b) => a[0] * b[0] + a[1] * b[1] + a[2] * b[2];
const cross = (a, b) => [a[1] * b[2] - a[2] * b[1], a[2] * b[0] - a[0] * b[2], a[0] * b[1] - a[1] * b[0]];
const len = a => Math.hypot(a[0], a[1], a[2]);
const norm = a => { const l = len(a) || 1; return [a[0] / l, a[1] / l, a[2] / l]; };

const C = {
  wood: [.47, .31, .17], dark: [.2, .15, .11], stone: [.5, .5, .52], iron: [.4, .42, .46], steel: [.6, .67, .78],
  brass: [.82, .6, .2], gold: [1, .8, .22], cyan: [.4, .9, 1], red: [.72, .17, .12], cloth: [.86, .79, .62],
  rope: [.62, .52, .32], warm: [1, .72, .32], ember: [1, .34, .1], core: [1, .7, .35], black: [.07, .07, .08], crate: [.55, .4, .22]
};
const METAL = [null, C.stone, C.iron, C.steel, C.gold, C.steel];
const ACCENT = [null, C.rope, C.red, [.2, .4, .7], [.5, .2, .6], C.cyan];

class Mesh {
  constructor(name) { this.name = name; this.p = []; this.n = []; this.c = []; this.uv = []; }
  tri(a, b, c, center, col, gloss, metal, emis) {
    let n = norm(cross(sub(b, a), sub(c, a)));
    const mid = mul(add(add(a, b), c), 1 / 3);
    if (dot(n, sub(mid, center)) < 0) { const t = b; b = c; c = t; n = mul(n, -1); }
    for (const v of [a, b, c]) {
      this.p.push(...v.map(x => Math.round(x * 10000) / 10000));
      this.n.push(...n.map(x => Math.round(x * 1000) / 1000));
      this.c.push(col[0], col[1], col[2], gloss);
      this.uv.push(metal, emis);
    }
  }
  seg(a, b, r0, r1, sides, col, o = {}) {
    const gloss = o.gloss ?? .3, metal = o.metal ?? 0, emis = o.emis ?? 0, spin = o.spin ?? 0, jit = o.jit ?? 0;
    const base = col;
    const ax = norm(sub(b, a));
    let u = norm(cross(ax, Math.abs(ax[1]) < .9 ? [0, 1, 0] : [1, 0, 0]));
    const v = cross(ax, u);
    const ring = (c, r) => { const out = []; for (let i = 0; i < sides; i++) { const t = spin + i / sides * Math.PI * 2; out.push(add(c, add(mul(u, Math.cos(t) * r * (o.sx ?? 1)), mul(v, Math.sin(t) * r * (o.sy ?? 1))))); } return out; };
    const A = ring(a, r0), B = ring(b, r1), center = mul(add(a, b), .5);
    for (let i = 0; i < sides; i++) {
      const j = (i + 1) % sides;
      if (jit) { const k = 1 + jit * (((i * 7 + sides * 3 + Math.round(r0 * 100)) % 5) / 2 - 1); col = base.map(x => Math.min(1, x * k)); }
      if (r0 > 1e-5) this.tri(A[i], A[j], B[i], center, col, gloss, metal, emis);
      if (r1 > 1e-5) this.tri(A[j], B[j], B[i], center, col, gloss, metal, emis);
      if (r0 > 1e-5) this.tri(a, A[i], A[j], center, col, gloss, metal, emis);
      if (r1 > 1e-5) this.tri(b, B[i], B[j], center, col, gloss, metal, emis);
    }
    return this;
  }
  box(c, s, col, o = {}) {
    const gloss = o.gloss ?? .2, metal = o.metal ?? 0, emis = o.emis ?? 0;
    const ry = o.ry ?? 0, rx = o.rx ?? 0, rz = o.rz ?? 0;
    const rot = p => {
      let [x, y, z] = p;
      let t = y * Math.cos(rx) - z * Math.sin(rx); z = y * Math.sin(rx) + z * Math.cos(rx); y = t;
      t = x * Math.cos(ry) + z * Math.sin(ry); z = -x * Math.sin(ry) + z * Math.cos(ry); x = t;
      t = x * Math.cos(rz) - y * Math.sin(rz); y = x * Math.sin(rz) + y * Math.cos(rz); x = t;
      return [x, y, z];
    };
    const k = [];
    for (let i = 0; i < 8; i++) k.push(add(c, rot([(i & 1 ? .5 : -.5) * s[0], (i & 2 ? .5 : -.5) * s[1], (i & 4 ? .5 : -.5) * s[2]])));
    for (const f of [[0, 1, 3, 2], [4, 5, 7, 6], [0, 1, 5, 4], [2, 3, 7, 6], [0, 2, 6, 4], [1, 3, 7, 5]]) {
      this.tri(k[f[0]], k[f[1]], k[f[2]], c, col, gloss, metal, emis);
      this.tri(k[f[0]], k[f[2]], k[f[3]], c, col, gloss, metal, emis);
    }
    return this;
  }
}

function pickaxe(t) {
  const m = new Mesh('pickaxe_' + t), s = 1 + .13 * (t - 1), metal = METAL[t], top = .6;
  m.seg([0, -.2, 0], [0, top + .03, 0], .021, .026, 6, t >= 4 ? C.dark : C.wood, { gloss: .15 });
  m.seg([0, -.2, 0], [0, -.23, 0], .03, .026, 6, metal, { metal: 1, gloss: .5 });
  m.seg([0, -.11, 0], [0, .04, 0], .029, .029, 6, ACCENT[t], { gloss: .1 });
  m.box([0, top, 0], [.062 * s, .075 * s, .1 * s], metal, { metal: 1, gloss: .5 });
  const tip = t === 5 ? C.cyan : metal, te = t === 5 ? 1 : 0;
  for (const d of [1, -1]) {
    const L = .27 * s, a = [0, top, d * .04 * s], b = [0, top - .012 * s, d * L * .5], c = [0, top - .06 * s, d * L * .85], e = [0, top - .13 * s, d * L];
    m.seg(a, b, .034 * s, .028 * s, 4, metal, { metal: 1, gloss: .55, spin: Math.PI / 4, sx: .75 });
    m.seg(b, c, .028 * s, .019 * s, 4, metal, { metal: 1, gloss: .55, spin: Math.PI / 4, sx: .75 });
    m.seg(c, e, .019 * s, 0, 4, tip, { metal: te ? 0 : 1, gloss: .8, emis: te, spin: Math.PI / 4, sx: .75 });
  }
  if (t >= 2) m.seg([0, top - .06, 0], [0, top - .1, 0], .036, .03, 6, metal, { metal: 1, gloss: .5 });
  if (t === 2) { m.seg([0, top - .11, 0], [0, top - .2, 0], .03, .03, 6, C.red, { gloss: .1 }); for (const d of [1, -1]) m.box([0, top + .045, d * .05], [.07, .02, .04], C.dark, { metal: 1, gloss: .4 }); }
  if (t >= 3) { m.box([0, top + .05 * s, 0], [.03, .05, .05], C.brass, { metal: 1, gloss: .7 }); m.seg([0, .3, 0], [0, .33, 0], .03, .03, 6, C.brass, { metal: 1, gloss: .7 }); }
  if (t >= 4) for (const d of [1, -1]) m.seg([0, top + .02, d * .09 * s], [0, top + .12 * s, d * .16 * s], .016, 0, 4, metal, { metal: 1, gloss: .8 });
  if (t === 5) { m.seg([0, top + .04, 0], [0, top + .2, 0], .03, 0, 6, C.cyan, { emis: 1, gloss: .9 }); m.seg([0, .12, 0], [0, .15, 0], .031, .031, 6, C.cyan, { emis: 1 }); }
  return m;
}

function drill(t) {
  const m = new Mesh('drill_' + t), s = 1 + .1 * (t - 1), metal = METAL[Math.max(2, t)], y = .06;
  const body = t >= 4 ? [.28, .3, .36] : t === 3 ? [.3, .42, .6] : t === 2 ? [.7, .4, .14] : [.45, .33, .2];
  m.seg([0, y, -.14], [0, y, .2 * s], .075 * s, .068 * s, 8, body, { gloss: .35, spin: Math.PI / 8 });
  m.seg([0, y, -.14], [0, y, -.2], .075 * s, .05 * s, 8, C.dark, { gloss: .2, spin: Math.PI / 8 });
  m.seg([0, -.2, -.02], [0, y - .04, .0], .026, .03, 6, C.dark, { gloss: .1 });
  m.seg([0, -.11, -.012], [0, .0, -.002], .032, .032, 6, ACCENT[t], { gloss: .1 });
  m.box([0, y - .1, .06], [.02, .05, .03], metal, { metal: 1, gloss: .5 });
  m.seg([0, y, .2 * s], [0, y, .2 * s + .06], .058 * s, .042 * s, 8, C.brass, { metal: 1, gloss: .7 });
  const z0 = .2 * s + .06, L = .2 + .055 * t, tipc = t === 5 ? C.cyan : C.steel;
  m.seg([0, y, z0], [0, y, z0 + L * .55], .04 * s, .026 * s, 6, C.steel, { metal: 1, gloss: .7 });
  m.seg([0, y, z0 + L * .55], [0, y, z0 + L], .026 * s, 0, 6, tipc, { metal: t === 5 ? 0 : 1, gloss: .85, emis: t === 5 ? 1 : 0 });
  const turns = 5 + t;
  for (let i = 0; i < turns; i++) {
    const f = i / turns, z = z0 + L * .08 + f * L * .7, r = (.042 - f * .022) * s, a = i * 2.1;
    m.box([Math.cos(a) * r, y + Math.sin(a) * r, z], [.03 * s, .012, .022], C.iron, { metal: 1, gloss: .6, rz: a + Math.PI / 2, ry: .5 });
  }
  if (t >= 2) m.seg([0, y + .07 * s, -.05], [0, y + .07 * s, .08], .02, .02, 6, metal, { metal: 1, gloss: .5 });
  if (t === 2 || t === 3) for (const z of [-.08, .1]) m.seg([0, y, z], [0, y, z + .025], .08 * s, .08 * s, 8, t === 2 ? C.brass : C.steel, { metal: 1, gloss: .7, spin: Math.PI / 8 });
  if (t >= 3) { m.seg([.07 * s, y, .1], [.19, y - .02, .1], .022, .026, 6, C.dark, { gloss: .1 }); for (let i = 0; i < 3; i++) m.box([-.078 * s, y, -.08 + i * .05], [.02, .07, .014], C.iron, { metal: 1, gloss: .4 }); }
  if (t >= 4) { m.seg([0, y + .075 * s, -.1], [0, y + .17, -.13], .022, .028, 6, C.iron, { metal: 1, gloss: .5 }); m.seg([0, y, .12 * s], [0, y, .15 * s], .082 * s, .082 * s, 8, C.brass, { metal: 1, gloss: .7, spin: Math.PI / 8 }); }
  if (t === 5) { m.seg([0, y, 0], [0, y, .03], .08 * s, .08 * s, 8, C.cyan, { emis: 1, spin: Math.PI / 8 }); m.seg([0, y, -.21], [0, y, -.2], .03, .03, 6, C.cyan, { emis: 1 }); }
  return m;
}

function charge(t) {
  const m = new Mesh('charge_' + t);
  const fuse = (x, z, y0, h) => { m.seg([x, y0, z], [x + .015, y0 + h * .6, z + .01], .005, .005, 4, C.rope); m.seg([x + .015, y0 + h * .6, z + .01], [x - .01, y0 + h, z], .005, .005, 4, C.rope); m.seg([x - .01, y0 + h, z], [x - .01, y0 + h + .025, z], .012, 0, 4, C.warm, { emis: 1 }); };
  if (t <= 3) {
    const n = [0, 1, 3, 6][t], R = t === 1 ? 0 : t === 2 ? .033 : .058;
    for (let i = 0; i < n; i++) {
      const a = i / (t === 3 ? 5 : n) * Math.PI * 2, c = t === 3 && i === 5, x = c || t === 1 ? 0 : Math.cos(a) * R, z = c || t === 1 ? 0 : Math.sin(a) * R;
      m.seg([x, -.11, z], [x, .11, z], .029, .029, 6, C.red, { gloss: .15 });
      m.seg([x, .11, z], [x, .125, z], .022, .018, 6, C.dark);
    }
    const br = t === 1 ? .032 : R + .033;
    for (const y of t === 1 ? [-.06, .06] : [-.055, .055]) m.seg([0, y - .012, 0], [0, y + .012, 0], br, br, t === 1 ? 6 : 8, t === 1 ? C.cloth : C.rope, { gloss: .1 });
    fuse(0, 0, .125, .09);
    if (t === 3) { m.box([0, 0, R + .045], [.07, .07, .03], C.brass, { metal: 1, gloss: .6 }); m.box([0, 0, R + .062], [.04, .04, .006], C.warm, { emis: .8 }); }
  } else {
    const r = t === 4 ? .075 : .09, h = t === 4 ? .12 : .14, shell = t === 4 ? C.iron : C.steel;
    m.seg([0, -h, 0], [0, h, 0], r, r, 8, t === 4 ? C.red : [.16, .2, .28], { gloss: .3 });
    for (const y of [-h, h]) m.seg([0, y - .018, 0], [0, y + .018, 0], r + .01, r + .01, 8, shell, { metal: 1, gloss: .6 });
    m.seg([0, h + .018, 0], [0, h + .05, 0], r * .5, r * .35, 6, shell, { metal: 1, gloss: .6 });
    m.seg([-r * .7, h + .02, 0], [-r * .7, h + .1, 0], .012, .012, 4, shell, { metal: 1 }); m.seg([r * .7, h + .02, 0], [r * .7, h + .1, 0], .012, .012, 4, shell, { metal: 1 });
    m.seg([-r * .7, h + .1, 0], [r * .7, h + .1, 0], .014, .014, 4, C.dark);
    if (t === 4) { m.box([0, 0, r + .012], [.08, .08, .03], C.brass, { metal: 1, gloss: .6 }); m.box([0, 0, r + .03], [.045, .045, .006], C.warm, { emis: .8 }); for (let i = 0; i < 3; i++) { const a = 2.1 + i * 1.05; m.seg([Math.cos(a) * (r + .02), -h + .02, Math.sin(a) * (r + .02)], [Math.cos(a) * (r + .02), h - .02, Math.sin(a) * (r + .02)], .018, .018, 6, C.red, { gloss: .15 }); } }
    else { m.seg([0, -.03, 0], [0, .03, 0], r + .004, r + .004, 8, C.cyan, { emis: 1 }); for (let i = 0; i < 4; i++) { const a = i * Math.PI / 2 + .78; m.box([Math.cos(a) * (r + .008), 0, Math.sin(a) * (r + .008)], [.02, h * 1.9, .02], C.steel, { metal: 1, gloss: .7, ry: -a }); } m.seg([0, h + .05, 0], [0, h + .085, 0], .02, 0, 6, C.cyan, { emis: 1 }); }
  }
  return m;
}

function counter(name = 'counter', o = {}) {
  const m = new Mesh(name);
  const c1 = o.c1 ?? C.red, c2 = o.c2 ?? C.cloth, post = o.post ?? C.dark, top = o.top ?? C.wood, front = o.front ?? C.crate, lamp = o.lamp ?? C.warm, pm = o.metal ? { metal: 1, gloss: .5 } : {};
  m.box([0, .86, 0], [1.9, .08, .8], top, { gloss: .15, ...(o.metal ? { metal: 1, gloss: .4 } : {}) });
  m.box([0, .45, .36], [1.8, .74, .05], front, { gloss: .1 });
  for (const x of [-.86, .86]) for (const z of [-.33, .33]) m.box([x, .41, z], [.09, .82, .09], post, pm);
  for (const x of [-.9, .9]) m.seg([x, .9, -.36], [x, 2.25, -.36], .04, .035, 6, post, pm);
  m.seg([-.98, 2.22, -.36], [.98, 2.22, -.36], .035, .035, 6, post, pm);
  if (o.roof === 'plain') {
    m.box([0, 2.0, .15], [2.0, .03, 1.2], c2, { rx: .42, gloss: .05 });
    m.box([-.5, 2.02, .2], [.3, .034, .34], c1, { rx: .42, gloss: .05, ry: .2 });
    for (const x of [-.98, .98]) m.seg([x, 1.76, .68], [x * 1.25, 0, 1.1], .008, .008, 4, C.rope);
  } else if (o.roof === 'plates') {
    for (let i = 0; i < 4; i++) { m.box([-.72 + i * .48, 2.06 - (i % 2) * .02, .1], [.47, .04, 1.08], i % 2 ? C.iron : C.steel, { rx: .32, metal: 1, gloss: .55 }); for (const z of [-.3, .5]) m.box([-.72 + i * .48, 2.1 - z * .33 + .03, z], [.05, .03, .05], C.brass, { rx: .32, metal: 1, gloss: .7 }); }
    for (const x of [-.95, .95]) m.seg([x, 2.2, -.3], [x, 1.5, .62], .012, .012, 4, C.iron, { metal: 1 });
  } else {
    for (let i = 0; i < 8; i++) m.box([-.84 + i * .24, 2.06, .1], [.24, .03, 1.05], i % 2 ? c1 : c2, { rx: .32, gloss: .05 });
    for (let i = 0; i < 8; i++) m.box([-.84 + i * .24, 1.85, .6], [.24, .12, .025], i % 2 ? c1 : c2, { gloss: .05 });
  }
  if (!o.plain) {
    m.seg([.5, .9, 0], [.5, 1.22, 0], .02, .015, 6, C.brass, { metal: 1, gloss: .7 });
    m.seg([.28, 1.2, 0], [.72, 1.2, 0], .012, .012, 4, C.brass, { metal: 1, gloss: .7 });
    for (const x of [.28, .72]) { m.seg([x, 1.2, 0], [x, 1.05, 0], .004, .004, 4, C.rope); m.seg([x, 1.05, 0], [x, 1.03, 0], .1, .07, 8, C.brass, { metal: 1, gloss: .7 }); }
    m.seg([.28, 1.05, 0], [.28, 1.1, 0], .05, .0, 5, C.gold, { metal: 1, gloss: .8 });
    m.box([0, 2.42, -.36], [.9, .3, .04], top); m.seg([-.15, 2.42, -.33], [.15, 2.42, -.33], .09, .09, 6, o.emblem ?? C.gold, { metal: o.emblemEmis ? 0 : 1, gloss: .8, sy: .3, emis: o.emblemEmis ?? 0 });
  }
  m.box([-.55, 1.0, -.05], [.34, .2, .3], C.crate); m.box([-.55, 1.12, -.05], [.36, .03, .32], C.dark);
  m.box([-.1, .95, .1], [.16, .1, .12], C.steel, { metal: 1, gloss: .6, ry: .4 }); m.box([.02, .94, -.12], [.12, .08, .1], [.86, .48, .18], { metal: 1, gloss: .5, ry: -.3 });
  m.box([-1.25, .22, .1], [.5, .44, .5], C.crate, { ry: .2 }); m.box([-1.2, .62, .08], [.4, .36, .4], C.crate, { ry: -.3 }); m.box([1.3, .2, -.1], [.46, .4, .46], C.crate, { ry: .5 });
  m.seg([-.9, 2.2, -.2], [-.9, 1.95, -.2], .004, .004, 4, C.rope);
  m.seg([-.9, 1.95, -.2], [-.9, 1.75, -.2], .07, .07, 6, lamp, { emis: 1.2 }); m.seg([-.9, 1.95, -.2], [-.9, 2.0, -.2], .08, .03, 6, C.dark); m.seg([-.9, 1.75, -.2], [-.9, 1.72, -.2], .08, .06, 6, C.dark);
  if (o.crystals) {
    const sh = (b, d, L, r, col) => { const dd = norm(d), mid = add(b, mul(dd, L * .7)); m.seg(b, mid, r * .7, r, 6, col.map(x => x * .7), { emis: .6, gloss: .9, jit: .25 }); m.seg(mid, add(b, mul(dd, L)), r, 0, 6, col, { emis: 1.2, gloss: .9, jit: .25 }); };
    sh([.9, 2.25, -.36], [.1, 1, 0], .42, .07, C.cyan); sh([.9, 2.25, -.36], [.5, 1, .2], .26, .05, [.7, .45, 1]); sh([-.9, 2.25, -.36], [-.2, 1, .1], .34, .06, [.7, .45, 1]);
    sh([1.3, .4, -.1], [.1, 1, .1], .4, .08, C.cyan); sh([1.42, .4, .0], [.5, 1, .2], .26, .05, [1, .45, .8]); sh([.6, .9, -.2], [0, 1, 0], .2, .04, C.cyan);
    for (const x of [-.6, 0, .6]) m.box([x, .5, .39], [.12, .12, .012], C.cyan, { emis: .9, rz: .785 });
  }
  if (o.vents) {
    for (let i = 0; i < 5; i++) m.box([-.6 + i * .3, .45, .39], [.2, .05, .012], C.ember, { emis: 1.3 });
    for (let i = 0; i < 5; i++) m.box([-.6 + i * .3, .58, .39], [.2, .05, .012], C.ember, { emis: .8 });
    for (const x of [-1.05, 1.05]) { m.seg([x, 0, -.3], [x, 2.6, -.3], .06, .06, 6, C.iron, { metal: 1, gloss: .5 }); m.seg([x, 2.6, -.3], [x, 2.66, -.3], .09, .07, 6, C.brass, { metal: 1, gloss: .7 }); m.seg([x, 2.66, -.3], [x, 2.67, -.3], .05, .05, 6, C.ember, { emis: 1.4 }); }
    m.box([0, .04, .5], [2.2, .08, .3], C.iron, { metal: 1, gloss: .4 });
  }
  return m;
}

function lantern(name = 'lantern', lamp = C.warm, flag = C.red, post = C.dark) {
  const m = new Mesh(name);
  m.seg([0, 0, 0], [0, 2.5, 0], .06, .045, 6, post);
  for (let i = 0; i < 5; i++) { const a = i * 1.26; m.box([Math.cos(a) * .2, .09, Math.sin(a) * .2], [.24, .18, .2], C.stone, { ry: a, rx: .2 }); }
  m.seg([0, 2.42, 0], [.5, 2.55, 0], .035, .03, 5, post);
  m.seg([.48, 2.54, 0], [.48, 2.3, 0], .006, .006, 4, C.rope);
  m.seg([.48, 2.3, 0], [.48, 2.02, 0], .1, .1, 6, lamp, { emis: 1.2 });
  m.seg([.48, 2.3, 0], [.48, 2.38, 0], .13, .03, 6, C.iron, { metal: 1 }); m.seg([.48, 2.02, 0], [.48, 1.98, 0], .12, .08, 6, C.iron, { metal: 1 });
  m.box([0, 1.5, .06], [.5, .26, .03], C.wood); m.box([0, 1.5, .08], [.3, .06, .012], C.cloth);
  m.box([-.02, 2.1, 0], [.5, .3, .012], flag, { gloss: .05 }).box([-.3, 2.0, 0], [.14, .16, .012], flag, { gloss: .05 });
  return m;
}

function elevator() {
  const m = new Mesh('elevator');
  m.box([0, .06, 0], [1.6, .12, 1.6], C.wood, { gloss: .1 });
  for (const x of [-.74, .74]) for (const z of [-.74, .74]) m.seg([x, .1, z], [x, 2.4, z], .045, .045, 4, C.iron, { metal: 1, gloss: .4, spin: Math.PI / 4 });
  for (const s of [-.74, .74]) { m.seg([-.74, 2.38, s], [.74, 2.38, s], .04, .04, 4, C.iron, { metal: 1 }); m.seg([s, 2.38, -.74], [s, 2.38, .74], .04, .04, 4, C.iron, { metal: 1 }); m.seg([s, 1.0, -.74], [s, 1.0, .74], .025, .025, 4, C.brass, { metal: 1, gloss: .6 }); }
  m.seg([-.74, 1.0, -.74], [.74, 1.0, -.74], .025, .025, 4, C.brass, { metal: 1, gloss: .6 });
  m.seg([-.3, 2.6, 0], [.3, 2.6, 0], .22, .22, 10, C.brass, { metal: 1, gloss: .6, sx: 1 });
  m.seg([-.36, 2.6, 0], [.36, 2.6, 0], .05, .05, 6, C.dark);
  for (const x of [-.34, .34]) m.box([x, 2.5, 0], [.05, .3, .12], C.iron, { metal: 1 });
  m.seg([0, 2.8, 0], [0, 4.4, 0], .018, .018, 4, C.rope);
  m.box([.74, 1.35, .3], [.07, .22, .16], C.dark); m.seg([.79, 1.35, .3], [.9, 1.5, .3], .016, .016, 4, C.red); m.seg([.9, 1.5, .3], [.9, 1.54, .3], .03, .03, 5, C.warm, { emis: 1 });
  return m;
}

function heartstone() {
  const m = new Mesh('heartstone');
  const shard = (base, dir, L, r, col, e) => { const d = norm(dir), mid = add(base, mul(d, L * .62)), tip = add(base, mul(d, L)); m.seg(base, mid, r * .55, r, 6, [col[0] * .72, col[1] * .5, col[2] * .5], { emis: e * .55, gloss: .9, jit: .3 }); m.seg(mid, tip, r, 0, 6, col, { emis: e, gloss: .9, jit: .28, spin: .5 }); };
  shard([0, .05, 0], [0, 1, 0], 1.7, .42, C.ember, 1);
  shard([0, .5, 0], [0, 1, 0], .9, .2, C.core, 1.6);
  const R = n => { let x = Math.sin(n * 127.1) * 43758.5453; return x - Math.floor(x); };
  for (let i = 0; i < 7; i++) { const a = i / 7 * Math.PI * 2 + .3, k = .5 + R(i + 1) * .5; shard([Math.cos(a) * .34, 0, Math.sin(a) * .34], [Math.cos(a) * (.5 + R(i + 9) * .4), 1, Math.sin(a) * (.5 + R(i + 5) * .4)], .5 + k * .6, .12 + k * .1, i % 3 === 0 ? C.core : C.ember, .9); }
  for (let i = 0; i < 9; i++) { const a = i / 9 * Math.PI * 2, r = .62 + R(i + 20) * .2; m.box([Math.cos(a) * r, .1, Math.sin(a) * r], [.42, .3 + R(i + 30) * .2, .36], [.1, .07, .08], { ry: a, rx: R(i + 40) * .5, gloss: .4 }); }
  for (let i = 0; i < 12; i++) { const a = i / 12 * Math.PI * 2 + .2, r = .95 + R(i + 50) * .3; shard([Math.cos(a) * r, .0, Math.sin(a) * r], [Math.cos(a) * .3, 1, Math.sin(a) * .3], .14 + R(i + 60) * .2, .05, C.ember, .8); }
  return m;
}


function glowCrystal(name, col, col2, S = 1, N = 6) {
  const m = new Mesh(name);
  const R = n => { let x = Math.sin(n * 91.7 + name.length * 13.1) * 43758.5453; return x - Math.floor(x); };
  const shard = (base, dir, L, r, c, e) => { const d = norm(dir), mid = add(base, mul(d, L * .7)), tip = add(base, mul(d, L)); m.seg(base, mid, r * .7, r, 6, [c[0] * .6, c[1] * .6, c[2] * .6], { emis: e * .5, gloss: .9, jit: .25 }); m.seg(mid, tip, r, 0, 6, c, { emis: e, gloss: .9, jit: .25, spin: .5 }); };
  shard([0, 0, 0], [.08, 1, .05], .95 * S, .15 * S, col, 1.3);
  if (S > 1.5) shard([.22 * S, 0, .1 * S], [.25, 1, .1], .7 * S, .12 * S, col2, 1.2);
  for (let i = 0; i < N; i++) { const a = i / N * Math.PI * 2 + R(i) * .8, k = .4 + R(i + 7) * .6, d = (.14 + (i % 3) * (S > 1.5 ? .06 : 0)) * S; shard([Math.cos(a) * d, 0, Math.sin(a) * d], [Math.cos(a) * (.4 + R(i + 3) * .6), 1, Math.sin(a) * (.4 + R(i + 5) * .6)], (.3 + k * .45) * S, (.06 + k * .06) * S, i % 2 ? col2 : col, 1); }
  for (let i = 0; i < N + 3; i++) { const a = i / (N + 3) * Math.PI * 2 + R(i + 60) * .9, d = (.16 + R(i + 20) * .3) * S, r = (.1 + R(i + 30) * .13) * S, t = .8 + R(i + 70) * .3; const base = [Math.cos(a) * d, -.06 * S, Math.sin(a) * d], top = add(base, mul(norm([Math.cos(a) * .5 + R(i + 80) - .5, 1, Math.sin(a) * .5 + R(i + 90) - .5]), r * (1.1 + R(i + 40) * .9))); m.seg(base, top, r * 1.15, r * (.2 + R(i + 50) * .45), 5, [.36 * t, .48 * t, .7 * t], { gloss: .15, jit: .22, spin: R(i + 95) * 6, sx: .8 + R(i + 99) * .5 }); }
  return m;
}

function rubble(name, n, spread, big, slope) {
  const m = new Mesh(name);
  const R = k => { let x = Math.sin(k * 78.233 + name.length * 37.7 + n) * 43758.5453; return x - Math.floor(x); };
  for (let i = 0; i < n; i++) {
    const a = R(i) * Math.PI * 2, d = Math.sqrt(R(i + 50)) * spread;
    let x = Math.cos(a) * d, z = Math.sin(a) * d * (slope ? .45 : 1);
    const lift = slope ? Math.max(0, (.45 - z) * slope) * (.5 + R(i + 9) * .5) : 0;
    const r = big * (.35 + R(i + 100) * .65) * (slope ? .6 + lift : 1), tone = .62 + R(i + 150) * .3;
    const tilt = [R(i + 200) - .5, 1, R(i + 250) - .5];
    const base = [x, lift - r * .25, z], top = add(base, mul(norm(tilt), r * (1 + R(i + 300) * .6)));
    m.seg(base, top, r, r * (.25 + R(i + 350) * .5), 5, [tone, tone, tone], { gloss: .1, jit: .22, spin: R(i + 400) * 6, sx: .8 + R(i + 450) * .5 });
  }
  return m;
}

function gear() {
  const out = [];
  let m = new Mesh('gear_boots');
  for (const x of [-.1, .1]) { m.seg([x, .06, 0], [x, .34, -.01], .062, .07, 6, C.wood, { gloss: .2 }); m.box([x, .04, .06], [.12, .08, .26], C.dark, { gloss: .2 }); m.box([x, .09, .14], [.11, .07, .1], C.wood, { gloss: .2 }); m.seg([x, .3, -.01], [x, .345, -.01], .075, .075, 6, C.red, { gloss: .1 }); m.box([x, .005, .06], [.13, .02, .28], C.iron, { metal: 1, gloss: .4 }); m.box([x + (x > 0 ? .07 : -.07), .2, -.02], [.012, .12, .05], C.cyan, { emis: 1, rx: -.5 }); }
  out.push(m);
  m = new Mesh('gear_magnet');
  for (const x of [-.09, .09]) { m.seg([x, .1, 0], [x, .28, 0], .04, .04, 6, C.red, { gloss: .4 }); m.seg([x, .0, 0], [x, .1, 0], .041, .041, 6, C.steel, { metal: 1, gloss: .7 }); }
  m.seg([-.09, .28, 0], [-.05, .36, 0], .04, .04, 6, C.red, { gloss: .4 }); m.seg([.09, .28, 0], [.05, .36, 0], .04, .04, 6, C.red, { gloss: .4 }); m.seg([-.055, .36, 0], [.055, .36, 0], .04, .04, 6, C.red, { gloss: .4 });
  for (const [x, y] of [[-.16, -.02], [.17, .0], [0, -.06]]) m.box([x, y, .02], [.035, .035, .035], C.gold, { metal: 1, gloss: .8, ry: .6, rx: .5 });
  out.push(m);
  m = new Mesh('gear_lamp');
  m.seg([0, .0, 0], [0, .12, 0], .16, .14, 8, [.8, .6, .15], { gloss: .5 }); m.seg([0, .12, 0], [0, .2, 0], .14, .06, 8, [.8, .6, .15], { gloss: .5 });
  m.box([0, .015, .13], [.3, .03, .12], [.7, .5, .12], { gloss: .4 });
  m.seg([0, .1, .13], [0, .1, .19], .05, .06, 8, C.iron, { metal: 1, gloss: .6 }); m.seg([0, .1, .19], [0, .1, .2], .05, .05, 8, C.warm, { emis: 1.4 });
  m.seg([0, .2, 0], [0, .22, 0], .03, .03, 6, C.iron, { metal: 1 });
  out.push(m);
  m = new Mesh('gear_shop');
  m.box([0, .13, 0], [.42, .26, .3], C.crate, { gloss: .15 }); m.box([0, .27, 0], [.44, .03, .32], C.dark);
  for (let i = 0; i < 4; i++) m.box([-.15 + i * .1, .32, 0], [.1, .03, .3], i % 2 ? C.red : C.cloth, { gloss: .05 });
  m.seg([.12, .34, .05], [.12, .5, .05], .012, .01, 5, C.brass, { metal: 1, gloss: .7 }); m.seg([.02, .49, .05], [.22, .49, .05], .008, .008, 4, C.brass, { metal: 1, gloss: .7 });
  for (const x of [.02, .22]) m.seg([x, .43, .05], [x, .42, .05], .045, .03, 6, C.brass, { metal: 1, gloss: .7 });
  m.box([0, .13, .155], [.1, .08, .012], C.brass, { metal: 1, gloss: .6 }); m.seg([-.14, .34, -.02], [-.14, .37, -.02], .04, .0, 5, C.gold, { metal: 1, gloss: .8 });
  out.push(m);
  m = new Mesh('gear_detector');
  m.seg([0, 0, 0], [0, .2, .02], .024, .028, 6, C.dark); m.box([0, .26, .04], [.16, .12, .08], [.28, .3, .36], { gloss: .4 });
  m.box([0, .27, .082], [.1, .06, .006], C.cyan, { emis: 1 }); m.seg([0, .32, .04], [0, .42, .1], .008, .008, 4, C.steel, { metal: 1 });
  m.seg([0, .42, .1], [0, .45, .16], .09, .02, 8, C.steel, { metal: 1, gloss: .7 }); m.seg([0, .445, .15], [0, .46, .18], .012, 0, 5, C.cyan, { emis: 1 });
  m.box([-.06, .2, .04], [.03, .03, .03], C.red, { emis: .6 }); m.box([.06, .2, .04], [.03, .03, .03], C.brass, { metal: 1 });
  out.push(m);
  m = new Mesh('gear_bag');
  m.seg([0, 0, 0], [0, .12, 0], .12, .17, 8, C.wood, { gloss: .15, sy: .75 }); m.seg([0, .12, 0], [0, .3, 0], .17, .13, 8, C.wood, { gloss: .15, sy: .75 }); m.seg([0, .3, 0], [0, .34, 0], .13, .07, 8, C.wood, { gloss: .15, sy: .75 });
  m.seg([0, .33, 0], [0, .36, 0], .075, .075, 8, C.rope, { sy: .75 }); m.seg([0, .36, 0], [0, .42, 0], .06, .1, 8, C.wood, { gloss: .15, sy: .75 });
  m.box([0, .16, .12], [.14, .1, .03], C.dark); m.box([0, .2, .137], [.04, .03, .01], C.brass, { metal: 1, gloss: .7 });
  for (const x of [-.1, .1]) m.seg([x, .3, -.1], [x, .06, -.11], .016, .016, 4, C.dark);
  m.seg([.04, .4, .03], [.05, .45, .04], .03, 0, 5, C.gold, { metal: 1, gloss: .8 }); m.seg([-.04, .4, 0], [-.05, .44, .0], .028, 0, 5, [.22, .62, .62], { metal: 1, gloss: .7 });
  out.push(m);
  return out;
}
const meshes = [];
for (let t = 1; t <= 5; t++) meshes.push(pickaxe(t), drill(t), charge(t));
meshes.push(counter(), lantern(), counter('counter_first', { roof: 'plain', plain: true, c1: [.5, .42, .36], c2: [.72, .74, .76], front: [.5, .38, .22] }), counter('counter_crystal', { c1: [.16, .34, .7], c2: [.72, .86, .95], post: C.iron, metal: true, top: [.3, .36, .46], front: [.2, .26, .4], lamp: C.cyan, crystals: true, emblem: C.cyan, emblemEmis: 1 }), counter('counter_deep', { roof: 'plates', post: C.iron, metal: true, top: C.iron, front: [.12, .1, .11], lamp: C.ember, vents: true, emblem: C.ember, emblemEmis: 1 }), lantern('lantern_crystal', C.cyan, [.16, .34, .7], C.iron), lantern('lantern_deep', C.ember, [.3, .3, .34], C.iron), elevator(), heartstone(), ...gear(), glowCrystal('crystal_warm', [1, .6, .2], [1, .8, .4]), glowCrystal('crystal_pink', [1, .35, .7], [.7, .4, 1]), glowCrystal('crystal_violet', [.62, .38, 1], [.3, .8, 1]), glowCrystal('crystal_giant_warm', [1, .6, .2], [1, .85, .45], 2.8, 11), glowCrystal('crystal_giant_pink', [1, .35, .7], [.75, .45, 1], 2.4, 10), glowCrystal('crystal_giant_violet', [.62, .38, 1], [.3, .85, 1], 3.1, 12), rubble('rubble_a', 7, .45, .14, 0), rubble('rubble_b', 12, .7, .1, 0), rubble('rubble_c', 4, .3, .22, 0), rubble('scree', 16, .5, .2, 1.1));
const out = resolve(here, 'out/props.json');
mkdirSync(dirname(out), { recursive: true });
writeFileSync(out, JSON.stringify({ meshes: meshes.map(m => ({ name: m.name, p: m.p, n: m.n, c: m.c, uv: m.uv })) }));
console.log(meshes.map(m => m.name + ':' + m.p.length / 9).join(' '));
