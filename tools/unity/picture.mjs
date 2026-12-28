// Draws the moments that `mini picture <folder>` wrote down: node picture.mjs <folder> <folder with three> [width] [names...]
// It's NOT how the game looks in Unity: same models and poses, other light and colors.
import http from 'node:http'
import fs from 'node:fs'
import path from 'node:path'
import { createRequire } from 'node:module'
const { chromium } = createRequire(import.meta.url)('playwright')
const [folder, three, width = '1280', ...names] = process.argv.slice(2)
const kinds = { '.html': 'text/html', '.js': 'text/javascript', '.gltf': 'application/json', '.jpg': 'image/jpeg', '.png': 'image/png' }
const server = http.createServer((q, r) => {
  const u = decodeURIComponent(q.url)
  const at = u == '/' ? new URL('picture.html', import.meta.url).pathname : u.startsWith('/three/') ? path.join(three, u.slice(7)) : u.startsWith('/file/') ? u.slice(5)
    : u == '/shaft' ? new URL('../../unity/Assets/Resources/Shaders/Shaft.hlsl', import.meta.url).pathname
    : u.startsWith('/font/') ? new URL('../../unity/Assets/Resources/Fonts/' + path.basename(u), import.meta.url).pathname : ''
  if (!at || !fs.existsSync(at)) return r.writeHead(404).end()
  r.writeHead(200, { 'Content-Type': kinds[path.extname(at)] ?? 'application/octet-stream' })
  fs.createReadStream(at).pipe(r)
}).listen(0, '127.0.0.1')
await new Promise(ok => server.on('listening', ok))
const browser = await chromium.launch({ args: ['--use-angle=swiftshader', '--enable-unsafe-swiftshader', '--ignore-gpu-blocklist'] })
const w = +width, h = Math.round(w * 9 / 16)
const page = await browser.newPage({ viewport: { width: w, height: h } })
page.on('console', m => m.type() == 'error' && console.log(m.text()))
page.on('pageerror', e => console.log(String(e)))
await page.goto(`http://127.0.0.1:${server.address().port}/`)
await page.waitForFunction(() => window.draw)
for (const f of fs.readdirSync(folder).filter(f => f.endsWith('.json') && (!names.length || names.some(n => f.startsWith(n))))) {
  await page.evaluate(([f, w, h]) => window.draw(f, w, h), [path.resolve(folder, f), w, h])
  await page.screenshot({ path: path.join(folder, f.replace('.json', '.png')) })
  console.log(f)
}
await browser.close()
server.close()
