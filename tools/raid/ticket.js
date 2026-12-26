// Draws the lottery ticket of raids: the printed ticket, the silver that comes off, the coin you scratch with, and its two pictures
// in the bag. Laid out like real scratch-offs: a big name on top, the silver play area, the list of prizes, a bar code and small
// print at the bottom. The game writes the numbers and prizes on it (Raid/ScratchTicket.cs); LAYOUT there and here must be the same.
// Needs Playwright and a folder with these fonts from npm (@fontsource): anton 400, oswald 600, courier-prime 400, alfa-slab-one 400.
// Run: node tools/raid/ticket.js FONT_FOLDER
const fs = require('fs'), path = require('path');
const { chromium } = require('playwright');
const root = path.join(__dirname, '../..'), game = path.join(root, 'unity/Assets/Resources/Raid'), icons = path.join(root, 'assets/raid/icons');
const W = 460, H = 660, GRID = { x: 24, y: 160, w: 412, h: 309, across: 4, down: 3 };
const FONTS = { Anton: 'anton-latin-400', Oswald: 'oswald-latin-600', Type: 'courier-prime-latin-400', Slab: 'alfa-slab-one-latin-400' };
const faces = Object.entries(FONTS).map(([n, f]) => `@font-face{font-family:${n};src:url(data:font/woff2;base64,${fs.readFileSync(path.join(process.argv[2], f + '-normal.woff2')).toString('base64')})}`).join('');

let seed = 7;
const rnd = (a = 1, b) => { seed = (seed * 16807) % 2147483647; const k = seed / 2147483647; return b === undefined ? k * a : a + k * (b - a); };
const R = (x, y, w, h, c, more = '') => `<rect x="${x}" y="${y}" width="${w}" height="${h}" fill="${c}" ${more}/>`;
const T = (s, x, y, size, c, font, more = '') => `<text x="${x}" y="${y}" font-family="${font}" font-size="${size}" fill="${c}" ${more}>${s}</text>`;

const defs = `<defs>
  <linearGradient id="sky" x1="0" y1="0" x2="0" y2="1"><stop offset="0" stop-color="#0b1238"/><stop offset=".16" stop-color="#2a2266"/><stop offset=".27" stop-color="#7a2f6d"/><stop offset=".5" stop-color="#3a1c56"/><stop offset="1" stop-color="#10122f"/></linearGradient>
  <linearGradient id="gold" x1="0" y1="0" x2="0" y2="1"><stop offset="0" stop-color="#fff3b8"/><stop offset=".45" stop-color="#ffc936"/><stop offset=".55" stop-color="#e08a0c"/><stop offset="1" stop-color="#ffd968"/></linearGradient>
  <radialGradient id="moon" cx=".4" cy=".38" r=".7"><stop offset="0" stop-color="#fffbe6"/><stop offset="1" stop-color="#f1cf7e"/></radialGradient>
  <radialGradient id="coin" cx=".36" cy=".3" r=".85"><stop offset="0" stop-color="#fff0b0"/><stop offset=".5" stop-color="#f0b429"/><stop offset="1" stop-color="#9a5b08"/></radialGradient>
  <filter id="grain" x="0" y="0" width="1" height="1"><feTurbulence type="fractalNoise" baseFrequency="1.1" numOctaves="2" seed="4"/><feColorMatrix values="0 0 0 0 .5  0 0 0 0 .5  0 0 0 0 .5  .9 0 0 0 -.32"/><feComposite in2="SourceGraphic" operator="in"/></filter>
  <filter id="soft"><feGaussianBlur stdDeviation="9"/></filter></defs>`;

const star = (x, y, r, c, more = '') => { let d = ''; for (let i = 0; i < 10; i++) { const a = -Math.PI / 2 + Math.PI * i / 5, k = i % 2 ? r * .42 : r; d += `${i ? 'L' : 'M'}${x + Math.cos(a) * k} ${y + Math.sin(a) * k}`; } return `<path d="${d}Z" fill="${c}" ${more}/>`; };
const coin = (x, y, r, squash = 1, turn = 0) => `<g transform="translate(${x} ${y}) rotate(${turn}) scale(1 ${squash})"><ellipse cx="0" cy="${r * .16}" rx="${r}" ry="${r}" fill="#7a4506"/><circle r="${r}" fill="url(#coin)" stroke="#8a5208" stroke-width="${r * .04}"/>${Array.from({ length: 48 }, (_, i) => `<path d="M0 ${-r * .97}V${-r * .89}" stroke="#8a5208" stroke-width="${r * .035}" transform="rotate(${i * 7.5})"/>`).join('')}<circle r="${r * .8}" fill="none" stroke="#a5670e" stroke-width="${r * .05}"/><circle r="${r * .77}" fill="none" stroke="#ffe79a" stroke-width="${r * .03}"/>${star(0, r * .03, r * .56, '#b87410')}${star(-r * .02, 0, r * .55, '#ffdf7d')}</g>`;

function skyline(base, tall, color, lit) {
  let s = '';
  for (let x = -6; x < W;) {
    const w = rnd(20, 46), h = rnd(.35, 1) * tall;
    s += R(x, base - h, w, h + 4, color);
    if (rnd() < .3) s += R(x + w / 2 - 1, base - h - 11, 2, 11, color);
    for (let v = base - h + 6; lit && v < base - 5; v += 8) for (let u = x + 4; u < x + w - 5; u += 7) if (rnd() < .42) s += R(u, v, 3.4, 4.2, rnd() < .8 ? '#ffd873' : '#9fd6ff', `opacity="${rnd(.5, 1)}"`);
    x += w + rnd(-1, 3);
  }
  return s;
}

function ticket() {
  let s = R(0, 0, W, H, 'url(#sky)');
  for (let i = 0; i < 18; i++) s += `<path d="M230 96L${230 + Math.cos(i * Math.PI / 9) * 700} ${96 + Math.sin(i * Math.PI / 9) * 700}L${230 + Math.cos((i + .5) * Math.PI / 9) * 700} ${96 + Math.sin((i + .5) * Math.PI / 9) * 700}Z" fill="#fff" opacity=".045"/>`;
  for (let i = 0; i < 46; i++) s += `<circle cx="${rnd(W)}" cy="${rnd(92)}" r="${rnd(.5, 1.4)}" fill="#fff" opacity="${rnd(.4, 1)}"/>`;
  s += `<circle cx="394" cy="52" r="40" fill="#ffdf8e" opacity=".35" filter="url(#soft)"/><circle cx="394" cy="52" r="29" fill="url(#moon)"/><circle cx="386" cy="45" r="6" fill="#e2bd6a" opacity=".5"/><circle cx="402" cy="60" r="4" fill="#e2bd6a" opacity=".5"/><circle cx="401" cy="42" r="3" fill="#e2bd6a" opacity=".45"/>`;
  s += skyline(152, 74, '#2b1a4e', false) + skyline(154, 48, '#120d2b', true);
  // the name, with a thick dark edge like on real ones
  const name = (dx, dy, fill, more = '') => `<g transform="translate(${204 + dx} ${dy}) rotate(-4)">${T('LUCKY', 0, 66, 58, fill, 'Anton', `text-anchor="middle" letter-spacing="1.5" ${more}`)}${T('NIGHT', 24, 118, 58, fill, 'Anton', `text-anchor="middle" letter-spacing="1.5" ${more}`)}</g>`;
  s += name(3, 5, '#08061c', 'stroke="#08061c" stroke-width="13" stroke-linejoin="round"') + name(0, 0, '#b3125a', 'stroke="#fff" stroke-width="9" stroke-linejoin="round"') + name(0, 0, 'url(#gold)', 'stroke="#7a1146" stroke-width="4" paint-order="stroke" stroke-linejoin="round"');
  s += coin(56, 122, 25, .92, -14) + coin(28, 138, 17, .9, 10) + coin(424, 132, 21, .9, 16) + coin(396, 143, 14, .86, -8);
  s += `<g transform="translate(62 46) rotate(-12)">${star(0, 0, 0, '#fff')}<path d="${Array.from({ length: 40 }, (_, i) => { const a = i * Math.PI / 20, k = i % 2 ? 33 : 39; return `${i ? 'L' : 'M'}${Math.cos(a) * k} ${Math.sin(a) * k}`; }).join('')}Z" fill="#e0203a" stroke="#fff" stroke-width="2.5"/>${T('WIN UP TO', 0, -9, 10, '#fff', 'Oswald', 'text-anchor="middle"')}${T('$25,000', 0, 11, 19, '#ffe46b', 'Anton', 'text-anchor="middle"')}${T('INSTANTLY', 0, 23, 8, '#fff', 'Oswald', 'text-anchor="middle"')}</g>`;
  // under the silver: paper with a fine print, so the numbers are hard to copy
  const g = GRID, q = g.w / g.across;
  s += R(g.x - 6, g.y - 6, g.w + 12, g.h + 12, '#0a0820', 'rx="9"') + R(g.x - 4, g.y - 4, g.w + 8, g.h + 8, 'url(#gold)', 'rx="7"') + R(g.x, g.y, g.w, g.h, '#f7f1de', 'rx="3"');
  for (let y = 0; y < g.down; y++) for (let x = 0; x < g.across; x++) {
    const u = g.x + x * q, v = g.y + y * q;
    s += R(u + 3, v + 3, q - 6, q - 6, (x + y) % 2 ? '#fbeccb' : '#e9e6f4', 'rx="6"');
    for (let i = 0; i < 9; i++) s += `<path d="M${u + 5} ${v + 12 + i * 10}q${q / 8 - 1} -5 ${q / 4 - 2} 0t${q / 4 - 2} 0t${q / 4 - 2} 0t${q / 4 - 5} 0" fill="none" stroke="${(x + y) % 2 ? '#d9a642' : '#8c84c4'}" stroke-width=".7" opacity=".45"/>`;
  }
  s += R(g.x, 482, g.w, 42, '#0a0820', 'rx="8" opacity=".85"') + `<rect x="${g.x}" y="482" width="${g.w}" height="42" rx="8" fill="none" stroke="url(#gold)" stroke-width="1.6"/>`;
  s += R(0, 596, W, 64, '#f4efe2');
  let x = 24;
  while (x < 150) { const w = rnd(.8, 3); s += R(x, 603, w, 34, '#141414'); x += w + rnd(.9, 2.6); }
  s += T('0 27311 06613 8', 28, 649, 11, '#141414', 'Type');
  const small = ['Rub off the silver. All the numbers together are your score,', 'and a multiplier multiplies the whole score. The highest prize', 'your score reaches is yours. Overall odds about 1 in 4.', 'Pay to bearer. Void if torn, altered or already cashed in.'];
  small.forEach((l, i) => s += T(l, 166, 612 + i * 11.2, 9.4, '#2c2838', 'Oswald'));
  s += R(0, 0, W, H, '#fff', 'filter="url(#grain)" opacity=".22"');
  return s;
}

function coat() {
  const w = GRID.w, h = GRID.h, q = w / GRID.across;
  let s = `<defs><linearGradient id="silver" x1="0" y1="0" x2="1" y2=".7">${[['#9da1a8', 0], ['#c3c6cb', .18], ['#a9adb4', .36], ['#d0d2d6', .55], ['#a4a8af', .72], ['#c6c9ce', .88], ['#9a9ea6', 1]].map(([c, o]) => `<stop offset="${o}" stop-color="${c}"/>`).join('')}</linearGradient></defs>` + R(0, 0, w, h, 'url(#silver)');
  for (let y = -1; y < 13; y++) for (let x = -1; x < 10; x++) s += `<g transform="translate(${x * 52 + (y % 2) * 26} ${y * 26 + 10}) rotate(-18)">${(x + y) % 2 ? T('LUCKY', 0, 4, 10, '#7f848d', 'Anton', 'text-anchor="middle" letter-spacing=".8" opacity=".75"') : star(0, 0, 6, '#878c95', 'opacity=".7"')}</g>`;
  for (let y = 0; y < GRID.down; y++) for (let x = 0; x < GRID.across; x++) {
    const u = (x + .5) * q, v = (y + .5) * q;
    s += `<circle cx="${u}" cy="${v}" r="31" fill="#b6bac1" stroke="#6f747d" stroke-width="2"/><circle cx="${u}" cy="${v}" r="26.5" fill="none" stroke="#878c95" stroke-width="1" stroke-dasharray="3 2.4"/>` + T('?', u, v + 14.5, 40, '#6a6f79', 'Slab', 'text-anchor="middle"');
  }
  for (let i = 1; i < GRID.across; i++) s += `<path d="M${i * q} 4V${h - 4}" stroke="#747983" stroke-width="1.4" stroke-dasharray="6 4"/>`;
  for (let i = 1; i < GRID.down; i++) s += `<path d="M4 ${i * q}H${w - 4}" stroke="#747983" stroke-width="1.4" stroke-dasharray="6 4"/>`;
  return s + R(0, 0, w, h, '#fff', 'filter="url(#grain)" opacity=".55"');
}

/// The ticket lying in the light, for the bag. won: scratched open, with the number that won.
function lying(won) {
  const g = GRID, q = g.w / g.across;
  let s = ticket();
  if (!won) s += `<g transform="translate(${g.x} ${g.y})">${coat()}</g>`;
  else for (let i = 0; i < 12; i++) s += T(['25', '40', '10', 'x5', '60', '15', '90', '35', '50', 'x2', '20', '75'][i], g.x + (i % 4 + .5) * q, g.y + ((i / 4 | 0) + .5) * q + 17, 46, i % 6 === 3 ? '#c8102e' : '#1d1a33', 'Anton', 'text-anchor="middle"');
  if (won) s += `<g transform="translate(230 330) rotate(-16)">${R(-178, -52, 356, 104, '#e0203a', 'rx="12" stroke="#fff" stroke-width="8"')}${T('WINNER', 0, 31, 88, '#ffe46b', 'Anton', 'text-anchor="middle" letter-spacing="4"')}</g>`;
  const svg = `<svg width="${W}" height="${H}" viewBox="0 0 ${W} ${H}">${defs}${s}</svg>`;
  return `<div style="width:900px;height:900px;perspective:2600px;display:grid;place-items:center"><div style="transform:rotateX(38deg) rotateZ(-27deg) scale(1.12);transform-style:preserve-3d;position:relative;width:${W}px;height:${H}px">
    <div style="position:absolute;inset:0;border-radius:9px;background:#b9b19c;transform:translateZ(-7px)"></div><div style="position:absolute;inset:0;border-radius:9px;background:#d9d2be;transform:translateZ(-3.5px)"></div>
    <div style="position:absolute;inset:0;border-radius:9px;overflow:hidden">${svg}<div style="position:absolute;inset:0;background:linear-gradient(115deg,#fff5 0%,#fff0 30%,#fff3 46%,#fff0 60%,#0003 100%)"></div></div></div></div>`;
}

(async () => {
  const b = await chromium.launch();
  const shoot = async (html, w, h, to, wide, tall, trim) => {
    const p = await b.newPage({ viewport: { width: Math.ceil(w), height: Math.ceil(h) }, deviceScaleFactor: Math.max(wide / w, tall / h, 1) });
    await p.setContent(`<style>${faces}*{margin:0}body{background:transparent}svg{display:block}</style>${html}`);
    await p.evaluate(() => document.fonts.ready);
    const png = await p.screenshot({ omitBackground: true });
    // onto a picture of exactly that size; trim: only what's there, in the middle
    const out = await p.evaluate(async ([src, wide, tall, trim]) => {
      const i = new Image(); i.src = 'data:image/png;base64,' + src; await i.decode();
      let [x, y, w, h] = [0, 0, i.width, i.height];
      if (trim) {
        const c = new OffscreenCanvas(w, h).getContext('2d'); c.drawImage(i, 0, 0);
        const d = c.getImageData(0, 0, w, h).data; let [l, t, r, u] = [w, h, 0, 0];
        for (let v = 0; v < h; v++) for (let q = 0; q < w; q++) if (d[(v * w + q) * 4 + 3] > 8) { l = Math.min(l, q); r = Math.max(r, q); t = Math.min(t, v); u = Math.max(u, v); }
        const s = Math.max(r - l, u - t) * 1.04; [x, y, w, h] = [(l + r - s) / 2, (t + u - s) / 2, s, s];
      }
      const c = document.createElement('canvas'); c.width = wide; c.height = tall; const g = c.getContext('2d'); g.imageSmoothingQuality = 'high';
      g.drawImage(i, x, y, w, h, 0, 0, wide, tall); return c.toDataURL('image/png').split(',')[1];
    }, [png.toString('base64'), wide, tall, trim]);
    fs.writeFileSync(to, Buffer.from(out, 'base64'));
    await p.close();
  };
  const svg = (w, h, s) => `<svg width="${w}" height="${h}" viewBox="0 0 ${w} ${h}">${defs}${s}</svg>`;
  await shoot(svg(W, H, `<clipPath id="card"><rect x="1" y="1" width="${W - 2}" height="${H - 2}" rx="10"/></clipPath><g clip-path="url(#card)">${ticket()}</g>`), W, H, path.join(game, 'ticket.png'), 1024, 2048);
  await shoot(svg(GRID.w, GRID.h, coat()), GRID.w, GRID.h, path.join(game, 'ticket_silver.png'), 1024, 1024);
  await shoot(svg(128, 128, coin(64, 60, 54)), 128, 128, path.join(game, 'ticket_coin.png'), 256, 256);
  for (const [name, won] of [['ticket', false], ['ticket_won', true]]) {
    await shoot(lying(won), 900, 900, path.join(icons, name + '.png'), 256, 256, true);
    fs.copyFileSync(path.join(icons, name + '.png'), path.join(game, `item_${name}.png`));
  }
  await b.close();
})();
