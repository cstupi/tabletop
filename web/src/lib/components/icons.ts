// Line icons on the client's 32-unit grid (client/content/themes/<id>/icons): round caps and joins, stroked in the
// current colour. Sci-fi draws a wide translucent stroke under the line (the client's glow); Fantasy draws one heavier line.
// objective and settings are the client's own paths.
const circle = (cx: number, cy: number, r: number) => `M${cx - r} ${cy} a${r} ${r} 0 1 0 ${2 * r} 0 a${r} ${r} 0 1 0 ${-2 * r} 0`;

export const ICONS = {
  objective: [circle(16, 16, 12), circle(16, 16, 6), circle(16, 16, 1.5)],
  settings: [circle(16, 16, 5), circle(16, 16, 9), 'M16 3 V7 M16 25 V29 M3 16 H7 M25 16 H29 M6.8 6.8 L9.6 9.6 M22.4 22.4 L25.2 25.2 M6.8 25.2 L9.6 22.4 M22.4 9.6 L25.2 6.8'],
  armies: ['M16 4 L26 8 V15 C26 21 21.5 25.5 16 28 C10.5 25.5 6 21 6 15 V8 Z', 'M11 13 L16 17 L21 13 M11 18 L16 22 L21 18'],
  library: ['M16 4 L27 10 V22 L16 28 L5 22 V10 Z', 'M5 10 L16 16 L27 10 M16 16 V28'],
  account: [circle(16, 11, 5), 'M6 27 C7 20.5 11 18 16 18 C21 18 25 20.5 26 27'],
  logout: ['M14 5 H7 V27 H14', 'M19 10 L25 16 L19 22 M25 16 H12'],
  plus: ['M16 7 V25 M7 16 H25'],
  edit: ['M7 25 L8.5 19.5 L21 7 L25 11 L12.5 23.5 Z', 'M18.5 9.5 L22.5 13.5'],
  swap: ['M6 11 H26 M21 6 L26 11 L21 16', 'M26 21 H6 M11 16 L6 21 L11 26'],
  move: ['M16 4 V28 M4 16 H28', 'M12 8 L16 4 L20 8 M12 24 L16 28 L20 24 M8 12 L4 16 L8 20 M24 12 L28 16 L24 20'],
  close: ['M9 9 L23 23 M23 9 L9 23'],
  upload: ['M16 21 V6 M10 12 L16 6 L22 12', 'M6 20 V26 H26 V20'],
  import: ['M16 5 V20 M10 14 L16 20 L22 14', 'M6 20 V26 H26 V20'],
  download: ['M16 4 V19 M10 13 L16 19 L22 13', 'M5 23 H27 M8 28 H24'],
  replay: ['M7 11 A11 11 0 1 1 5 17', 'M4 6 V11 H9', 'M13 11 L21 16 L13 21 Z'],
  chevron:['M12 8 L20 16 L12 24'],
  back: ['M20 8 L12 16 L20 24'],
  folder: ['M4 8 H12 L15 11 H28 V25 H4 Z'],
  miniature: [circle(16, 9, 4), 'M11 25 C11 19 12.5 15 16 15 C19.5 15 21 19 21 25', 'M7 26 H25'],
  terrain: ['M4 26 L11 14 L16 20 L21 11 L28 26 Z'],
  texture: ['M6 6 H26 V26 H6 Z', 'M6 16 H26 M16 6 V26'],
  alert: ['M16 5 L28 26 H4 Z', 'M16 13 V19 M16 23 V23.2'],
  activated: [circle(16, 16, 12), 'M10 16 L14 21 L22 11'],
  hold: ['M11 8 V24 M21 8 V24'], // the client themes' hold.svg: an activated unit that didn't move
  ready: [circle(16, 16, 12.5), 'M10 16.5 L14 20.5 L22 11.5'],
  warning: ['M16 4 L29 27 H3 Z', 'M16 12 V19', 'M16 23 V23.2'],
  player: [circle(16, 10, 5.5), 'M5.5 28 C5.5 22 10.2 18 16 18 C21.8 18 26.5 22 26.5 28'],
  offer: ['M5 14 H27 V27 H5 Z', 'M3 9 H29 V14 H3 Z', 'M16 9 V27', 'M16 9 C13 9 10 7.5 10 5.5 C10 3.5 13 3.5 16 9 C19 3.5 22 3.5 22 5.5 C22 7.5 19 9 16 9'],
  mesh: ['M16 4 L27 10 V22 L16 28 L5 22 V10 Z', 'M5 10 L16 16 L27 10 M16 16 V28', 'M10.5 7 L21.5 13 M21.5 7 L10.5 13'],
  menu: [circle(8, 16, 1.2), circle(16, 16, 1.2), circle(24, 16, 1.2)],
  caret: ['M10 13 L16 19 L22 13'],
  link: ['M13 19 L19 13', 'M14 9 L17 6 C19.5 3.5 23.5 3.5 26 6 C28.5 8.5 28.5 12.5 26 15 L23 18', 'M18 23 L15 26 C12.5 28.5 8.5 28.5 6 26 C3.5 23.5 3.5 19.5 6 17 L9 14'],
  external: ['M18 5 H27 V14', 'M27 5 L15 17', 'M23 19 V27 H5 V9 H13'],
  quality: [circle(16, 16, 11), circle(16, 16, 5), 'M16 2 V8 M16 24 V30 M2 16 H8 M24 16 H30'],
  defense: ['M16 4 L26 8 V15 C26 21 21.5 25.5 16 28 C10.5 25.5 6 21 6 15 V8 Z'],
  base: ['M4 18 C4 15.2 9.4 13 16 13 C22.6 13 28 15.2 28 18 C28 20.8 22.6 23 16 23 C9.4 23 4 20.8 4 18 Z', 'M4 18 V21 C4 23.8 9.4 26 16 26 C22.6 26 28 23.8 28 21 V18'],
  height: ['M16 4 V28', 'M11 9 L16 4 L21 9 M11 23 L16 28 L21 23', 'M6 4 H26 M6 28 H26'],
  copy: ['M11 11 H27 V27 H11 Z', 'M21 11 V5 H5 V21 H11'],
  remove: ['M6 9 H26', 'M13 9 V5 H19 V9', 'M8 9 L9.5 27 H22.5 L24 9', 'M13.5 14 V22 M18.5 14 V22'],
  grimdark: [circle(16, 16, 8), 'M3 19 C3 14 30 9 29 14 C28.5 17 14 22 6 22 C4 22 3 21 3 19 Z'],
  fantasy: ['M16 3 L19 7 V22 H13 V7 Z', 'M9 22 H23', 'M16 22 V29', 'M13.5 29 H18.5'],
  theme: [circle(16, 16, 12), 'M16 4 A12 12 0 0 1 16 28 Z'],
  search: [circle(14, 14, 8.5), 'M20.5 20.5 L27 27'],
  recent: [circle(16, 16, 12), 'M16 9 V16 L21 19'],
  suggest: ['M16 4 L19.2 12.2 L28 12.8 L21.2 18.4 L23.4 27 L16 22.2 L8.6 27 L10.8 18.4 L4 12.8 L12.8 12.2 Z'],
} as const;

export type IconName = keyof typeof ICONS;
