"""Ash Wolf as a 3D model: armature, metaball body with fur tufts, glow parts.

Runs inside Blender. Metres; the wolf faces -Y (towards the camera), +X is its left side, which is
the viewer's right. Everything is built from code, deterministic for a given seed.
"""
import bisect
import math
import random

import bmesh
import bpy
from mathutils import Euler, Matrix, Vector

V = Vector

# Bones: name -> (head, tail, parent). Right-side bones are mirrored from these at build time.
BONES = {
    "chest": ((0, 0.02, 0.64), (0, -0.26, 0.68), None),
    "back": ((0, 0.02, 0.64), (0, 0.42, 0.62), "chest"),
    "neck": ((0, -0.26, 0.68), (0, -0.44, 0.67), "chest"),
    "head": ((0, -0.44, 0.67), (0, -0.74, 0.60), "neck"),
    "jaw": ((0, -0.49, 0.605), (0, -0.74, 0.545), "head"),
    "tail1": ((0, 0.44, 0.62), (0, 0.62, 0.50), "back"),
    "tail2": ((0, 0.62, 0.50), (0, 0.70, 0.30), "tail1"),
    "ear.L": ((0.065, -0.49, 0.735), (0.12, -0.47, 0.93), "head"),
    "upperarm.L": ((0.145, -0.20, 0.58), (0.155, -0.15, 0.36), "chest"),
    "forearm.L": ((0.155, -0.15, 0.36), (0.16, -0.20, 0.10), "upperarm.L"),
    "paw.L": ((0.16, -0.20, 0.10), (0.16, -0.29, 0.025), "forearm.L"),
    "thigh.L": ((0.12, 0.40, 0.58), (0.13, 0.30, 0.38), "back"),
    "shin.L": ((0.13, 0.30, 0.38), (0.13, 0.46, 0.18), "thigh.L"),
    "hock.L": ((0.13, 0.46, 0.18), (0.13, 0.44, 0.045), "shin.L"),
    "hpaw.L": ((0.13, 0.44, 0.045), (0.13, 0.35, 0.02), "hock.L"),
    # IK targets, unparented so the feet stay planted while the body moves.
    "ik_fore.L": ((0.16, -0.20, 0.10), (0.16, -0.20, 0.18), None),
    "ik_hind.L": ((0.13, 0.46, 0.18), (0.13, 0.46, 0.26), None),
}
IK = {"forearm": "ik_fore", "shin": "ik_hind"}
# Bones that may pull on the fused body mesh (the jaw and ears are separate rigid parts).
BODY_BONES = ["chest", "back", "neck", "head", "tail1", "tail2", "upperarm", "forearm", "paw",
              "thigh", "shin", "hock", "hpaw"]

EYE_X, EYE_Z = 0.044, 0.678
SURF = 0.575  # metaball surface radius / element radius at stiffness 2, threshold 0.6


def mirror_name(n):
    return n[:-2] + ".R" if n.endswith(".L") else n[:-2] + ".L" if n.endswith(".R") else n


def all_bones():
    out = {}
    for n, (h, t, p) in BONES.items():
        out[n] = (V(h), V(t), p)
        if n.endswith(".L"):
            out[mirror_name(n)] = (V((-h[0], h[1], h[2])), V((-t[0], t[1], t[2])),
                                   mirror_name(p) if p and p.endswith(".L") else p)
    return out


# ------------------------------------------------------------------------------- metaballs

class Meta:
    def __init__(self, name, res=0.006):
        self.mb = bpy.data.metaballs.new(name)
        self.mb.resolution = res
        self.mb.render_resolution = res
        self.mb.threshold = 0.6
        self.ob = bpy.data.objects.new(name, self.mb)
        bpy.context.scene.collection.objects.link(self.ob)

    def ball(self, c, r, both=True):
        for cc in _sides(c, both):
            e = self.mb.elements.new(type="BALL")
            e.co = cc
            e.radius = r / SURF

    def ell(self, c, semi, rot=(0, 0, 0), both=True):
        """Ellipsoid with surface semi-axes `semi`, rotated by Euler degrees `rot`."""
        m = max(semi)
        for i, cc in enumerate(_sides(c, both)):
            e = self.mb.elements.new(type="ELLIPSOID")
            e.co = cc
            e.radius = m / SURF
            e.size_x, e.size_y, e.size_z = (s / m for s in semi)
            rx, ry, rz = rot if i == 0 else (rot[0], -rot[1], -rot[2])
            e.rotation = Euler((math.radians(rx), math.radians(ry), math.radians(rz))).to_quaternion()

    def cap(self, a, b, r, both=True):
        """Capsule from a to b with surface radius r."""
        pairs = [(V(a), V(b))]
        if both and abs(a[0]) > 1e-6:
            pairs.append((V((-a[0], a[1], a[2])), V((-b[0], b[1], b[2]))))
        for p, q in pairs:
            e = self.mb.elements.new(type="CAPSULE")
            e.co = (p + q) / 2
            e.radius = r / SURF
            e.size_x = (q - p).length / 2
            e.rotation = V((1, 0, 0)).rotation_difference((q - p).normalized())

    def to_mesh(self):
        dg = bpy.context.evaluated_depsgraph_get()
        me = bpy.data.meshes.new_from_object(self.ob.evaluated_get(dg))
        bpy.data.objects.remove(self.ob)
        return me


def _sides(c, both):
    if both and abs(c[0]) > 1e-6:
        return [V(c), V((-c[0], c[1], c[2]))]
    return [V(c)]


def body_metaballs():
    m = Meta("WolfBody")
    # Deep, narrow ribcage under high, heavy shoulders; the loin tucks up towards the hips.
    m.ell((0, -0.05, 0.60), (0.125, 0.25, 0.16))
    m.ell((0, -0.24, 0.53), (0.10, 0.09, 0.12))                # brisket
    m.ell((0.105, -0.16, 0.66), (0.07, 0.10, 0.11), (0, -10, 0))  # shoulder blades, hunched
    m.ell((0, -0.08, 0.735), (0.085, 0.16, 0.05))              # withers
    m.cap((0, 0.06, 0.60), (0, 0.36, 0.62), 0.09)               # loin
    m.ell((0, 0.40, 0.61), (0.11, 0.10, 0.10))                 # croup
    # Neck: thick but lower than the shoulders, so the head is carried low between them.
    m.cap((0, -0.20, 0.64), (0, -0.44, 0.66), 0.085)
    m.ell((0, -0.32, 0.64), (0.12, 0.09, 0.10))
    m.ell((0, -0.50, 0.675), (0.092, 0.09, 0.078))             # skull
    m.ell((0.064, -0.52, 0.632), (0.055, 0.05, 0.048))         # cheeks
    m.ell((0.036, -0.58, 0.706), (0.032, 0.024, 0.017), (0, 14, 0))  # brow ridges
    m.cap((0, -0.55, 0.652), (0, -0.725, 0.618), 0.044)         # upper muzzle
    m.ell((0.022, -0.66, 0.612), (0.03, 0.06, 0.03))           # upper lips, flared
    m.ell((0, -0.75, 0.624), (0.027, 0.022, 0.021))             # nose
    # Forelegs.
    m.ell((0.14, -0.17, 0.49), (0.055, 0.07, 0.12))            # upper arm muscle
    m.cap((0.15, -0.15, 0.40), (0.155, -0.15, 0.36), 0.04)
    m.cap((0.155, -0.15, 0.36), (0.16, -0.20, 0.11), 0.033)
    m.cap((0.16, -0.20, 0.11), (0.16, -0.235, 0.04), 0.028)     # pastern
    m.ell((0.16, -0.245, 0.028), (0.042, 0.058, 0.027))         # forepaw
    for dx in (-0.024, -0.008, 0.008, 0.024):
        m.ball((0.16 + dx, -0.286 + abs(dx) * 0.4, 0.02), 0.017)
    # Hind legs.
    m.ell((0.115, 0.36, 0.50), (0.06, 0.10, 0.13))
    m.cap((0.12, 0.30, 0.38), (0.13, 0.46, 0.18), 0.032)
    m.cap((0.13, 0.46, 0.18), (0.13, 0.44, 0.05), 0.024)
    m.ell((0.13, 0.40, 0.025), (0.036, 0.05, 0.024))
    # Tail.
    m.cap((0, 0.44, 0.62), (0, 0.62, 0.50), 0.045)
    m.cap((0, 0.62, 0.50), (0, 0.70, 0.30), 0.04)
    return m.to_mesh()


def jaw_metaballs():
    m = Meta("WolfJaw")
    m.cap((0, -0.52, 0.585), (0, -0.71, 0.552), 0.03)
    m.ell((0.04, -0.54, 0.588), (0.03, 0.06, 0.03))
    m.ell((0.02, -0.66, 0.566), (0.022, 0.05, 0.022))
    m.ball((0, -0.716, 0.553), 0.025)
    return m.to_mesh()


# ------------------------------------------------------------------------------ explicit parts

def _cone(bm, base, direction, length, r0, r1=0.0, sides=5, bend=None, up=None):
    """Two-segment tapered spike from base along direction; `bend` curves the tip."""
    d = direction.normalized()
    up = up or (V((0, 0, 1)) if abs(d.z) < 0.9 else V((1, 0, 0)))
    a = d.cross(up).normalized()
    b = d.cross(a).normalized()
    mid = base + d * length * 0.5
    tipd = (d + (bend or V())).normalized()
    tip = mid + tipd * length * 0.5
    rings = []
    for centre, r in ((base, r0), (mid, (r0 + r1) * 0.55)):
        ring = []
        for k in range(sides):
            t = 2 * math.pi * k / sides
            ring.append(bm.verts.new(centre + (a * math.cos(t) + b * math.sin(t)) * r))
        rings.append(ring)
    tv = bm.verts.new(tip)
    for k in range(sides):
        k2 = (k + 1) % sides
        bm.faces.new((rings[0][k], rings[0][k2], rings[1][k2], rings[1][k]))
        bm.faces.new((rings[1][k], rings[1][k2], tv))
    bm.faces.new(list(reversed(rings[0])))
    return rings[0] + rings[1] + [tv]


def ear_mesh(side):
    """Tall pointed ear: a flattened cone, cupped towards the front."""
    bm = bmesh.new()
    s = 1 if side == "L" else -1
    base = V((0.064 * s, -0.49, 0.72))
    tip = V((0.12 * s, -0.47, 0.935))
    n = 10
    ring = []
    for k in range(n):
        t = 2 * math.pi * k / n
        x = math.cos(t) * 0.044
        y = math.sin(t) * 0.02 + (0.006 if math.sin(t) < 0 else 0)
        ring.append(bm.verts.new(base + V((x * s, y, 0))))
    midc = base.lerp(tip, 0.55)
    mid = [bm.verts.new(midc + (v.co - base) * 0.5) for v in ring]
    tv = bm.verts.new(tip)
    for k in range(n):
        k2 = (k + 1) % n
        bm.faces.new((ring[k], ring[k2], mid[k2], mid[k]))
        bm.faces.new((mid[k], mid[k2], tv))
    bm.faces.new(list(reversed(ring)))
    return bm


# Readability at phone size: a feature the player must read (fang, claw, eye, seam) is at least
# about 0.022 m across, roughly 20 px in the 1024 frame at fight distance; anything that would come
# out under about 10 px (incisors, fine teeth) is left out rather than drawn as noise.

def teeth_mesh(bm_upper, bm_jaw):
    """Fangs and a few big cheek teeth: dark against the maw glow."""
    for s in (1, -1):
        _cone(bm_upper, V((0.025 * s, -0.708, 0.592)), V((0.1 * s, -0.25, -1)), 0.062, 0.013, sides=6)
        _cone(bm_jaw, V((0.022 * s, -0.69, 0.552)), V((0.05 * s, -0.2, 1)), 0.046, 0.011, sides=6)
        # Cheek teeth along the jaw edges: they make the open maw jagged instead of a clean slot.
        for k, y in enumerate((-0.668, -0.625)):
            x = 0.036 + k * 0.009
            _cone(bm_upper, V((x * s, y, 0.588 + k * 0.004)), V((0.15 * s, 0, -1)), 0.042 - k * 0.006, 0.011,
                  sides=5)
            _cone(bm_jaw, V((x * s, y + 0.01, 0.57 + k * 0.004)), V((0.15 * s, 0, 1)), 0.036 - k * 0.005,
                  0.011, sides=5)


def claws(bm):
    for s in (1, -1):
        for dx in (-0.027, -0.009, 0.009, 0.027):
            base = V(((0.16 + dx) * s, -0.292 + abs(dx) * 0.4, 0.028))
            _cone(bm, base, V((dx * 2 * s, -1, -0.45)), 0.056, 0.012, sides=5, bend=V((0, 0, -0.7)))


# --------------------------------------------------------------------------------------- fur

def _blade(bm, root, d, wv, length, width, bend, sides=6):
    """Flat, curved leaf of fur: wide at the root, pointed at the tip."""
    tv = d.cross(wv).normalized()
    verts, rings = [], []
    for t, k in ((0.0, 1.0), (0.35, 0.85), (0.7, 0.5)):
        c = root + d * length * t + bend * length * t * t
        ring = [bm.verts.new(c + (wv * math.cos(a) * width * 0.5 + tv * math.sin(a) * width * 0.16) * k)
                for a in (2 * math.pi * q / sides for q in range(sides))]
        rings.append(ring)
        verts += ring
    tip = bm.verts.new(root + d * length + bend * length)
    verts.append(tip)
    for r0, r1 in zip(rings, rings[1:]):
        for q in range(sides):
            bm.faces.new((r0[q], r0[(q + 1) % sides], r1[(q + 1) % sides], r1[q]))
    for q in range(sides):
        bm.faces.new((rings[-1][q], rings[-1][(q + 1) % sides], tip))
    bm.faces.new(list(reversed(rings[0])))
    return verts


def clump_specs(seed=5):
    """Where the coat gathers into clumps: (point near the surface, flow, length, width, trim).
    `trim` is how far the clump shrinks in poses that need the head and legs clear of the coat.

    Placed by hand region by region, so the outline carries a few bold points rather than noise:
    a collar ruff, cheek tufts, a chest bib, hackles, elbow and thigh feathering, the tail brush."""
    rnd = random.Random(seed)
    j = lambda v, k=0.12: v * rnd.uniform(1 - k, 1 + k)
    out = []
    for s in (1, -1):
        # Kept below the ears (no clumps over the top of the neck) so the head keeps its outline.
        for y, thetas, ln, w in ((-0.40, (-40, -15, 10, 34), 0.065, 0.042),
                                 (-0.33, (-55, -28, 0, 24, 46), 0.085, 0.05),
                                 (-0.25, (-30, 0, 28, 52), 0.075, 0.048)):
            for th in thetas:
                t = math.radians(th + rnd.uniform(-6, 6))
                out.append(((s * math.cos(t) * 0.22, y, 0.645 + math.sin(t) * 0.2),
                            (s * math.cos(t) * 0.5, 0.9, math.sin(t) * 0.35 - 0.2), j(ln), j(w), 0.6))
        for z in (0.60, 0.635, 0.668):
            out.append(((s * 0.14, -0.52, z), (s, 0.4, -0.25), j(0.058), j(0.032), 0.35))
        for z in (0.40, 0.46):
            out.append(((s * 0.21, -0.12, z), (s * 0.4, 0.7, -0.7), j(0.055), j(0.03), 0.7))
        for y in (0.38, 0.46):
            for z in (0.44, 0.53):
                out.append(((s * 0.19, y, z), (s * 0.4, 0.8, -0.6), j(0.06), j(0.036), 0.0))
        for k, y in enumerate((0.0, 0.09, 0.18, 0.27)):
            out.append(((s * 0.035, y, 0.9), (s * 0.3, 0.8, 0.8), j(0.06 - k * 0.006), j(0.04), 0.5))
        for y in (0.0, 0.1, 0.2, 0.3):
            out.append(((s * 0.04, y, 0.38), (0, 0.3, -1), j(0.05), j(0.032), 0.0))
    for x, z, ln in ((-0.07, 0.49, 0.085), (-0.035, 0.48, 0.1), (0, 0.47, 0.11), (0.035, 0.48, 0.1),
                     (0.07, 0.49, 0.085), (-0.05, 0.42, 0.08), (0, 0.41, 0.09), (0.05, 0.42, 0.08)):
        out.append(((x, -0.36, z), (x * 2, -0.35, -1), j(ln, 0.08), j(0.046), 0.6))
    tail = [V((0, 0.44, 0.62)), V((0, 0.62, 0.50)), V((0, 0.70, 0.30))]
    for k in range(5):
        t = 0.25 + k * 0.4
        a, b = (tail[0], tail[1]) if t < 1 else (tail[1], tail[2])
        c = a.lerp(b, t if t < 1 else t - 1)
        along = (b - a).normalized()
        for ang in (0, 90, 180, 270):
            r = math.radians(ang + k * 30)
            radial = V((math.cos(r), 0, math.sin(r)))
            radial = (radial - along * radial.dot(along)).normalized()
            out.append((tuple(c + radial * 0.12), tuple(along * 0.8 + radial * 0.6), j(0.08), j(0.045), 0.0))
    return out


def add_fur(bm_src, bm_dst, seed=5):
    """Grow each clump as a main blade with two shorter flanking points. Returns, per vertex
    created, the root point whose skin weights it should take and the clump's trim factor."""
    from mathutils.bvhtree import BVHTree
    bvh = BVHTree.FromBMesh(bm_src)
    rnd = random.Random(seed + 1)
    roots, trims = [], []
    for guess, flow, length, width, trim in clump_specs(seed):
        p, n, *_ = bvh.find_nearest(V(guess))
        flow = V(flow).normalized()
        d = (n * 0.3 + flow).normalized()  # mostly along the coat, lifted a little off it
        wv = n.cross(d)
        wv = wv.normalized() if wv.length > 1e-4 else d.orthogonal().normalized()
        root = p - n * 0.008
        for k, (ang, f) in enumerate(((0, 1.0), (24, 0.68), (-22, 0.6))):
            r = Matrix.Rotation(math.radians(ang + rnd.uniform(-5, 5)), 3, d.cross(wv))
            dk = (r @ d).normalized()
            off = wv * width * 0.28 * (0 if k == 0 else (1 if ang > 0 else -1))
            verts = _blade(bm_dst, root + off, dk, wv, length * f, width * (0.9 if k == 0 else 0.6),
                           flow * 0.35)
            roots += [p.copy()] * len(verts)
            trims += [trim] * len(verts)
    return roots, trims


# ------------------------------------------------------------------------------------- embers

CRACKS = [  # (start, direction, length, branches), left side; mirrored for the right
    ((0.17, -0.24, 0.70), (0.0, -0.3, -1), 0.30, 2),   # shoulder down the upper arm
    ((0.17, -0.21, 0.32), (0.05, -0.1, -1), 0.20, 1),  # foreleg
    ((0.19, 0.34, 0.60), (0.0, 0.4, -1), 0.24, 1),     # haunch
]


def _walk(bvh, start, direction, length, step, rnd, bend=0.35):
    """Trace a wandering path over the surface: (points, normals)."""
    p, n, *_ = bvh.find_nearest(V(start))
    d = V(direction).normalized()
    pts, nrm = [p], [n]
    for _ in range(max(2, int(length / step))):
        d = (d - n * d.dot(n)).normalized()
        d = (Matrix.Rotation(rnd.uniform(-bend, bend), 3, n) @ d).normalized()
        q, n2, *_ = bvh.find_nearest(p + d * step)
        if q is None:
            break
        p, n = q, n2
        pts.append(p)
        nrm.append(n)
    return pts, nrm


def _ribbon(bm, pts, nrm, w0, roots):
    """Tapered strip lying on the surface, raised a hair so it shows over the holdout body."""
    m = len(pts)
    prev = None
    for i, (p, n) in enumerate(zip(pts, nrm)):
        d = (pts[min(i + 1, m - 1)] - pts[max(i - 1, 0)]).normalized()
        side = n.cross(d).normalized()
        w = w0 * (0.35 + 0.65 * math.sin(math.pi * (i + 0.5) / m) ** 0.5)
        c = p + n * 0.004
        pair = (bm.verts.new(c - side * w * 0.5), bm.verts.new(c + side * w * 0.5))
        roots += [p.copy(), p.copy()]
        if prev:
            bm.faces.new((prev[0], prev[1], pair[1], pair[0]))
        prev = pair


def add_cracks(bm_src, bm_dst, seed=7):
    """A few bold branching ember seams per side, like the drawn creatures'."""
    from mathutils.bvhtree import BVHTree
    bvh = BVHTree.FromBMesh(bm_src)
    rnd = random.Random(seed)
    roots = []
    for s in (1, -1):
        for start, direction, length, branches in CRACKS:
            st = (start[0] * s, start[1], start[2])
            dr = (direction[0] * s, direction[1], direction[2])
            pts, nrm = _walk(bvh, st, dr, length, 0.014, rnd)
            _ribbon(bm_dst, pts, nrm, 0.036, roots)
            for _ in range(branches):
                k = rnd.randint(len(pts) // 4, max(len(pts) // 4, len(pts) * 3 // 4))
                t = (pts[min(k + 1, len(pts) - 1)] - pts[k - 1]).normalized()
                bd = Matrix.Rotation(rnd.choice((-1, 1)) * rnd.uniform(0.6, 1.0), 3, nrm[k]) @ t
                bp, bn = _walk(bvh, pts[k], bd, length * rnd.uniform(0.35, 0.5), 0.014, rnd)
                _ribbon(bm_dst, bp, bn, 0.028, roots)
    return roots


# ------------------------------------------------------------------------------- skin weights

def _seg_dist(p, a, b):
    ab = b - a
    t = max(0.0, min(1.0, (p - a).dot(ab) / ab.length_squared))
    return (a + ab * t - p).length


def body_weights(p, bones):
    """Smooth inverse-distance weights to the nearest body bones (top three)."""
    ws = []
    for n, (h, t, _) in bones.items():
        if n.split(".")[0] not in BODY_BONES:
            continue
        # Legs only take vertices on their own side.
        if n.endswith(".L") and p.x < 0.02 or n.endswith(".R") and p.x > -0.02:
            continue
        d = _seg_dist(p, h, t)
        ws.append((1.0 / (d * d + 0.0009) ** 3, n))
    ws.sort(reverse=True)
    ws = ws[:3]
    s = sum(w for w, _ in ws)
    return [(n, w / s) for w, n in ws]


# --------------------------------------------------------------------------------- assembly

def build_armature():
    bones = all_bones()
    arm = bpy.data.armatures.new("WolfRig")
    ob = bpy.data.objects.new("WolfRig", arm)
    bpy.context.scene.collection.objects.link(ob)
    bpy.context.view_layer.objects.active = ob
    bpy.ops.object.mode_set(mode="EDIT")
    eb = {}
    for n, (h, t, _) in bones.items():
        b = arm.edit_bones.new(n)
        b.head, b.tail = h, t
        d = (t - h).normalized()
        b.align_roll(V((1, 0, 0)).cross(d))  # local X follows world X: +X rotation pitches
        eb[n] = b
    for n, (_, _, p) in bones.items():
        if p:
            eb[n].parent = eb[p]
            eb[n].use_connect = False
    bpy.ops.object.mode_set(mode="OBJECT")
    for side in ("L", "R"):
        for chain, target in IK.items():
            pb = ob.pose.bones[f"{chain}.{side}"]
            c = pb.constraints.new("IK")
            c.target = ob
            c.subtarget = f"{target}.{side}"
            c.chain_count = 2
            c.use_tail = True
    for pb in ob.pose.bones:
        pb.rotation_mode = "XYZ"
    return ob, bones


def _mesh_object(name, bm, rig, material):
    me = bpy.data.meshes.new(name)
    bm.to_mesh(me)
    bm.free()
    ob = bpy.data.objects.new(name, me)
    bpy.context.scene.collection.objects.link(ob)
    for p in me.polygons:
        p.use_smooth = True
    me.materials.append(material)  # a slot, filled per pass
    mod = ob.modifiers.new("rig", "ARMATURE")
    mod.object = rig
    return ob


def _rigid(ob, bone):
    g = ob.vertex_groups.new(name=bone)
    g.add(list(range(len(ob.data.vertices))), 1.0, "REPLACE")


def _part(name, bm, rig, body_pass, glow_pass, bone=None):
    """Mesh object deformed by the rig; `pass_*` name the material it wears in each render."""
    ob = _mesh_object(name, bm, rig, None)
    ob["pass_body"], ob["pass_glow"] = body_pass, glow_pass
    if bone:
        _rigid(ob, bone)
    return ob


def _skin(ob, bones, roots=None):
    groups = {}
    for i, v in enumerate(ob.data.vertices):
        p = roots[i] if roots and i < len(roots) else v.co
        for n, w in body_weights(p, bones):
            if n not in groups:
                groups[n] = ob.vertex_groups.new(name=n)
            groups[n].add([i], w, "ADD")


def build(seed=5):
    """Create the rig and every part. Returns (rig, parts); each part names its pass materials:
    `depth` or `depth_fur` in the body pass, `holdout`, `teeth`, `ember`, `eye` or `maw` in the
    glow pass."""
    rig, bones = build_armature()

    # Skin: metaballs fused into one mesh.
    bm = bmesh.new()
    bm.from_mesh(body_metaballs())
    bmesh.ops.recalc_face_normals(bm, faces=bm.faces)
    bm.faces.ensure_lookup_table()
    fur_bm = bmesh.new()
    roots, trims = add_fur(bm, fur_bm, seed=seed)
    claws(fur_bm)
    ember_bm = bmesh.new()
    ember_roots = add_cracks(bm, ember_bm)
    body = _part("WolfBody", bm, rig, "depth", "holdout")
    _skin(body, bones)
    # Fur and claws: kept apart so separation lines ignore them; clumps follow their root point.
    fur = _part("WolfFur", fur_bm, rig, "depth_fur", "holdout")
    _skin(fur, bones, roots)
    # "trim" shape key: each clump drawn back towards its root by its trim factor, so the ruff can
    # be cut back in the attack frames without a second coat.
    fur.shape_key_add(name="Basis")
    key = fur.shape_key_add(name="trim")
    for i, v in enumerate(fur.data.vertices):
        if i < len(roots):
            key.data[i].co = roots[i] + (v.co - roots[i]) * (1 - trims[i])
    # Ember seams: glow only, riding the skin beneath them.
    embers = _part("WolfEmbers", ember_bm, rig, None, "ember")
    _skin(embers, bones, ember_roots)

    upper, lower = bmesh.new(), bmesh.new()
    teeth_mesh(upper, lower)
    parts = [body, fur, embers,
             _part("WolfTeethUpper", upper, rig, "depth", "teeth", "head"),
             _part("WolfTeethLower", lower, rig, "depth", "teeth", "jaw")]
    jbm = bmesh.new()
    jbm.from_mesh(jaw_metaballs())
    parts.append(_part("WolfJaw", jbm, rig, "depth", "holdout", "jaw"))
    for side in ("L", "R"):
        parts.append(_part(f"WolfEar.{side}", ear_mesh(side), rig, "depth", "holdout", f"ear.{side}"))

    # Eyes: slanted almonds set just proud of the skull surface, found by ray casting.
    for s in (1, -1):
        x, z = EYE_X * s, EYE_Z
        hit, loc, *_ = _ray(body, V((x, -2.0, z)), V((0, 1, 0)))
        y = loc.y + 0.007 if hit else -0.57
        ebm = bmesh.new()
        bmesh.ops.create_uvsphere(ebm, u_segments=24, v_segments=12, radius=1.0)
        m = (Matrix.Translation((x, y, z)) @ Matrix.Rotation(math.radians(-24 * s), 4, "Y")
             @ Matrix.Diagonal((0.03, 0.008, 0.019, 1)))
        bmesh.ops.transform(ebm, matrix=m, verts=ebm.verts)
        parts.append(_part(f"WolfEye.{'L' if s > 0 else 'R'}", ebm, rig, None, "eye", "head"))

    # Maw: a slab inside the mouth, wide at the corners and narrow at the incisors; its top rides
    # the head and its bottom the jaw, so it opens with the jaw.
    mbm = bmesh.new()
    for y, hw in ((-0.53, 0.07), (-0.62, 0.05), (-0.70, 0.03)):
        for x in (-hw, 0.0, hw):
            for zt in (0.60, 0.566):
                mbm.verts.new((x, y, zt))
    bmesh.ops.convex_hull(mbm, input=mbm.verts)
    maw = _part("WolfMaw", mbm, rig, None, "maw")
    gh = maw.vertex_groups.new(name="head")
    gj = maw.vertex_groups.new(name="jaw")
    for v in maw.data.vertices:
        (gh if v.co.z > 0.582 else gj).add([v.index], 1.0, "REPLACE")
    parts.append(maw)
    return rig, parts


def _ray(ob, origin, direction):
    dg = bpy.context.evaluated_depsgraph_get()
    oe = ob.evaluated_get(dg)
    return oe.ray_cast(origin, direction)
