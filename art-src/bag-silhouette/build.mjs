import { readFileSync, writeFileSync, mkdirSync } from 'node:fs';
import { dirname, resolve } from 'node:path';
import { fileURLToPath } from 'node:url';
import { execFileSync } from 'node:child_process';
import { BAG, maskBody, shadeBody } from './shape.mjs';

const here = dirname(fileURLToPath(import.meta.url));
const root = resolve(here, '../..');
const tmp = process.argv[2];
if (!tmp) throw new Error('usage: node build.mjs <임시 폴더>');
const chrome = process.env.CHROME || '/Applications/Google Chrome.app/Contents/MacOS/Google Chrome';

const html = readFileSync(resolve(here, 'page.html'), 'utf8')
  .replace('/*__BAG__*/', () => JSON.stringify(BAG))
  .replace('/*__MASKFN__*/', () => maskBody.toString() + '\n  ' + shadeBody.toString());
writeFileSync(resolve(root, 'docs/art/proposals/011-bag-silhouette.html'), html);

const outDir = resolve(root, 'game/Assets/Art/UI/Resources/UI');
mkdirSync(outDir, { recursive: true });
mkdirSync(tmp, { recursive: true });
const W = 512, H = 640, h = BAG.y1 - BAG.y0;
for (const [name, gaps] of [['BagSilhouette', false]]) {
  const page = resolve(tmp, name + '.html'), shot = resolve(tmp, name + '-shot.png');
  writeFileSync(page, `<!DOCTYPE html><html><body style="margin:0;background:transparent"><svg xmlns="http://www.w3.org/2000/svg" width="${W}" height="${H}" viewBox="${BAG.cx - h * 0.4} ${BAG.y0} ${h * 0.8} ${h}" preserveAspectRatio="none" style="display:block"><defs><mask id="m" maskUnits="userSpaceOnUse" x="-20" y="-20" width="200" height="220">${maskBody(BAG, 0, gaps)}</mask></defs><g mask="url(#m)"><rect x="-20" y="-20" width="200" height="220" fill="#fff"/>${shadeBody('s')}</g></svg></body></html>`);
  execFileSync(chrome, ['--headless=new', '--hide-scrollbars', '--force-device-scale-factor=1', '--default-background-color=00000000', `--user-data-dir=${resolve(tmp, 'prof')}`, '--window-size=800,900', `--screenshot=${shot}`, 'file://' + page], { stdio: 'ignore' });
  execFileSync('ffmpeg', ['-loglevel', 'error', '-y', '-i', shot, '-vf', `crop=${W}:${H}:0:0`, resolve(outDir, name + '.png')]);
  console.log(resolve(outDir, name + '.png'));
}
