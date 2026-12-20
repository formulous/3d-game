export const BAG = {
  id: 'R', name: '캔버스 배낭',
  y0: 9.0, y1: 159,
  fills: [
    'M27,150 L23,72 C22,50 31,36 47,30 L92,23 C107,22 115,34 116,52 L119,140 C119,150 115,155 107,155 L48,156 Z',
    'M21,99 C12,101 10,113 10,127 C10,142 14,150 22,151 L44,154 L44,101 Z'
  ],
  strokes: [
    { d: 'M59,27 C57,8 81,6 81,24', w: 5 },
    { d: 'M29,45 C10,53 8,86 14,101', w: 6 },
    { d: 'M115,52 C123,72 122,112 119,138', w: 5 }
  ],
  gaps: [
    { d: 'M23,63 L46,68 C58,78 74,80 88,78 C100,76 110,70 116,62' },
    { d: 'M46,68 C45,100 46,130 48,156' },
    { d: 'M57,156 L57,108 C57,102 60,100 66,100 L102,101 C108,101 110,105 110,111 L110,155' },
    { d: 'M57,117 C74,124 94,124 110,119' },
    { d: 'M12,115 C22,120 33,120 44,118' },
    { d: 'M18,100 L44,102' },
    { d: 'M65,42 L65,100' }, { d: 'M73,41 L73,100' },
    { d: 'M94,39 L95,101' }, { d: 'M102,39 L103,101' },
    { d: 'M62,84 L76,84 L76,93 L62,93 Z' },
    { d: 'M91.5,84 L105.5,84 L105.5,93 L91.5,93 Z' },
    { d: 'M65,42 L73,41' }, { d: 'M94,39 L102,39' }
  ]
};

export function maskBody(b, extra, gaps) {
  let s = '';
  for (const d of b.fills) s += `<path d="${d}" fill="#fff" stroke="#fff" stroke-width="${6 + extra}" stroke-linejoin="round"/>`;
  for (const k of b.strokes) s += `<path d="${k.d}" fill="none" stroke="#fff" stroke-width="${k.w + extra}" stroke-linecap="round" stroke-linejoin="round"/>`;
  if (gaps) for (const g of b.gaps) s += g.fill ? `<path d="${g.d}" fill="#000"/>` : `<path d="${g.d}" fill="none" stroke="#000" stroke-width="3" stroke-linecap="round" stroke-linejoin="round"/>`;
  return s;
}
