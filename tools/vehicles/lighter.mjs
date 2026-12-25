// Used by pack.py. node lighter.mjs <folder with node_modules> <work folder> <[[name, points, triangles], ...]> <triangles to keep>
import fs from "node:fs";
import path from "node:path";
import { createRequire } from "node:module";
import { pathToFileURL } from "node:url";
const [tool, work, info, budget] = process.argv.slice(2);
const { MeshoptSimplifier: S } = await import(pathToFileURL(createRequire(path.resolve(tool, "x.js")).resolve("meshoptimizer")).href);
await S.ready;
const want = +budget, far = want < 5000;
const parts = JSON.parse(info).map(([name, n, t]) => {
	const b = fs.readFileSync(`${work}/${name}.bin`), a = new Float32Array(b.buffer.slice(b.byteOffset, b.byteOffset + n * 32));
	const pos = a.slice(0, n * 3), look = new Float32Array(n * 5), idx = new Uint32Array(b.buffer.slice(b.byteOffset + n * 32, b.byteOffset + n * 32 + t * 12));
	for (let i = 0; i < n; i++) { look.set(a.subarray(n * 3 + i * 3, n * 3 + i * 3 + 3), i * 5); look.set(a.subarray(n * 6 + i * 2, n * 6 + i * 2 + 2), i * 5 + 3); }
	return { name, pos, look, idx };
});
const run = (p, err) => S.simplifyWithAttributes(p.idx, p.pos, 3, p.look, 5, far ? [.02, .02, .02, .3, .3] : [.35, .35, .35, 1, 1], null, 0, err, far ? ["ErrorAbsolute", "Prune", "Permissive"] : ["ErrorAbsolute", "Prune"])[0];
let lo = 0, hi = far ? 1 : .2, best = null;
for (let i = 0; i < 16; i++) {                     // the smallest shared error that fits the budget
	const e = Math.sqrt(Math.max(lo, 1e-6) * hi), got = parts.map(p => run(p, e)), n = got.reduce((a, g) => a + g.length / 3, 0);
	if (n > want) lo = Math.max(e, 1e-6); else { hi = e; best = [got, e, n]; }
}
if (!best) { const got = parts.map(p => run(p, hi)); best = [got, hi, got.reduce((a, g) => a + g.length / 3, 0)]; }
console.log(`error ${(best[1] * 1000).toFixed(2)} mm, ${best[2]} triangles`);
parts.forEach((p, i) => fs.writeFileSync(`${work}/${p.name}.out`, Buffer.from(best[0][i].buffer, best[0][i].byteOffset, best[0][i].byteLength)));
