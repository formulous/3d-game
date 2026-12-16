'use strict';
(function () {
  const PI = Math.PI;
  const clamp = (x, a, b) => Math.min(b, Math.max(a, x));
  const lerp = (a, b, t) => a + (b - a) * t;
  const sstep = (a, b, x) => { const t = clamp((x - a) / (b - a), 0, 1); return t * t * (3 - 2 * t); };
  const add = (a, b) => [a[0] + b[0], a[1] + b[1], a[2] + b[2]];
  const sub = (a, b) => [a[0] - b[0], a[1] - b[1], a[2] - b[2]];
  const mul = (a, s) => [a[0] * s, a[1] * s, a[2] * s];
  const dot = (a, b) => a[0] * b[0] + a[1] * b[1] + a[2] * b[2];
  const cross = (a, b) => [a[1] * b[2] - a[2] * b[1], a[2] * b[0] - a[0] * b[2], a[0] * b[1] - a[1] * b[0]];
  const len = a => Math.hypot(a[0], a[1], a[2]);
  const norm = a => { const l = len(a) || 1; return [a[0] / l, a[1] / l, a[2] / l]; };
  const mix3 = (a, b, t) => [lerp(a[0], b[0], t), lerp(a[1], b[1], t), lerp(a[2], b[2], t)];

  function m4mul(a, b) {
    const o = new Float32Array(16);
    for (let c = 0; c < 4; c++) for (let r = 0; r < 4; r++) {
      o[c * 4 + r] = a[r] * b[c * 4] + a[4 + r] * b[c * 4 + 1] + a[8 + r] * b[c * 4 + 2] + a[12 + r] * b[c * 4 + 3];
    }
    return o;
  }
  const m4T = p => new Float32Array([1, 0, 0, 0, 0, 1, 0, 0, 0, 0, 1, 0, p[0], p[1], p[2], 1]);
  const m4S = s => new Float32Array([s, 0, 0, 0, 0, s, 0, 0, 0, 0, s, 0, 0, 0, 0, 1]);
  const m4RX = a => { const c = Math.cos(a), s = Math.sin(a); return new Float32Array([1, 0, 0, 0, 0, c, s, 0, 0, -s, c, 0, 0, 0, 0, 1]); };
  const m4RY = a => { const c = Math.cos(a), s = Math.sin(a); return new Float32Array([c, 0, -s, 0, 0, 1, 0, 0, s, 0, c, 0, 0, 0, 0, 1]); };
  const m4RZ = a => { const c = Math.cos(a), s = Math.sin(a); return new Float32Array([c, s, 0, 0, -s, c, 0, 0, 0, 0, 1, 0, 0, 0, 0, 1]); };
  const m4chain = (...ms) => ms.reduce((a, b) => m4mul(a, b));
  function m4persp(fovy, aspect, n, f) {
    const t = 1 / Math.tan(fovy / 2), o = new Float32Array(16);
    o[0] = t / aspect; o[5] = t; o[10] = (f + n) / (n - f); o[11] = -1; o[14] = 2 * f * n / (n - f);
    return o;
  }
  function m4ortho(l, r, b, t, n, f) {
    const o = new Float32Array(16);
    o[0] = 2 / (r - l); o[5] = 2 / (t - b); o[10] = -2 / (f - n);
    o[12] = -(r + l) / (r - l); o[13] = -(t + b) / (t - b); o[14] = -(f + n) / (f - n); o[15] = 1;
    return o;
  }
  function m4look(eye, target, up) {
    const z = norm(sub(eye, target)), x = norm(cross(up, z)), y = cross(z, x);
    return new Float32Array([x[0], y[0], z[0], 0, x[1], y[1], z[1], 0, x[2], y[2], z[2], 0, -dot(x, eye), -dot(y, eye), -dot(z, eye), 1]);
  }
  const m4pt = (m, p) => [m[0] * p[0] + m[4] * p[1] + m[8] * p[2] + m[12], m[1] * p[0] + m[5] * p[1] + m[9] * p[2] + m[13], m[2] * p[0] + m[6] * p[1] + m[10] * p[2] + m[14]];
  const m4dir = (m, p) => [m[0] * p[0] + m[4] * p[1] + m[8] * p[2], m[1] * p[0] + m[5] * p[1] + m[9] * p[2], m[2] * p[0] + m[6] * p[1] + m[10] * p[2]];

  function mulberry32(a) {
    return function () {
      a |= 0; a = a + 0x6D2B79F5 | 0;
      let t = Math.imul(a ^ a >>> 15, 1 | a);
      t = t + Math.imul(t ^ t >>> 7, 61 | t) ^ t;
      return ((t ^ t >>> 14) >>> 0) / 4294967296;
    };
  }
  function hash3(x, y, z) {
    let h = Math.imul(x, 374761393) ^ Math.imul(y, 668265263) ^ Math.imul(z, 1440662683);
    h = Math.imul(h ^ (h >>> 13), 1274126177);
    return ((h ^ (h >>> 16)) >>> 0) / 4294967295;
  }
  function vnoise(x, y, z) {
    const xi = Math.floor(x), yi = Math.floor(y), zi = Math.floor(z);
    let xf = x - xi, yf = y - yi, zf = z - zi;
    xf = xf * xf * (3 - 2 * xf); yf = yf * yf * (3 - 2 * yf); zf = zf * zf * (3 - 2 * zf);
    const h = (a, b, c) => hash3(xi + a, yi + b, zi + c);
    const x00 = lerp(h(0, 0, 0), h(1, 0, 0), xf), x10 = lerp(h(0, 1, 0), h(1, 1, 0), xf);
    const x01 = lerp(h(0, 0, 1), h(1, 0, 1), xf), x11 = lerp(h(0, 1, 1), h(1, 1, 1), xf);
    return lerp(lerp(x00, x10, yf), lerp(x01, x11, yf), zf);
  }
  const fbm = (x, y, z) => vnoise(x, y, z) * 0.65 + vnoise(x * 2.1 + 5.3, y * 2.1 + 3.1, z * 2.1 + 7.7) * 0.35;

  const C = hex => {
    const n = parseInt(hex.slice(1), 16);
    return [(n >> 16 & 255) / 255, (n >> 8 & 255) / 255, (n & 255) / 255].map(v => Math.pow(v, 2.2));
  };

  const ICO = (function () {
    const t = (1 + Math.sqrt(5)) / 2;
    const v = [[-1, t, 0], [1, t, 0], [-1, -t, 0], [1, -t, 0], [0, -1, t], [0, 1, t], [0, -1, -t], [0, 1, -t], [t, 0, -1], [t, 0, 1], [-t, 0, -1], [-t, 0, 1]].map(norm);
    const f = [[0, 11, 5], [0, 5, 1], [0, 1, 7], [0, 7, 10], [0, 10, 11], [1, 5, 9], [5, 11, 4], [11, 10, 2], [10, 7, 6], [7, 1, 8], [3, 9, 4], [3, 4, 2], [3, 2, 6], [3, 6, 8], [3, 8, 9], [4, 9, 5], [2, 4, 11], [6, 2, 10], [8, 6, 7], [9, 8, 1]];
    const v1 = v.slice(), f1 = [], cache = {};
    const mid = (a, b) => {
      const k = a < b ? a + '_' + b : b + '_' + a;
      if (cache[k] === undefined) { cache[k] = v1.length; v1.push(norm(add(v1[a], v1[b]))); }
      return cache[k];
    };
    for (const [a, b, c] of f) {
      const ab = mid(a, b), bc = mid(b, c), ca = mid(c, a);
      f1.push([a, ab, ca], [b, bc, ab], [c, ca, bc], [ab, bc, ca]);
    }
    return [{ v, f }, { v: v1, f: f1 }];
  })();

  function rot3(p, r) {
    let [x, y, z] = p;
    let c = Math.cos(r[0]), s = Math.sin(r[0]);
    [y, z] = [y * c - z * s, y * s + z * c];
    c = Math.cos(r[1]); s = Math.sin(r[1]);
    [x, z] = [x * c + z * s, -x * s + z * c];
    c = Math.cos(r[2]); s = Math.sin(r[2]);
    [x, y] = [x * c - y * s, x * s + y * c];
    return [x, y, z];
  }

  class MB {
    constructor(rnd) { this.d = []; this.rnd = rnd; }
    get n() { return this.d.length / 9; }
    v(p, c, m, s) { this.d.push(p[0], p[1], p[2], c[0] * s, c[1] * s, c[2] * s, m[0], m[1], m[2]); }
    tri(a, b, c, col, mat, sa = 1, sb = 1, sc = 1, vr = 0.13) {
      const f = 1 + (this.rnd() - 0.5) * 2 * vr;
      this.v(a, col, mat, sa * f); this.v(b, col, mat, sb * f); this.v(c, col, mat, sc * f);
    }
    quad(a, b, c, d, col, mat, sa = 1, sb = 1, sc = 1, sd = 1, vr = 0.13) {
      if (this.rnd() < 0.5) { this.tri(a, b, c, col, mat, sa, sb, sc, vr); this.tri(a, c, d, col, mat, sa, sc, sd, vr); }
      else { this.tri(a, b, d, col, mat, sa, sb, sd, vr); this.tri(b, c, d, col, mat, sb, sc, sd, vr); }
    }
    blob(c, r, sc, jit, col, mat, sub = 0, o = {}) {
      const rnd = this.rnd, ico = ICO[sub];
      const rot = o.rot || [rnd() * 6.3, rnd() * 6.3, rnd() * 6.3];
      const lo = o.lo === undefined ? 0.62 : o.lo, hi = o.hi === undefined ? 1.18 : o.hi;
      const P = [], S = [];
      for (const v of ico.v) {
        const k = 1 + (rnd() - 0.5) * 2 * jit;
        const p = rot3([v[0] * r * sc[0] * k, v[1] * r * sc[1] * k, v[2] * r * sc[2] * k], rot);
        S.push(lerp(lo, hi, clamp(p[1] / (r * Math.max(sc[1], 0.3)) * 0.5 + 0.5, 0, 1)));
        P.push(add(p, c));
      }
      for (const [a, b, d] of ico.f) this.tri(P[a], P[b], P[d], col, mat, S[a], S[b], S[d], o.vr === undefined ? 0.13 : o.vr);
    }
    spike(base, dir, length, rad, sides, col, mat, o = {}) {
      const rnd = this.rnd, d = norm(dir);
      const u = norm(cross(d, Math.abs(d[1]) < 0.9 ? [0, 1, 0] : [1, 0, 0])), w = cross(d, u);
      const r0 = o.r0 === undefined ? 0.8 : o.r0, mid = o.mid === undefined ? 0.65 : o.mid;
      const s0 = o.s0 === undefined ? 0.55 : o.s0, s1 = o.s1 === undefined ? 1.3 : o.s1, jit = o.jit || 0;
      const sm = (s0 + s1) / 2, a0 = rnd() * 6.3, A = [], B = [];
      for (let i = 0; i < sides; i++) {
        const a = a0 + i / sides * 2 * PI, cu = Math.cos(a), sv = Math.sin(a);
        const ra = rad * r0 * (1 + (rnd() - 0.5) * jit), rb = rad * (1 + (rnd() - 0.5) * jit);
        A.push(add(base, add(mul(u, cu * ra), mul(w, sv * ra))));
        B.push(add(add(base, mul(d, length * mid)), add(mul(u, cu * rb), mul(w, sv * rb))));
      }
      const tip = add(add(base, mul(d, length)), [(rnd() - 0.5) * rad * jit, 0, (rnd() - 0.5) * rad * jit]);
      for (let i = 0; i < sides; i++) {
        const j = (i + 1) % sides;
        this.quad(A[i], A[j], B[j], B[i], col, mat, s0, s0, sm, sm);
        this.tri(B[i], B[j], tip, col, mat, sm, sm, s1);
      }
    }
    gem(c, r, h, sides, col, mat, rot) {
      const ring = [], up = [];
      const X = p => add(rot3(p, rot), c);
      for (let i = 0; i < sides; i++) {
        const a = i / sides * 2 * PI;
        ring.push(X([Math.cos(a) * r, 0, Math.sin(a) * r]));
        up.push(X([Math.cos(a) * r * 0.55, h * 0.5, Math.sin(a) * r * 0.55]));
      }
      const top = X([0, h * 0.58, 0]), bot = X([0, -h * 0.8, 0]);
      for (let i = 0; i < sides; i++) {
        const j = (i + 1) % sides;
        this.tri(bot, ring[i], ring[j], col, mat, 0.5, 0.8, 0.8, 0.2);
        this.quad(ring[i], ring[j], up[j], up[i], col, mat, 0.9, 0.9, 1.2, 1.2, 0.2);
        this.tri(up[i], up[j], top, col, mat, 1.35, 1.35, 1.5, 0.1);
      }
    }
    box(M, h, col, mat) {
      const P = [];
      for (let i = 0; i < 8; i++) P.push(m4pt(M, [(i & 1 ? 1 : -1) * h[0], (i & 2 ? 1 : -1) * h[1], (i & 4 ? 1 : -1) * h[2]]));
      const q = (a, b, c, d, s) => this.quad(P[a], P[b], P[c], P[d], col, mat, s, s, s, s, 0.06);
      q(2, 3, 7, 6, 1.18); q(0, 1, 5, 4, 0.6); q(4, 5, 7, 6, 1.0); q(0, 1, 3, 2, 0.82); q(1, 5, 7, 3, 0.9); q(0, 4, 6, 2, 0.9);
    }
  }

  const VARIANTS = {
    A: {
      seed: 11, pitch: -0.13,
      wall: C('#8a5a44'), dark: C('#4b2c30'), floor: C('#6b4636'), chunk: C('#a06a4c'), pebble: C('#7a5040'),
      top: [1.12, 1.04, 0.92], under: [0.72, 0.66, 0.86],
      ore: [
        { col: C('#f07a2a'), e: 0.05, s: 1.0 },
        { col: C('#2fd3b6'), e: 0.35, s: 1.3 },
        { col: C('#ffd23e'), e: 0.9, s: 1.6 }
      ],
      key: { pos: [-1.25, 2.05, -1.95], target: [0.4, 1.0, -3.0], col: [1.0, 0.6, 0.24], int: 7.0, range: 9, flicker: 1 },
      pls: [
        { pos: [1.72, 0.42, -1.25], col: [1.0, 0.55, 0.2], int: 2.2, range: 5, flicker: 1 },
        { pos: [0.2, 1.5, 1.0], col: [0.75, 0.45, 0.55], int: 1.0, range: 7 }
      ],
      sky: [0.075, 0.05, 0.09], gnd: [0.07, 0.035, 0.03], fog: [0.02, 0.008, 0.012], fogD: 0.075, clearA: 0,
      rim: [1.0, 0.55, 0.25], moss: 0, mossCol: [0, 0, 0], exp: 1.15,
      bloom: 0.85, thr: 0.62, sat: 1.12, vig: 0.75,
      dust: [0.55, 0.38, 0.28], spark: [1.0, 0.75, 0.3], mote: [1.0, 0.7, 0.35], moteN: 26, moteA: 0.35
    },
    B: {
      seed: 23, pitch: -0.13,
      wall: C('#4a4f8c'), dark: C('#252852'), floor: C('#383c74'), chunk: C('#5d62a8'), pebble: C('#454a86'),
      top: [0.95, 1.05, 1.15], under: [0.8, 0.66, 0.95],
      ore: [
        { col: C('#6fd8ff'), e: 0.3, s: 1.2 },
        { col: C('#8438ff'), e: 0.6, s: 1.4 },
        { col: C('#ff3aa0'), e: 1.0, s: 1.6 }
      ],
      key: { pos: [1.15, 2.45, -2.0], target: [-0.3, 0.9, -2.9], col: [0.35, 0.85, 1.0], int: 6.0, range: 9 },
      pls: [
        { pos: [-1.85, 0.75, -1.9], col: [1.0, 0.3, 0.8], int: 3.4, range: 5.5 },
        { pos: [2.0, 0.7, -0.9], col: [0.3, 0.9, 1.0], int: 1.6, range: 4.5 },
        { pos: [0, 1.5, 1.0], col: [0.45, 0.35, 0.9], int: 1.1, range: 7 }
      ],
      sky: [0.045, 0.055, 0.14], gnd: [0.05, 0.025, 0.09], fog: [0.012, 0.012, 0.05], fogD: 0.085, clearA: 0,
      rim: [0.45, 0.8, 1.0], moss: 0, mossCol: [0, 0, 0], exp: 1.2,
      bloom: 1.25, thr: 0.55, sat: 1.18, vig: 0.8,
      dust: [0.4, 0.42, 0.7], spark: [0.6, 0.95, 1.0], mote: [0.5, 0.95, 1.0], moteN: 46, moteA: 0.6,
      crystal: C('#4fe3ff'), crystal2: C('#ff5ad0')
    },
    C: {
      seed: 37, pitch: -0.1,
      wall: C('#c98652'), dark: C('#87503c'), floor: C('#b57d50'), chunk: C('#e6a35c'), pebble: C('#bf8a58'),
      top: [1.1, 1.06, 0.95], under: [0.74, 0.8, 0.98],
      ore: [
        { col: C('#d8402c'), e: 0.05, s: 1.1 },
        { col: C('#2a86f0'), e: 0.25, s: 1.5 },
        { col: C('#ffc21a'), e: 0.55, s: 1.7 }
      ],
      key: { dir: norm([-0.22, -1, -0.5]), center: [0, 1.2, -2.2], col: [1.0, 0.9, 0.7], int: 3.1 },
      pls: [
        { pos: [0, 1.6, 1.2], col: [0.6, 0.8, 1.0], int: 1.3, range: 8 }
      ],
      sky: [0.2, 0.3, 0.44], gnd: [0.26, 0.15, 0.1], fog: [0.5, 0.72, 0.82], fogD: 0.016, clearA: 0.75,
      clear: [0.72, 0.92, 1.0],
      rim: [0.9, 0.95, 1.0], moss: 1, mossCol: C('#6aa636'), exp: 1.0,
      bloom: 0.6, thr: 0.74, sat: 1.3, vig: 0.5,
      dust: [0.85, 0.72, 0.55], spark: [1.0, 0.9, 0.6], mote: [1.0, 0.95, 0.75], moteN: 40, moteA: 0.55,
      leaf: C('#58a832'), leaf2: C('#8fd04a')
    }
  };

  const WALL_Z = -3.0, VCX = 0, VCY = 1.32, VRX = 1.75, VRY = 1.0;

  function buildScene(key) {
    const V = VARIANTS[key];
    const rnd = mulberry32(V.seed * 7919);
    const R = (a, b) => a + (b - a) * rnd();
    const st = new MB(rnd), dy = new MB(rnd);
    const ROCK = [0, 1, 0], DROCK = [0, 0.9, 0], PLAIN = [0, 0, 0], METAL = [0, 0, 0.8];
    const oreMat = t => [V.ore[t].e, 0, V.ore[t].s];
    const sd = V.seed * 3.7;

    const floorY = (x, z) => 0.04 + 0.09 * vnoise(x * 1.3 + sd, 0, z * 1.3) + 0.55 * sstep(1.7, 2.9, Math.abs(x));
    const shellRaw = (th, z) => {
      const n = fbm(Math.cos(th) * 1.6 + sd, Math.sin(th) * 1.6, z * 0.55);
      const rr = 1 + (n - 0.5) * 0.6;
      return { p: [Math.cos(th) * 3.25 * rr, 1.2 + Math.sin(th) * 2.05 * rr, z], n };
    };
    const wallBase = (x, y) => WALL_Z + (fbm(x * 0.9 + sd, y * 0.9, 3.3) - 0.5) * 0.5 + 0.07 * x * x;
    const recess = (x, y) => {
      const e = Math.pow((x - VCX) / VRX, 2) + Math.pow((y - VCY) / VRY, 2);
      return 1 - sstep(0.8, 1.2, e);
    };
    const wallZ = (x, y) => wallBase(x, y) - recess(x, y) * 0.5;

    const NT = 32, NZ = 14, Z0 = 2.6, Z1 = -3.8;
    const SP = [];
    for (let j = 0; j <= NZ; j++) {
      const row = [];
      for (let i = 0; i < NT; i++) {
        const th = (i + (j % 2) * 0.5) / NT * 2 * PI + R(-0.04, 0.04);
        const z = lerp(Z0, Z1, j / NZ) + R(-0.12, 0.12);
        const s = shellRaw(th, z);
        const fy = floorY(s.p[0], z);
        let fl = false;
        if (s.p[1] < fy + 0.05) { s.p[1] = fy; fl = true; }
        row.push({ p: s.p, n: s.n, fl, fy });
      }
      SP.push(row);
    }
    const holeShell = (th, z) => key === 'C' && th > 0.36 * PI && th < 0.63 * PI && z < -1.0;
    for (let j = 0; j < NZ; j++) for (let i = 0; i < NT; i++) {
      const a = SP[j][i], b = SP[j][(i + 1) % NT], c = SP[j + 1][(i + 1) % NT], d = SP[j + 1][i];
      const th = (i + 0.75) / NT * 2 * PI, z = lerp(Z0, Z1, (j + 0.5) / NZ);
      if (holeShell(th, z)) continue;
      const allFl = a.fl && b.fl && c.fl && d.fl;
      const sh = q => q.fl ? 0.95 - 0.3 * sstep(1.3, 2.5, Math.abs(q.p[0])) : (0.7 + 0.5 * (1 - q.n)) * (0.6 + 0.4 * sstep(0, 0.9, q.p[1] - q.fy));
      const col = allFl ? V.floor : mix3(V.dark, V.wall, sstep(0.2, 2.2, (a.p[1] + c.p[1]) / 2));
      st.quad(a.p, b.p, c.p, d.p, col, ROCK, sh(a), sh(b), sh(c), sh(d));
    }

    const NX = 22, NY = 12, WX0 = -4.0, WX1 = 4.0, WY0 = -0.3, WY1 = 4.0;
    const WP = [];
    for (let iy = 0; iy <= NY; iy++) {
      const row = [];
      for (let ix = 0; ix <= NX; ix++) {
        const x = lerp(WX0, WX1, ix / NX) + R(-0.1, 0.1), y = lerp(WY0, WY1, iy / NY) + R(-0.1, 0.1);
        row.push({ p: [x, y, wallZ(x, y) + R(-0.05, 0.05)], r: recess(x, y), n: fbm(x * 0.9 + sd, y * 0.9, 3.3) });
      }
      WP.push(row);
    }
    const notch = (x, y) => key === 'C' && y > 2.62 + 0.22 * Math.sin(x * 3.1) && Math.abs(x - 0.3) < 1.7;
    for (let iy = 0; iy < NY; iy++) for (let ix = 0; ix < NX; ix++) {
      const a = WP[iy][ix], b = WP[iy][ix + 1], c = WP[iy + 1][ix + 1], d = WP[iy + 1][ix];
      const cx = (a.p[0] + c.p[0]) / 2, cy = (a.p[1] + c.p[1]) / 2;
      if (notch(cx, cy)) continue;
      const rr = (a.r + b.r + c.r + d.r) / 4;
      const col = mix3(mix3(V.dark, V.wall, sstep(0.1, 1.6, cy)), V.dark, rr * 0.75);
      const sh = q => (0.72 + 0.5 * q.n) * (1 - q.r * 0.3) * (0.6 + 0.4 * sstep(0, 0.8, q.p[1]));
      st.quad(a.p, b.p, c.p, d.p, col, ROCK, sh(a), sh(b), sh(c), sh(d));
    }

    const oreAt = (mb, t, c, dir, scale) => {
      const o = V.ore[t], m = oreMat(t);
      if (t === 0) {
        const k = 2 + (rnd() < 0.5 ? 1 : 0);
        for (let i = 0; i < k; i++) mb.blob(add(c, [R(-0.07, 0.07) * scale, R(-0.07, 0.07) * scale, R(-0.02, 0.03) * scale]), R(0.06, 0.1) * scale, [1, R(0.7, 1), R(0.7, 1)], 0.28, o.col, m, 0, { lo: 0.7, hi: 1.25 });
      } else if (t === 1) {
        const k = 3;
        for (let i = 0; i < k; i++) mb.spike(add(c, [R(-0.06, 0.06) * scale, R(-0.06, 0.06) * scale, -0.04 * scale]), add(dir, [R(-0.55, 0.55), R(-0.4, 0.6), 0]), R(0.17, 0.27) * scale, R(0.045, 0.065) * scale, 6, o.col, m, { s0: 0.5, s1: 1.45 });
      } else {
        mb.gem(add(c, mul(dir, 0.05 * scale)), 0.115 * scale, 0.24 * scale, 6, o.col, m, [PI / 2 + R(-0.4, 0.4), R(0, 6), R(-0.3, 0.3)]);
        for (let i = 0; i < 2; i++) mb.spike(add(c, [R(-0.12, 0.12) * scale, R(-0.12, 0.12) * scale, -0.03]), add(dir, [R(-0.7, 0.7), R(-0.5, 0.7), 0]), R(0.12, 0.18) * scale, 0.04 * scale, 5, o.col, m, { s0: 0.5, s1: 1.4 });
      }
    };

    for (let i = 0; i < 9; i++) {
      const a = R(0, 6.3), r = Math.sqrt(rnd()) * 0.8;
      const x = VCX + Math.cos(a) * r * VRX, y = VCY + Math.sin(a) * r * VRY;
      oreAt(st, rnd() < 0.6 ? 0 : 1, [x, y, wallZ(x, y) + 0.03], [0, 0, 1], 0.8);
    }

    const objs = [], chunks = [];
    const veinY = x => VCY + 0.32 * x + 0.24 * Math.sin(x * 2.1 + V.seed);
    let t3 = 0;
    const SX = 0.5, SY = 0.44;
    for (let r = -3; r <= 3; r++) for (let c = -5; c <= 5; c++) {
      const x = VCX + (c + (r & 1) * 0.5) * SX + R(-0.07, 0.07), y = VCY + r * SY + R(-0.06, 0.06);
      const e = Math.pow((x - VCX) / VRX, 2) + Math.pow((y - VCY) / VRY, 2);
      if (e > 0.98) continue;
      const first = dy.n;
      const sc = [R(0.36, 0.42), R(0.32, 0.38), R(0.26, 0.32)];
      dy.blob([0, 0, 0], 1, sc, 0.2, V.chunk, DROCK, 1, { rot: [R(-0.3, 0.3), R(-0.3, 0.3), R(0, 6.3)], lo: 0.7, hi: 1.15 });
      const dv = Math.abs(y - veinY(x)), tiers = [];
      const u = rnd();
      if (dv < 0.2 && u > 0.35 && t3 < 4) { tiers.push(2); t3++; }
      else if (dv < 0.42) { tiers.push(1); if (u > 0.5) tiers.push(0); }
      else if (dv < 0.8 ? u > 0.2 : u > 0.72) { tiers.push(0); if (u > 0.8) tiers.push(0); }
      tiers.forEach((t, i) => oreAt(dy, t, [R(-0.14, 0.14) + (i ? 0.14 : 0) * (rnd() < 0.5 ? -1 : 1), R(-0.12, 0.12), sc[2] * 0.72], [0, 0, 1], 1));
      const ch = { kind: 'chunk', first, count: dy.n - first, pos: [x, y, wallBase(x, y) - 0.1], home: null, tiers, alive: true, jig: 0, breakAt: 1e9, debris: [] };
      const mk = (kind, tier, build, rad) => {
        const f = dy.n; build();
        const o = { kind, tier, first: f, count: dy.n - f, active: false, pos: [0, 0, 0], vel: [0, 0, 0], rot: [0, 0, 0], av: [0, 0, 0], scale: 1, rad, rest: false, cStart: -1, c0: null };
        ch.debris.push(o); objs.push(o);
      };
      const ns = 3 + (rnd() < 0.5 ? 1 : 0);
      for (let i = 0; i < ns; i++) {
        const rr = R(0.07, 0.15);
        mk('shard', -1, () => dy.blob([0, 0, 0], rr, [1, R(0.6, 0.9), R(0.6, 1)], 0.3, V.chunk, DROCK, 0, { lo: 0.75, hi: 1.15 }), rr);
      }
      for (const t of tiers) {
        const k = t === 2 ? 1 : 2;
        for (let i = 0; i < k; i++) {
          if (t === 0) mk('ore', 0, () => dy.blob([0, 0, 0], 0.085, [1, 0.85, 0.9], 0.28, V.ore[0].col, oreMat(0), 0, { lo: 0.7, hi: 1.25 }), 0.08);
          else if (t === 1) mk('ore', 1, () => {
            dy.spike([0, -0.1, 0], [0, 1, 0], 0.24, 0.055, 6, V.ore[1].col, oreMat(1), { s0: 0.6, s1: 1.45 });
            dy.spike([0, -0.1, 0], [0.5, -1, 0.2], 0.1, 0.05, 6, V.ore[1].col, oreMat(1), { s0: 0.6, s1: 1.2, r0: 1 });
          }, 0.07);
          else mk('ore', 2, () => dy.gem([0, 0, 0], 0.13, 0.27, 6, V.ore[2].col, oreMat(2), [0, 0, 0]), 0.12);
        }
        if (t === 2) mk('ore', 1, () => dy.spike([0, -0.08, 0], [0, 1, 0], 0.2, 0.05, 6, V.ore[1].col, oreMat(1), { s0: 0.6, s1: 1.45 }), 0.06);
      }
      chunks.push(ch);
    }

    for (let i = 0; i < 26; i++) {
      const x = R(-3.0, 3.0), big = rnd() < 0.3;
      if (Math.abs(x) < 1.5 && big) continue;
      const r = big ? R(0.35, 0.6) : R(0.14, 0.3), z = WALL_Z + 0.07 * x * x + R(0.15, 0.6);
      st.blob([x, floorY(x, z) + r * 0.35, z], r, [R(0.9, 1.3), R(0.6, 0.9), R(0.8, 1.1)], 0.22, mix3(V.wall, V.dark, R(0, 0.5)), ROCK, big ? 1 : 0);
    }
    for (const sgn of [-1, 1]) for (let i = 0; i < 9; i++) {
      const z = R(-2.6, 0.4), x = sgn * R(2.0, 2.9), r = R(0.25, 0.75);
      st.blob([x, floorY(x, z) + r * 0.3, z], r, [R(0.8, 1.1), R(0.7, 1.3), R(0.8, 1.2)], 0.22, mix3(V.wall, V.dark, R(0.1, 0.6)), ROCK, r > 0.45 ? 1 : 0);
    }
    for (let i = 0; i < 70; i++) {
      const x = R(-2.3, 2.3), z = R(-2.9, -0.5), r = R(0.03, 0.09);
      st.blob([x, floorY(x, z) + r * 0.4, z], r, [1, R(0.5, 0.8), 1], 0.3, mix3(V.pebble, V.chunk, rnd()), ROCK, 0);
    }
    for (let i = 0; i < 7; i++) {
      const x = R(-1.9, 1.9), z = R(-2.7, -1.5);
      const t = rnd() < 0.75 ? 0 : 1, f = floorY(x, z);
      if (t === 0) st.blob([x, f + 0.05, z], 0.07, [1, 0.8, 0.9], 0.28, V.ore[0].col, oreMat(0), 0, { lo: 0.7, hi: 1.25 });
      else st.spike([x, f + 0.03, z], [R(-1, 1), 0.25, R(-1, 1)], 0.2, 0.05, 6, V.ore[1].col, oreMat(1), { s0: 0.6, s1: 1.4 });
    }
    for (let i = 0; i < 20; i++) {
      const th = R(0.2, 0.8) * PI, z = R(-3.2, -0.2);
      if (holeShell(th, z - 0.2) || holeShell(th, z + 0.2)) continue;
      const s = shellRaw(th, z), L = R(0.3, 1.0);
      st.spike(add(s.p, [0, 0.2, 0]), [R(-0.12, 0.12), -1, R(-0.12, 0.12)], L + 0.2, R(0.1, 0.2), 5, mix3(V.wall, V.dark, R(0.2, 0.7)), ROCK, { r0: 1.25, mid: 0.45, s0: 0.75, s1: 1.0, jit: 0.4 });
    }
    for (let i = 0; i < 9; i++) {
      const sgn = rnd() < 0.5 ? -1 : 1, x = sgn * R(1.7, 2.6), z = R(-2.8, -0.3), L = R(0.3, 0.9);
      st.spike([x, floorY(x, z) - 0.1, z], [R(-0.1, 0.1), 1, R(-0.1, 0.1)], L, R(0.1, 0.18), 5, mix3(V.wall, V.dark, R(0.1, 0.5)), ROCK, { r0: 1.3, mid: 0.4, s0: 0.7, s1: 1.15, jit: 0.4 });
    }
    for (let i = 0; i < 16; i++) {
      const th = (rnd() < 0.5 ? R(0.02, 0.3) : R(0.7, 0.98)) * PI, z = R(-3.0, -0.6);
      const s = shellRaw(th, z), inw = norm(sub([0, 1.2, z], s.p));
      oreAt(st, rnd() < 0.7 ? 0 : 1, add(s.p, mul(inw, 0.02)), inw, 0.9);
    }

    const halos = [], shafts = [];
    if (key === 'A') {
      const WOOD = C('#8f5a2a'), WOOD2 = C('#6e421f'), IRON = C('#3a3238');
      st.box(m4chain(m4T([-2.2, 1.35, -2.35]), m4RZ(0.04), m4RY(0.2)), [0.1, 1.4, 0.1], WOOD, PLAIN);
      st.box(m4chain(m4T([2.25, 1.35, -2.3]), m4RZ(-0.05), m4RY(-0.3)), [0.1, 1.4, 0.1], WOOD2, PLAIN);
      st.box(m4chain(m4T([0, 2.72, -2.33]), m4RZ(0.025)), [2.5, 0.1, 0.11], WOOD, PLAIN);
      st.box(m4chain(m4T([-1.85, 2.38, -2.33]), m4RZ(0.8)), [0.34, 0.05, 0.06], WOOD2, PLAIN);
      st.box(m4chain(m4T([1.9, 2.38, -2.3]), m4RZ(-0.8)), [0.34, 0.05, 0.06], WOOD, PLAIN);
      const lantern = (p, hang) => {
        if (hang) st.box(m4T([p[0], p[1] + 0.3, p[2]]), [0.008, 0.2, 0.008], IRON, METAL);
        st.box(m4T([p[0], p[1] + 0.1, p[2]]), [0.075, 0.018, 0.075], IRON, METAL);
        st.box(m4T([p[0], p[1] - 0.1, p[2]]), [0.075, 0.018, 0.075], IRON, METAL);
        st.spike([p[0], p[1] + 0.11, p[2]], [0, 1, 0], 0.08, 0.06, 4, IRON, METAL, { r0: 1.2, mid: 0.3 });
        st.box(m4T(p), [0.05, 0.085, 0.05], [1.0, 0.62, 0.2], [2.2, 0, 0]);
        for (let i = 0; i < 4; i++) st.box(m4T([p[0] + (i & 1 ? 0.068 : -0.068), p[1], p[2] + (i & 2 ? 0.068 : -0.068)]), [0.007, 0.09, 0.007], IRON, METAL);
        halos.push({ p, size: 0.55, col: [1.0, 0.6, 0.22], a: 0.5, flicker: 1 });
      };
      lantern([-1.25, 2.12, -2.02], true);
      st.box(m4chain(m4T([2.02, floorY(2.02, -1.75) + 0.24, -1.75]), m4RY(0.45)), [0.34, 0.24, 0.3], WOOD, PLAIN);
      st.box(m4chain(m4T([2.02, floorY(2.02, -1.75) + 0.5, -1.75]), m4RY(0.45)), [0.36, 0.025, 0.32], WOOD2, PLAIN);
      for (let i = 0; i < 6; i++) st.blob([2.02 + R(-0.2, 0.2), floorY(2.02, -1.75) + 0.58 + R(0, 0.06), -1.75 + R(-0.16, 0.16)], R(0.07, 0.1), [1, 0.8, 0.9], 0.28, V.ore[i % 3 === 2 ? 2 : 0].col, oreMat(i % 3 === 2 ? 2 : 0), 0);
      lantern([1.72, floorY(1.72, -1.25) + 0.13, -1.25], false);
      for (let i = 0; i < 4; i++) st.box(m4chain(m4T([-1.2 + i * 0.75 + R(-0.1, 0.1), floorY(0, -2.0) + 0.0, -1.2 + R(-0.05, 0.05)]), m4RY(R(-0.15, 0.15))), [0.09, 0.035, 0.75], WOOD2, PLAIN);
    }
    const cluster = (base, dir, n, size, col, e) => {
      for (let i = 0; i < n; i++) {
        const d = norm(add(norm(dir), [R(-0.6, 0.6), R(-0.6, 0.6), R(-0.6, 0.6)]));
        const L = size * (i === 0 ? 1 : R(0.4, 0.8));
        st.spike(add(base, [R(-0.1, 0.1) * size, R(-0.05, 0.05), R(-0.1, 0.1) * size]), i === 0 ? dir : d, L, L * R(0.16, 0.22), 6, col, [e, 0, 1.4], { s0: 0.45, s1: 1.5, r0: 0.75, mid: 0.72 });
      }
    };
    if (key === 'B') {
      const kp = V.key.pos;
      cluster([kp[0] + 0.25, kp[1] + 0.75, kp[2] - 0.1], [-0.25, -1, 0.05], 7, 0.75, V.crystal, 1.3);
      halos.push({ p: [kp[0] + 0.1, kp[1] + 0.3, kp[2]], size: 1.0, col: [0.3, 0.85, 1.0], a: 0.4 });
      cluster([-2.05, floorY(-2.05, -2.0) - 0.05, -2.0], [0.3, 1, 0.15], 7, 0.95, V.crystal2, 1.2);
      halos.push({ p: [-1.9, 0.7, -1.9], size: 1.0, col: [1.0, 0.3, 0.8], a: 0.38 });
      cluster([2.2, floorY(2.2, -0.95) - 0.05, -0.95], [-0.25, 1, -0.1], 5, 0.7, V.crystal, 1.1);
      halos.push({ p: [2.05, 0.75, -0.95], size: 0.7, col: [0.3, 0.85, 1.0], a: 0.3 });
      for (let i = 0; i < 14; i++) {
        const th = R(0, 1) * PI, z = R(-3.3, -0.4);
        const s = shellRaw(th, z), inw = norm(sub([0, 1.2, z], s.p));
        const pink = rnd() < 0.35;
        cluster(add(s.p, mul(inw, -0.05)), inw, 3, R(0.2, 0.42), pink ? V.crystal2 : V.crystal, 0.9);
        if (i < 6) halos.push({ p: add(s.p, mul(inw, 0.15)), size: 0.35, col: pink ? [1, 0.3, 0.8] : [0.3, 0.85, 1.0], a: 0.22 });
      }
      for (let i = 0; i < 46; i++) {
        const th = R(-0.1, 1.1) * PI, z = R(-3.4, 0.2);
        const s = shellRaw(th, z), inw = norm(sub([0, 1.2, z], s.p));
        st.blob(add(s.p, mul(inw, 0.03)), R(0.02, 0.05), [1, 1, 1], 0.2, rnd() < 0.3 ? V.crystal2 : [0.3, 1.0, 0.75], [1.0, 0, 0], 0);
      }
      for (let i = 0; i < 12; i++) {
        const x = R(-3.2, 3.2), y = R(0.3, 3.0);
        if (recess(x, y) > 0.05) continue;
        cluster([x, y, wallZ(x, y) - 0.03], [R(-0.3, 0.3), R(-0.2, 0.4), 1], 3, R(0.18, 0.35), rnd() < 0.4 ? V.crystal2 : V.crystal, 0.9);
      }
    }
    if (key === 'C') {
      for (let i = 0; i < 30; i++) {
        const x = 0.3 + R(-1.9, 1.9), y = 2.62 + 0.22 * Math.sin(x * 3.1) + R(-0.12, 0.18);
        const zb = wallZ(x, y);
        const r = R(0.1, 0.24);
        st.blob([x, y, zb + R(0, 0.15)], r, [1.2, 0.7, 1], 0.3, rnd() < 0.5 ? V.leaf : V.leaf2, PLAIN, 0, { lo: 0.6, hi: 1.25 });
        if (rnd() < 0.6) {
          const L = R(0.35, 1.25), z = zb + R(0.1, 0.25);
          st.spike([x, y + 0.05, z], [R(-0.08, 0.08), -1, R(-0.02, 0.06)], L, 0.022, 3, V.leaf, PLAIN, { r0: 1, mid: 0.8, s0: 1.0, s1: 0.8 });
          const nl = Math.floor(L / 0.16);
          for (let k = 1; k <= nl; k++) st.blob([x + R(-0.05, 0.05), y - k * 0.16, z + R(-0.02, 0.04)], R(0.035, 0.06), [1, 0.5, 1], 0.3, rnd() < 0.5 ? V.leaf : V.leaf2, PLAIN, 0, { lo: 0.7, hi: 1.25 });
        }
      }
      for (let i = 0; i < 22; i++) {
        const th = (rnd() < 0.5 ? R(0.3, 0.37) : R(0.62, 0.7)) * PI, z = R(-3.4, -1.0);
        const s = shellRaw(th, z);
        st.blob(add(s.p, [0, -0.05, 0]), R(0.14, 0.3), [1.2, 0.6, 1.2], 0.3, rnd() < 0.5 ? V.leaf : V.leaf2, PLAIN, 0, { lo: 0.6, hi: 1.25 });
        if (rnd() < 0.5) st.spike(add(s.p, [0, -0.05, 0]), [R(-0.06, 0.06), -1, R(-0.06, 0.06)], R(0.4, 1.3), 0.022, 3, V.leaf, PLAIN, { r0: 1, mid: 0.8, s0: 1, s1: 0.8 });
      }
      for (let i = 0; i < 16; i++) {
        const x = R(-2.4, 2.4), z = R(-2.85, -0.9), f = floorY(x, z);
        const n = 4 + Math.floor(rnd() * 3);
        for (let k = 0; k < n; k++) st.spike([x, f, z], [R(-0.9, 0.9), 1, R(-0.9, 0.9)], R(0.12, 0.26), 0.035, 3, rnd() < 0.5 ? V.leaf : V.leaf2, PLAIN, { r0: 0.5, mid: 0.5, s0: 0.7, s1: 1.3 });
      }
      const d = V.key.dir;
      for (let i = 0; i < 7; i++) {
        const top = [R(-0.9, 1.3), 3.5, R(-3.1, -1.3)];
        shafts.push({ top, bot: add(top, mul(d, 3.9)), w0: R(0.12, 0.3), w1: R(0.3, 0.6), a: R(0.04, 0.09), ph: R(0, 6.3) });
      }
    }

    const pickFirst = dy.n;
    {
      const WOOD = C('#9a6a3a'), STEEL = C('#8e98a8'), DARK = C('#4a4f5c');
      dy.box(m4T([0, 0.36, 0]), [0.021, 0.4, 0.027], WOOD, PLAIN);
      dy.box(m4T([0, -0.02, 0]), [0.026, 0.03, 0.032], C('#5a3a20'), PLAIN);
      dy.box(m4T([0, 0.76, 0]), [0.034, 0.045, 0.06], DARK, METAL);
      dy.spike([0, 0.765, -0.05], [0, -0.3, -1], 0.34, 0.04, 4, STEEL, [0, 0, 1.2], { r0: 1, mid: 0.45, s0: 0.75, s1: 1.4 });
      dy.spike([0, 0.765, 0.05], [0, -0.3, 1], 0.3, 0.04, 4, STEEL, [0, 0, 1.2], { r0: 1, mid: 0.45, s0: 0.75, s1: 1.2 });
    }
    const pick = { first: pickFirst, count: dy.n - pickFirst };

    return { V, st: new Float32Array(st.d), dy: new Float32Array(dy.d), chunks, objs, pick, halos, shafts, floorY, wallBase };
  }

  function makeStoneTex() {
    const S = 512, cv = document.createElement('canvas');
    cv.width = cv.height = S;
    const g = cv.getContext('2d'), rnd = mulberry32(4242), R = (a, b) => a + (b - a) * rnd();
    g.fillStyle = '#7e7e7e'; g.fillRect(0, 0, S, S);
    const wrap = fn => { for (const dx of [-S, 0, S]) for (const dy of [-S, 0, S]) { g.save(); g.translate(dx, dy); fn(); g.restore(); } };
    for (let i = 0; i < 46; i++) {
      const x = R(0, S), y = R(0, S), r = R(40, 150), v = rnd() < 0.5 ? 50 : 205, a = R(0.12, 0.3);
      wrap(() => {
        const gr = g.createRadialGradient(x, y, 0, x, y, r);
        gr.addColorStop(0, `rgba(${v},${v},${v},${a})`); gr.addColorStop(1, `rgba(${v},${v},${v},0)`);
        g.fillStyle = gr; g.fillRect(x - r, y - r, 2 * r, 2 * r);
      });
    }
    g.lineCap = 'round';
    for (let i = 0; i < 620; i++) {
      const x = R(0, S), y = R(0, S), ang = -0.75 + R(-0.55, 0.55) + (rnd() < 0.15 ? 1.5 : 0), L = R(18, 74), w = R(4, 19);
      const v = Math.floor(rnd() < 0.5 ? R(70, 118) : R(140, 205)), a = R(0.1, 0.3);
      const ex = x + Math.cos(ang) * L, ey = y + Math.sin(ang) * L, mx = (x + ex) / 2 + R(-9, 9), my = (y + ey) / 2 + R(-9, 9);
      wrap(() => { g.strokeStyle = `rgba(${v},${v},${v},${a})`; g.lineWidth = w; g.beginPath(); g.moveTo(x, y); g.quadraticCurveTo(mx, my, ex, ey); g.stroke(); });
    }
    for (let i = 0; i < 16; i++) {
      let x = R(0, S), y = R(0, S), ang = R(0, 6.3);
      const pts = [[x, y]], n = 3 + Math.floor(rnd() * 5);
      for (let k = 0; k < n; k++) { ang += R(-0.8, 0.8); const L = R(14, 44); x += Math.cos(ang) * L; y += Math.sin(ang) * L; pts.push([x, y]); }
      const path = (ox, oy) => { g.beginPath(); pts.forEach((p, k) => k ? g.lineTo(p[0] + ox, p[1] + oy) : g.moveTo(p[0] + ox, p[1] + oy)); g.stroke(); };
      wrap(() => {
        g.lineJoin = 'round';
        g.strokeStyle = 'rgba(235,235,235,0.32)'; g.lineWidth = 3; path(1.8, 2.4);
        g.strokeStyle = 'rgba(28,28,28,0.6)'; g.lineWidth = 2.4; path(0, 0);
      });
    }
    for (let i = 0; i < 90; i++) {
      const x = R(0, S), y = R(0, S), s = R(4, 13), a0 = R(0, 6.3), v = rnd() < 0.65 ? 225 : 45;
      wrap(() => {
        g.fillStyle = `rgba(${v},${v},${v},${R(0.14, 0.32)})`; g.beginPath();
        for (let k = 0; k < 3; k++) { const a = a0 + k * 2.1 + R(-0.4, 0.4), r = s * R(0.6, 1.2); k ? g.lineTo(x + Math.cos(a) * r, y + Math.sin(a) * r) : g.moveTo(x + Math.cos(a) * r, y + Math.sin(a) * r); }
        g.fill();
      });
    }
    for (let i = 0; i < 420; i++) {
      const v = rnd() < 0.5 ? 40 : 220;
      g.fillStyle = `rgba(${v},${v},${v},${R(0.1, 0.3)})`; g.beginPath(); g.arc(R(0, S), R(0, S), R(0.6, 2.2), 0, 6.3); g.fill();
    }
    return cv;
  }

  const VS_MAIN = `#version 300 es
layout(location=0) in vec3 aPos; layout(location=1) in vec3 aCol; layout(location=2) in vec3 aMat;
uniform mat4 uVP,uModel,uLVP;
out vec3 vW; out vec3 vL; out vec3 vCol; out vec3 vMat; out vec4 vS;
void main(){ vec4 w=uModel*vec4(aPos,1.); vW=w.xyz; vL=aPos; vCol=aCol; vMat=aMat; vS=uLVP*w; gl_Position=uVP*w; }`;
  const FS_MAIN = `#version 300 es
precision highp float; precision highp sampler2DShadow;
in vec3 vW; in vec3 vL; in vec3 vCol; in vec3 vMat; in vec4 vS;
uniform sampler2D uTex; uniform sampler2DShadow uSh;
uniform vec3 uCam; uniform vec4 uKey; uniform vec3 uKeyCol; uniform float uKeyRange;
uniform vec4 uPLp[4]; uniform vec3 uPLc[4];
uniform vec3 uSky,uGnd,uFog,uMossCol,uRim,uTop,uUnder;
uniform float uFogD,uTime,uMoss,uExp,uShOn;
out vec4 o;
float shadow(){
  if(uShOn<0.5||vS.w<=0.) return 1.;
  vec3 p=vS.xyz/vS.w*0.5+0.5;
  if(p.x<0.||p.x>1.||p.y<0.||p.y>1.||p.z>1.) return 1.;
  float r=2.4/2048., s=0., b=p.z-0.0012;
  s+=texture(uSh,vec3(p.xy,b))*2.;
  s+=texture(uSh,vec3(p.xy+vec2(r,r*.4),b)); s+=texture(uSh,vec3(p.xy+vec2(-r*.4,r),b));
  s+=texture(uSh,vec3(p.xy+vec2(-r,-r*.4),b)); s+=texture(uSh,vec3(p.xy+vec2(r*.4,-r),b));
  s+=texture(uSh,vec3(p.xy+vec2(r*1.8,-r*1.2),b)); s+=texture(uSh,vec3(p.xy+vec2(-r*1.8,r*1.2),b));
  s+=texture(uSh,vec3(p.xy+vec2(r*1.2,r*1.8),b)); s+=texture(uSh,vec3(p.xy+vec2(-r*1.2,-r*1.8),b));
  return s/10.;
}
float att(float d,float r){ float x=clamp(1.-d/r,0.,1.); return x*x/(1.+d*d*0.35); }
void main(){
  vec3 N=normalize(cross(dFdx(vW),dFdy(vW)));
  vec3 Vd=normalize(uCam-vW);
  float emis=vMat.x, texOn=step(0.5,vMat.y), spec=vMat.z;
  vec3 w=pow(abs(N),vec3(4.)); w/=(w.x+w.y+w.z);
  float sc=0.42;
  float tx=texture(uTex,vL.zy*sc).r*w.x+texture(uTex,vL.xz*sc).r*w.y+texture(uTex,vL.xy*sc).r*w.z;
  vec3 alb=vCol*mix(1.,0.5+1.0*tx,texOn);
  alb*=mix(uUnder,uTop,N.y*0.5+0.5);
  float mp=smoothstep(0.5,0.64,texture(uTex,vL.xz*0.11+vL.y*0.05).r);
  float ms=smoothstep(0.45,0.85,N.y+(tx-0.5)*0.9)*mp*uMoss*step(0.95,vMat.y);
  alb=mix(alb,uMossCol*(0.55+0.9*tx),ms);
  vec3 col=alb*mix(uGnd,uSky,N.y*0.5+0.5);
  vec3 L; float ka;
  if(uKey.w>0.5){ vec3 d=uKey.xyz-vW; float dl=length(d); L=d/dl; ka=att(dl,uKeyRange); } else { L=-uKey.xyz; ka=1.; }
  float nl=dot(N,L);
  float dif=smoothstep(-0.2,0.75,nl);
  float sh=mix(1.,shadow(),smoothstep(-0.2,0.1,nl));
  vec3 kc=uKeyCol*ka*sh;
  col+=alb*kc*dif;
  vec3 H=normalize(L+Vd);
  col+=kc*spec*(pow(max(dot(N,H),0.),36.)*1.4+pow(max(dot(N,H),0.),6.)*0.12)*max(nl,0.);
  for(int i=0;i<4;i++){
    vec3 d=uPLp[i].xyz-vW; float dl=length(d); vec3 Lp=d/dl; float a=att(dl,uPLp[i].w);
    float n2=dot(N,Lp);
    col+=alb*uPLc[i]*a*smoothstep(-0.25,0.8,n2);
    col+=uPLc[i]*a*spec*pow(max(dot(N,normalize(Lp+Vd)),0.),30.)*0.9*max(n2,0.);
  }
  float fr=pow(1.-max(dot(N,Vd),0.),3.);
  col+=uRim*fr*spec*0.22*(0.4+length(alb));
  float pulse=0.82+0.18*sin(uTime*2.3+vW.x*3.1+vW.y*2.3);
  col+=vCol*emis*pulse*(0.75+0.5*fr);
  col+=alb*spec*0.07;
  float dist=length(uCam-vW);
  col=mix(col,uFog,1.-exp(-dist*uFogD));
  col=1.-exp(-col*uExp);
  o=vec4(sqrt(col),clamp(emis*0.7,0.,1.));
}`;
  const VS_SH = `#version 300 es
layout(location=0) in vec3 aPos; uniform mat4 uLVP,uModel;
void main(){ gl_Position=uLVP*uModel*vec4(aPos,1.); }`;
  const FS_SH = `#version 300 es
precision mediump float; void main(){}`;
  const VS_FX = `#version 300 es
layout(location=0) in vec3 aPos; layout(location=1) in vec2 aUV; layout(location=2) in vec4 aCol; layout(location=3) in float aMode;
uniform mat4 uVP; out vec2 vUV; out vec4 vCol; out float vMode;
void main(){ vUV=aUV; vCol=aCol; vMode=aMode; gl_Position=uVP*vec4(aPos,1.); }`;
  const FS_FX = `#version 300 es
precision highp float; in vec2 vUV; in vec4 vCol; in float vMode; out vec4 o;
void main(){
  float d=length(vUV), a, addv=1.;
  if(vMode<0.5){ a=clamp(1.-d,0.,1.); a=a*a*(1.5-0.5*a); addv=0.; }
  else if(vMode<1.5){ a=pow(clamp(1.-d,0.,1.),2.2); }
  else if(vMode<2.5){ a=pow(clamp(1.-abs(vUV.x),0.,1.),1.6)*smoothstep(-1.,-0.45,vUV.y)*smoothstep(1.,0.75,vUV.y); }
  else { float c=clamp(1.-d,0.,1.); a=pow(c,5.)+pow(max(0.,1.-abs(vUV.x*vUV.y)*60.),4.)*c*0.9; }
  a*=vCol.a;
  o=vec4(vCol.rgb*a,a*(1.-addv));
}`;
  const VS_QUAD = `#version 300 es
out vec2 vUV; void main(){ vec2 p=vec2(float(gl_VertexID&1)*4.-1.,float(gl_VertexID>>1)*4.-1.); vUV=p*0.5+0.5; gl_Position=vec4(p,0.,1.); }`;
  const FS_BRIGHT = `#version 300 es
precision highp float; in vec2 vUV; uniform sampler2D uT; uniform float uThr; uniform vec2 uPx; out vec4 o;
vec3 s(vec2 uv){ vec4 t=texture(uT,uv); vec3 c=t.rgb*t.rgb; float l=dot(c,vec3(.3,.6,.1)); return c*max(t.a,smoothstep(uThr,1.,l)*0.8); }
void main(){ vec3 c=(s(vUV+uPx*vec2(1.,1.))+s(vUV+uPx*vec2(-1.,1.))+s(vUV+uPx*vec2(1.,-1.))+s(vUV+uPx*vec2(-1.,-1.)))*0.25; o=vec4(sqrt(c),1.); }`;
  const FS_BLUR = `#version 300 es
precision highp float; in vec2 vUV; uniform sampler2D uT; uniform vec2 uDir; out vec4 o;
void main(){ vec3 c=texture(uT,vUV).rgb*0.227;
  c+=(texture(uT,vUV+uDir*1.385).rgb+texture(uT,vUV-uDir*1.385).rgb)*0.316;
  c+=(texture(uT,vUV+uDir*3.231).rgb+texture(uT,vUV-uDir*3.231).rgb)*0.0703; o=vec4(c,1.); }`;
  const FS_COMP = `#version 300 es
precision highp float; in vec2 vUV; uniform sampler2D uT,uB; uniform float uBloom,uSat,uVig,uFade; out vec4 o;
void main(){ vec3 c=texture(uT,vUV).rgb; c*=c; vec3 b=texture(uB,vUV).rgb; c+=b*b*uBloom;
  float l=dot(c,vec3(.3,.6,.1)); c=mix(vec3(l),c,uSat);
  vec2 q=vUV-0.5; c*=1.-uVig*smoothstep(0.25,0.95,dot(q,q)*2.2);
  c=c*(1.+c*0.15)/(1.+c*0.15+0.02)*uFade;
  o=vec4(pow(clamp(c,0.,1.),vec3(1./2.2)),1.); }`;

  let stoneCanvas = null;

  class Scene {
    constructor(canvas, key) {
      this.canvas = canvas; this.key = key;
      const gl = this.gl = canvas.getContext('webgl2', { antialias: false, alpha: false, powerPreference: 'high-performance' });
      if (!gl) throw new Error('WebGL2 unavailable');
      const B = this.B = buildScene(key);
      this.V = B.V;
      this.rnd = mulberry32(B.V.seed * 31 + 5);
      this.time = 0; this.mode = 'auto'; this.visible = true; this.paused = false;
      this.mx = 0; this.my = 0; this.smx = 0; this.smy = 0;
      this.parts = []; this.motes = [];
      this.fxData = new Float32Array(1500 * 6 * 10);
      this.W = 0; this.H = 0;
      this.initGL();
      this.initMotes();
      this.reset();
    }
    prog(vs, fs) {
      const gl = this.gl, p = gl.createProgram();
      for (const [t, s] of [[gl.VERTEX_SHADER, vs], [gl.FRAGMENT_SHADER, fs]]) {
        const sh = gl.createShader(t); gl.shaderSource(sh, s); gl.compileShader(sh);
        if (!gl.getShaderParameter(sh, gl.COMPILE_STATUS)) throw new Error(gl.getShaderInfoLog(sh));
        gl.attachShader(p, sh);
      }
      gl.linkProgram(p);
      if (!gl.getProgramParameter(p, gl.LINK_STATUS)) throw new Error(gl.getProgramInfoLog(p));
      const cache = {};
      return { p, u: n => cache[n] !== undefined ? cache[n] : (cache[n] = gl.getUniformLocation(p, n)) };
    }
    meshVAO(data) {
      const gl = this.gl, vao = gl.createVertexArray(), buf = gl.createBuffer();
      gl.bindVertexArray(vao); gl.bindBuffer(gl.ARRAY_BUFFER, buf); gl.bufferData(gl.ARRAY_BUFFER, data, gl.STATIC_DRAW);
      for (let i = 0; i < 3; i++) { gl.enableVertexAttribArray(i); gl.vertexAttribPointer(i, 3, gl.FLOAT, false, 36, i * 12); }
      gl.bindVertexArray(null);
      return vao;
    }
    initGL() {
      const gl = this.gl, B = this.B;
      this.pMain = this.prog(VS_MAIN, FS_MAIN); this.pSh = this.prog(VS_SH, FS_SH); this.pFx = this.prog(VS_FX, FS_FX);
      this.pBright = this.prog(VS_QUAD, FS_BRIGHT); this.pBlur = this.prog(VS_QUAD, FS_BLUR); this.pComp = this.prog(VS_QUAD, FS_COMP);
      this.vaoSt = this.meshVAO(B.st); this.nSt = B.st.length / 9;
      this.vaoDy = this.meshVAO(B.dy);
      this.vaoFx = gl.createVertexArray(); this.bufFx = gl.createBuffer();
      gl.bindVertexArray(this.vaoFx); gl.bindBuffer(gl.ARRAY_BUFFER, this.bufFx);
      gl.bufferData(gl.ARRAY_BUFFER, this.fxData.byteLength, gl.DYNAMIC_DRAW);
      const st = 40;
      gl.enableVertexAttribArray(0); gl.vertexAttribPointer(0, 3, gl.FLOAT, false, st, 0);
      gl.enableVertexAttribArray(1); gl.vertexAttribPointer(1, 2, gl.FLOAT, false, st, 12);
      gl.enableVertexAttribArray(2); gl.vertexAttribPointer(2, 4, gl.FLOAT, false, st, 20);
      gl.enableVertexAttribArray(3); gl.vertexAttribPointer(3, 1, gl.FLOAT, false, st, 36);
      gl.bindVertexArray(null);
      this.vaoQ = gl.createVertexArray();

      if (!stoneCanvas) stoneCanvas = makeStoneTex();
      this.texStone = gl.createTexture();
      gl.bindTexture(gl.TEXTURE_2D, this.texStone);
      gl.texImage2D(gl.TEXTURE_2D, 0, gl.RGBA, gl.RGBA, gl.UNSIGNED_BYTE, stoneCanvas);
      gl.generateMipmap(gl.TEXTURE_2D);
      gl.texParameteri(gl.TEXTURE_2D, gl.TEXTURE_MIN_FILTER, gl.LINEAR_MIPMAP_LINEAR);
      gl.texParameteri(gl.TEXTURE_2D, gl.TEXTURE_MAG_FILTER, gl.LINEAR);

      const SM = this.SM = 2048;
      this.texSh = gl.createTexture();
      gl.bindTexture(gl.TEXTURE_2D, this.texSh);
      gl.texImage2D(gl.TEXTURE_2D, 0, gl.DEPTH_COMPONENT24, SM, SM, 0, gl.DEPTH_COMPONENT, gl.UNSIGNED_INT, null);
      gl.texParameteri(gl.TEXTURE_2D, gl.TEXTURE_MIN_FILTER, gl.LINEAR);
      gl.texParameteri(gl.TEXTURE_2D, gl.TEXTURE_MAG_FILTER, gl.LINEAR);
      gl.texParameteri(gl.TEXTURE_2D, gl.TEXTURE_WRAP_S, gl.CLAMP_TO_EDGE);
      gl.texParameteri(gl.TEXTURE_2D, gl.TEXTURE_WRAP_T, gl.CLAMP_TO_EDGE);
      gl.texParameteri(gl.TEXTURE_2D, gl.TEXTURE_COMPARE_MODE, gl.COMPARE_REF_TO_TEXTURE);
      gl.texParameteri(gl.TEXTURE_2D, gl.TEXTURE_COMPARE_FUNC, gl.LEQUAL);
      this.fbSh = gl.createFramebuffer();
      gl.bindFramebuffer(gl.FRAMEBUFFER, this.fbSh);
      gl.framebufferTexture2D(gl.FRAMEBUFFER, gl.DEPTH_ATTACHMENT, gl.TEXTURE_2D, this.texSh, 0);
      gl.drawBuffers([gl.NONE]); gl.readBuffer(gl.NONE);
      gl.bindFramebuffer(gl.FRAMEBUFFER, null);

      const k = this.V.key;
      if (k.pos) this.LVP = m4mul(m4persp(2.15, 1, 0.3, 14), m4look(k.pos, k.target, [0, 1, 0]));
      else this.LVP = m4mul(m4ortho(-5, 5, -5, 5, 1, 24), m4look(sub(k.center, mul(k.dir, 12)), k.center, [1, 0, 0]));
    }
    tex(w, h) {
      const gl = this.gl, t = gl.createTexture();
      gl.bindTexture(gl.TEXTURE_2D, t);
      gl.texImage2D(gl.TEXTURE_2D, 0, gl.RGBA8, w, h, 0, gl.RGBA, gl.UNSIGNED_BYTE, null);
      gl.texParameteri(gl.TEXTURE_2D, gl.TEXTURE_MIN_FILTER, gl.LINEAR);
      gl.texParameteri(gl.TEXTURE_2D, gl.TEXTURE_MAG_FILTER, gl.LINEAR);
      gl.texParameteri(gl.TEXTURE_2D, gl.TEXTURE_WRAP_S, gl.CLAMP_TO_EDGE);
      gl.texParameteri(gl.TEXTURE_2D, gl.TEXTURE_WRAP_T, gl.CLAMP_TO_EDGE);
      const fb = gl.createFramebuffer();
      gl.bindFramebuffer(gl.FRAMEBUFFER, fb);
      gl.framebufferTexture2D(gl.FRAMEBUFFER, gl.COLOR_ATTACHMENT0, gl.TEXTURE_2D, t, 0);
      return { t, fb, w, h };
    }
    resize() {
      const gl = this.gl, cv = this.canvas;
      const dpr = Math.min(window.devicePixelRatio || 1, 1.5);
      const w = Math.max(2, Math.round(cv.clientWidth * dpr)), h = Math.max(2, Math.round(cv.clientHeight * dpr));
      if (w === this.W && h === this.H) return;
      this.W = cv.width = w; this.H = cv.height = h;
      if (this.fbMS) {
        gl.deleteFramebuffer(this.fbMS); gl.deleteRenderbuffer(this.rbC); gl.deleteRenderbuffer(this.rbD);
        for (const t of [this.scn, this.blA, this.blB]) { gl.deleteTexture(t.t); gl.deleteFramebuffer(t.fb); }
      }
      const samples = Math.min(4, gl.getParameter(gl.MAX_SAMPLES));
      this.fbMS = gl.createFramebuffer(); this.rbC = gl.createRenderbuffer(); this.rbD = gl.createRenderbuffer();
      gl.bindRenderbuffer(gl.RENDERBUFFER, this.rbC); gl.renderbufferStorageMultisample(gl.RENDERBUFFER, samples, gl.RGBA8, w, h);
      gl.bindRenderbuffer(gl.RENDERBUFFER, this.rbD); gl.renderbufferStorageMultisample(gl.RENDERBUFFER, samples, gl.DEPTH_COMPONENT24, w, h);
      gl.bindFramebuffer(gl.FRAMEBUFFER, this.fbMS);
      gl.framebufferRenderbuffer(gl.FRAMEBUFFER, gl.COLOR_ATTACHMENT0, gl.RENDERBUFFER, this.rbC);
      gl.framebufferRenderbuffer(gl.FRAMEBUFFER, gl.DEPTH_ATTACHMENT, gl.RENDERBUFFER, this.rbD);
      this.scn = this.tex(w, h);
      const bw = Math.max(2, w >> 2), bh = Math.max(2, h >> 2);
      this.blA = this.tex(bw, bh); this.blB = this.tex(bw, bh);
      gl.bindFramebuffer(gl.FRAMEBUFFER, null);
    }
    initMotes() {
      const V = this.V, r = this.rnd;
      for (let i = 0; i < V.moteN; i++) {
        const inShaft = this.key === 'C' && i < V.moteN * 0.7;
        this.motes.push({
          p: inShaft ? [-0.6 + r() * 1.6, 0.3 + r() * 2.6, -2.9 + r() * 1.4] : [-2.2 + r() * 4.4, 0.2 + r() * 2.6, -2.9 + r() * 2.4],
          ph: r() * 6.3, sp: 0.3 + r() * 0.7, size: 0.012 + r() * 0.02
        });
      }
    }
    reset() {
      const B = this.B;
      for (const c of B.chunks) { c.alive = true; c.jig = 0; c.breakAt = 1e9; }
      for (const o of B.objs) { o.active = false; o.rest = false; o.cStart = -1; o.c0 = null; o.scale = 1; }
      this.parts.length = 0;
      this.seqT = 0; this.ev = 0; this.swing = -1; this.swingEv = null; this.impactDone = false;
      this.shake = 0; this.collecting = false; this.collapsed = false; this.fade = 0; this.fadeDir = 1;
      this.manualCollapseT = -1; this.glintT = 0;
    }
    setMode(m) {
      this.mode = m; this.paused = false; this.reset();
      if (m === 'after') {
        this.fade = 1;
        this.doImpact({ hit: [0, 1.4], all: true, quiet: true });
        for (let i = 0; i < 260; i++) this.step(1 / 60);
        this.parts.length = 0;
      }
    }
    fastForward(T) { this.fade = 1; while (this.seqT < T) this.update(1 / 60); this.paused = true; }
    emit(p) { if (this.parts.length < 900) this.parts.push(p); }
    startSwing(ev) { if (this.swing >= 0) return; this.swing = 0; this.swingEv = ev; this.impactDone = false; }
    aliveCount() { let n = 0; for (const c of this.B.chunks) if (c.alive) n++; return n; }
    doImpact(ev) {
      const B = this.B, V = this.V, r = this.rnd;
      const hp = [ev.hit[0], ev.hit[1], B.wallBase(ev.hit[0], ev.hit[1]) + 0.25];
      const list = B.chunks.filter(c => c.alive).map(c => ({ c, d: Math.hypot(c.pos[0] - hp[0], c.pos[1] - hp[1]) })).sort((a, b) => a.d - b.d);
      if (!ev.quiet) {
        this.shake = ev.all ? 1.5 : 0.8;
        for (let i = 0; i < (ev.all ? 26 : 16); i++) {
          const a = r() * 6.3, s = 1.5 + r() * 4;
          this.emit({ p: hp.slice(), v: [Math.cos(a) * s, Math.sin(a) * s + 1, 1 + r() * 3], life: 0, max: 0.25 + r() * 0.35, size: 0.035 + r() * 0.035, grow: -0.04, col: V.spark, a: 1, mode: 3, grav: 7, drag: 1.5 });
        }
        for (let i = 0; i < 7; i++) this.dust(add(hp, [(r() - 0.5) * 0.5, (r() - 0.5) * 0.5, 0.05]), 0.9);
        this.emit({ p: hp.slice(), v: [0, 0, 0], life: 0, max: 0.14, size: 0.5, grow: 2.5, col: V.spark, a: 0.7, mode: 1, grav: 0, drag: 0 });
      }
      let doAll = !!ev.all;
      if (!doAll) {
        const n = Math.min(ev.n || 2, list.length);
        for (let i = 0; i < n; i++) this.breakChunk(list[i].c, hp);
        for (let i = n; i < list.length; i++) if (list[i].d < 1.1) list[i].c.jig = 1;
        if (ev.manual && this.aliveCount() <= B.chunks.length * 0.55) { doAll = true; this.shake = 1.5; }
      }
      if (doAll) {
        for (const { c, d } of list) if (c.alive) c.breakAt = ev.quiet ? 0 : this.time + 0.03 + d * 0.14 + r() * 0.1 + Math.max(0, c.pos[1] - 0.8) * 0.06;
        this.collapseHP = hp; this.collapsed = true;
        if (ev.manual) this.manualCollapseT = this.time;
      }
    }
    dust(p, k) {
      const V = this.V, r = this.rnd, g = 0.75 + r() * 0.4;
      this.emit({ p: p.slice(), v: [(r() - 0.5) * 1.1, 0.2 + r() * 0.7, 0.3 + r() * 0.9], life: 0, max: 0.9 + r() * 1.1, size: 0.14 + r() * 0.12, grow: 0.35, col: mul(V.dust, g), a: 0.34 * k, mode: 0, grav: -0.25, drag: 1.6 });
    }
    breakChunk(c, hp) {
      const r = this.rnd;
      c.alive = false; c.breakAt = 1e9;
      for (const o of c.debris) {
        o.active = true; o.rest = false; o.cStart = -1; o.c0 = null; o.scale = 1;
        o.pos = [c.pos[0] + (r() - 0.5) * 0.3, c.pos[1] + (r() - 0.5) * 0.3, c.pos[2] + 0.25 + r() * 0.15];
        o.vel = [(c.pos[0] - hp[0]) * 0.9 + (r() - 0.5) * 2.2, 0.4 + r() * 2.6, 0.45 + r() * 1.7];
        o.rot = [r() * 6.3, r() * 6.3, r() * 6.3];
        o.av = [(r() - 0.5) * 16, (r() - 0.5) * 16, (r() - 0.5) * 16];
      }
      for (let i = 0; i < 3; i++) this.dust(add(c.pos, [(r() - 0.5) * 0.4, (r() - 0.5) * 0.4, 0.3]), 1);
    }
    startCollect() {
      this.collecting = true;
      const ores = this.B.objs.filter(o => o.active && o.kind === 'ore').sort((a, b) => b.pos[2] - a.pos[2]);
      ores.forEach((o, i) => { o.cStart = this.time + i * 0.04; o.c0 = null; });
    }
    step(dt) {
      const B = this.B, V = this.V, r = this.rnd;
      this.time += dt;
      for (const c of B.chunks) {
        if (c.alive && this.time >= c.breakAt) this.breakChunk(c, this.collapseHP || [0, 1.4, -3]);
        c.jig = Math.max(0, c.jig - dt * 3.5);
      }
      const tgt = [0, 0.85, -0.15];
      for (const o of B.objs) {
        if (!o.active) continue;
        if (o.cStart >= 0 && this.time >= o.cStart) {
          if (!o.c0) o.c0 = o.pos.slice();
          const u = (this.time - o.cStart) / 0.42;
          if (u >= 1) { o.active = false; continue; }
          const e = u * u;
          o.pos = [lerp(o.c0[0], tgt[0], e), lerp(o.c0[1], tgt[1], e) + Math.sin(u * PI) * 0.35, lerp(o.c0[2], tgt[2], e)];
          o.rot[1] += dt * 9; o.scale = 1 - 0.5 * e;
          if (r() < 0.25) this.emit({ p: o.pos.slice(), v: [0, 0, 0], life: 0, max: 0.3, size: 0.03, grow: 0, col: V.ore[o.tier].col.map(v => Math.pow(v, 0.45)), a: 0.8, mode: 3, grav: 0, drag: 0 });
          continue;
        }
        if (o.rest) continue;
        o.vel[1] -= 12 * dt;
        o.pos[0] += o.vel[0] * dt; o.pos[1] += o.vel[1] * dt; o.pos[2] += o.vel[2] * dt;
        o.rot[0] += o.av[0] * dt; o.rot[1] += o.av[1] * dt; o.rot[2] += o.av[2] * dt;
        if (o.pos[2] > -1.05) { o.pos[2] = -1.05; o.vel[2] *= -0.3; }
        if (Math.abs(o.pos[0]) > 2.3) { o.pos[0] = Math.sign(o.pos[0]) * 2.3; o.vel[0] *= -0.4; }
        const fy = B.floorY(o.pos[0], o.pos[2]) + o.rad * 0.55;
        if (o.pos[1] < fy) {
          o.pos[1] = fy;
          if (o.vel[1] < -1.2) {
            if (o.vel[1] < -3.5 && r() < 0.3) this.dust([o.pos[0], fy, o.pos[2]], 0.5);
            o.vel[1] *= -0.34; o.vel[0] *= 0.7; o.vel[2] *= 0.7; o.av = mul(o.av, 0.55);
          } else {
            o.vel[1] = 0; const f = Math.pow(0.02, dt);
            o.vel[0] *= f; o.vel[2] *= f; o.av = mul(o.av, Math.pow(0.01, dt));
            if (Math.hypot(o.vel[0], o.vel[2]) < 0.06) o.rest = true;
          }
        }
      }
      for (let i = this.parts.length - 1; i >= 0; i--) {
        const p = this.parts[i];
        p.life += dt;
        if (p.life >= p.max) { this.parts[i] = this.parts[this.parts.length - 1]; this.parts.pop(); continue; }
        const dr = Math.exp(-p.drag * dt);
        p.v[0] *= dr; p.v[1] = p.v[1] * dr - p.grav * dt; p.v[2] *= dr;
        p.p[0] += p.v[0] * dt; p.p[1] += p.v[1] * dt; p.p[2] += p.v[2] * dt;
        p.size = Math.max(0.002, p.size + p.grow * dt);
      }
      this.glintT -= dt;
      if (this.glintT <= 0) {
        this.glintT = 0.12 + r() * 0.18;
        const cand = [];
        for (const c of B.chunks) if (c.alive && c.tiers.includes(2)) cand.push([c.pos[0], c.pos[1], c.pos[2] + 0.42]);
        for (const o of B.objs) if (o.active && o.rest && o.cStart < 0 && o.tier >= 1 && r() < 0.5) cand.push([o.pos[0], o.pos[1] + 0.08, o.pos[2] + 0.05]);
        if (cand.length) {
          const c = cand[Math.floor(r() * cand.length)];
          this.emit({ p: add(c, [(r() - 0.5) * 0.2, (r() - 0.5) * 0.2, 0]), v: [0, 0, 0], life: 0, max: 0.45, size: 0.07 + r() * 0.05, grow: 0, col: [1, 1, 1], a: 0.9, mode: 3, grav: 0, drag: 0, tw: 1 });
        }
      }
    }
    update(dt) {
      const m = this.mode;
      if (m === 'auto' || m === 'play') {
        this.seqT += dt;
        const EV = [{ t: 1.4, hit: [-0.8, 1.75], n: 2 }, { t: 2.3, hit: [0.75, 1.1], n: 3 }, { t: 3.2, hit: [0, 1.4], all: true }];
        if (this.ev < EV.length && this.seqT >= EV[this.ev].t) { this.swing = -1; this.startSwing(EV[this.ev]); this.ev++; }
        if (this.seqT > 6.6 && !this.collecting) this.startCollect();
        if (m === 'auto' && this.seqT > 8.9) { this.fadeDir = -1; if (this.fade <= 0) this.reset(); }
      } else if (this.manualCollapseT >= 0) {
        if (!this.collecting && this.time > this.manualCollapseT + 3.2) this.startCollect();
      }
      this.fade = clamp(this.fade + this.fadeDir * dt * 2.8, 0, 1);
      if (this.swing >= 0) {
        this.swing += dt;
        if (!this.impactDone && this.swing >= 0.2) { this.impactDone = true; this.doImpact(this.swingEv); }
        if (this.swing > 0.62) this.swing = -1;
      }
      this.shake = Math.max(0, this.shake - dt * 3.2);
      this.smx += (this.mx - this.smx) * Math.min(1, dt * 5); this.smy += (this.my - this.smy) * Math.min(1, dt * 5);
      this.step(dt);
    }
    pickPose() {
      const K = [
        { t: 0, rx: -0.42, p: [0.4, -0.66, -0.66], rz: 0.2, ry: 0.5 },
        { t: 0.13, rx: 0.55, p: [0.42, -0.5, -0.56], rz: 0.1, ry: 0.35 },
        { t: 0.2, rx: -1.3, p: [0.2, -0.56, -0.92], rz: 0.34, ry: 0.3 },
        { t: 0.27, rx: -1.15, p: [0.22, -0.56, -0.86], rz: 0.32, ry: 0.32 },
        { t: 0.62, rx: -0.42, p: [0.4, -0.66, -0.66], rz: 0.2, ry: 0.5 }
      ];
      let a = K[0], b = K[0], u = 0;
      if (this.swing >= 0) {
        for (let i = 0; i < K.length - 1; i++) if (this.swing >= K[i].t && this.swing <= K[i + 1].t) {
          a = K[i]; b = K[i + 1]; u = (this.swing - a.t) / (b.t - a.t);
          u = i === 1 ? u * u : u * u * (3 - 2 * u);
        }
      }
      const tt = this.time;
      return {
        rx: lerp(a.rx, b.rx, u) + Math.sin(tt * 1.3) * 0.02, rz: lerp(a.rz, b.rz, u), ry: lerp(a.ry, b.ry, u),
        p: [lerp(a.p[0], b.p[0], u) + this.smx * -0.02, lerp(a.p[1], b.p[1], u) + Math.sin(tt * 1.7) * 0.008, lerp(a.p[2], b.p[2], u)]
      };
    }
    objMatrix(o) {
      return m4chain(m4T(o.pos), m4RZ(o.rot[2]), m4RY(o.rot[1]), m4RX(o.rot[0]), m4S(o.scale));
    }
    draw() {
      this.resize();
      const gl = this.gl, V = this.V, B = this.B, t = this.time;
      const sx = Math.sin(t * 71.3) * this.shake * 0.018, sy = Math.cos(t * 83.1) * this.shake * 0.018;
      const lunge = this.swing >= 0.15 && this.swing < 0.35 ? 0.03 : 0;
      const eye = [sx, 1.56 + sy + Math.sin(t * 0.9) * 0.008, 0.2 - lunge];
      const yaw = -this.smx * 0.075 + sx * 0.6, pitch = V.pitch + this.smy * 0.05 + sy * 0.6;
      const camW = m4chain(m4T(eye), m4RY(yaw), m4RX(pitch));
      const view = m4chain(m4RX(-pitch), m4RY(-yaw), m4T(mul(eye, -1)));
      const fov = 1.2, aspect = this.W / this.H;
      const proj = m4persp(fov, aspect, 0.05, 60);
      const VP = m4mul(proj, view);
      this.cam = { eye, camW, fov, aspect };

      const mats = [];
      for (const c of B.chunks) if (c.alive) {
        const j = c.jig * 0.012;
        mats.push([c, m4T([c.pos[0] + Math.sin(t * 61 + c.pos[1] * 9) * j, c.pos[1] + Math.cos(t * 53 + c.pos[0] * 7) * j, c.pos[2]])]);
      }
      for (const o of B.objs) if (o.active) mats.push([o, this.objMatrix(o)]);
      const I = m4S(1);

      gl.enable(gl.DEPTH_TEST); gl.depthFunc(gl.LEQUAL); gl.disable(gl.CULL_FACE); gl.disable(gl.BLEND); gl.depthMask(true);

      gl.bindFramebuffer(gl.FRAMEBUFFER, this.fbSh);
      gl.viewport(0, 0, this.SM, this.SM);
      gl.clear(gl.DEPTH_BUFFER_BIT);
      gl.enable(gl.POLYGON_OFFSET_FILL); gl.polygonOffset(2.5, 6);
      gl.useProgram(this.pSh.p);
      gl.uniformMatrix4fv(this.pSh.u('uLVP'), false, this.LVP);
      gl.uniformMatrix4fv(this.pSh.u('uModel'), false, I);
      gl.bindVertexArray(this.vaoSt); gl.drawArrays(gl.TRIANGLES, 0, this.nSt);
      gl.bindVertexArray(this.vaoDy);
      for (const [o, m] of mats) { gl.uniformMatrix4fv(this.pSh.u('uModel'), false, m); gl.drawArrays(gl.TRIANGLES, o.first, o.count); }
      gl.disable(gl.POLYGON_OFFSET_FILL);

      gl.bindFramebuffer(gl.FRAMEBUFFER, this.fbMS);
      gl.viewport(0, 0, this.W, this.H);
      const cc = V.clear ? V.clear.map(Math.sqrt) : V.fog.map(Math.sqrt);
      gl.clearColor(cc[0], cc[1], cc[2], V.clearA);
      gl.clear(gl.COLOR_BUFFER_BIT | gl.DEPTH_BUFFER_BIT);
      const P = this.pMain;
      gl.useProgram(P.p);
      gl.uniformMatrix4fv(P.u('uVP'), false, VP);
      gl.uniformMatrix4fv(P.u('uLVP'), false, this.LVP);
      gl.uniformMatrix4fv(P.u('uModel'), false, I);
      gl.uniform3fv(P.u('uCam'), eye);
      const fl = s => 0.9 + 0.1 * Math.sin(t * 11.3 + s) * Math.sin(t * 7.1 + s * 2) + 0.04 * Math.sin(t * 23 + s);
      const k = V.key, kf = k.flicker ? fl(0) : 1;
      if (k.pos) gl.uniform4f(P.u('uKey'), k.pos[0], k.pos[1], k.pos[2], 1); else gl.uniform4f(P.u('uKey'), k.dir[0], k.dir[1], k.dir[2], 0);
      gl.uniform3fv(P.u('uKeyCol'), mul(k.col, k.int * kf));
      gl.uniform1f(P.u('uKeyRange'), k.range || 1);
      const plp = new Float32Array(16), plc = new Float32Array(12);
      V.pls.forEach((l, i) => { plp.set([l.pos[0], l.pos[1], l.pos[2], l.range], i * 4); plc.set(mul(l.col, l.int * (l.flicker ? fl(i + 3) : 1)), i * 3); });
      for (let i = V.pls.length; i < 4; i++) plp[i * 4 + 3] = 1;
      gl.uniform4fv(P.u('uPLp[0]'), plp); gl.uniform3fv(P.u('uPLc[0]'), plc);
      gl.uniform3fv(P.u('uSky'), V.sky); gl.uniform3fv(P.u('uGnd'), V.gnd); gl.uniform3fv(P.u('uFog'), V.fog);
      gl.uniform3fv(P.u('uMossCol'), V.mossCol); gl.uniform3fv(P.u('uRim'), V.rim);
      gl.uniform3fv(P.u('uTop'), V.top); gl.uniform3fv(P.u('uUnder'), V.under);
      gl.uniform1f(P.u('uFogD'), V.fogD); gl.uniform1f(P.u('uTime'), t); gl.uniform1f(P.u('uMoss'), V.moss); gl.uniform1f(P.u('uExp'), V.exp);
      gl.uniform1f(P.u('uShOn'), 1);
      gl.activeTexture(gl.TEXTURE0); gl.bindTexture(gl.TEXTURE_2D, this.texStone); gl.uniform1i(P.u('uTex'), 0);
      gl.activeTexture(gl.TEXTURE1); gl.bindTexture(gl.TEXTURE_2D, this.texSh); gl.uniform1i(P.u('uSh'), 1);
      gl.bindVertexArray(this.vaoSt); gl.drawArrays(gl.TRIANGLES, 0, this.nSt);
      gl.bindVertexArray(this.vaoDy);
      for (const [o, m] of mats) { gl.uniformMatrix4fv(P.u('uModel'), false, m); gl.drawArrays(gl.TRIANGLES, o.first, o.count); }

      const n = this.buildFx(camW);
      if (n) {
        gl.useProgram(this.pFx.p);
        gl.uniformMatrix4fv(this.pFx.u('uVP'), false, VP);
        gl.bindVertexArray(this.vaoFx); gl.bindBuffer(gl.ARRAY_BUFFER, this.bufFx);
        gl.bufferSubData(gl.ARRAY_BUFFER, 0, this.fxData.subarray(0, n * 10));
        gl.enable(gl.BLEND); gl.blendFuncSeparate(gl.ONE, gl.ONE_MINUS_SRC_ALPHA, gl.ZERO, gl.ONE_MINUS_SRC_ALPHA);
        gl.depthMask(false);
        gl.drawArrays(gl.TRIANGLES, 0, n);
        gl.depthMask(true); gl.disable(gl.BLEND);
      }

      gl.clear(gl.DEPTH_BUFFER_BIT);
      gl.useProgram(P.p);
      gl.uniform1f(P.u('uShOn'), 0);
      const pp = this.pickPose();
      gl.uniformMatrix4fv(P.u('uModel'), false, m4chain(camW, m4T(pp.p), m4RY(pp.ry), m4RZ(pp.rz), m4RX(pp.rx), m4S(0.82)));
      gl.bindVertexArray(this.vaoDy); gl.drawArrays(gl.TRIANGLES, B.pick.first, B.pick.count);

      gl.bindFramebuffer(gl.READ_FRAMEBUFFER, this.fbMS); gl.bindFramebuffer(gl.DRAW_FRAMEBUFFER, this.scn.fb);
      gl.blitFramebuffer(0, 0, this.W, this.H, 0, 0, this.W, this.H, gl.COLOR_BUFFER_BIT, gl.NEAREST);
      gl.disable(gl.DEPTH_TEST);
      gl.bindVertexArray(this.vaoQ);
      const pass = (prog, target, texs, setup) => {
        gl.bindFramebuffer(gl.FRAMEBUFFER, target ? target.fb : null);
        gl.viewport(0, 0, target ? target.w : this.W, target ? target.h : this.H);
        gl.useProgram(prog.p);
        texs.forEach((tx, i) => { gl.activeTexture(gl.TEXTURE0 + i); gl.bindTexture(gl.TEXTURE_2D, tx); });
        setup(prog);
        gl.drawArrays(gl.TRIANGLES, 0, 3);
      };
      pass(this.pBright, this.blA, [this.scn.t], p => { gl.uniform1i(p.u('uT'), 0); gl.uniform1f(p.u('uThr'), V.thr); gl.uniform2f(p.u('uPx'), 1 / this.W, 1 / this.H); });
      for (const s of [1, 2.2, 3.6]) {
        pass(this.pBlur, this.blB, [this.blA.t], p => { gl.uniform1i(p.u('uT'), 0); gl.uniform2f(p.u('uDir'), s / this.blA.w, 0); });
        pass(this.pBlur, this.blA, [this.blB.t], p => { gl.uniform1i(p.u('uT'), 0); gl.uniform2f(p.u('uDir'), 0, s / this.blA.h); });
      }
      pass(this.pComp, null, [this.scn.t, this.blA.t], p => {
        gl.uniform1i(p.u('uT'), 0); gl.uniform1i(p.u('uB'), 1);
        gl.uniform1f(p.u('uBloom'), V.bloom); gl.uniform1f(p.u('uSat'), V.sat); gl.uniform1f(p.u('uVig'), V.vig); gl.uniform1f(p.u('uFade'), this.fade);
      });
      gl.bindVertexArray(null);
    }
    buildFx(camW) {
      const V = this.V, t = this.time, d = this.fxData;
      const right = m4dir(camW, [1, 0, 0]), up = m4dir(camW, [0, 1, 0]), eye = this.cam.eye;
      let n = 0;
      const vtx = (p, u, v, c, a, mode) => { const i = n * 10; d[i] = p[0]; d[i + 1] = p[1]; d[i + 2] = p[2]; d[i + 3] = u; d[i + 4] = v; d[i + 5] = c[0]; d[i + 6] = c[1]; d[i + 7] = c[2]; d[i + 8] = a; d[i + 9] = mode; n++; };
      const quad4 = (a, b, c, e, col, al, mode) => { vtx(a, -1, -1, col, al, mode); vtx(b, 1, -1, col, al, mode); vtx(c, 1, 1, col, al, mode); vtx(a, -1, -1, col, al, mode); vtx(c, 1, 1, col, al, mode); vtx(e, -1, 1, col, al, mode); };
      const bill = (p, s, col, al, mode) => {
        if (n > 1480 * 6) return;
        const r = mul(right, s), u = mul(up, s);
        quad4(sub(sub(p, r), u), sub(add(p, r), u), add(add(p, r), u), add(sub(p, r), u), col, al, mode);
      };
      for (const s of this.B.shafts) {
        const ax = norm(sub(s.bot, s.top)), side = norm(cross(ax, sub(eye, s.top)));
        const a = s.a * (0.75 + 0.25 * Math.sin(t * 0.7 + s.ph));
        const dx = Math.sin(t * 0.25 + s.ph) * 0.08;
        const T = add(s.top, [dx, 0, 0]), Bt = add(s.bot, [dx, 0, 0]);
        quad4(sub(Bt, mul(side, s.w1)), add(Bt, mul(side, s.w1)), add(T, mul(side, s.w0)), sub(T, mul(side, s.w0)), [1.0, 0.93, 0.7], a, 2);
      }
      for (const h of this.B.halos) {
        const f = h.flicker ? 0.88 + 0.12 * Math.sin(t * 11.3) * Math.sin(t * 7.1) : 0.9 + 0.1 * Math.sin(t * 1.7 + h.p[0] * 3);
        bill(h.p, h.size * f, h.col, h.a * f, 1);
      }
      for (const m of this.motes) {
        const p = [m.p[0] + Math.sin(t * 0.21 * m.sp + m.ph) * 0.35, m.p[1] + Math.sin(t * 0.17 * m.sp + m.ph * 2) * 0.3, m.p[2] + Math.cos(t * 0.19 * m.sp + m.ph) * 0.3];
        bill(p, m.size, V.mote, V.moteA * (0.55 + 0.45 * Math.sin(t * 1.3 * m.sp + m.ph * 3)), 1);
      }
      for (const p of this.parts) {
        const u = p.life / p.max;
        let a = p.a * (p.mode === 0 ? Math.min(1, u * 8) * (1 - u) : 1 - u * u);
        if (p.tw) a = p.a * Math.sin(u * PI);
        bill(p.p, p.size, p.col, a, p.mode);
      }
      return n;
    }
    clickAt(nx, ny) {
      if (!this.cam || this.swing >= 0) return;
      const { eye, camW, fov, aspect } = this.cam, th = Math.tan(fov / 2);
      const dir = m4dir(camW, [nx * th * aspect, ny * th, -1]);
      const tt = (-2.95 - eye[2]) / dir[2];
      const h = add(eye, mul(dir, tt));
      this.startSwing({ hit: [clamp(h[0], -1.6, 1.6), clamp(h[1], 0.5, 2.2)], n: 3, manual: true });
    }
  }

  const scenes = [];
  function mount(el) {
    const key = el.dataset.variant, cv = el.querySelector('canvas');
    let sc;
    try { sc = new Scene(cv, key); } catch (e) {
      const m = document.createElement('div'); m.className = 'glfail';
      m.textContent = 'WebGL2 장면을 만들지 못함: ' + e.message; el.appendChild(m);
      return null;
    }
    scenes.push(sc);
    const btns = el.parentElement.querySelectorAll('[data-mode]');
    const sync = () => btns.forEach(b => b.setAttribute('aria-pressed', b.dataset.mode === sc.mode ? 'true' : 'false'));
    btns.forEach(b => b.addEventListener('click', () => { sc.setMode(b.dataset.mode); sync(); }));
    sync();
    cv.addEventListener('pointermove', e => { const r = cv.getBoundingClientRect(); sc.mx = ((e.clientX - r.left) / r.width) * 2 - 1; sc.my = -(((e.clientY - r.top) / r.height) * 2 - 1); });
    cv.addEventListener('pointerleave', () => { sc.mx = 0; sc.my = 0; });
    cv.addEventListener('click', e => { const r = cv.getBoundingClientRect(); sc.clickAt(((e.clientX - r.left) / r.width) * 2 - 1, -(((e.clientY - r.top) / r.height) * 2 - 1)); });
    if ('IntersectionObserver' in window) new IntersectionObserver(es => { for (const en of es) sc.visible = en.isIntersecting; }, { rootMargin: '120px' }).observe(el);
    return sc;
  }

  function start() {
    const shot = /^#shot-([ABC])-([a-z]+)(?:-(\d+))?$/.exec(location.hash);
    document.querySelectorAll('.stage').forEach(el => {
      if (shot && el.dataset.variant !== shot[1]) return;
      const sc = mount(el);
      if (sc && shot) {
        document.body.classList.add('shot'); el.classList.add('shot-on');
        sc.setMode(shot[2]);
        if (shot[3]) sc.fastForward(+shot[3] / 1000);
        else if (shot[2] !== 'after') sc.fade = 1;
        sc.paused = true;
      }
    });
    const tx = document.getElementById('stone-tex');
    if (tx) {
      if (!stoneCanvas) stoneCanvas = makeStoneTex();
      const tints = ['#808080', '#a8694c', '#5a5fae', '#e0b07a'];
      tints.forEach(c => {
        const cv = document.createElement('canvas'); cv.width = cv.height = 256;
        const g = cv.getContext('2d');
        g.drawImage(stoneCanvas, 0, 0, 256, 256);
        g.globalCompositeOperation = 'multiply'; g.fillStyle = c; g.fillRect(0, 0, 256, 256);
        g.globalCompositeOperation = 'screen'; g.globalAlpha = 0.25; g.fillRect(0, 0, 256, 256);
        tx.appendChild(cv);
      });
    }
    let last = performance.now();
    const loop = now => {
      const dt = Math.min(0.033, (now - last) / 1000); last = now;
      for (const sc of scenes) {
        if (!sc.visible) continue;
        if (!sc.paused) sc.update(dt);
        sc.draw();
      }
      requestAnimationFrame(loop);
    };
    requestAnimationFrame(loop);
  }
  if (document.readyState === 'loading') document.addEventListener('DOMContentLoaded', start); else start();
})();
