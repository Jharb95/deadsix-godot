// Everything printed in the casino: cards, chips, the three cloths, the numbers of the wheel, the rug, labels, screens, signs.
// node prints.js <folder with svg-cards> <out>   (see README.md)
const { chromium } = require('playwright')
const fs = require('fs'), path = require('path')
const [cards, out] = process.argv.slice(2)
const only = process.argv[4]

const page = async () => {
  // K: how many pixels each way for one of the measures below. What's read from close by is drawn twice as fine
  let K = 1
  const canvas = (w, h) => { const c = document.createElement('canvas'); c.width = w * K; c.height = h * K; const g = c.getContext('2d'); g.scale(K, K); g.textAlign = 'center'; g.textBaseline = 'middle'; return [c, g] }
  let seed = 7
  const dice = () => (seed = (seed * 16807) % 2147483647) / 2147483647
  const SERIF = '"Liberation Serif", serif', SANS = '"Liberation Sans Narrow", "Liberation Sans", sans-serif'
  const GOLD = '#d9b45c', CREAM = '#efe6cf'
  const reds = [1, 3, 5, 7, 9, 12, 14, 16, 18, 19, 21, 23, 25, 27, 30, 32, 34, 36]
  const wheel = [0, 32, 15, 19, 4, 21, 2, 25, 17, 34, 6, 27, 13, 36, 11, 30, 8, 23, 10, 5, 24, 16, 33, 1, 20, 14, 31, 9, 22, 18, 29, 7, 28, 12, 35, 3, 26]

  // wool under a lamp: a woven grain, worn a little where hands and chips go
  function wool(g, w, h, color, wear = []) {
    g.fillStyle = color; g.fillRect(0, 0, w, h)
    for (const [x, y, r, a] of wear) {
      const s = g.createRadialGradient(x, y, 0, x, y, r)
      s.addColorStop(0, `rgba(255,255,255,${a})`); s.addColorStop(1, 'rgba(255,255,255,0)')
      g.fillStyle = s; g.fillRect(0, 0, w, h)
    }
  }
  function grain(g, w, h, how) {
    w = g.canvas.width; h = g.canvas.height
    const d = g.getImageData(0, 0, w, h), p = d.data
    for (let y = 0, i = 0; y < h; y++) for (let x = 0; x < w; x++, i += 4) {
      const n = (dice() - .5) * how + ((x + y) % 3 - 1) * how * .12
      p[i] += n; p[i + 1] += n; p[i + 2] += n
    }
    g.putImageData(d, 0, 0)
  }
  function arc(g, text, x, y, r, size, font, color, spread = 1, down = true) {
    // along a circle: letter by letter. down: read from below, bending like a smile
    const [, style, face] = font.match(/^(bold |italic )?(.*)$/)
    g.save(); g.font = `${style ?? ''}${size}px ${face}`; g.fillStyle = color
    const all = [...text].map(c => g.measureText(c).width * spread), whole = all.reduce((a, b) => a + b, 0)
    let at = -whole / 2
    for (const [i, c] of [...text].entries()) {
      const a = (at + all[i] / 2) / r
      g.save(); g.translate(x, y); g.rotate(down ? -a : a); g.translate(0, down ? r : -r); g.fillText(c, 0, 0); g.restore()
      at += all[i]
    }
    g.restore()
  }
  const suits = '\u2663\u2666\u2665\u2660'

  const draw = {
    // ---------------------------------------------------------------- cards: 10 beside each other, 7 rows
    async cards(svgs) {
      const [c, g] = canvas(2048, 2048), W = 204.8, H = 2048 / 7
      g.fillStyle = '#f7f5ee'; g.fillRect(0, 0, 2048, 2048)
      for (const [i, s] of svgs.entries()) {
        const im = new Image(); im.src = 'data:image/svg+xml;base64,' + s; await im.decode()
        const x = i % 10 * W, y = Math.floor(i / 10) * H
        g.save(); g.beginPath(); g.rect(x, y, W, H); g.clip()
        g.drawImage(im, x - 1, y - 1, W + 2, H + 2)          // its own thin black line stays outside
        g.restore()
      }
      const x = 2 * W, y = 5 * H                              // the back
      g.save(); g.translate(x, y); g.beginPath(); g.rect(0, 0, W, H); g.clip()
      g.fillStyle = '#f7f5ee'; g.fillRect(0, 0, W, H)
      g.fillStyle = '#7d1420'; g.beginPath(); g.roundRect(13, 13, W - 26, H - 26, 8); g.fill(); g.clip()
      g.strokeStyle = '#e8d9b4'; g.lineWidth = 1.3
      for (let i = -30; i < 60; i++) { g.beginPath(); g.moveTo(i * 11, 0); g.lineTo(i * 11 + H, H); g.moveTo(i * 11, H); g.lineTo(i * 11 + H, 0); g.stroke() }
      g.fillStyle = '#7d1420'; g.beginPath(); g.ellipse(W / 2, H / 2, 48, 66, 0, 0, 7); g.fill(); g.lineWidth = 3; g.stroke()
      g.fillStyle = '#e8d9b4'; g.font = `bold 74px ${SERIF}`; g.fillText('6', W / 2, H / 2 + 3)
      g.restore()
      return c.toDataURL('image/png')
    },
    // ---------------------------------------------------------------- chips: 7 faces of 256 in a row, their edges below
    chips() {
      const [c, g] = canvas(2048, 512)
      const kinds = [['1', '#e9e5da', '#33557f'], ['5', '#a81f24', '#efe6d2'], ['25', '#1d6b3c', '#efe6d2'], ['100', '#1c1c1f', '#efe6d2'], ['500', '#57307f', '#efe6d2'], ['1K', '#d8a51c', '#1c1c1f'], ['5K', '#b5551f', '#efe6d2']]
      g.fillStyle = '#888'; g.fillRect(0, 0, 2048, 512)
      kinds.forEach(([n, a, b], i) => {
        const x = i * 256 + 128, y = 128
        g.fillStyle = a; g.fillRect(i * 256, 0, 256, 256)
        for (let k = 0; k < 6; k++) {                          // the spots on the rim, moulded through
          const t = k * Math.PI / 3
          g.fillStyle = b; g.beginPath(); g.arc(x, y, 150, t - .17, t + .17); g.arc(x, y, 90, t + .17, t - .17, true); g.fill()
          g.fillStyle = a; g.beginPath(); g.arc(x, y, 150, t - .05, t + .05); g.arc(x, y, 90, t + .05, t - .05, true); g.fill()
        }
        g.strokeStyle = 'rgba(0,0,0,.35)'; g.lineWidth = 3; g.beginPath(); g.arc(x, y, 88, 0, 7); g.stroke()
        g.fillStyle = '#f1ead8'; g.beginPath(); g.arc(x, y, 72, 0, 7); g.fill()
        g.strokeStyle = a == '#e9e5da' ? b : a; g.lineWidth = 5; g.beginPath(); g.arc(x, y, 63, 0, 7); g.stroke()
        g.fillStyle = '#1b1917'; g.font = `bold ${n.length > 2 ? 48 : 62}px ${SANS}`; g.fillText(n, x, y + 3)
        arc(g, 'LUCKY SIX', x, y, 50, 14, SANS, '#1b1917', 1.1, false)
        // the edge: once around is 256 wide
        g.fillStyle = a; g.fillRect(i * 256, 256, 256, 256)
        for (let k = 0; k < 6; k++) { const e = i * 256 + (k + .5) * 256 / 6; g.fillStyle = b; g.fillRect(e - 7, 256, 5, 256); g.fillRect(e + 2, 256, 5, 256) }
        g.fillStyle = 'rgba(0,0,0,.45)'; g.fillRect(i * 256, 256, 256, 22); g.fillRect(i * 256, 490, 256, 22)
      })
      grain(g, 2048, 512, 10)
      return c.toDataURL('image/png')
    },
    // ---------------------------------------------------------------- 2.26 x 0.92 m. The numbers go where Roulette.cs has them
    roulette() {
      const S = 2048 / 2.26, w = 2048, h = Math.round(.92 * S), [c, g] = canvas(w, h)
      wool(g, w, h, '#0f5636', [[1250, 430, 700, .05], [500, 300, 350, .03]])
      const X = m => (m + .30 + .80) * S, Y = m => (m + .18) * S       // the zero line is 1.10 m from the left edge, the top 0.18 m down
      const Wd = .082, T = .098, D = .085
      g.strokeStyle = CREAM; g.lineWidth = 3.2; g.lineJoin = 'round'
      const box = (x, y, a, b) => g.strokeRect(X(x), Y(y), a * S, b * S)
      const oval = (x, y, rx, ry, n, color, size = 34) => {
        g.save(); g.translate(X(x), Y(y)); g.fillStyle = color; g.beginPath(); g.ellipse(0, 0, rx * S, ry * S, 0, 0, 7); g.fill()
        g.rotate(-Math.PI / 2); g.fillStyle = '#fff'; g.font = `bold ${size}px ${SERIF}`; g.fillText(n, 0, 2); g.restore()
      }
      for (let k = 0; k < 12; k++) for (let r = 0; r < 3; r++) {
        const n = k * 3 + 3 - r
        box(k * Wd, r * T, Wd, T)
        oval((k + .5) * Wd, (r + .5) * T, .029, .037, n, reds.includes(n) ? '#a3161f' : '#121214', 40)
      }
      g.beginPath(); g.moveTo(X(0), Y(0)); g.lineTo(X(-.045), Y(0)); g.lineTo(X(-.085), Y(1.5 * T)); g.lineTo(X(-.045), Y(3 * T)); g.lineTo(X(0), Y(3 * T)); g.closePath(); g.stroke()
      g.save(); g.translate(X(-.042), Y(1.5 * T)); g.rotate(-Math.PI / 2); g.fillStyle = CREAM; g.font = `bold 52px ${SERIF}`; g.fillText('0', 0, 0); g.restore()
      for (let r = 0; r < 3; r++) { box(12 * Wd, r * T, Wd, T); g.save(); g.translate(X(12.5 * Wd), Y((r + .5) * T)); g.rotate(-Math.PI / 2); g.fillStyle = CREAM; g.font = `bold 27px ${SERIF}`; g.fillText('2 to 1', 0, 0); g.restore() }
      ;['1st 12', '2nd 12', '3rd 12'].forEach((t, i) => { box(i * 4 * Wd, 3 * T, 4 * Wd, D); g.fillStyle = CREAM; g.font = `italic bold 42px ${SERIF}`; g.fillText(t, X((i * 4 + 2) * Wd), Y(3 * T + D / 2)) })
      ;['1 to 18', 'EVEN', '', '', 'ODD', '19 to 36'].forEach((t, i) => {
        box(i * 2 * Wd, 3 * T + D, 2 * Wd, D); g.fillStyle = CREAM; g.font = `bold 32px ${SERIF}`; g.fillText(t, X((i * 2 + 1) * Wd), Y(3 * T + D * 1.5))
        if (i == 2 || i == 3) { const x = X((i * 2 + 1) * Wd), y = Y(3 * T + D * 1.5); g.fillStyle = i == 2 ? '#121214' : '#a3161f'; g.beginPath(); g.moveTo(x - 58, y); g.lineTo(x, y - 29); g.lineTo(x + 58, y); g.lineTo(x, y + 29); g.closePath(); g.fill(); g.lineWidth = 2; g.stroke(); g.lineWidth = 3.2 }
      })
      g.fillStyle = GOLD; g.font = `italic bold 30px ${SERIF}`; g.fillText('Lucky Six  \u2022  single zero roulette  \u2022  inside $25 to $1,000   outside $25 to $5,000', X(.49), Y(-.075))
      grain(g, w, h, 16)
      return c.toDataURL('image/png')
    },
    // ---------------------------------------------------------------- 2.10 x 1.24 m, the dealer's straight side up
    blackjack() {
      const S = 2048 / 2.10, w = 2048, h = Math.round(1.24 * S), [c, g] = canvas(w, h)
      wool(g, w, h, '#7a1a26', [[1024, 700, 800, .05]])
      const x = w / 2, y = .14 * S
      arc(g, 'BLACKJACK PAYS 3 TO 2', x, y - 520, 520 + .30 * S, 84, `bold ${SERIF}`, GOLD, 1.12)
      arc(g, 'Dealer stands on all 17s and must draw to 16', x, y - 520, 520 + .385 * S, 36, `italic ${SERIF}`, CREAM, 1.12)
      g.strokeStyle = CREAM; g.lineWidth = 3
      for (const r of [.44, .515]) { g.beginPath(); g.arc(x, y - 520, 520 + r * S, Math.PI * .5 - .72, Math.PI * .5 + .72); g.stroke() }
      arc(g, 'INSURANCE PAYS 2 TO 1    \u2666    INSURANCE PAYS 2 TO 1', x, y - 520, 520 + .479 * S, 38, `bold ${SERIF}`, CREAM, 1.1)
      // the boxes: BlackjackTable.Box has the same numbers
      for (let i = 0; i < 5; i++) {
        const a = (i - 2) * 34 * Math.PI / 180, bx = x + Math.sin(a) * .80 * S, by = (.18 + Math.cos(a) * .72) * S
        g.save(); g.translate(bx, by); g.rotate(-a)
        g.strokeStyle = GOLD; g.lineWidth = 5; g.beginPath(); g.arc(0, 0, .066 * S, 0, 7); g.stroke(); g.lineWidth = 2; g.beginPath(); g.arc(0, 0, .058 * S, 0, 7); g.stroke()
        g.globalAlpha = .5; g.fillStyle = GOLD; g.font = `64px ${SERIF}`; g.fillText(suits[i % 4], 0, 4); g.restore()
      }
      grain(g, w, h, 16)
      return c.toDataURL('image/png')
    },
    // ---------------------------------------------------------------- 2.24 x 1.02 m
    poker() {
      const S = 2048 / 2.24, w = 2048, h = Math.round(1.02 * S), [c, g] = canvas(w, h)
      wool(g, w, h, '#123a5a', [[1024, 460, 700, .06]])
      const race = r => { g.beginPath(); const hh = .51 * S - r * S; g.arc(.51 * S, .51 * S, hh, Math.PI / 2, Math.PI * 1.5); g.arc(w - .51 * S, .51 * S, hh, -Math.PI / 2, Math.PI / 2); g.closePath() }
      race(.19); g.fillStyle = 'rgba(0,0,0,.16)'; g.fill(); g.strokeStyle = GOLD; g.lineWidth = 5; g.stroke(); race(.203); g.lineWidth = 1.6; g.stroke()
      g.fillStyle = GOLD; g.globalAlpha = .55; g.font = `italic bold 74px ${SERIF}`; g.fillText('Lucky Six', w / 2, h * .66); g.font = `28px ${SERIF}`; g.fillText("NO LIMIT HOLD'EM", w / 2, h * .725); g.globalAlpha = 1
      g.strokeStyle = 'rgba(239,230,207,.45)'; g.lineWidth = 2
      for (let i = 0; i < 5; i++) { g.beginPath(); g.roundRect(w / 2 + (i - 2) * .076 * S - .034 * S, .39 * S, .068 * S, .094 * S, 6); g.stroke() }     // PokerTable.Board
      grain(g, w, h, 16)
      return c.toDataURL('image/png')
    },
    // ---------------------------------------------------------------- the part of the wheel that turns, from above, 52 cm wide
    wheel() {
      const n = 2048, R = n / 2 / .26, [c, g] = canvas(n, n)
      g.translate(n / 2, n / 2)
      g.fillStyle = '#3a1d10'; g.fillRect(-n / 2, -n / 2, n, n)
      const each = Math.PI * 2 / 37
      wheel.forEach((v, i) => {
        const a = i * each                                   // clockwise from the top
        g.fillStyle = v == 0 ? '#0e6a37' : reds.includes(v) ? '#a5141d' : '#101012'
        g.beginPath(); g.arc(0, 0, .256 * R, a - each / 2 - Math.PI / 2, a + each / 2 - Math.PI / 2); g.arc(0, 0, .153 * R, a + each / 2 - Math.PI / 2, a - each / 2 - Math.PI / 2, true); g.fill()
        g.save(); g.rotate(a); g.translate(0, -.2305 * R); g.fillStyle = '#f4efe2'; g.font = `bold 118px ${SANS}`; g.scale(.94, 1.12); g.fillText(v, 0, 4); g.restore()
      })
      g.strokeStyle = GOLD; g.lineWidth = 7
      for (const r of [.2525, .2085]) { g.beginPath(); g.arc(0, 0, r * R, 0, 7); g.stroke() }
      return c.toDataURL('image/png')
    },
    // ---------------------------------------------------------------- a woven rug, 4 x 2.8 m
    rug() {
      const w = 1536, h = 1076, [c, g] = canvas(w, h), ink = ['#5e1a1c', '#1f2742', '#c3a267', '#8a3324', '#e0cfa4']
      g.fillStyle = ink[0]; g.fillRect(0, 0, w, h)
      const frame = (m, t, color) => { g.strokeStyle = color; g.lineWidth = t; g.strokeRect(m + t / 2, m + t / 2, w - 2 * m - t, h - 2 * m - t) }
      frame(0, 26, ink[1]); frame(26, 8, ink[2]); frame(34, 84, ink[3]); frame(118, 8, ink[2]); frame(126, 26, ink[1]); frame(152, 6, ink[4])
      const star = (x, y, r, a, b) => { for (const [k, col] of [[1, a], [.62, b], [.28, a]]) { g.fillStyle = col; g.beginPath(); for (let i = 0; i < 16; i++) { const t = i * Math.PI / 8, q = r * k * (i % 2 ? .62 : 1); g.lineTo(x + Math.cos(t) * q, y + Math.sin(t) * q) } g.fill() } }
      for (let x = 76; x <= w - 70; x += (w - 152) / 16) for (const y of [76, h - 76]) star(x, y, 32, ink[4], ink[1])
      for (let y = 76; y <= h - 70; y += (h - 152) / 11) for (const x of [76, w - 76]) star(x, y, 32, ink[4], ink[1])
      for (let i = 0; i < 9; i++) for (let j = 0; j < 6; j++) { const x = 250 + i * (w - 500) / 8, y = 245 + j * (h - 490) / 5; star(x, y, 30, i + j & 1 ? ink[2] : ink[1], ink[3]); g.fillStyle = ink[2]; for (const [a, b] of [[44, 0], [-44, 0], [0, 40], [0, -40]]) { g.beginPath(); g.moveTo(x + a, y + b - 7); g.lineTo(x + a + 7, y + b); g.lineTo(x + a, y + b + 7); g.lineTo(x + a - 7, y + b); g.fill() } }
      const lozenge = (x, y, rx, ry, col) => { g.fillStyle = col; g.beginPath(); for (let i = 0; i < 40; i++) { const t = i / 40, s = Math.floor(t * 4), f = t * 4 - s, st = Math.round(f * 9) / 9, p = [[rx, 0], [0, ry], [-rx, 0], [0, -ry], [rx, 0]]; g.lineTo(x + p[s][0] * (1 - st) + p[s + 1][0] * st, y + p[s][1] * (1 - f) + p[s + 1][1] * f) } g.fill() }
      lozenge(w / 2, h / 2, 400, 300, ink[1]); lozenge(w / 2, h / 2, 375, 280, ink[2]); lozenge(w / 2, h / 2, 355, 265, ink[3]); lozenge(w / 2, h / 2, 215, 160, ink[1]); star(w / 2, h / 2, 110, ink[4], ink[0])
      for (const s of [-1, 1]) star(w / 2 + s * 275, h / 2, 46, ink[4], ink[1])
      // worn and woven
      const d = g.getImageData(0, 0, w, h), p = d.data
      for (let y = 0, i = 0; y < h; y++) { const row = (dice() - .5) * 14; for (let x = 0; x < w; x++, i += 4) { const n = row + (dice() - .5) * 30 + (y % 3 ? 5 : -12) + (x % 4 ? 0 : -8); for (let k = 0; k < 3; k++) p[i + k] = p[i + k] * .84 + 8 + n } }
      g.putImageData(d, 0, 0)
      return c.toDataURL('image/png')
    },
    // ---------------------------------------------------------------- labels for bottles, 4 x 2; below them posters and papers
    labels() {
      const [c, g] = canvas(2048, 2048)
      g.fillStyle = '#222'; g.fillRect(0, 0, 2048, 2048)
      const all = [['OLD MESA', 'Kentucky style bourbon', '#e8d8b0', '#4a2310', '#8c1d18'], ['Coyote Ridge', 'rye whiskey', '#1b1a18', '#e0b65a', '#e0b65a'], ['PALOMA NEGRA', 'tequila reposado', '#0f4b4a', '#f0e2bd', '#e8893a'], ['Saint Alder', 'London dry gin', '#dfe8ea', '#1c3c5e', '#1c3c5e'],
        ['VOLNA', 'vodka', '#f4f4f2', '#b01c24', '#20242c'], ['Captain Moss', 'dark rum', '#3c1f12', '#f0d79c', '#c9502b'], ['Bitterroot', 'amaro', '#b8471f', '#fdf0d0', '#2a1408'], ['DRY LAKE', 'lager', '#c9a227', '#26190a', '#a3161f']]
      all.forEach(([a, b, paper, ink, second], i) => {
        const x = i % 4 * 512, y = Math.floor(i / 4) * 512
        g.fillStyle = paper; g.fillRect(x, y, 512, 512); g.strokeStyle = ink; g.lineWidth = 6; g.strokeRect(x + 26, y + 26, 460, 460); g.lineWidth = 2; g.strokeRect(x + 38, y + 38, 436, 436)
        g.fillStyle = second; g.beginPath(); g.arc(x + 256, y + 155, 74, 0, 7); g.fill(); g.fillStyle = paper; g.font = `100px ${SERIF}`; g.fillText('\u2605\u2663\u2666\u2660\u2665\u2694\u2618\u2600'[i], x + 256, y + 160)
        g.fillStyle = ink; let s = 82; do g.font = `bold ${s -= 2}px ${SERIF}`; while (g.measureText(a).width > 410); g.fillText(a, x + 256, y + 300)
        g.font = `italic 36px ${SERIF}`; g.fillText(b, x + 256, y + 362); g.font = `24px ${SANS}`; g.fillText('70 cl   40% vol', x + 256, y + 428)
      })
      // four posters, 512 x 1024
      const poster = (i, paper, f) => { const x = i * 512; g.save(); g.beginPath(); g.rect(x, 1024, 512, 1024); g.clip(); g.translate(x, 1024); g.fillStyle = paper; g.fillRect(0, 0, 512, 1024); f(); g.restore() }
      poster(0, '#d9b878', () => {          // desert
        g.fillStyle = '#c4512a'; g.beginPath(); g.arc(256, 430, 170, 0, 7); g.fill()
        g.fillStyle = '#7a2f22'; g.beginPath(); g.moveTo(0, 640); for (const [x, y] of [[60, 560], [170, 555], [185, 640], [300, 645], [320, 520], [440, 515], [460, 620], [512, 630]]) g.lineTo(x, y); g.lineTo(512, 780); g.lineTo(0, 780); g.fill()
        g.fillStyle = '#3c1f1c'; g.fillRect(0, 760, 512, 264); g.fillStyle = '#1f3a2c'; for (const [x, k] of [[110, 1], [410, .75]]) { g.beginPath(); g.roundRect(x - 20 * k, 780 - 260 * k, 40 * k, 270 * k, 20 * k); g.roundRect(x - 75 * k, 780 - 190 * k, 28 * k, 90 * k, 14 * k); g.roundRect(x - 75 * k, 780 - 125 * k, 80 * k, 28 * k, 14 * k); g.roundRect(x + 45 * k, 780 - 220 * k, 28 * k, 90 * k, 14 * k); g.roundRect(x, 780 - 155 * k, 70 * k, 28 * k, 14 * k); g.fill() }
        g.fillStyle = '#f3dfb0'; g.font = `bold 84px ${SERIF}`; g.fillText('DRY LAKE', 256, 880); g.font = `italic 38px ${SERIF}`; g.fillText('nothing for miles', 256, 950); g.fillStyle = '#3c1f1c'; g.font = `bold 40px ${SANS}`; g.fillText('STAY A WHILE', 256, 110)
      })
      poster(1, '#efe3c4', () => {          // live music
        g.fillStyle = '#a3161f'; g.fillRect(0, 0, 512, 230); g.fillStyle = '#efe3c4'; g.font = `bold 96px ${SANS}`; g.fillText('LIVE', 256, 82); g.fillText('MUSIC', 256, 174)
        g.fillStyle = '#1d1a18'; g.save(); g.translate(256, 560); g.rotate(-.5); g.beginPath(); g.ellipse(0, 110, 118, 100, 0, 0, 7); g.ellipse(0, -10, 86, 74, 0, 0, 7); g.fill(); g.fillRect(-15, -330, 30, 340); g.fillRect(-28, -390, 56, 80); g.fillStyle = '#efe3c4'; g.beginPath(); g.arc(0, 40, 36, 0, 7); g.fill(); g.restore()
        g.fillStyle = '#1d1a18'; g.font = `bold 58px ${SERIF}`; g.fillText('Every Friday', 256, 860); g.font = `34px ${SERIF}`; g.fillText('on the Lucky Six stage', 256, 920); g.fillText('doors at eight', 256, 966)
      })
      poster(2, '#e9e2cf', () => {          // house rules
        g.fillStyle = '#1d1a18'; g.font = `bold 74px ${SERIF}`; g.fillText('HOUSE', 256, 90); g.fillText('RULES', 256, 165); g.fillRect(60, 215, 392, 5)
        g.font = `bold 40px ${SERIF}`; ['Guns stay down.', 'No fighting.', 'No credit.', 'Chips are cash.', 'The dealer is', 'always right.', 'Leave your', 'troubles outside.'].forEach((t, i) => g.fillText(t, 256, 290 + i * 74 + (i > 5 ? 26 : 0) + (i > 3 ? 26 : 0)))
        g.fillStyle = '#a3161f'; g.font = `bold 96px ${SERIF}`; g.fillText('6', 256, 955)
      })
      poster(3, '#16253f', () => {          // hands of poker
        g.fillStyle = '#efe6cf'; g.font = `bold 58px ${SERIF}`; g.fillText('POKER HANDS', 256, 70); g.font = `bold 27px ${SANS}`
        const hands = [['Royal flush', 'A\u2660 K\u2660 Q\u2660 J\u2660 10\u2660'], ['Straight flush', '9\u2665 8\u2665 7\u2665 6\u2665 5\u2665'], ['Four of a kind', '8\u2663 8\u2666 8\u2665 8\u2660 K\u2663'], ['Full house', 'Q\u2663 Q\u2666 Q\u2665 4\u2660 4\u2666'], ['Flush', 'K\u2666 J\u2666 8\u2666 4\u2666 3\u2666'], ['Straight', '7\u2663 6\u2665 5\u2660 4\u2666 3\u2663'], ['Three of a kind', '5\u2663 5\u2666 5\u2665 J\u2660 2\u2666'], ['Two pair', 'K\u2663 K\u2665 9\u2660 9\u2666 4\u2663'], ['Pair', 'A\u2663 A\u2665 10\u2660 6\u2666 2\u2663'], ['High card', 'A\u2660 J\u2666 8\u2663 5\u2665 2\u2660']]
        hands.forEach(([a, b], i) => { const y = 145 + i * 87; g.fillStyle = '#d9b45c'; g.font = `bold 30px ${SERIF}`; g.fillText(a, 256, y); g.fillStyle = '#efe6cf'; g.font = `32px ${SERIF}`; g.fillText(b, 256, y + 38) })
      })
      grain(g, 2048, 2048, 9)
      return c.toDataURL('image/png')
    },
    // ---------------------------------------------------------------- what glows: screens, a lit sign, windows with curtains (each 512)
    screens() {
      const [c, g] = canvas(2048, 1024)
      const at = (i, f) => { g.save(); g.translate(i % 4 * 512, Math.floor(i / 4) * 512); g.beginPath(); g.rect(0, 0, 512, 512); g.clip(); f(); g.restore() }
      at(0, () => { g.fillStyle = '#0b2747'; g.fillRect(0, 0, 512, 512); g.fillStyle = '#fff'; g.font = `bold 60px ${SANS}`; g.fillText('CASH', 256, 90); g.font = `30px ${SANS}`; g.fillText('Out of order', 256, 180); g.fillText('Your cash works at', 256, 260); g.fillText('every table.', 256, 300); g.fillStyle = '#e8b23a'; g.fillRect(120, 380, 272, 60); g.fillStyle = '#0b2747'; g.font = `bold 32px ${SANS}`; g.fillText('LUCKY SIX', 256, 412) })
      at(1, () => { g.fillStyle = '#101418'; g.fillRect(0, 0, 512, 512); g.fillStyle = '#e8b23a'; g.font = `bold 64px ${SANS}`; g.fillText('PARKING', 256, 90); g.fillStyle = '#fff'; g.font = `34px ${SANS}`; g.fillText('Your ride is ready', 256, 190); g.fillStyle = '#2f9e57'; g.beginPath(); g.roundRect(76, 260, 360, 120, 20); g.fill(); g.fillStyle = '#fff'; g.font = `bold 54px ${SANS}`; g.fillText('GO HOME', 256, 322) })
      const tv = (f) => { const s = g.createLinearGradient(0, 0, 0, 512); s.addColorStop(0, '#4c7fb5'); s.addColorStop(.5, '#d99a5b'); s.addColorStop(.52, '#7b5a3a'); s.addColorStop(1, '#3b2a1e'); g.fillStyle = s; g.fillRect(0, 0, 512, 512); f(); g.fillStyle = 'rgba(10,14,24,.85)'; g.fillRect(0, 430, 512, 60) }
      at(2, () => { tv(() => { g.fillStyle = '#5a5148'; g.beginPath(); g.moveTo(200, 262); g.lineTo(312, 262); g.lineTo(512, 512); g.lineTo(0, 512); g.fill(); g.fillStyle = '#d9d2c0'; for (let i = 0; i < 5; i++) g.fillRect(253 - i, 280 + i * i * 9, 6 + i * 2, 10 + i * 6); g.fillStyle = '#a3161f'; g.beginPath(); g.roundRect(290, 330, 110, 46, 14); g.fill(); g.fillStyle = '#20242c'; g.fillRect(306, 318, 70, 24); g.fillStyle = '#111'; for (const x of [312, 378]) { g.beginPath(); g.arc(x, 376, 15, 0, 7); g.fill() } }); g.fillStyle = '#fff'; g.font = `bold 30px ${SANS}`; g.fillText('DESERT RALLY   LAP 12', 256, 461) })
      at(3, () => { g.fillStyle = '#14532d'; g.fillRect(0, 0, 512, 512); g.fillStyle = '#efe6cf'; g.font = `bold 60px ${SERIF}`; g.fillText('HOLD\u2019EM', 256, 90); g.fillText('TONIGHT', 256, 160); ['A\u2660', 'K\u2665', 'Q\u2663'].forEach((t, i) => { g.save(); g.translate(256 + (i - 1) * 110, 310); g.rotate((i - 1) * .16); g.fillStyle = '#f7f5ee'; g.beginPath(); g.roundRect(-55, -78, 110, 156, 10); g.fill(); g.fillStyle = i == 1 ? '#a3161f' : '#111'; g.font = `bold 58px ${SERIF}`; g.fillText(t, 0, 0); g.restore() }); g.fillStyle = '#e8b23a'; g.font = `bold 34px ${SANS}`; g.fillText('blinds $25 / $50', 256, 455) })
      const curtain = (i, color, gap, lamp) => at(i, () => { g.fillStyle = lamp; g.fillRect(0, 0, 512, 512); for (let x = 0; x < 512; x += 2) { const open = Math.abs(x - 256) < gap; const f = .55 + .3 * Math.sin(x * .11) + .15 * Math.sin(x * .31 + 1); if (!open) { g.fillStyle = color; g.globalAlpha = .55 + .4 * f; g.fillRect(x, 0, 2, 512); g.globalAlpha = 1 } } const s = g.createRadialGradient(256, 200, 30, 256, 256, 400); s.addColorStop(0, 'rgba(0,0,0,0)'); s.addColorStop(1, 'rgba(0,0,0,.65)'); g.fillStyle = s; g.fillRect(0, 0, 512, 512) })
      curtain(4, '#8a4a1c', 46, '#ffd998'); curtain(5, '#5b6b2f', 0, '#e8c078')
      at(6, () => { g.fillStyle = '#0a1020'; g.fillRect(0, 0, 512, 512); for (let y = 8; y < 512; y += 22) { g.fillStyle = '#b9ab90'; g.fillRect(0, y, 512, 15); g.fillStyle = 'rgba(0,0,0,.35)'; g.fillRect(0, y + 11, 512, 4) } })
      at(7, () => { g.fillStyle = '#f2ead4'; g.fillRect(0, 0, 512, 512); g.fillStyle = '#a3161f'; g.font = `bold 92px ${SANS}`; g.fillText('VACANCY', 256, 128, 480); g.fillStyle = '#1d1a18'; g.font = `bold 60px ${SANS}`; g.fillText('POKER', 256, 250); g.fillText('BLACKJACK', 256, 325); g.fillText('ROULETTE', 256, 400) })
      return c.toDataURL('image/png')
    },
  }
  const fine = ['cards', 'chips', 'roulette', 'blackjack', 'poker', 'wheel']
  window.draw = (n, ...a) => { K = fine.includes(n) ? 2 : 1; return draw[n](...a) }
}

;(async () => {
  const browser = await chromium.launch(), tab = await browser.newPage()
  await tab.goto('about:blank'); await tab.evaluate(page)
  const names = ['', '', '2', '3', '4', '5', '6', '7', '8', '9', '10', 'jack', 'queen', 'king', 'ace'], suits = ['clubs', 'diamonds', 'hearts', 'spades'], svgs = []
  for (let i = 0; i < 52; i++) { const r = CARD(i); svgs.push(fs.readFileSync(path.join(cards, `${names[r.rank]}_of_${suits[r.suit]}.svg`)).toString('base64')) }
  function CARD(i) { return { rank: i % 13 + 2, suit: Math.floor(i / 13) } }          // Card.At in Cards.cs
  for (const n of ['cards', 'chips', 'roulette', 'blackjack', 'poker', 'wheel', 'rug', 'labels', 'screens']) {
    if (only && !only.split(',').includes(n)) continue
    const png = await tab.evaluate(([n, s]) => draw(n, s), [n, n == 'cards' ? svgs : null])
    fs.writeFileSync(path.join(out, `hub_${n}.png`), Buffer.from(png.split(',')[1], 'base64'))
  }
  await browser.close()
})()
