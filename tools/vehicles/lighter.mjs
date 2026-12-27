// Used by pack.py. node lighter.mjs <folder with node_modules> <work folder> <[[name, points, triangles], ...]> <triangles to keep> <whole budget>
import fs from "node:fs";
import path from "node:path";
import { createRequire } from "node:module";
import { pathToFileURL } from "node:url";
const [tool, work, info, budget, whole] = process.argv.slice(2);
const { MeshoptSimplifier: S } = await import(pathToFileURL(createRequire(path.resolve(tool, "x.js")).resolve("meshoptimizer")).href);
await S.ready;
const far = +whole < 5000, parts = {};
for (const [name, n, t] of JSON.parse(info)) {          // a point: place, normal, place in the picture, material
	const b = fs.readFileSync(`${work}/${name}.bin`), a = new Float32Array(b.buffer.slice(b.byteOffset, b.byteOffset + n * 36));
	const pos = new Float32Array(n * 3), look = new Float32Array(n * 3);
	for (let i = 0; i < n; i++) { pos.set(a.subarray(i * 9, i * 9 + 3), i * 3); look.set(a.subarray(i * 9 + 3, i * 9 + 6), i * 3); }
	parts[name] = { pos, look, idx: new Uint32Array(b.buffer.slice(b.byteOffset + n * 36, b.byteOffset + n * 36 + t * 12)) };
}
let left = +budget;
for (const name of ["lining", "skin"].filter(n => parts[n])) {
	const p = parts[name], lining = name === "lining", w = lining || far ? .03 : .05;
	const [got, err] = S.simplifyWithAttributes(p.idx, p.pos, 3, p.look, 3, [w, w, w], null, Math.max(0, Math.floor(lining ? 1100 : left)) * 3, lining ? .03 : far ? .15 : .0014, ["ErrorAbsolute"]);
	left -= got.length / 3;
	process.stdout.write(`${name} ${got.length / 3}, off by ${(err * 1000).toFixed(1)} mm  `);
	fs.writeFileSync(`${work}/${name}.out`, Buffer.from(got.buffer, got.byteOffset, got.byteLength));
}
console.log();
