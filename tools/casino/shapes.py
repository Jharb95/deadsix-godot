"""Shapes for build.py, in Unity's own directions (x right, y up, z ahead) and in metres, and writing them as glTF.

A Model has parts (nodes); every part has a list of triangles for each material. Pictures of a surface repeat at the size they have in
real life, so the same plank is as wide on a table as on the wall.
"""
import json, math, os
import numpy as np

TAU = math.tau


def norm(v):
    v = np.asarray(v, float)
    return v / np.maximum(np.linalg.norm(v, axis=-1, keepdims=True), 1e-12)


def turn(yaw=0., pitch=0., roll=0.):
    """As Unity's Quaternion.Euler(pitch, yaw, roll)."""
    a, b, c = np.radians([pitch, yaw, roll])
    X = np.array([[1, 0, 0], [0, math.cos(a), -math.sin(a)], [0, math.sin(a), math.cos(a)]])
    Y = np.array([[math.cos(b), 0, math.sin(b)], [0, 1, 0], [-math.sin(b), 0, math.cos(b)]])
    Z = np.array([[math.cos(c), -math.sin(c), 0], [math.sin(c), math.cos(c), 0], [0, 0, 1]])
    return Y @ X @ Z


class Part:
    def __init__(s, name, at=(0, 0, 0)):
        s.name, s.at, s.looks = name, np.array(at, float), {}
        s.place = [(np.eye(3), np.zeros(3))]

    # ---- where the next shapes go
    def push(s, at=(0, 0, 0), yaw=0., pitch=0., roll=0.):
        m, o = s.place[-1]
        s.place.append((m @ turn(yaw, pitch, roll), o + m @ np.array(at, float)))
        return s

    def __enter__(s): return s
    def __exit__(s, *_): s.place.pop()

    def add(s, look, points, normals, uvs, faces):
        """Counterclockwise from outside, looking with x to the right and y up in a right-handed view; flipped when written."""
        m, o = s.place[-1]
        s.looks.setdefault(look, []).append((np.asarray(points, float) @ m.T + o, np.asarray(normals, float) @ m.T, np.asarray(uvs, float), np.asarray(faces, int).reshape(-1, 3)))

    def sheet(s, look, P, uv=None, N=None, wrap=False, tile=1., away=None):
        """A grid of points [rows, columns, 3] as one smooth surface. away: a point it looks away from, if its normals aren't given."""
        P = np.asarray(P, float)
        r, c, _ = P.shape
        if N is None:
            du, dv = np.gradient(P, axis=1), np.gradient(P, axis=0)
            if wrap:
                du[:, 0] = du[:, -1] = P[:, 1] - P[:, -2]
            N = norm(np.cross(du, dv))
        if uv is None:
            a = np.concatenate([np.zeros((r, 1)), np.cumsum(np.linalg.norm(np.diff(P, axis=1), axis=2), 1)], 1).max(0)
            b = np.concatenate([np.zeros((1, c)), np.cumsum(np.linalg.norm(np.diff(P, axis=0), axis=2), 0)], 0).max(1)
            uv = np.stack(np.meshgrid(a / tile, b / tile), -1)
        i = np.arange(r * c).reshape(r, c)
        a, b, d, e = i[:-1, :-1], i[:-1, 1:], i[1:, 1:], i[1:, :-1]
        f = np.concatenate([np.stack([a, b, d], -1).reshape(-1, 3), np.stack([a, d, e], -1).reshape(-1, 3)])
        q = P.reshape(-1, 3)
        keep = np.linalg.norm(np.cross(q[f[:, 1]] - q[f[:, 0]], q[f[:, 2]] - q[f[:, 0]]), axis=1) > 1e-12
        f = f[keep]
        N = N.reshape(-1, 3)
        # faces the way the normals say
        if len(f):
            g = np.cross(q[f[:, 1]] - q[f[:, 0]], q[f[:, 2]] - q[f[:, 0]])
            if (g * N[f].mean(1)).sum() < 0:
                f = f[:, ::-1]
        if away is not None and (N * norm(q - np.array(away, float))).sum() < 0:
            N, f = -N, f[:, ::-1]
        s.add(look, q, N, np.asarray(uv).reshape(-1, 2), f)

    def quad(s, look, a, b, c, d, uv=(0, 0, 1, 1)):
        """a bottom left, b bottom right, c top right, d top left, as you look at it. uv: left, top, right, bottom of the picture."""
        P = np.array([a, b, c, d], float)
        n = norm(np.cross(P[3] - P[0], P[1] - P[0]))
        u0, v0, u1, v1 = uv
        s.add(look, P, [n] * 4, [[u0, v1], [u1, v1], [u1, v0], [u0, v0]], [[0, 2, 1], [0, 3, 2]])

    def flat(s, look, at, size, facing='z-', uv=(0, 0, 1, 1), tile=None):
        """An upright picture at its middle. facing: which way it looks."""
        w, h = size[0] / 2, size[1] / 2
        r = {'z-': (1, 0, 0), 'z+': (-1, 0, 0), 'x-': (0, 0, -1), 'x+': (0, 0, 1), 'y+': (1, 0, 0)}[facing]
        u = (0, 0, 1) if facing == 'y+' else (0, 1, 0)
        r, u, at = np.array(r, float) * w, np.array(u, float) * h, np.array(at, float)
        if tile:
            uv = (0, 0, size[0] / tile, size[1] / tile)
        s.quad(look, at - r - u, at + r - u, at + r + u, at - r + u, uv)

    def box(s, look, at, size, tile=1., bevel=0., skip='', long=None, shift=None):
        """at: its middle. bevel: rounded edges. skip: sides nobody sees, such as 'y-'. long: the axis the grain runs along."""
        at, h = np.array(at, float), np.array(size, float) / 2
        bevel = min(bevel, h.min() * .98)
        axes = np.eye(3)
        long = int(np.argmax(h)) if long is None else 'xyz'.index(long)
        shift = np.array([at.sum() * .37 % 1, at @ [.71, .13, .29] % 1]) if shift is None else np.array(shift)
        for k in range(3):
            i, j = [q for q in range(3) if q != k]
            if j == long:
                i, j = j, i                      # u along the grain
            for sg in (-1, 1):
                if 'xyz'[k] + ('+' if sg > 0 else '-') in skip:
                    continue
                n, u, v = axes[k] * sg, axes[i], axes[j]
                e = [(-1, -1), (1, -1), (1, 1), (-1, 1)]
                P = np.array([n * h[k] + u * a * (h[i] - bevel) + v * b * (h[j] - bevel) for a, b in e])
                uv = np.stack([P @ u, P @ v], 1) / tile + shift
                f = [[0, 1, 2], [0, 2, 3]]
                if np.dot(np.cross(u, v), n) < 0:
                    f = [q[::-1] for q in f]
                s.add(look, P + at, [n] * 4, uv, f)
        if bevel <= 0:
            return
        steps = 3 if bevel > .006 else 2
        t = np.linspace(0, math.pi / 2, steps)
        for k in range(3):                       # the twelve edges, along k
            i, j = (k + 1) % 3, (k + 2) % 3
            for a in (-1, 1):
                for b in (-1, 1):
                    N = np.array([axes[i] * a * math.cos(q) + axes[j] * b * math.sin(q) for q in t])
                    C = axes[i] * a * (h[i] - bevel) + axes[j] * b * (h[j] - bevel)
                    P = np.stack([C + N * bevel + axes[k] * e * (h[k] - bevel) for e in (-1, 1)])
                    s.sheet(look, P + at, N=np.stack([N, N]), uv=np.stack([np.stack([np.full(steps, e * (h[k] - bevel)), t * bevel], -1) for e in (-1, 1)]) / tile + shift)
        for a in (-1, 1):                        # and the eight corners
            for b in (-1, 1):
                for c in (-1, 1):
                    p = np.linspace(0, math.pi / 2, steps)
                    N = np.array([[[a * math.cos(x) * math.cos(y), b * math.sin(y), c * math.sin(x) * math.cos(y)] for x in p] for y in p])
                    s.sheet(look, N * bevel + np.array([a, b, c]) * (h - bevel) + at, N=N, uv=N[..., :2] * bevel / tile + shift)

    def lathe(s, look, profile, at=(0, 0, 0), sides=24, tile=1., sharp=35., uv=None, arc=(0, 1)):
        """Turned around y. profile: (radius, height) from bottom to top along the outside; the other way for an
        inside. Edges sharper than `sharp` degrees stay edges."""
        p = np.array(profile, float)
        d = norm(np.diff(p, axis=0))
        cut = [0] + [i for i in range(1, len(p) - 1) if math.degrees(math.acos(np.clip(d[i - 1] @ d[i], -1, 1))) > sharp] + [len(p) - 1]
        t = np.linspace(arc[0] * TAU, arc[1] * TAU, sides + 1)
        far = np.concatenate([[0], np.cumsum(np.linalg.norm(np.diff(p, axis=0), axis=1))])
        for a, b in zip(cut, cut[1:]):
            q = p[a:b + 1]
            e = np.gradient(q, axis=0) if len(q) > 1 else d[a:a + 1]
            n = norm(np.stack([e[:, 1], -e[:, 0]], 1))
            P = np.stack([q[:, :1] * np.cos(t), np.repeat(q[:, 1:], sides + 1, 1), q[:, :1] * np.sin(t)], -1) + np.array(at, float)
            N = np.stack([n[:, :1] * np.cos(t), np.repeat(n[:, 1:], sides + 1, 1), n[:, :1] * np.sin(t)], -1)
            w = max(round(q[:, 0].max() * TAU / tile), 1)
            U = uv(q, t) if uv else np.stack([np.repeat((t / TAU * w)[None], len(q), 0), np.repeat(far[a:b + 1, None] / tile, sides + 1, 1)], -1)
            s.sheet(look, P, uv=U, N=N)

    def tube(s, look, path, r, sides=10, closed=False, tile=1., ends=True, squash=1.):
        """Along a path of points."""
        p = np.array(path, float)
        if closed:
            p = np.concatenate([p, p[:1]])
        n = len(p)
        t = np.gradient(p, axis=0)
        if closed:
            t[0] = t[-1] = p[1] - p[-2]
        t = norm(t)
        up = np.array([0, 1., 0]) if abs(t[:, 1]).max() < .9 else np.array([.0, .0, 1.]) if abs(t[:, 2]).max() < .9 else np.array([1., 0, 0])
        a = norm(np.cross(up, t)); b = np.cross(t, a)
        q = np.linspace(0, TAU, sides + 1)
        N = a[:, None] * np.cos(q)[None, :, None] + b[:, None] * np.sin(q)[None, :, None]
        rr = np.broadcast_to(np.asarray(r, float), (n,))
        P = p[:, None] + (a[:, None] * np.cos(q)[None, :, None] + b[:, None] * np.sin(q)[None, :, None] * squash) * rr[:, None, None]
        s.sheet(look, P, N=N, tile=tile)
        if ends and not closed:
            for k, sg in ((0, -1), (-1, 1)):
                c = P[k][:-1]
                f = [[0, i, i + 1] for i in range(1, sides - 1)]
                g = np.cross(c[1] - c[0], c[2] - c[0]) @ (t[k] * sg)
                s.add(look, c, [t[k] * sg] * sides, c[:, :2] / tile, f if g > 0 else [x[::-1] for x in f])

    def ring(s, outline, y0, profile, look, tile=1., sharp=35.):
        """A moulding around a closed flat outline [(x, z)...] seen from above, counterclockwise or not. profile: (outwards, height), from
        the inside over the top and down the outside."""
        o = np.array(outline, float)
        area = np.sum(o[:, 0] * np.roll(o[:, 1], -1) - np.roll(o[:, 0], -1) * o[:, 1])
        if area < 0:
            o = o[::-1]
        d1, d2 = norm(o - np.roll(o, 1, 0)), norm(np.roll(o, -1, 0) - o)
        n1, n2 = np.stack([d1[:, 1], -d1[:, 0]], 1), np.stack([d2[:, 1], -d2[:, 0]], 1)
        m = norm(n1 + n2)
        m = m / np.maximum((m * n1).sum(1), .3)[:, None]
        o, m = np.concatenate([o, o[:1]]), np.concatenate([m, m[:1]])
        p = np.array(profile, float)
        d = norm(np.diff(p, axis=0))
        cut = [0] + [i for i in range(1, len(p) - 1) if math.degrees(math.acos(np.clip(d[i - 1] @ d[i], -1, 1))) > sharp] + [len(p) - 1]
        for a, b in zip(cut, cut[1:]):
            q = p[a:b + 1]
            e = norm(np.gradient(q, axis=0))
            P = np.stack([np.stack([o[:, 0] + m[:, 0] * x, np.full(len(o), y0 + y), o[:, 1] + m[:, 1] * x], -1) for x, y in q])
            u = norm(m)
            N = np.stack([np.stack([-u[:, 0] * w[1], np.full(len(o), w[0]), -u[:, 1] * w[1]], -1) for w in e])
            s.sheet(look, P, N=norm(N), tile=tile)

    def slab(s, outline, y, look, uv, up=True):
        """A flat, convex outline [(x, z)...] at height y. uv: from x and z to the picture."""
        o = np.array(outline, float)
        area = np.sum(o[:, 0] * np.roll(o[:, 1], -1) - np.roll(o[:, 0], -1) * o[:, 1])
        if area < 0:
            o = o[::-1]
        P = np.stack([o[:, 0], np.full(len(o), y), o[:, 1]], 1)
        P = np.concatenate([[P.mean(0)], P])
        k = len(o)
        f = np.array([[0, 1 + (i + 1) % k, 1 + i] for i in range(k)])
        s.add(look, P, [[0, 1. if up else -1., 0]] * (k + 1), [uv(x, z) for x, _, z in P], f if up else f[:, ::-1])


class Model:
    def __init__(s, name): s.name, s.parts = name, []

    def part(s, name='Body', at=(0, 0, 0)):
        p = Part(name, at)
        s.parts.append(p)
        return p

    def write(s, folder, looks):
        """looks: what every material is, as in glTF, with pictures by file name."""
        used = sorted({l for p in s.parts for l in p.looks})
        pics, blob, views, acc, meshes, nodes = [], bytearray(), [], [], [], []

        def pic(name):
            if name not in pics:
                pics.append(name)
            return {'index': pics.index(name)}

        def put(a, target, kind, comp, ends=False):
            views.append({'buffer': 0, 'byteOffset': len(blob), 'byteLength': a.nbytes, 'target': target})
            blob.extend(a.tobytes())
            while len(blob) % 4:
                blob.append(0)
            x = {'bufferView': len(views) - 1, 'componentType': comp, 'count': len(a), 'type': kind}
            if ends:
                x['min'], x['max'] = [float(v) for v in a.min(0)], [float(v) for v in a.max(0)]
            acc.append(x)
            return len(acc) - 1

        mats = []
        for l in used:
            w = looks[l]
            m = {'name': l, 'pbrMetallicRoughness': {'baseColorFactor': [*w.get('color', (1, 1, 1)), 1], 'metallicFactor': w.get('metal', 0.), 'roughnessFactor': w.get('rough', .8)}}
            if 'albedo' in w: m['pbrMetallicRoughness']['baseColorTexture'] = pic(w['albedo'])
            if 'orm' in w: m['pbrMetallicRoughness']['metallicRoughnessTexture'] = pic(w['orm']); m['occlusionTexture'] = pic(w['orm'])
            if 'normal' in w: m['normalTexture'] = {**pic(w['normal']), 'scale': w.get('bumps', 1.)}
            if 'glow' in w:
                m['emissiveFactor'] = list(w['glow'])
                if 'albedo' in w: m['emissiveTexture'] = pic(w['albedo'])
            if w.get('double'): m['doubleSided'] = True
            mats.append(m)
        count = 0
        for p in s.parts:
            prims = []
            for l in sorted(p.looks):
                P, N, U, F, at = [], [], [], [], 0
                for a, b, c, f in p.looks[l]:
                    P.append(a); N.append(b); U.append(c); F.append(f + at); at += len(a)
                P, N, U, F = np.concatenate(P), norm(np.concatenate(N)), np.concatenate(U), np.concatenate(F)
                # the same corner twice is one corner
                key = np.concatenate([np.round(P, 5), np.round(N, 3), np.round(U, 5)], 1).astype(np.float32)
                _, first, back = np.unique(key, axis=0, return_index=True, return_inverse=True)
                P, N, U, F = P[first], N[first], U[first], back.reshape(-1)[F]
                P, N = P * [-1, 1, 1], N * [-1, 1, 1]          # Unity counts x the other way than glTF
                g = np.cross(P[F[:, 1]] - P[F[:, 0]], P[F[:, 2]] - P[F[:, 0]])
                wrong = (g * N[F].sum(1)).sum(1) < 0
                F[wrong] = F[wrong][:, ::-1]
                count += len(F)
                small = len(P) < 65536
                prims.append({'attributes': {'POSITION': put(P.astype('<f4'), 34962, 'VEC3', 5126, True), 'NORMAL': put(N.astype('<f4'), 34962, 'VEC3', 5126), 'TEXCOORD_0': put(U.astype('<f4'), 34962, 'VEC2', 5126)},
                              'indices': put(F.reshape(-1).astype('<u2' if small else '<u4'), 34963, 'SCALAR', 5123 if small else 5125), 'material': used.index(l)})
            meshes.append({'name': f'{s.name} {p.name}', 'primitives': prims})
            nodes.append({'name': p.name, 'mesh': len(meshes) - 1, 'translation': [-float(p.at[0]), float(p.at[1]), float(p.at[2])]})
        g = {'asset': {'version': '2.0', 'generator': 'tools/casino/build.py'}, 'scene': 0, 'scenes': [{'nodes': list(range(len(nodes)))}], 'nodes': nodes, 'meshes': meshes, 'materials': mats,
             'accessors': acc, 'bufferViews': views, 'buffers': [{'uri': f'{s.name}.bin', 'byteLength': len(blob)}]}
        if pics:
            g['images'] = [{'uri': f} for f in pics]
            g['samplers'] = [{'magFilter': 9729, 'minFilter': 9987, 'wrapS': 10497, 'wrapT': 10497}]
            g['textures'] = [{'sampler': 0, 'source': i} for i in range(len(pics))]
        open(os.path.join(folder, s.name + '.bin'), 'wb').write(blob)
        json.dump(g, open(os.path.join(folder, s.name + '.gltf'), 'w'))
        return count
