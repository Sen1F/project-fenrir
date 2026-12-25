"""Builds the caster's hand for the game: mesh, bone weights and baked maps.

    blender -b -P make_hands.py                 build and write the game's files
    blender -b -P make_hands.py -- preview DIR  the same, and pictures of it in DIR

Writes Resources/Stage/caster_hand.bytes (mesh, read by CasterHandsMesh) and caster_hand_map.bytes
(a PNG: red and green the slope of the skin, blue how open it lies, alpha the ember cracks). Bytes,
not a model and a picture, so that no import setting can change them.
"""
import math
import os
import struct
import sys

import bpy
import numpy as np

HERE = os.path.dirname(os.path.abspath(__file__))
sys.path.insert(0, HERE)
import hand_shape as H  # noqa: E402

ROOT = os.path.abspath(os.path.join(HERE, "..", "..", ".."))
STAGE = os.path.join(ROOT, "src", "ProjectFenrir", "Assets", "_Project", "Resources", "Stage")
VOXEL = 0.0012
TRIANGLES = 9000        # of skin in one hand
MAP = 1024
CUT = -0.085            # the skin ends here, under the wrapping
PAD = 10                # texels painted past each edge
MAGIC = 0x4E414843


def to_blender(v):
    return np.stack([v[:, 0], v[:, 2], v[:, 1]], 1)


# ------------------------------------------------------------------------------- skin

def skin_mesh():
    import openvdb
    low, high = np.array([-0.088, CUT - 0.012, -0.032]), np.array([0.062, 0.212, 0.052])
    size = np.ceil((high - low) / VOXEL).astype(int)
    axes = [low[i] + VOXEL * np.arange(size[i]) for i in range(3)]
    grid = np.stack(np.meshgrid(*axes, indexing="ij"), -1).reshape(-1, 3)
    field = np.concatenate([H.coarse(chunk) for chunk in np.array_split(grid, 24)])
    field = np.maximum(field, CUT - grid[:, 1])
    volume = openvdb.FloatGrid(1.0)
    volume.copyFromArray(field.reshape(size).astype(np.float32))
    points, _, quads = volume.convertToPolygons(isovalue=0.0, adaptivity=0.0)
    points = points * VOXEL + low
    mesh = bpy.data.meshes.new("skin")
    mesh.from_pydata([tuple(p) for p in points], [], [tuple(int(i) for i in q) for q in quads])
    mesh.validate()
    obj = bpy.data.objects.new("skin", mesh)
    bpy.context.collection.objects.link(obj)
    bpy.context.view_layer.objects.active = obj
    obj.select_set(True)
    bpy.ops.object.mode_set(mode="EDIT")
    bpy.ops.mesh.select_all(action="SELECT")
    bpy.ops.mesh.normals_make_consistent(inside=False)
    bpy.ops.object.mode_set(mode="OBJECT")
    fewer = obj.modifiers.new("fewer", "DECIMATE")
    fewer.ratio = TRIANGLES / (len(obj.data.polygons) * 2)
    bpy.ops.object.modifier_apply(modifier="fewer")
    # Back onto the shape: thinning out cuts the corners.
    p = np.array([v.co[:] for v in obj.data.vertices])
    keep = p[:, 1] > CUT + 0.004
    for _ in range(4):
        p[keep] -= H.gradient(H.coarse, p[keep], 0.0006) * H.coarse(p[keep])[:, None]
    obj.data.vertices.foreach_set("co", p.ravel())
    # The flat end under the wrapping is never seen.
    bpy.ops.object.mode_set(mode="EDIT")
    bpy.ops.mesh.select_all(action="DESELECT")
    bpy.ops.object.mode_set(mode="OBJECT")
    for poly in obj.data.polygons:
        poly.select = all(obj.data.vertices[i].co.y < CUT + 0.002 for i in poly.vertices)
    bpy.ops.object.mode_set(mode="EDIT")
    bpy.ops.mesh.delete(type="FACE")
    bpy.ops.mesh.select_all(action="SELECT")
    bpy.ops.mesh.quads_convert_to_tris()
    bpy.ops.uv.smart_project(angle_limit=math.radians(72), island_margin=0.008, area_weight=0.2)
    bpy.ops.object.mode_set(mode="OBJECT")
    return obj


def split_by_uv(obj):
    """One vertex for each place and texture coordinate, wound for the game's left-handed axes."""
    mesh = obj.data
    uv = mesh.uv_layers.active.data
    place = np.array([v.co[:] for v in mesh.vertices])
    index, points, uvs, tris = {}, [], [], []
    for poly in mesh.polygons:
        corner = []
        for loop in poly.loop_indices:
            v = mesh.loops[loop].vertex_index
            key = (v, round(uv[loop].uv[0], 5), round(uv[loop].uv[1], 5))
            if key not in index:
                index[key] = len(points)
                points.append(place[v])
                uvs.append(uv[loop].uv[:])
            corner.append(index[key])
        tris.append(corner)
    points, uvs, tris = np.array(points), np.array(uvs), np.array(tris)
    normals = H.gradient(H.coarse, points, 0.0007)
    # Clockwise from outside is the front in the game.
    a, b, c = points[tris[:, 0]], points[tris[:, 1]], points[tris[:, 2]]
    outward = np.einsum("ij,ij->i", np.cross(b - a, c - a), normals[tris].mean(1))
    flip = outward < 0          # right-handed cross product of what will be read left-handed
    tris[flip] = tris[flip][:, [0, 2, 1]]
    return points, normals, uvs, tris


def tangents(points, normals, uvs, tris):
    e1, e2 = points[tris[:, 1]] - points[tris[:, 0]], points[tris[:, 2]] - points[tris[:, 0]]
    d1, d2 = uvs[tris[:, 1]] - uvs[tris[:, 0]], uvs[tris[:, 2]] - uvs[tris[:, 0]]
    det = d1[:, 0] * d2[:, 1] - d1[:, 1] * d2[:, 0]
    r = 1 / np.where(np.abs(det) < 1e-14, 1e-14, det)
    t = (e1 * d2[:, 1:2] - e2 * d1[:, 1:2]) * r[:, None]
    b = (e2 * d1[:, 0:1] - e1 * d2[:, 0:1]) * r[:, None]
    ts, bs = np.zeros_like(points), np.zeros_like(points)
    for k in range(3):
        np.add.at(ts, tris[:, k], t)
        np.add.at(bs, tris[:, k], b)
    ts -= normals * np.einsum("ij,ij->i", ts, normals)[:, None]
    ts /= np.maximum(np.linalg.norm(ts, axis=1, keepdims=True), 1e-12)
    sign = np.where(np.einsum("ij,ij->i", np.cross(normals, ts), bs) < 0, -1.0, 1.0)
    return np.concatenate([ts, sign[:, None]], 1)


def step(a, b, x):
    t = np.clip((x - a) / (b - a), 0, 1)
    return t * t * (3 - 2 * t)


def weights(points):
    names = [b[0] for b in H.bones()]
    w = np.zeros((len(points), len(names)))
    near = np.stack([H.finger_field(points, f) for f in H.FINGER], 1)
    share = np.exp(-(near - near.min(1, keepdims=True)) / 0.0016)
    share /= share.sum(1, keepdims=True)
    for i, f in enumerate(H.FINGER):
        s = (points - f.joints[0]) @ f.way
        thumb = i == 0
        # The palm lets go of a finger over the web; a thumb over its whole cushion.
        own = step(-0.016, 0.022, s) if thumb else step(-0.011, 0.014, s)
        own = own * share[:, i] * (step(0.034, 0.016, near[:, i]) if thumb else 1)
        for k in range(3):
            start = sum(f.lengths[:k])
            soft = 0.0052 if not thumb else 0.0068
            here = 1.0 if k == 0 else step(start - soft, start + soft, s)
            if k < 2:
                here = here * (1 - step(start + f.lengths[k] - soft, start + f.lengths[k] + soft, s))
            w[:, names.index(f"{f.name}{k + 1}")] = own * here
    rest = np.clip(1 - w.sum(1), 0, 1)
    hand = step(-H.WRIST_BLEND, H.WRIST_BLEND * 0.75, points[:, 1])
    w[:, 1] = rest * hand
    w[:, 0] = rest * (1 - hand)
    return w / w.sum(1, keepdims=True)


def openness(points, normals):
    """How much sky a point sees: the shape itself says how near its neighbours are."""
    shade = np.ones(len(points))
    for far, part in ((0.003, 0.9), (0.007, 0.9), (0.014, 0.7), (0.026, 0.5)):
        shade -= part * np.clip(far - H.coarse(points + normals * far), 0, far) / far * 0.42
    return np.clip(shade, 0.08, 1)


# ------------------------------------------------------------------------------- the wrapping

def arm_size(y):
    t = np.clip(-y / 0.25, 0, 1)
    return 0.0255 + 0.0190 * t ** 0.9, 0.0190 + 0.0200 * t ** 0.9


def wrapping():
    """A strip of cloth wound up the forearm, each turn lying over the last, and a torn sleeve above it."""
    rng = np.random.default_rng(8)
    points, uvs, tris, shade = [], [], [], []

    def sheet(rows, cols, at, light):
        first = len(points)
        for r in range(rows):
            for c in range(cols):
                p, uv = at(r, c)
                points.append(p)
                uvs.append(uv)
                shade.append(light(r, c))
        for r in range(rows - 1):
            for c in range(cols - 1):
                a = first + r * cols + c
                tris.append((a, a + cols, a + 1))
                tris.append((a + 1, a + cols, a + cols + 1))

    turns, round_, pitch = 6.6, 30, 0.0205
    cols = int(turns * round_) + 1
    wave = np.convolve(rng.normal(size=cols + 40), np.ones(17) / 17, "same")[20:20 + cols] * 0.0045
    profile = [(-0.62, 0.0002), (-0.56, 0.0030), (-0.46, 0.0036), (-0.1, 0.0033), (0.36, 0.0022), (0.62, 0.0004)]

    def strip(r, c):
        turn = c / round_
        across, out = profile[r]
        angle = turn * 2 * math.pi + 0.6
        y = -0.041 - turn * pitch + across * (pitch + wave[c] * 0.6) * 1.12 * -1 + wave[c]
        rx, rz = arm_size(y)
        out = out + 0.0005 * math.sin(angle * 3.1 + r)
        n = np.array([math.cos(angle), 0, math.sin(angle)])
        return np.array([n[0] * (rx + out), y, n[2] * (rz + out) + 0.0025]), (turn * 2 * math.pi * 0.034, across * pitch)
    sheet(len(profile), cols, strip, lambda r, c: (0.45, 0.62, 1.0, 1.0, 0.8, 0.35)[r])

    sides = 40
    torn = rng.uniform(-1, 1, sides) * 0.007
    torn = np.append(torn, torn[0])
    rows = [(-0.150, 0.0050), (-0.1485, 0.0085), (-0.157, 0.0098), (-0.185, 0.0125), (-0.215, 0.0145), (-0.250, 0.0175), (-0.300, 0.0205), (-0.350, 0.0240)]

    def sleeve(r, c):
        angle = c / sides * 2 * math.pi
        y, out = rows[r]
        y += torn[c] * max(0.0, 1 - r * 0.35)
        rx, rz = arm_size(y)
        fold = 0.0022 * math.sin(angle * 5 + y * 70) * min(1, r / 3) + 0.0016 * math.sin(angle * 9 - y * 45) * min(1, r / 3)
        return np.array([math.cos(angle) * (rx + out + fold), y, math.sin(angle) * (rz + out + fold) + 0.0025]), (angle * 0.05, y)
    sheet(len(rows), sides + 1, sleeve, lambda r, c: (0.2, 0.9, 1.0, 0.9, 0.85, 0.8, 0.6, 0.4)[r])

    points, uvs, tris, shade = np.array(points), np.array(uvs), np.array(tris), np.array(shade)
    normals = np.zeros_like(points)
    outward = points * (1, 0, 1)
    a, b, c = points[tris[:, 0]], points[tris[:, 1]], points[tris[:, 2]]
    n = np.cross(b - a, c - a)
    flip = np.einsum("ij,ij->i", n, outward[tris[:, 0]]) < 0
    # The tucked edges face the arm: judge the whole strip by its middle, which every row here does.
    if flip.mean() > 0.5:
        tris = tris[:, [0, 2, 1]]
        n = -n
    for k in range(3):
        np.add.at(normals, tris[:, k], n)
    # The sleeve's seam.
    normals /= np.maximum(np.linalg.norm(normals, axis=1, keepdims=True), 1e-12)
    return points, normals, uvs, tris, shade


# ------------------------------------------------------------------------------- maps

def bake(points, normals, tangent, uvs, tris):
    """Walks the triangles over the map and asks the shape for its detail at every texel."""
    place = np.zeros((MAP, MAP, 3))
    normal = np.zeros((MAP, MAP, 3))
    along = np.zeros((MAP, MAP, 3))
    sign = np.ones((MAP, MAP))
    hit = np.zeros((MAP, MAP), bool)
    for tri in tris:
        q = uvs[tri] * MAP - 0.5
        lo = np.maximum(np.floor(q.min(0)).astype(int) - 1, 0)
        hi = np.minimum(np.ceil(q.max(0)).astype(int) + 1, MAP - 1)
        gx, gy = np.meshgrid(np.arange(lo[0], hi[0] + 1), np.arange(lo[1], hi[1] + 1))
        d = (q[1, 1] - q[2, 1]) * (q[0, 0] - q[2, 0]) + (q[2, 0] - q[1, 0]) * (q[0, 1] - q[2, 1])
        if abs(d) < 1e-12:
            continue
        u = ((q[1, 1] - q[2, 1]) * (gx - q[2, 0]) + (q[2, 0] - q[1, 0]) * (gy - q[2, 1])) / d
        v = ((q[2, 1] - q[0, 1]) * (gx - q[2, 0]) + (q[0, 0] - q[2, 0]) * (gy - q[2, 1])) / d
        w = 1 - u - v
        inside = (u > -0.02) & (v > -0.02) & (w > -0.02)
        if not inside.any():
            continue
        y, x = gy[inside], gx[inside]
        bary = np.stack([u[inside], v[inside], w[inside]], 1)
        place[y, x] = bary @ points[tri]
        normal[y, x] = bary @ normals[tri]
        along[y, x] = bary @ tangent[tri, :3]
        sign[y, x] = tangent[tri[0], 3]
        hit[y, x] = True

    ys, xs = np.nonzero(hit)
    p, n, t = place[ys, xs], normal[ys, xs], along[ys, xs]
    n /= np.linalg.norm(n, axis=1, keepdims=True)
    t -= n * np.einsum("ij,ij->i", t, n)[:, None]
    t /= np.maximum(np.linalg.norm(t, axis=1, keepdims=True), 1e-12)
    b = np.cross(n, t) * sign[ys, xs][:, None]
    e = 0.00022
    slope_t = np.zeros(len(p))
    slope_b = np.zeros(len(p))
    open_ = np.zeros(len(p))
    ember = np.zeros(len(p))
    for part in np.array_split(np.arange(len(p)), 16):
        q = p[part]
        slope_t[part] = (H.relief(q + t[part] * e) - H.relief(q - t[part] * e)) / (2 * e)
        slope_b[part] = (H.relief(q + b[part] * e) - H.relief(q - b[part] * e)) / (2 * e)
        # A groove is darker than what lies round it.
        here = H.relief(q)
        ring = sum(H.relief(q + (t[part] * math.cos(a) + b[part] * math.sin(a)) * 0.0011) for a in (0, 1.57, 3.14, 4.71)) / 4
        open_[part] = openness(q, n[part]) * np.clip(1 + (here - ring) / 0.00042 * 0.55, 0.25, 1.25)
        ember[part] = H.cracks(q)[0]
    out = np.zeros((MAP, MAP, 4))
    out[..., :2] = 0.5
    out[..., 2] = 1
    out[ys, xs, 0] = np.clip(0.5 - slope_t * 0.5, 0, 1)
    out[ys, xs, 1] = np.clip(0.5 - slope_b * 0.5, 0, 1)
    out[ys, xs, 2] = np.clip(open_ * 0.8, 0, 1)
    out[ys, xs, 3] = ember
    for _ in range(PAD):
        total = np.zeros_like(out)
        count = np.zeros((MAP, MAP))
        for dy, dx in ((0, 1), (0, -1), (1, 0), (-1, 0)):
            total += np.roll(out * hit[..., None], (dy, dx), (0, 1))
            count += np.roll(hit, (dy, dx), (0, 1))
        grow = ~hit & (count > 0)
        out[grow] = total[grow] / count[grow][:, None]
        hit |= grow
    return out


def save_png(pixels, path):
    import zlib
    data = (np.clip(pixels, 0, 1) * 255 + 0.5).astype(np.uint8)[::-1]
    raw = b"".join(b"\0" + row.tobytes() for row in data)

    def chunk(kind, body):
        return struct.pack(">I", len(body)) + kind + body + struct.pack(">I", zlib.crc32(kind + body))
    h, w = data.shape[:2]
    kind = 6 if data.shape[2] == 4 else 2
    with open(path, "wb") as f:
        f.write(b"\x89PNG\r\n\x1a\n" + chunk(b"IHDR", struct.pack(">IIBBBBB", w, h, 8, kind, 0, 0, 0))
                + chunk(b"IDAT", zlib.compress(raw, 9)) + chunk(b"IEND", b""))


# ------------------------------------------------------------------------------- all of it

def build():
    points, normals, uvs, tris = split_by_uv(skin_mesh())
    tangent = tangents(points, normals, uvs, tris)
    w = weights(points)
    _, tip = H.cracks(points)
    skin = len(points)
    cp, cn, cu, ct, cs = wrapping()
    ctan = np.tile([0.0, 1, 0, 1], (len(cp), 1))
    ctan[:, :3] -= cn * np.einsum("ij,ij->i", ctan[:, :3], cn)[:, None]
    ctan[:, :3] /= np.maximum(np.linalg.norm(ctan[:, :3], axis=1, keepdims=True), 1e-9)
    cw = np.zeros((len(cp), w.shape[1]))
    hold = step(-0.052, -0.012, cp[:, 1]) * 0.8
    cw[:, 1], cw[:, 0] = hold, 1 - hold
    colour = np.zeros((skin + len(cp), 4))
    colour[:skin, 0] = openness(points, normals)
    colour[:skin, 1] = tip                          # how far out along a finger
    colour[:skin, 2] = np.clip((points[:, 1] + 0.10) / 0.20, 0, 1)
    colour[skin:, 0] = cs
    colour[skin:, 2] = np.clip((cp[:, 1] + 0.10) / 0.20, 0, 1)
    colour[skin:, 3] = 1                            # cloth
    maps = bake(points, normals, tangent, uvs, tris)
    return dict(points=np.vstack([points, cp]), normals=np.vstack([normals, cn]), tangents=np.vstack([tangent, ctan]),
                uvs=np.vstack([uvs, cu]), tris=np.vstack([tris, ct + skin]), colour=colour,
                weights=np.vstack([w, cw]), maps=maps, skin=skin, skin_tris=len(tris))


def write(hand):
    n = len(hand["points"])
    order = np.argsort(-hand["weights"], 1)[:, :4]
    four = np.take_along_axis(hand["weights"], order, 1)
    four /= four.sum(1, keepdims=True)
    bones = H.bones()
    with open(os.path.join(STAGE, "caster_hand.bytes"), "wb") as f:
        f.write(struct.pack("<IIII", MAGIC, n, len(hand["tris"]) * 3, len(bones)))
        for _, parent, origin, along, back in bones:
            f.write(struct.pack("<i9f", parent, *origin, *along, *back))
        f.write(hand["points"].astype("<f4").tobytes())
        f.write((np.clip(hand["normals"], -1, 1) * 32767).astype("<i2").tobytes())
        f.write((np.clip(hand["tangents"], -1, 1) * 32767).astype("<i2").tobytes())
        f.write(hand["uvs"].astype("<f4").tobytes())
        f.write((np.clip(hand["colour"], 0, 1) * 255 + 0.5).astype("u1").tobytes())
        f.write(order.astype("u1").tobytes())
        f.write((four * 65535).astype("<u2").tobytes())
        f.write(hand["tris"].astype("<u2").tobytes())
    save_png(hand["maps"], os.path.join(STAGE, "caster_hand_map.bytes"))
    print(f"hand: {n} vertices, {len(hand['tris'])} triangles ({hand['skin_tris']} skin)")


if __name__ == "__main__":
    for thing in list(bpy.data.objects):
        bpy.data.objects.remove(thing)
    made = build()
    write(made)
    words = sys.argv[sys.argv.index("--") + 1:] if "--" in sys.argv else []
    if words[:1] == ["preview"]:
        import hand_preview
        hand_preview.run(made, words[1])
