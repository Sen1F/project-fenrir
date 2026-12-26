"""The Ash Revenant's body, coat and greatsword, built from code.

Metres, facing -Y, +X its left. Armour is rigid on single bones and overlaps at the joints, so
nothing has to stretch; the under-suit, hood and cloth carry the bending. Everything comes out as
plain vertex and face lists with bone weights, then becomes two Blender meshes.
"""
import math
import random

import numpy as np

import duelist_rig as R
from duelist_rig import unit, v3

MATS = ("body", "ember", "metal", "cloth")
BODY, EMBER, METAL, CLOTH = range(4)


# ------------------------------------------------------------------------------------- cloth

def _robe_point(ang, t):
    """Coat surface: angle from the front (+ to its left), t 0 at the waist to 1 at the hem."""
    a = math.radians(ang)
    rx = 0.185 + 0.30 * t ** 0.85
    ry = 0.145 + (0.30 if abs(ang) > 90 else 0.20) * t ** 0.9
    return v3(math.sin(a) * rx, -math.cos(a) * ry + 0.02, 1.09 - 0.94 * t)


def _tabard_point(ang, t):
    """The narrow cloth that hangs from the belt between the legs."""
    return v3(ang / 8 * (0.040 + 0.012 * t), -0.185 - 0.055 * t ** 0.8, 1.07 - 0.54 * t)


def _strip_point(ang, t):
    return _tabard_point(ang, t) if abs(ang) < 20 else _robe_point(ang + math.copysign(13 * t, ang) * (abs(ang) < 90), t)


def _cape_point(u, t):
    """Cape surface: u -1..1 across, t 0 at the shoulders to 1 at the hem."""
    x = u * (0.27 + 0.27 * t)
    return v3(x, 0.165 + 0.27 * t ** 0.8 - 0.10 * u * u * (1 - 0.4 * t), 1.70 - 0.05 * u * u - 1.54 * t)


# The coat is open at the front so that the legs can be read; strips 4 and 5 are the cloth between them.
ROBE = [-155, -115, -75, -8, 8, 75, 115, 155]
CAPE = [-1, -0.5, 0, 0.5, 1]
HOOD = [(0.008, 0.0, 2.112), (0.076, 0.106, 2.098), (0.130, 0.155, 1.905)]
LEGS = [(f"{a}.{s}", f"{b}.{s}", r) for s in "LR"
        for a, b, r in (("thigh", "shin", 0.125), ("shin", "foot", 0.095))]


def cloth_groups():
    robe = np.array([[_strip_point(a, t / 3) for t in range(4)] for a in ROBE])
    cape = np.array([[_cape_point(u, t / 4) for t in range(5)] for u in CAPE])
    hood = np.array([[v3(*p) for p in HOOD]])

    def group(names, parent, pts, stiff, drag, weight, avoid, ring):
        gap = None
        if ring:
            i = np.arange(len(names))
            pairs = (np.array((3, 5, 6, 7, 0, 1)), np.array((4, 6, 7, 0, 1, 2))) if ring == "coat" else (i[:-1], i[1:])
            gap = np.linalg.norm(pts[pairs[1]] - pts[pairs[0]], axis=2)
            ring = pairs
        return dict(names=names, parent=parent, pts=pts, stiff=stiff, drag=drag, weight=weight, avoid=avoid,
                    ring=ring, gap=gap, len=np.linalg.norm(np.diff(pts, axis=1), axis=2))

    torso = [("hips", "chest", 0.20), ("chest", "neck", 0.17)]
    return [
        group([f"robe{i + 1}_" for i in range(8)], "hips", robe, (0.075, 0.030, 0.016), 2.4, 1.0,
              LEGS + [("hips", "spine1", 0.17)], "coat"),
        group([f"cape{i + 1}_" for i in range(5)], "chest", cape, (0.070, 0.022, 0.010, 0.007), 2.8, 0.9,
              torso + [(a, b, r + 0.05) for a, b, r in LEGS], "open"),
        group(["hood_"], "head", hood, (0.62, 0.48), 9.0, 0.25, [], None),
    ]


def chains(groups):
    return [dict(name=n, parent=g["parent"], points=list(g["pts"][i]))
            for g in groups for i, n in enumerate(g["names"])]


# --------------------------------------------------------------------------------- mesh lists

class Build:
    def __init__(self, seed=5):
        self.v, self.w, self.f, self.m = [], [], [], []
        self.paint = []  # per vertex: how far the cracks burn, blade edge, how freely it hangs
        self.hot, self.edge, self.hang = (lambda p: 0.0), 0.0, 0.0
        self.rnd = random.Random(seed)

    def vert(self, p, w):
        self.v.append(np.array(p, float))
        self.w.append(w if isinstance(w, dict) else {w: 1.0})
        self.paint.append((min(1.0, max(0.0, self.hot(self.v[-1]))) ** 0.6, self.edge, self.hang))
        return len(self.v) - 1

    def face(self, idx, mat):
        self.f.append(tuple(idx))
        self.m.append(mat)

    def shell(self, rows, weight, mat, closed=False, thick=0.012, lip=None):
        """Sheet of points (rows x columns) given thickness, edges sealed. weight: bone name or
        f(row, column) -> weights. lip: material for the sealed edge."""
        p = np.array(rows, float)
        m, n, _ = p.shape
        du = np.gradient(p, axis=0)
        dv = (np.roll(p, -1, 1) - np.roll(p, 1, 1)) if closed else np.gradient(p, axis=1)
        nrm = np.cross(du, dv)
        nrm /= np.linalg.norm(nrm, axis=2, keepdims=True) + 1e-9
        w = weight if callable(weight) else (lambda i, j: weight)
        A = [[self.vert(p[i, j] + nrm[i, j] * thick / 2, w(i, j)) for j in range(n)] for i in range(m)]
        B = [[self.vert(p[i, j] - nrm[i, j] * thick / 2, w(i, j)) for j in range(n)] for i in range(m)]
        cols = n if closed else n - 1
        for i in range(m - 1):
            for j in range(cols):
                k = (j + 1) % n
                self.face((A[i][j], A[i][k], A[i + 1][k], A[i + 1][j]), mat)
                self.face((B[i][j], B[i + 1][j], B[i + 1][k], B[i][k]), mat)
        e = mat if lip is None else lip
        for j in range(cols):
            k = (j + 1) % n
            self.face((A[0][j], B[0][j], B[0][k], A[0][k]), e)
            self.face((A[-1][j], A[-1][k], B[-1][k], B[-1][j]), e)
        if not closed:
            for i in range(m - 1):
                self.face((A[i][0], A[i + 1][0], B[i + 1][0], B[i][0]), e)
                self.face((A[i][-1], B[i][-1], B[i + 1][-1], A[i + 1][-1]), e)

    def solid(self, rings, weight, mat):
        """Closed body through rings of points, capped at both ends; a one-point ring is a tip."""
        w = weight if callable(weight) else (lambda i, j: weight)
        ids = [[self.vert(q, w(i, j)) for j, q in enumerate(r)] for i, r in enumerate(rings)]
        for a, b in zip(ids, ids[1:]):
            n = max(len(a), len(b))
            for j in range(n):
                k = (j + 1) % n
                if len(a) == 1:
                    self.face((a[0], b[k], b[j]), mat)
                elif len(b) == 1:
                    self.face((a[j], a[k], b[0]), mat)
                else:
                    self.face((a[j], a[k], b[k], b[j]), mat)
        for r in (ids[0][::-1], ids[-1]):
            if len(r) > 2:
                self.face(r, mat)

    def tube(self, pts, radii, weight, mat, sides=10, flat=None):
        pts = [np.array(p, float) for p in pts]
        rings = []
        ref = v3(0.13, -0.9, 0.4) if flat is None else flat
        for i, (p, r) in enumerate(zip(pts, radii)):
            d = unit(pts[min(i + 1, len(pts) - 1)] - pts[max(i - 1, 0)])
            a = unit(ref - d * (ref @ d))
            b = np.cross(d, a)
            ra, rb = r if isinstance(r, tuple) else (r, r)
            if max(ra, rb) <= 0:
                rings.append([p])
            else:
                rings.append([p + a * math.cos(t) * ra + b * math.sin(t) * rb
                              for t in (2 * math.pi * k / sides for k in range(sides))])
        self.solid(rings, weight if not callable(weight) else (lambda i, j: weight(i)), mat)

    def spike(self, base, direction, length, r, weight, mat, bend=(0, 0, 0), sides=6):
        d = unit(np.array(direction, float))
        b = np.array(bend, float)
        pts = [np.array(base, float) + d * length * t + b * length * t * t for t in (-0.12, 0.0, 0.45, 0.8, 1.0)]
        self.tube(pts, [r * 1.15, r, r * 0.62, r * 0.28, 0], weight, mat, sides, flat=unit(np.cross(d, v3(0.3, 0.9, 0.2))))

    def polygons(self, first=0):
        return self.v, self.f[first:]


def ellipse_ring(z, rx, ry, yc, n, start=0.0, keel=0.0, square=2.0):
    out = []
    for k in range(n):
        a = 2 * math.pi * k / n + start
        s, c = math.sin(a), -math.cos(a)
        e = 2.0 / square
        x = math.copysign(abs(s) ** e, s) * rx
        y = math.copysign(abs(c) ** e, c) * ry
        if keel and c < 0:
            y -= keel * max(0.0, 1 - abs(x) / (rx * 0.75)) ** 1.2
        out.append(v3(x, y + yc, z))
    return out


def lerp_table(table, z):
    """Linear reading of [(key, (values...)), ...]."""
    if z <= table[0][0]:
        return table[0][1]
    for (a, va), (b, vb) in zip(table, table[1:]):
        if z <= b:
            t = (z - a) / (b - a)
            return tuple(x + (y - x) * t for x, y in zip(va, vb))
    return table[-1][1]


SPINE = [(1.12, "hips"), (1.28, "spine1"), (1.43, "spine2"), (1.56, "chest"), (1.76, "chest"), (1.85, "neck"),
         (1.93, "head")]


def spine_weights(z):
    if z <= SPINE[0][0]:
        return {"hips": 1.0}
    for (a, na), (b, nb) in zip(SPINE, SPINE[1:]):
        if z <= b:
            t = (z - a) / (b - a)
            return {na: 1.0} if na == nb else {na: 1 - t, nb: t}
    return {"head": 1.0}


# -------------------------------------------------------------------------------------- body

def torso(b):
    table = [(1.00, (0.150, 0.112)), (1.10, (0.160, 0.118)), (1.22, (0.145, 0.108)), (1.36, (0.170, 0.122)),
             (1.50, (0.205, 0.140)), (1.62, (0.215, 0.145)), (1.70, (0.170, 0.120)), (1.77, (0.085, 0.080)),
             (1.92, (0.068, 0.072))]
    zs = [1.0, 1.08, 1.16, 1.24, 1.32, 1.40, 1.48, 1.56, 1.64, 1.70, 1.77, 1.84, 1.92]
    b.solid([ellipse_ring(z, *lerp_table(table, z), 0.0, 14) for z in zs], lambda i, j: spine_weights(zs[i]), BODY)

    b.hot = lambda p: (1.15 - math.hypot(p[0] * 1.15, (p[2] - 1.57) * 0.85) / 0.23) * (p[1] < 0.02)
    # Breastplate: deep keel, waist cut to a point, collar standing off the neck.
    n = 28
    rows = []
    for t in np.linspace(0, 1, 8):
        ring = []
        for k in range(n):
            a = 2 * math.pi * k / n
            front = max(0.0, math.cos(a))
            z = 1.375 - 0.075 * front ** 3 + t * (0.345 + 0.075 * front ** 3 - 0.04 * front ** 6)
            prof = math.sin(math.pi * (0.18 + 0.62 * t)) ** 0.8
            rx = 0.150 + 0.110 * prof
            ry = 0.112 + 0.075 * prof
            s, c = math.sin(a), -math.cos(a)
            x = math.copysign(abs(s) ** 0.85, s) * rx
            y = math.copysign(abs(c) ** 0.85, c) * ry
            if c < 0:
                y -= 0.040 * max(0, 1 - abs(x) / 0.16) * prof
            ring.append(v3(x, y, z))
        rows.append(ring)
    b.shell(rows, "chest", METAL, closed=True, thick=0.014)
    # Two raised rims keep the big plate from reading as one flat shape.
    for lo, hi, grow in ((0.0, 0.05, 0.012), (0.93, 1.0, 0.012)):
        i0, i1 = int(lo * 7), min(7, int(math.ceil(hi * 7)))
        band = [[p * v3(1 + grow * 3, 1 + grow * 4, 1) for p in rows[i]] for i in (i0, i1)]
        mid = [[q0 * (1 - s) + q1 * s for q0, q1 in zip(*band)] for s in ((0.0, 0.28) if lo == 0 else (0.72, 1.0))]
        b.shell(mid, "chest", METAL, closed=True, thick=0.016)

    b.hot = lambda p: (0.8 - abs(p[0]) / 0.17 - max(0.0, 1.30 - p[2]) * 3) * (p[1] < 0)
    # Overlapping plates down the belly, each on its own bone, each flaring over the next.
    for z0, z1, r0, r1, bone in ((1.365, 1.270, (0.158, 0.128), (0.176, 0.146), "spine2"),
                                 (1.285, 1.185, (0.160, 0.130), (0.182, 0.150), "spine1"),
                                 (1.200, 1.075, (0.166, 0.134), (0.206, 0.170), "hips")):
        rows = []
        for t in (0, 0.5, 1):
            ring = ellipse_ring(z0 + (z1 - z0) * t, r0[0] + (r1[0] - r0[0]) * t, r0[1] + (r1[1] - r0[1]) * t,
                                0.0, 22, keel=0.018)
            for k, p in enumerate(ring):
                p[2] -= 0.035 * t * max(0, -p[1] / 0.17) ** 4
            rows.append(ring)
        b.shell(rows, bone, METAL, closed=True, thick=0.010)
    b.hot = lambda p: 0.0
    # Belt with a heavy clasp.
    b.shell([ellipse_ring(z, 0.212, 0.176, 0.0, 22) for z in (1.105, 1.055)], "hips", BODY, closed=True, thick=0.022)
    b.solid([[v3(sx * r, -0.196 - d, 1.08 + sz * r * 1.25) for sx, sz in ((0, 1), (1, 0), (0, -1), (-1, 0))]
             for r, d in ((0.050, 0.0), (0.050, 0.012), (0.022, 0.026))], "hips", METAL)


def lean_over(way, deg):
    """The turn that tips something upright over towards a level direction."""
    axis = np.cross(v3(0, 0, 1), way)
    k = np.array(((0, -axis[2], axis[1]), (axis[2], 0, -axis[0]), (-axis[1], axis[0], 0)))
    a = math.radians(deg)
    return np.eye(3) + math.sin(a) * k + (1 - math.cos(a)) * (k @ k)


def head(b):
    # A dark face set deep in the hood; only the eyes and an iron jaw come forward.
    rings = []
    for t in np.linspace(0, 1, 9):
        a = math.pi * t
        r = math.sin(a)
        z = 1.985 + math.cos(a) * -0.145
        rings.append([v3(0, -0.005, z)] if r < 1e-3 else ellipse_ring(z, 0.092 * r, 0.108 * r, -0.005, 12))
    b.solid(rings, "head", BODY)
    for s in (1, -1):
        # Slanted, burning, wider than life so they hold at phone size.
        c = v3(0.043 * s, -0.116, 2.000)
        out, up, fw = v3(s, 0.32, 0.34), v3(-0.34 * s, 0, 1), v3(0.28 * s, -1, 0)
        out, up, fw = unit(out), unit(up), unit(fw)
        shape = [(-0.027, -0.003), (-0.010, 0.004), (0.012, 0.007), (0.033, 0.009), (0.020, -0.002), (0.000, -0.0065)]
        b.solid([[c + out * x + up * y for x, y in shape], [c + out * x * 0.7 + up * y * 0.6 + fw * 0.012 for x, y in shape]],
                "head", EMBER)
    # Jaw plate: a narrow iron muzzle with a ridge, chipped on one side.
    rows = []
    for t in np.linspace(0, 1, 5):
        row = []
        for u in np.linspace(-1, 1, 9):
            w = 0.074 * (1 - 0.55 * t ** 1.4)
            y = -0.128 + 0.075 * abs(u) ** 1.7 - 0.016 * (1 - abs(u)) + 0.022 * t
            z = 1.938 + 0.050 * (1 - abs(u)) ** 1.6 * (1 - t) - 0.100 * t + 0.022 * abs(u) * t
            row.append(v3(u * w, y, z))
        rows.append(row)
    b.shell(rows, "head", METAL, thick=0.010)

    # Helm: a brow plate with a guard down the nose, and cheek plates, so there is iron in the shadow.
    def skull(z, a, off):
        r = max(0.80, math.sqrt(max(0.0, 1 - ((z - 1.985) / 0.150) ** 2)))
        return v3(math.sin(a) * (0.092 * r + off), -0.005 - math.cos(a) * (0.108 * r + off), z)

    rows = []
    for t in np.linspace(0, 1, 4):
        row = []
        for u in np.linspace(-1, 1, 15):
            nose = max(0.0, 1 - abs(u) * 7)
            low = 2.030 + 0.020 * min(1.0, abs(u) * 2.2) - 0.052 * nose
            row.append(skull(low + (2.118 - low) * t, u * math.radians(98), 0.013 + 0.016 * max(0.0, 1 - abs(u) * 5) + 0.010 * (t == 0)))
        rows.append(row)
    b.shell(rows, "head", METAL, thick=0.010)
    for s in (1, -1):
        rows = [[skull(z + 0.012 * u, s * math.radians(62 + 40 * u - 8 * (z < 1.90) * (1 - u)), 0.010) for u in np.linspace(0, 1, 5)]
                for z in (1.984, 1.945, 1.905, 1.868)]
        b.shell(rows, "head", METAL, thick=0.010)

    # Hood: a heavy cowl. It lies close over the crown, closes under the chin and goes down into the
    # mantle on every side: ends left hanging open beside the face catch the fire behind and read as
    # long fair hair. Its empty point has fallen over and hangs down behind, to one side, on two bones.
    # centre, half width, half depth, half the opening in degrees, how far the ring is tipped over
    level = [((0.0, 0.004, 1.775), 0.158, 0.150, 0, 0), ((0.0, 0.002, 1.815), 0.152, 0.160, 0, 0), ((0.0, 0.000, 1.850), 0.152, 0.166, 24, 0),
             ((0.0, -0.008, 1.895), 0.147, 0.150, 44, 0), ((0.0, -0.012, 1.945), 0.150, 0.156, 51, 0), ((0.0, -0.012, 1.995), 0.151, 0.160, 51, 0),
             ((0.0, -0.014, 2.043), 0.146, 0.160, 45, 0), ((0.002, -0.014, 2.084), 0.134, 0.152, 30, 3), ((0.008, -0.004, 2.112), 0.117, 0.136, 0, 12),
             ((0.022, 0.026, 2.130), 0.095, 0.104, 0, 32), ((0.046, 0.066, 2.128), 0.075, 0.077, 0, 64), ((0.076, 0.106, 2.098), 0.057, 0.056, 0, 104),
             ((0.102, 0.136, 2.044), 0.043, 0.040, 0, 138), ((0.120, 0.150, 1.982), 0.029, 0.026, 0, 158), ((0.128, 0.154, 1.925), 0.014, 0.013, 0, 168),
             ((0.132, 0.156, 1.885), 0.003, 0.003, 0, 172)]
    side = unit(v3(0.60, 0.80, 0))  # the way the point has fallen
    wob = [b.rnd.uniform(-1, 1) for _ in range(60)]
    cols = 25
    rows = []
    for i, (c, rx, ry, gap, tip) in enumerate(level):
        row = []
        turn = lean_over(side, tip)
        for j, t in enumerate(np.linspace(-1, 1, cols)):
            edge = max(0.0, 1 - (1 - abs(t)) * 6)
            a = math.radians(t * (180 - gap if gap else 184))
            behind = max(0.0, math.cos(a))
            # A few slack folds that run round the head from the brim, none that run down it like locks.
            fold = 1 + 0.022 * math.sin(2.1 * i + 2.6 * abs(a)) + 0.02 * math.sin(2 * a + 0.5) + 0.012 * wob[(3 * i + j) % 60]
            # A slack roll of cloth lies on the nape, with a deep crease above it.
            fold += behind * (0.14 * (i == 2) + 0.06 * (i == 1) - 0.12 * (i == 3))
            hem = edge * (0.0, 0.004, 0.012, 0.030, 0.044, 0.050, 0.054, 0.056, 0.042)[i] if i < 9 else 0.0
            p = v3(math.sin(a) * rx * fold, math.cos(a) * ry * fold, 0)
            row.append(v3(*c) + turn @ p + v3(0, -hem, 0))
        rows.append(row)

    def hangs(z, k):
        """The weights of cloth at height z, k = 0 behind and 1 in front."""
        spread = max(0.0, min(1.0, (1.84 - z) / 0.08))
        low = max(0.0, min(1.0, (1.96 - z) / 0.12)) * (0.8 - 0.35 * k) * (1 - spread)
        return {n: v for n, v in {"chest": 0.6 * spread, "neck": low + 0.4 * spread, "head": 1 - low - spread}.items() if v > 0.01}

    def hw(i, j):
        if i < 8:
            return hangs(level[i][0][2], abs(np.linspace(-1, 1, cols)[j]))
        k1, k2 = min(1.0, (i - 8) / 3), max(0.0, min(1.0, (i - 10) / 2))
        return {n: v for n, v in {"head": 1 - k1, "hood_1": k1 - k2, "hood_2": k2}.items() if v > 0.01}
    b.shell(rows, hw, CLOTH, thick=0.014)

    # The brim: a broad hem turned back all round the opening. It faces the player, so it stays dark
    # and frames the helm; only its outer edge catches light. Nicked and worn, but one piece.
    n = 36
    rows = []
    for u in (0.0, 0.35, 0.75, 1.0):
        ring = []
        for k in range(n):
            a = 2 * math.pi * k / n
            up, out = math.cos(a), math.sin(a)
            nick = 0.007 * wob[(7 * k) % 60] + (0.016 if k in (5, 14, 23, 29) else 0.0)
            wide = u * (0.050 + 0.006 * wob[(3 * k + 5) % 60]) + nick * (1 - u) + (0.012 * max(0.0, -wob[(5 * k) % 60])) * (u == 1)
            x = math.copysign(abs(out) ** 0.85, out) * (0.103 + wide) + 0.004 * up
            z = 1.970 + up * (0.104 + wide * 0.92) - 0.010 * max(0.0, 1 - abs(out) * 4) * (up > 0) * (1 - u)
            y = -0.176 - 0.022 * max(0.0, up) - 0.012 * max(0.0, -up) + 0.004 * (u == 0) - 0.010 * math.sin(math.pi * u) + 0.034 * u * u
            ring.append(v3(x, y, z))
        rows.append(ring)
    b.shell(rows, lambda i, k: hangs(max(1.86, rows[i][k][2]), 1.0), CLOTH, closed=True, thick=0.012)

    # A heavy roll of cloth round the neck joins the hood to the mantle.
    n = 28
    ring = [2 * math.pi * k / n for k in range(n + 1)]
    b.tube([v3(math.sin(a) * 0.172, 0.006 - math.cos(a) * (0.172 if math.cos(a) > 0 else 0.158), 1.800 - 0.030 * max(0.0, math.cos(a)) ** 2 + 0.006 * math.sin(3 * a)) for a in ring],
           [0.031 + 0.005 * math.sin(4 * a + 1) for a in ring], {"neck": 0.45, "chest": 0.55}, CLOTH, sides=7, flat=v3(0, 0, 1))

    # Mantle: broad cloth from the neck out over collar and shoulders, with a few deep tears in its hem.
    n = 40
    rag = [b.rnd.uniform(-1, 1) for _ in range(n)]
    rows = []
    for t in np.linspace(0, 1, 6):
        ring = []
        for k in range(n):
            a = 2 * math.pi * k / n
            s, c = math.sin(a), -math.cos(a)
            rx, ry = 0.112 + 0.195 * t ** 0.9, 0.112 + (0.118 if c > 0 else 0.138) * t ** 0.8
            drop = 0.150 + (0.03 if c < 0 else 0.10) * abs(c) ** 3 + 0.014 * rag[k] + 0.012 * math.sin(3 * a + 1) - (0.055 if k in (4, 13, 18, 23, 33) else 0.0)
            z = 1.850 - drop * t ** 1.25
            ring.append(v3(s * rx, c * ry + 0.012, z))
        rows.append(ring)
    b.shell(rows, lambda i, j: {"neck": max(0, 0.75 - i * 0.28), "chest": 1 - max(0, 0.75 - i * 0.28)}, CLOTH,
            closed=True, thick=0.014)


def pauldron(b, side):
    s = 1 if side == "L" else -1
    big = 1.20 if side == "L" else 1.06
    bone = f"pauldron.{side}"
    c = v3(0.285 * s, 0.012, 1.672)
    axis = unit(v3(0.55 * s, -0.05, 0.84))
    ref = unit(np.cross(axis, v3(0, 1, 0)))
    ref2 = np.cross(axis, ref)
    out_dir = unit(v3(s, 0, 0) - axis * axis[0] * s)
    base = math.atan2(out_dir @ ref2, out_dir @ ref)

    def point(theta, phi, r):
        d = axis * math.cos(theta) + (ref * math.cos(phi) + ref2 * math.sin(phi)) * math.sin(theta)
        return c + d * v3(0.160, 0.158, 0.148) * r * big

    n = 16
    b.hot = lambda p: 0.70 * max(0.0, min(1.0, (abs(p[0]) - 0.25) / 0.14)) * (0.35 if p[1] > 0.06 else 1.0)
    rows = []
    for i, t in enumerate((0.03, 0.34, 0.62, 0.84, 1.0)):
        th = math.radians(60) * t
        rows.append([point(th, base + 2 * math.pi * k / n,
                           1.0 + (0.07 if i == 4 else 0) + (0.030 * t if k % 4 == 0 else 0))
                     for k in range(n)])
    b.shell(rows, bone, METAL, closed=True, thick=0.016)
    for lo, hi, r in ((48, 82, 0.985), (72, 107, 0.970), (97, 133, 0.950)):
        rows = []
        for t in np.linspace(0, 1, 4):
            row = []
            for u in np.linspace(-1, 1, 11):
                phi = base + u * math.radians(118)
                chip = 9 * math.sin(u * 17 + lo) * (t > 0.9)
                row.append(point(math.radians(lo + (hi - lo) * t + chip), phi, r + 0.13 * t ** 2))
            rows.append(row)
        lower = lo > 90
        b.shell(rows, {f"upperarm.{side}": 0.45, bone: 0.55} if lower else bone, METAL, thick=0.012)
    # A crown of spikes: the tallest at the top, shorter ones round the rim.
    spikes = [(12, 0.0, 0.215, 0.031), (38, 0.75, 0.165, 0.029), (38, -0.75, 0.170, 0.029), (44, 0.0, 0.190, 0.030),
              (70, 0.55, 0.115, 0.024), (70, -0.55, 0.120, 0.024)]
    if side == "L":
        spikes += [(66, 0.0, 0.150, 0.027), (60, 1.35, 0.120, 0.024), (60, -1.35, 0.110, 0.024)]
    for th, ph, ln, r in spikes:
        p = point(math.radians(th), base + ph, 0.99 + 0.04 * (th > 50))
        d = unit(p - c)
        b.spike(p, d + v3(0.05 * s, 0.03, 0.42), ln, r, bone, METAL, bend=(-0.06 * s, 0.03, 0.20), sides=6)
    b.hot = lambda p: 0.0


def arm(b, side):
    s = 1 if side == "L" else -1
    sh, el, wr = R.REST_ARM[side]
    up, fo, ha, cl = f"upperarm.{side}", f"forearm.{side}", f"hand.{side}", f"clav.{side}"
    pts, rad, ws = [], [], []
    for t, r in ((-0.10, 0.070), (0.08, 0.078), (0.3, 0.076), (0.55, 0.068), (0.78, 0.062), (0.92, 0.060)):
        pts.append(sh + (el - sh) * t)
        rad.append(r)
        ws.append({cl: 1 - min(1, max(0, (t + 0.05) / 0.3)), up: min(1, max(0, (t + 0.05) / 0.3))} if t < 0.3 else
                  {up: 1.0} if t < 0.75 else {up: 0.8, fo: 0.2} if t < 0.85 else {up: 0.62, fo: 0.38})
    for t, r in ((0.08, 0.060), (0.22, 0.060), (0.45, 0.056), (0.75, 0.045), (0.95, 0.036), (1.06, 0.034)):
        pts.append(el + (wr - el) * t)
        rad.append(r)
        ws.append({up: 0.38, fo: 0.62} if t < 0.1 else {up: 0.18, fo: 0.82} if t < 0.3 else {fo: 1.0} if t < 0.9 else
                  {fo: 0.6, ha: 0.4} if t < 1 else {fo: 0.3, ha: 0.7})
    b.tube(pts, rad, lambda i: {k: v for k, v in ws[i].items() if v > 0}, BODY, sides=10)

    def sleeve(a, c, prof, bone, arc=360, n=14, mat=METAL, thick=0.010, aim=None, jag=0.0):
        """Plate wrapped round a limb: prof is [(t, radius)]; arc < 360 leaves the inside open."""
        d = unit(c - a)
        out = aim if aim is not None else v3(s, 0.25, 0.2)
        x = unit(out - d * (out @ d))
        y = np.cross(d, x)
        rows = []
        for i, (t, r) in enumerate(prof):
            row = []
            for k in range(n):
                u = k / n if arc == 360 else k / (n - 1)
                ph = math.radians(-arc / 2 + arc * u)
                tt = t + (jag * math.cos(ph) if i in (0, len(prof) - 1) else 0) * (1 if i else -1)
                row.append(a + d * tt * np.linalg.norm(c - a) + (x * math.cos(ph) + y * math.sin(ph)) * r)
            rows.append(row)
        b.shell(rows, bone, mat, closed=arc == 360, thick=thick)

    sleeve(sh, el, ((0.40, 0.086), (0.55, 0.086), (0.80, 0.076)), up, arc=230, jag=0.05)
    b.hot = lambda p: 0.55 * max(0.0, 1.0 - np.linalg.norm(p - wr) / 0.26)
    sleeve(el, wr, ((0.14, 0.094), (0.24, 0.076), (0.45, 0.070), (0.72, 0.057), (0.93, 0.052), (1.0, 0.066)), fo, jag=0.05)
    b.hot = lambda p: 0.0
    # Elbow: a cupped plate with a short hooked spur, carried half by each bone.
    half = {up: 0.5, fo: 0.5}
    back = unit(el * 2 - sh - wr)
    d = unit(wr - sh)
    side_v = np.cross(back, d)
    rows = []
    for t in np.linspace(0.06, 1, 4):
        rows.append([el + back * ((1 - t) * 0.105 + 0.004) + (d * math.cos(p) * 1.25 + side_v * math.sin(p)) * t ** 0.8 * 0.078
                     for p in (2 * math.pi * k / 8 for k in range(8))])
    b.shell(rows, half, METAL, closed=True, thick=0.010)
    b.spike(el + back * 0.078, back - d * 0.25, 0.095, 0.022, half, METAL, bend=-d * 0.35, sides=5)
    # Three fins stand off the forearm, longest at the elbow.
    fd = unit(wr - el)
    out = unit(v3(s, 0.25, 0.2) - fd * (v3(s, 0.25, 0.2) @ fd))
    for t, ln in ((0.26, 0.095), (0.44, 0.075), (0.60, 0.055)):
        b.spike(el + (wr - el) * t + out * 0.060, out - fd * 0.9, ln, 0.016, fo, METAL, bend=-fd * 0.2, sides=5)
    hand(b, side)


def hand(b, side):
    h, g, p = R.REST_HAND[side]
    w = R.REST_ARM[side][2]
    ha = f"hand.{side}"
    rings = []
    for t, wd, th, off in ((-0.012, 0.030, 0.026, 0.0), (0.030, 0.043, 0.028, -0.004), (0.075, 0.050, 0.026, -0.006),
                           (0.110, 0.046, 0.020, -0.004)):
        rings.append([w + h * t + g * wd * math.cos(a) + p * (th * math.sin(a) + off)
                      for a in (2 * math.pi * k / 10 for k in range(10))])
    b.solid(rings, ha, METAL)
    # Knuckle plate.
    b.shell([[w + h * t + g * u * 0.052 - p * (0.030 + 0.010 * (1 - u * u) + lift) for u in np.linspace(-1, 1, 5)]
             for t, lift in ((0.035, 0.002), (0.080, 0.008), (0.116, 0.002))], ha, METAL, thick=0.008)
    f0 = R.BODY["fingers.L"][0]
    c0 = R.BODY["claws.L"][0]
    m = v3(1 if side == "L" else -1, 1, 1)
    f0, c0 = v3(*f0) * m, v3(*c0) * m
    for k, off in enumerate((0.036, 0.012, -0.012, -0.036)):
        ln = (0.95, 1.05, 1.0, 0.82)[k]
        o = g * off
        b.tube([f0 + o - h * 0.012, f0 + o + h * 0.012, c0 + o + h * 0.004], [0.0125, 0.0135, 0.0115],
               f"fingers.{side}", METAL, sides=6, flat=g)
        b.tube([c0 + o - h * 0.004, c0 + o + h * 0.022 * ln + p * 0.002, c0 + o + h * 0.052 * ln + p * 0.010,
                c0 + o + h * 0.078 * ln + p * 0.024], [0.0118, 0.0105, 0.0070, 0.0], f"claws.{side}", METAL, sides=6, flat=g)
    t0 = v3(*R.BODY["thumb.L"][0]) * m
    td = unit(h * 0.8 + g * 0.45 + p * 0.25)
    b.tube([t0 - td * 0.02, t0 + td * 0.02, t0 + td * 0.05, t0 + td * 0.082 + p * 0.012], [0.015, 0.015, 0.010, 0.0],
           f"thumb.{side}", METAL, sides=6, flat=g)


def leg(b, side):
    s = 1 if side == "L" else -1
    hip, kn, an, ba = R.REST_LEG[side]
    th, sn, ft, to = f"thigh.{side}", f"shin.{side}", f"foot.{side}", f"toe.{side}"
    pts, rad, ws = [], [], []
    for t, r in ((-0.06, 0.098), (0.12, 0.100), (0.4, 0.090), (0.7, 0.076), (0.92, 0.068)):
        pts.append(hip + (kn - hip) * t)
        rad.append(r)
        ws.append({"hips": 0.6, th: 0.4} if t < 0 else {"hips": 0.2, th: 0.8} if t < 0.2 else {th: 1.0} if t < 0.8 else {th: 0.65, sn: 0.35})
    for t, r in ((0.08, 0.066), (0.3, 0.066), (0.6, 0.055), (0.95, 0.042)):
        pts.append(kn + (an - kn) * t)
        rad.append(r)
        ws.append({th: 0.35, sn: 0.65} if t < 0.1 else {sn: 1.0})
    b.tube(pts, rad, lambda i: ws[i], BODY, sides=10)
    fwd = v3(0, -1, 0)

    def plate(a, c, prof, bone, arc, n, pinch=0.0, jag=0.0):
        d = unit(c - a)
        x = unit(fwd - d * (fwd @ d))
        y = np.cross(d, x)
        rows = []
        for i, (t, r) in enumerate(prof):
            row = []
            for k in range(n):
                u = k / (n - 1) * 2 - 1
                ph = math.radians(arc / 2 * u)
                rr = r + pinch * max(0, 1 - abs(u) * 3)
                tt = t + (jag * (1 - abs(u)) if i == 0 else 0)
                row.append(a + (c - a) * tt + (x * math.cos(ph) + y * math.sin(ph)) * rr)
            rows.append(row)
        b.shell(rows, bone, METAL, thick=0.010)

    plate(hip, kn, ((0.28, 0.108), (0.5, 0.104), (0.84, 0.086)), th, 210, 11, pinch=0.012)
    plate(kn, an, ((0.12, 0.080), (0.28, 0.078), (0.6, 0.066), (0.9, 0.056), (0.98, 0.066)), sn, 290, 13, pinch=0.020, jag=-0.10)
    half = {th: 0.5, sn: 0.5}
    rows = []
    for t in np.linspace(0.06, 1, 4):
        rows.append([kn + fwd * ((1 - t) * 0.115 + 0.006) + (v3(1, 0, 0) * math.cos(p) + v3(0, 0, 1.35) * math.sin(p)) * t ** 0.8 * 0.080
                     for p in (2 * math.pi * k / 8 for k in range(8))])
    b.shell(rows, half, METAL, closed=True, thick=0.010)
    b.spike(kn + fwd * 0.09 + v3(0, 0, 0.02), v3(0.15 * s, -0.7, 0.75), 0.085, 0.020, half, METAL, sides=5)
    # Boot: heel to ball on the foot bone, a pointed cap on the toe.
    x = an[0]

    def sole(y, w, h, z0=0.0):
        return [v3(x + w * cx, y, z0 + h * cz) for cx, cz in ((-1, 0), (-1.02, 0.42), (-0.62, 0.86), (0, 1), (0.62, 0.86), (1.02, 0.42), (1, 0), (0, 0))]
    b.solid([sole(0.105, 0.030, 0.090, 0.004), sole(0.080, 0.046, 0.150), sole(0.020, 0.052, 0.175), sole(-0.050, 0.055, 0.125),
             sole(-0.135, 0.060, 0.080)], ft, METAL)
    b.solid([sole(-0.120, 0.058, 0.076), sole(-0.175, 0.055, 0.060), sole(-0.235, 0.032, 0.040), [v3(x + 0.01 * s, -0.285, 0.022)]], to, METAL)


def robe(b):
    """A long coat, open at the front and torn to tatters, and a narrow cloth between the legs."""
    rnd = b.rnd
    after = {0: 1, 1: 2, 5: 6, 6: 7, 7: 0, 3: 4}  # strips sewn to one another; the front stays open
    before = {v: k for k, v in after.items()}
    for i, a0 in enumerate(ROBE):
        tabard = i in (3, 4)
        cols, rows_n = (6, 9) if tabard else (13, 10)
        half = 8.0 if tabard else 29
        # Long tongues of cloth with the tears between them, no two alike.
        hem = []
        for k in range(cols):
            tongue = 1.0 - 0.10 * rnd.random()
            hem.append(tongue if k % 2 == 0 else tongue - rnd.uniform(0.10, 0.34))
        if not tabard:
            hem[rnd.choice((3, 5, 7, 9))] -= 0.16
        lift = 0.010 * (i % 2) + 0.004

        def place(u, t):
            if tabard:
                return _tabard_point(a0 + half * u, t) + v3(0, -0.004 * (i % 2) - 0.006 * math.sin(u * 5 + i) * t, 0)
            p = _robe_point(a0 + half * u + math.copysign(13 * t, a0) * (abs(a0) < 90), t)
            out = unit(v3(p[0], p[1], 0))
            return p + out * (lift + 0.022 * math.sin(u * 8 + i) * t)
        rows = [[place(k / (cols - 1) * 2 - 1, r / (rows_n - 1) * hem[k]) for k in range(cols)] for r in range(rows_n)]
        side = {1: after.get(i), -1: before.get(i)}

        def w(r, k, hem=hem, side=side, cols=cols, rows_n=rows_n):
            if r == 0:
                return {"hips": 1.0}
            t = r / (rows_n - 1) * hem[k] * 3
            u = k / (cols - 1) * 2 - 1
            j = side[1 if u > 0 else -1]
            across = 0.0 if j is None else 0.42 * abs(u) ** 1.5
            out = {}
            for c, wc in ((i, 1 - across), (j, across)):
                if wc < 0.02:
                    continue
                s = min(2, int(t))
                f = t - s
                pairs = [(s, 1.0)]
                if f < 0.35 and s > 0:
                    pairs = [(s - 1, 0.5 - f / 0.7), (s, 0.5 + f / 0.7)]
                elif f > 0.65 and s < 2:
                    pairs = [(s, 0.5 + (1 - f) / 0.7), (s + 1, 0.5 - (1 - f) / 0.7)]
                for q, wq in pairs:
                    n = f"robe{c + 1}_{q + 1}"
                    out[n] = out.get(n, 0) + wc * wq
            return out
        b.hot, b.hang = (lambda p: 0.8 * max(0.0, 1.0 - (p[2] - 0.12) / 0.22)), 0.3
        b.shell(rows, w, CLOTH, thick=0.010)
        b.hang = 0.0
    b.hot = lambda p: 0.0
    # Hip plates hang on the coat's top bones and swing with it.
    for i, a0 in ((2, -80), (5, 80), (1, -118), (6, 118)):
        rows = []
        for t in np.linspace(0, 1, 5):
            row = []
            for u in np.linspace(-1, 1, 7):
                p = _robe_point(a0 + 20 * u * (1 - 0.35 * t ** 2), 0.01 + (0.27 - 0.07 * abs(u)) * t)
                out = unit(v3(p[0], p[1], 0))
                row.append(p + out * (0.030 + 0.012 * (1 - abs(u)) + 0.012 * t))
            rows.append(row)
        b.shell(rows, f"robe{i + 1}_1", METAL, thick=0.010)


def cape(b):
    rnd = b.rnd
    cols, rows_n = 23, 14
    hem = []
    for k in range(cols):
        hem.append(1.0 - (0.10 + 0.24 * rnd.random() if k % 2 else 0.06 * rnd.random()) - (0.16 if k in (6, 7, 15) else 0))
    rows = []
    for r in range(rows_n):
        t = r / (rows_n - 1)
        row = []
        for k in range(cols):
            u = k / (cols - 1) * 2 - 1
            p = _cape_point(u, t * hem[k])
            row.append(p + v3(0, 0.034 * math.sin(u * 11 + 0.6) * min(1, 0.3 + t * 2.0), 0))
        rows.append(row)

    def w(r, k):
        u = (k / (cols - 1)) * 4
        t = r / (rows_n - 1) * hem[k] * 4
        if r == 0:
            return {"chest": 1.0}
        c = min(3, int(u))
        fu = u - c
        fu = fu * fu * (3 - 2 * fu)
        s = min(3, int(t))
        f = t - s
        pairs = [(s, 1.0)]
        if f < 0.4 and s > 0:
            pairs = [(s - 1, 0.5 - f / 0.8), (s, 0.5 + f / 0.8)]
        elif f > 0.6 and s < 3:
            pairs = [(s, 0.5 + (1 - f) / 0.8), (s + 1, 0.5 - (1 - f) / 0.8)]
        out = {}
        for cc, wc in ((c, 1 - fu), (c + 1, fu)):
            for q, wq in pairs:
                if wc * wq > 0.01:
                    out[f"cape{cc + 1}_{q + 1}"] = wc * wq
        return out
    b.shell(rows, w, CLOTH, thick=0.012)


# ------------------------------------------------------------------------------------- sword

def sword(b):
    """Greatsword in its own frame: x along the blade from the right hand, y towards an edge."""
    rnd = random.Random(8)
    O = v3(0, 0, 0)
    X, Y, Z = np.eye(3)
    chips = {0.38: (1, 0.014), 0.52: (-1, 0.020), 0.63: (1, 0.010), 0.74: (1, 0.024), 0.86: (-1, 0.013), 0.99: (-1, 0.024),
             1.10: (1, 0.015), 1.20: (-1, 0.011)}
    st = [0.095, 0.150, 0.185, 0.215, 0.27]
    for x in chips:
        st += [x - 0.016, x, x + 0.022]
    st += [1.30, 1.37, 1.41]
    rings = []
    for i, x in enumerate(st):
        w = lerp_table([(0.09, (0.030,)), (0.15, (0.034,)), (0.185, (0.052,)), (0.215, (0.074,)), (0.27, (0.068,)),
                        (0.9, (0.063,)), (1.22, (0.058,)), (1.32, (0.044,)), (1.41, (0.014,))], x)[0]
        side, depth = chips.get(x, (0, 0))
        a = w - (depth if side > 0 else 0) - rnd.uniform(0, 0.002)
        c = w - (depth if side < 0 else 0) - rnd.uniform(0, 0.002)
        e = min(0.0165, w * 0.36)
        t = 0.0125 if x < 1.3 else 0.008
        rings.append([X * x + Y * a, X * x + Y * (a - e) + Z * t * 0.72, X * x + Z * t, X * x - Y * (c - e) + Z * t * 0.72,
                      X * x - Y * c, X * x - Y * (c - e) - Z * t * 0.72, X * x - Z * t, X * x + Y * (a - e) - Z * t * 0.72])
    b.hot = lambda p: 0.35 + 0.65 * min(1.0, max(0.0, (p[0] - 0.22) / 0.10))
    ids = []
    for r in rings:
        row = []
        for k, p in enumerate(r):
            b.edge = 1.0 if k in (0, 4) else 0.0
            row.append(b.vert(p, "sword"))
        ids.append(row)
    b.edge = 0.0
    # The cutting edge still burns where it is not chipped away or gone cold.
    for i, (r0, r1) in enumerate(zip(ids, ids[1:])):
        for k in range(8):
            q = (k + 1) % 8
            b.face((r0[k], r0[q], r1[q], r1[k]), METAL)
    tip = b.vert(X * R.BLADE_TIP, "sword")
    for k in range(8):
        b.face((ids[-1][k], ids[-1][(k + 1) % 8], tip), METAL)
    b.face(ids[0][::-1], METAL)
    for sgn in (1, -1):
        rim = [(x, r[0 if sgn > 0 else 4]) for x, r in zip(st, rings) if x > 0.23]
        for (x0, p0), (x1, p1) in zip(rim, rim[1:]):
            if rnd.random() < 0.24:
                continue
            m = (p0 + p1) / 2
            ends = []
            for p, wd in ((p0, rnd.uniform(0.001, 0.004)), (m, rnd.uniform(0.004, 0.010)), (p1, rnd.uniform(0.001, 0.004))):
                rise = wd * 0.50 + 0.0012
                ends.append([b.vert(p + Y * sgn * 0.0014, "sword"), b.vert(p - Y * sgn * wd + Z * rise, "sword"), b.vert(p - Y * sgn * wd - Z * rise, "sword")])
            for a, c in zip(ends, ends[1:]):
                for u, v in ((0, 1), (1, 2), (2, 0)):
                    b.face((a[u], a[v], c[v], c[u]), EMBER)
    # The blade has split along its middle: one long seam, wider and narrower, throwing off branches
    # that the cracks of the material carry on to the edges.

    def top(x, y):
        half = lerp_table([(0.2, (0.074,)), (0.9, (0.063,)), (1.22, (0.058,)), (1.32, (0.044,)), (1.41, (0.014,))], x)[0]
        t = 0.0125 if x < 1.3 else 0.0125 - (x - 1.3) * 0.055
        return t * (1 - 0.28 * min(1.0, abs(y) / max(0.012, half - min(0.0165, half * 0.36)))) + 0.0012

    def seam(x0, x1, y0, y1, wide, sgn, wander):
        n = max(3, int(abs(x1 - x0) / 0.026))
        prev = None
        for i in range(n + 1):
            t = i / n
            x = x0 + (x1 - x0) * t + (rnd.uniform(-0.006, 0.006) if 0 < i < n else 0)
            y = y0 + (y1 - y0) * t + (wander * (1 if i % 2 else -1) * rnd.uniform(0.3, 1.0) if 0 < i < n else 0)
            w = wide * (1 - t ** 3) * rnd.uniform(0.45, 1.25) * (0.3 if i == 0 else 1)
            row = [b.vert(v3(x, y + e * w, sgn * top(x, y + e * w)), "sword") for e in (-1, 1)]
            if prev:
                f = (prev[0], row[0], row[1], prev[1])
                b.face(f if sgn > 0 else f[::-1], EMBER)
            prev = row
    for sgn in (1, -1):
        seam(0.205, 1.385, 0.0, 0.0, 0.0072, sgn, 0.0065)
        for x in np.arange(0.29, 1.24, 0.085):
            x += rnd.uniform(-0.02, 0.02)
            far = rnd.choice((-1, 1)) * rnd.uniform(0.026, 0.050)
            seam(x, x + rnd.uniform(0.045, 0.10), 0.0, far, 0.0034, sgn, 0.003)
    b.hot = lambda p: 0.0
    # Guard: heavy bar bent towards the blade, clawed ends.
    for s in (1, -1):
        b.tube([v3(0.078, 0.0, 0), v3(0.080, 0.07 * s, 0), v3(0.094, 0.135 * s, 0), v3(0.128, 0.185 * s, 0), v3(0.185, 0.212 * s, 0)],
               [(0.022, 0.026), (0.019, 0.022), (0.017, 0.018), (0.013, 0.013), 0], "sword", METAL, sides=8, flat=X)
        b.spike(v3(0.080, 0.125 * s, 0), v3(-0.7, 0.8 * s, 0), 0.055, 0.013, "sword", METAL, sides=5)
    b.solid([[v3(0.080 + dx, y, z) for y, z in ((0.036, 0), (0, 0.030), (-0.036, 0), (0, -0.030))] for dx in (-0.026, 0.034)], "sword", METAL)
    # Grip with wound leather, then a spiked pommel.
    xs = np.linspace(0.066, -0.268, 15)
    b.tube([v3(x, 0, 0) for x in xs], [0.0165 + (0.0035 if i % 2 else 0) for i in range(len(xs))], "sword", CLOTH, sides=8, flat=Y)
    b.tube([v3(x, 0, 0) for x in (-0.262, -0.275, -0.300, -0.325, -0.342, -0.385)], [0.018, 0.034, 0.040, 0.030, 0.015, 0], "sword", METAL,
           sides=8, flat=Y)


# --------------------------------------------------------------------------- Blender objects

# colour, roughness, metallic, how often the tile repeats in a metre, relief, how far cracks may burn
LOOK = {"body": ((0.050, 0.044, 0.044), 0.80, 0.0, 1.5, 0.0, 0.0), "metal": (None, 0.46, 0.80, 1.1, 1.0, 1.0),
        "cloth": ((0.040, 0.031, 0.030), 0.95, 0.0, 2.2, 0.0, 0.7), "ember": ((1.0, 0.26, 0.04), 0.6, 0.0, 0, 0, 0)}
GLOW = (1.0, 0.21, 0.026, 1)


def materials(plate, rust):
    """plate, rust: the two images revenant_surface writes."""
    import bpy
    tile = bpy.data.images.load(plate)
    tile.colorspace_settings.name = "Non-Color"
    tile.alpha_mode = "CHANNEL_PACKED"
    rust = bpy.data.images.load(rust)
    rust.colorspace_settings.name = "Non-Color"
    for image in (tile, rust):
        image.pack()
    out = []
    for name in MATS:
        m = bpy.data.materials.new(name)
        m.use_nodes = True
        nt = m.node_tree
        col, rough, metal, scale, relief, burn = LOOK[name]
        p = nt.nodes["Principled BSDF"]
        p.inputs["Roughness"].default_value = rough
        p.inputs["Metallic"].default_value = metal
        p.inputs["Emission Color"].default_value = GLOW
        m.diffuse_color = (*(col or (0.1, 0.1, 0.1)), 1)
        out.append(m)
        if name == "ember":
            p.inputs["Base Color"].default_value = (*col, 1)
            p.inputs["Emission Strength"].default_value = 1.9
            continue

        def node(kind, **values):
            n = nt.nodes.new(kind)
            for k, v in values.items():
                setattr(n, k, v)
            return n

        def math_(op, a, b):
            n = node("ShaderNodeMath", operation=op)
            for sock, v in zip(n.inputs, (a, b)):
                if isinstance(v, (int, float)):
                    sock.default_value = v
                else:
                    nt.links.new(v, sock)
            return n.outputs[0]
        uv = node("ShaderNodeMapping")
        uv.inputs["Scale"].default_value = (scale, scale, scale)
        nt.links.new(node("ShaderNodeUVMap", uv_map="UVMap").outputs[0], uv.inputs[0])
        t = node("ShaderNodeTexImage", image=tile)
        nt.links.new(uv.outputs[0], t.inputs[0])
        rgb = node("ShaderNodeSeparateColor")
        nt.links.new(t.outputs["Color"], rgb.inputs[0])
        paint = node("ShaderNodeSeparateColor")
        nt.links.new(node("ShaderNodeVertexColor", layer_name="Col").outputs[0], paint.inputs[0])
        # Colour: worn by the tile, darkened where the shape shades itself.
        worn = rgb.outputs[0]
        if col is not None:  # cloth and leather: stains that run downwards, not the marks of iron
            soil, long_ = node("ShaderNodeTexNoise"), node("ShaderNodeMapping")
            soil.inputs["Scale"].default_value, soil.inputs["Detail"].default_value = 9.0, 6.0
            long_.inputs["Scale"].default_value = (2.2, 0.5, 1.0)
            nt.links.new(node("ShaderNodeUVMap", uv_map="UVMap").outputs[0], long_.inputs[0])
            nt.links.new(long_.outputs[0], soil.inputs["Vector"])
            worn = soil.outputs[0]
        shade = math_("MULTIPLY", paint.outputs[0], math_("ADD", math_("MULTIPLY", worn, 0.95), 0.10))
        mul = node("ShaderNodeVectorMath", operation="SCALE")
        nt.links.new(shade, mul.inputs["Scale"])
        if col is None:
            c = node("ShaderNodeTexImage", image=rust)
            nt.links.new(uv.outputs[0], c.inputs[0])
            nt.links.new(c.outputs["Color"], mul.inputs[0])
            nt.links.new(math_("SUBTRACT", 0.82, math_("MULTIPLY", rgb.outputs[0], 0.62)), p.inputs["Roughness"])
        else:
            mul.inputs[0].default_value = col
        nt.links.new(mul.outputs[0], p.inputs["Base Color"])
        slope = node("ShaderNodeCombineColor")
        nt.links.new(rgb.outputs[2], slope.inputs[0])
        nt.links.new(t.outputs["Alpha"], slope.inputs[1])
        slope.inputs[2].default_value = 0.93
        n = node("ShaderNodeNormalMap", uv_map="UVMap")
        n.inputs["Strength"].default_value = relief
        nt.links.new(slope.outputs[0], n.inputs["Color"])
        nt.links.new(n.outputs[0], p.inputs["Normal"])
        # As in the game: the more a place burns, the wider its cracks, and hollows have gone out.
        amount = math_("MULTIPLY", paint.outputs[1], burn)
        alive = node("ShaderNodeMapRange", interpolation_type="SMOOTHSTEP")
        alive.inputs["From Min"].default_value, alive.inputs["From Max"].default_value = 0.30, 0.62
        nt.links.new(math_("ADD", rgb.outputs[0], math_("MULTIPLY", amount, 0.18)), alive.inputs[0])
        amount = math_("MULTIPLY", amount, alive.outputs[0])
        width = math_("ADD", math_("MULTIPLY", amount, 0.13), 0.045)
        core = math_("MAXIMUM", math_("SUBTRACT", 1.0, math_("DIVIDE", rgb.outputs[1], width)), 0.0)
        halo = math_("MAXIMUM", math_("SUBTRACT", 1.0, math_("DIVIDE", rgb.outputs[1], math_("MULTIPLY", width, 5.0))), 0.0)
        glow = math_("ADD", math_("MULTIPLY", core, core), math_("MULTIPLY", halo, 0.07))
        nt.links.new(math_("MULTIPLY", math_("MULTIPLY", glow, amount), 3.2), p.inputs["Emission Strength"])
    return out


def shaded(me, rays=28, reach=0.55):
    """How much of the sky each vertex of the standing figure sees past its own armour and cloth, 0..1."""
    from mathutils import Vector
    from mathutils.bvhtree import BVHTree
    tree = BVHTree.FromPolygons([v.co for v in me.vertices], [p.vertices[:] for p in me.polygons])
    gold = math.pi * (3 - math.sqrt(5))
    dirs = []
    for i in range(rays):
        z = 1 - 2 * (i + 0.5) / rays
        q = math.sqrt(1 - z * z)
        dirs.append(Vector((math.cos(gold * i) * q, math.sin(gold * i) * q, z)))
    out = []
    for v in me.vertices:
        o = v.co + v.normal * 0.006
        seen = full = 0.0
        for d in dirs:
            w = d.dot(v.normal)
            if w > 0.05:
                w *= 1.0 + 0.5 * d.z
                full += w
                hit = tree.ray_cast(o, d, reach)
                seen += w if hit[0] is None else w * 0.55 * (hit[3] / reach)
        out.append(seen / full if full else 1.0)
    return out


def to_mesh(name, b, mats, sharp=40):
    """One Blender mesh: outward faces, crisp plate edges, UVs in metres, and in the vertex colour the
    shade of the shape, where cracks burn, the blade's edge and how freely cloth hangs."""
    import bmesh
    import bpy
    me = bpy.data.meshes.new(name)
    me.from_pydata([tuple(v) for v in b.v], [], b.f)
    for m in mats:
        me.materials.append(m)
    me.polygons.foreach_set("material_index", b.m)
    bm = bmesh.new()
    bm.from_mesh(me)
    closed = [f for f in bm.faces if all(e.is_manifold for e in f.edges)]
    bmesh.ops.recalc_face_normals(bm, faces=closed)
    bmesh.ops.triangulate(bm, faces=bm.faces)
    bm.to_mesh(me)
    bm.free()
    me.polygons.foreach_set("use_smooth", [True] * len(me.polygons))
    me.set_sharp_from_angle(angle=math.radians(sharp))
    uv = me.uv_layers.new(name="UVMap")
    for p in me.polygons:
        ax = max(range(3), key=lambda i: abs(p.normal[i]))
        i, j = ((1, 2), (0, 2), (0, 1))[ax]
        for li in p.loop_indices:
            co = me.vertices[me.loops[li].vertex_index].co
            uv.data[li].uv = (co[i], co[j])
    col = me.color_attributes.new(name="Col", type="BYTE_COLOR", domain="CORNER")
    shade = shaded(me)
    for p in me.polygons:
        for li in p.loop_indices:
            k = me.loops[li].vertex_index
            burn, edge, hang = b.paint[k]
            whole = mats[p.material_index].name == "ember"  # eyes and seams glow all over
            col.data[li].color = (0.18 + 0.82 * shade[k], 1.0 if whole else burn, edge, hang)
    me.update()
    ob = bpy.data.objects.new(name, me)
    bpy.context.scene.collection.objects.link(ob)
    return ob


def build_lists():
    b = Build()
    torso(b)
    head(b)
    for side in "LR":
        pauldron(b, side)
        arm(b, side)
        leg(b, side)
    robe(b)
    cape(b)
    s = Build()
    sword(s)
    return b, s
