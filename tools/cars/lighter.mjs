// Used by pack.py. node lighter.mjs <folder with node_modules> <work folder> <[[name, points, triangles, wanted, how far off in meters], ...]>
import fs from "node:fs";
import path from "node:path";
import { createRequire } from "node:module";
import { pathToFileURL } from "node:url";
const [tool, work, info] = process.argv.slice(2);
const { MeshoptSimplifier: S } = await import(pathToFileURL(createRequire(path.resolve(tool, "x.js")).resolve("meshoptimizer")).href);
await S.ready;
for (const [name, n, t, want, off] of JSON.parse(info)) {          // a point: place, normal, place in the picture, material
	const b = fs.readFileSync(`${work}/${name}.bin`), a = new Float32Array(b.buffer.slice(b.byteOffset, b.byteOffset + n * 36));
	const pos = new Float32Array(n * 3), look = new Float32Array(n * 3);
	for (let i = 0; i < n; i++) { pos.set(a.subarray(i * 9, i * 9 + 3), i * 3); look.set(a.subarray(i * 9 + 3, i * 9 + 6), i * 3); }
	const idx = new Uint32Array(b.buffer.slice(b.byteOffset + n * 36, b.byteOffset + n * 36 + t * 12)), w = off > .005 ? .02 : .05;
	const [got, err] = S.simplifyWithAttributes(idx, pos, 3, look, 3, [w, w, w], null, want * 3, off, ["ErrorAbsolute"]);
	process.stdout.write(`${name} ${got.length / 3} (${(err * 1000).toFixed(1)} mm)  `);
	fs.writeFileSync(`${work}/${name}.out`, Buffer.from(got.buffer, got.byteOffset, got.byteLength));
}
console.log();
