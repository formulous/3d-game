export const BAG = {
  id: 'R', name: '캔버스 배낭',
  cx: 67.6, y0: 3, y1: 158,
  fills: [
    'M36,19 L86,13 Q99,15 101,30 L103,80 L117,84 Q121,100 119,128 L104,135 L100,141 L66,156 L24,154 Q10,152 10,140 L9,104 L15,99 L12,96 L14,80 L29,78 L30,53 L21,49 Q26,26 36,19 Z'
  ],
  strokes: [
    { d: 'M60,16 C60,3 83,1 83,14', w: 4.5 },
    { d: 'M91,16 C116,20 126,50 124,84 C123,112 120,132 106,144', w: 7 },
    { d: 'M113,136 L120,153', w: 5 }
  ],
  gaps: []
};

export function maskBody(b, extra, gaps) {
  let s = '';
  for (const d of b.fills) s += `<path d="${d}" fill="#fff" stroke="#fff" stroke-width="${6 + extra}" stroke-linejoin="round"/>`;
  for (const k of b.strokes) s += `<path d="${k.d}" fill="none" stroke="#fff" stroke-width="${k.w + extra}" stroke-linecap="round" stroke-linejoin="round"/>`;
  if (gaps) for (const g of b.gaps) s += g.fill ? `<path d="${g.d}" fill="#000"/>` : `<path d="${g.d}" fill="none" stroke="#000" stroke-width="3" stroke-linecap="round" stroke-linejoin="round"/>`;
  return s;
}

export function shadeBody(u) {
  return `<defs><linearGradient id="${u}g" gradientUnits="userSpaceOnUse" x1="24" y1="18" x2="112" y2="150"><stop offset="0" stop-color="#000" stop-opacity="0"/><stop offset="0.45" stop-color="#000" stop-opacity="0.05"/><stop offset="1" stop-color="#000" stop-opacity="0.2"/></linearGradient><filter id="${u}f" filterUnits="userSpaceOnUse" x="-20" y="-20" width="170" height="200"><feGaussianBlur stdDeviation="5"/></filter><filter id="${u}k" filterUnits="userSpaceOnUse" x="-20" y="-20" width="170" height="200"><feGaussianBlur stdDeviation="3.2"/></filter></defs>
<rect x="-20" y="-20" width="170" height="200" fill="url(#${u}g)"/>
<g filter="url(#${u}f)" fill="none" stroke="#000" stroke-linecap="round">
<path d="M88,22 L92,74 L100,138" stroke-width="16" stroke-opacity="0.13"/>
<path d="M122,40 C126,70 124,110 112,140" stroke-width="10" stroke-opacity="0.12"/>
<path d="M12,150 L62,153 L98,138" stroke-width="12" stroke-opacity="0.12"/>
</g>
<g filter="url(#${u}k)" fill="none" stroke="#000" stroke-linecap="round">
<path d="M26,54 C46,64 70,64 92,56" stroke-width="7" stroke-opacity="0.13"/>
<path d="M30,84 C44,88 58,88 70,86" stroke-width="6" stroke-opacity="0.11"/>
<path d="M104,88 L116,91" stroke-width="5" stroke-opacity="0.1"/>
</g>`;
}
