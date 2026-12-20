import fs from 'fs';
import path from 'path';
import { execFileSync } from 'child_process';

const [out, colsArg, heading, ...rest] = process.argv.slice(2);
const cols = Number(colsArg);
const items = rest.map(s => { const i = s.indexOf('|'); return [path.resolve(s.slice(0, i)), s.slice(i + 1)]; });
const cw = 640, ch = 360, lh = 46, pad = 10, top = 70;
const rows = Math.ceil(items.length / cols);
const W = cols * cw + (cols + 1) * pad, H = top + rows * (ch + lh + pad) + pad;
const cells = items.map(([p, t], i) => `<div class="c"><img src="file://${p}"><div class="l">${i + 1}. ${t}</div></div>`).join('');
const html = `<!DOCTYPE html><html><head><meta charset="utf-8"><style>
body{margin:0;background:#121217;width:${W}px;height:${H}px;overflow:hidden;font-family:"Apple SD Gothic Neo",sans-serif}
h1{margin:0;padding:14px ${pad + 4}px 0;height:${top - 14}px;font-size:34px;color:#ffd180}
.g{display:grid;grid-template-columns:repeat(${cols},${cw}px);gap:${pad}px;padding:0 ${pad}px}
.c{width:${cw}px;height:${ch + lh}px;background:#212129}
.c img{display:block;width:${cw}px;height:${ch}px;object-fit:cover}
.l{height:${lh}px;line-height:${lh}px;padding-left:12px;font-size:24px;font-weight:600;color:#fff}
</style></head><body><h1>${heading}</h1><div class="g">${cells}</div></body></html>`;
const tmp = path.resolve(out + '.html');
fs.writeFileSync(tmp, html);
execFileSync('/Applications/Google Chrome.app/Contents/MacOS/Google Chrome', ['--headless=new', '--disable-gpu', '--hide-scrollbars', '--allow-file-access-from-files', `--screenshot=${path.resolve(out)}`, `--window-size=${W},${H}`, 'file://' + tmp], { stdio: 'ignore', timeout: 60000 });
fs.unlinkSync(tmp);
