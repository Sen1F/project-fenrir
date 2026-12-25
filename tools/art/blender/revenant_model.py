"""The Ash Revenant's body, robe and greatsword, built from code.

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
    """Robe surface: angle from the front (+ to its left), t 0 at the waist to 1 at the hem."""
    a = math.radians(ang)
    rx = 0.185 + 0.27 * t ** 0.85
    ry = 0.145 + (0.27 if abs(ang) > 90 else 0.20) * t ** 0.9
    return v3(math.sin(a) * rx, -math.cos(a) * ry + 0.02, 1.09 - 0.93 * t)


def _cape_point(u, t):
    """Cape surface: u -1..1 across, t 0 at the shoulders to 1 at the hem."""
    x = u * (0.27 + 0.27 * t)
    return v3(x, 0.165 + 0.27 * t ** 0.8 - 0.10 * u * u * (1 - 0.4 * t), 1.70 - 0.05 * u * u - 1.54 * t)


ROBE = [-156, -112, -68, -24, 24, 68, 112, 156]
CAPE = [-1, -0.5, 0, 0.5, 1]
LEGS = [(f"{a}.{s}", f"{b}.{s}", r) for s in "LR"
        for a, b, r in (("thigh", "shin", 0.125), ("shin", "foot", 0.095))]


def cloth_groups():
    robe = np.array([[_robe_point(a, t / 3) for t in range(4)] for a in ROBE])
    cape = np.array([[_cape_point(u, t / 4) for t in range(5)] for u in CAPE])
    hood = np.array([[v3(0, 0.08, 2.12), v3(0, 0.155, 2.03), v3(0, 0.212, 1.885)]])

    def group(names, parent, pts, stiff, drag, weight, avoid, ring):
        gap = None
        if ring:
            i = np.arange(len(names))
            pairs = (i, np.roll(i, -1)) if ring == "closed" else (i[:-1], i[1:])
            gap = np.linalg.norm(pts[pairs[1]] - pts[pairs[0]], axis=2)
            ring = pairs
        return dict(names=names, parent=parent, pts=pts, stiff=stiff, drag=drag, weight=weight, avoid=avoid,
                    ring=ring, gap=gap, len=np.linalg.norm(np.diff(pts, axis=1), axis=2))

    torso = [("hips", "chest", 0.20), ("chest", "neck", 0.17)]
    return [
        group([f"robe{i + 1}_" for i in range(8)], "hips", robe, (0.075, 0.030, 0.016), 2.4, 1.0,
              LEGS + [("hips", "spine1", 0.17)], "closed"),
        group([f"cape{i + 1}_" for i in range(5)], "chest", cape, (0.070, 0.022, 0.010, 0.007), 2.8, 0.9,
              torso + [(a, b, r + 0.05) for a, b, r in LEGS], "open"),
        group(["hood_"], "head", hood, (0.16, 0.10), 6.0, 0.35, [], None),
    ]


def chains(groups):
    return [dict(name=n, parent=g["parent"], points=list(g["pts"][i]))
            for g in groups for i, n in enumerate(g["names"])]


# --------------------------------------------------------------------------------- mesh lists

class Build:
    def __init__(self, seed=5):
        self.v, self.w, self.f, self.m = [], [], [], []
        self.rnd = random.Random(seed)

    def vert(self, p, w):
        self.v.append(np.array(p, float))
        self.w.append(w if isinstance(w, dict) else {w: 1.0})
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
    first = len(b.f)
    b.shell(rows, "chest", METAL, closed=True, thick=0.014)
    plate = (first, len(b.f))
    # Two raised rims keep the big plate from reading as one flat shape.
    for lo, hi, grow in ((0.0, 0.05, 0.012), (0.93, 1.0, 0.012)):
        i0, i1 = int(lo * 7), min(7, int(math.ceil(hi * 7)))
        band = [[p * v3(1 + grow * 3, 1 + grow * 4, 1) for p in rows[i]] for i in (i0, i1)]
        mid = [[q0 * (1 - s) + q1 * s for q0, q1 in zip(*band)] for s in ((0.0, 0.28) if lo == 0 else (0.72, 1.0))]
        b.shell(mid, "chest", METAL, closed=True, thick=0.016)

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
    # Belt with a heavy clasp.
    b.shell([ellipse_ring(z, 0.212, 0.176, 0.0, 22) for z in (1.105, 1.055)], "hips", BODY, closed=True, thick=0.022)
    b.solid([[v3(sx * r, -0.196 - d, 1.08 + sz * r * 1.25) for sx, sz in ((0, 1), (1, 0), (0, -1), (-1, 0))]
             for r, d in ((0.050, 0.0), (0.050, 0.012), (0.022, 0.026))], "hips", METAL)
    return plate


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

    # Hood: a deep, heavy cowl whose brim overhangs the face; the empty tip slumps down the back and
    # lags on its own two bones.
    sec = [(-0.172, 0.090, 1.800, 2.085, 0.046), (-0.152, 0.114, 1.785, 2.128, 0.038), (-0.100, 0.137, 1.775, 2.178, 0.020),
           (-0.035, 0.150, 1.770, 2.206, 0.006), (0.030, 0.150, 1.770, 2.202, 0.0), (0.085, 0.138, 1.775, 2.166, 0.0),
           (0.130, 0.116, 1.780, 2.110, 0.0), (0.164, 0.088, 1.785, 2.040, 0.0), (0.190, 0.056, 1.790, 1.962, 0.0),
           (0.212, 0.014, 1.800, 1.885, 0.0)]
    wob = [b.rnd.uniform(-1, 1) for _ in range(40)]
    rows = []
    for i, (y, hw, zb, top, nod) in enumerate(sec):
        row = []
        for j, t in enumerate(np.linspace(-1, 1, 17)):
            u = (1 - abs(t)) ** 0.85
            x = math.copysign(hw * (1 - u ** 2.7) ** 0.55, t) if u < 1 else 0.0
            tuck = 0.93 + 0.07 * min(1, u / 0.35)
            crease = 0.007 * math.sin(j * 1.9 + i * 0.8) + 0.004 * wob[(i * 3 + j) % 40]
            # The middle of the brim dips to a point over the brow.
            beak = 0.026 * max(0, 1 - abs(t) * 3.2) * (i < 2)
            row.append(v3(x * tuck + crease, y - nod * u + 0.045 * (1 - u) * (y < 0) - beak,
                          zb + (top - zb) * u - beak * 0.9 + crease))
        rows.append(row)

    def hw(i, j):
        x, y, z = rows[i][j]
        k = max(0.0, min(1.0, (y - 0.06) / 0.09))
        k2 = max(0.0, min(1.0, (y - 0.15) / 0.05))
        low = max(0.0, min(1.0, (1.90 - z) / 0.12)) * 0.6 * (1 - k)
        out = {"hood_1": k - k2, "hood_2": k2, "neck": low}
        out["head"] = 1 - sum(out.values())
        return {n: v for n, v in out.items() if v > 0.01}
    b.shell(rows, hw, CLOTH, thick=0.016)

    # Cowl: the hood's skirt over collar and shoulders, torn to points front and back.
    n = 30
    rag = [b.rnd.uniform(0, 1) for _ in range(n)]
    rows = []
    for t in np.linspace(0, 1, 6):
        ring = []
        for k in range(n):
            a = 2 * math.pi * k / n
            s, c = math.sin(a), -math.cos(a)
            rx, ry = 0.112 + 0.190 * t ** 0.9, 0.112 + 0.115 * t ** 0.8
            drop = 0.115 + (0.02 if c < 0 else 0.10) * abs(c) ** 3 + (0.075 * rag[k] if k % 2 else 0.0)
            z = 1.862 - drop * t ** 1.25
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

    first = len(b.f)
    n = 12
    rows = []
    for i, t in enumerate((0.03, 0.34, 0.62, 0.84, 1.0)):
        th = math.radians(80) * t
        rows.append([point(th, base + 2 * math.pi * k / n,
                           1.0 + (0.07 if i == 4 else 0) + (0.055 * t if k % 3 == 0 else 0) + b.rnd.uniform(-0.018, 0.018))
                     for k in range(n)])
    b.shell(rows, bone, METAL, closed=True, thick=0.016)
    cap = (first, len(b.f))
    for lo, hi, r in ((66, 104, 0.985), (94, 132, 0.965)):
        rows = []
        for t in np.linspace(0, 1, 4):
            row = []
            for u in np.linspace(-1, 1, 11):
                phi = base + u * math.radians(118)
                chip = 9 * math.sin(u * 17 + lo) * (t > 0.9)
                row.append(point(math.radians(lo + (hi - lo) * t + chip), phi, r + 0.10 * t ** 2))
            rows.append(row)
        lower = lo > 90
        b.shell(rows, {f"upperarm.{side}": 0.45, bone: 0.55} if lower else bone, METAL, thick=0.012)
    spikes = [(16, 0.0, 0.250, 0.036), (42, 0.6, 0.190, 0.033), (42, -0.65, 0.170, 0.032)]
    if side == "L":
        spikes += [(62, 0.05, 0.140, 0.028)]
    for th, ph, ln, r in spikes:
        p = point(math.radians(th), base + ph, 0.98)
        d = unit(p - c)
        b.spike(p, d + v3(0.05 * s, 0.05, 0.55), ln, r, bone, METAL, bend=(-0.10 * s, 0.05, 0.28), sides=6)
    return cap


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
    sleeve(el, wr, ((0.14, 0.094), (0.24, 0.076), (0.45, 0.070), (0.72, 0.057), (0.93, 0.052), (1.0, 0.066)), fo, jag=0.05)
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
    rnd = b.rnd
    for i, a0 in enumerate(ROBE):
        cols, rows_n = 9, 9
        half = 29
        hem = [1.0 - (0.05 + 0.20 * rnd.random() if k % 2 else 0.05 * rnd.random()) for k in range(cols)]
        lift = 0.010 * (i % 2) + 0.004
        nb = {-1: (i - 1) % 8, 1: (i + 1) % 8}
        rows = []
        for r in range(rows_n):
            t = r / (rows_n - 1)
            row = []
            for k in range(cols):
                u = k / (cols - 1) * 2 - 1
                tt = t * hem[k]
                p = _robe_point(a0 + half * u * (1 - 0.10 * t), tt)
                out = unit(v3(p[0], p[1], 0))
                fold = 0.016 * math.sin(u * 7 + i) * t
                row.append(p + out * (lift + fold))
            rows.append(row)

        def w(r, k, i=i, hem=hem, nb=nb):
            t = r / 8 * hem[k] * 3
            u = k / 8 * 2 - 1
            side = 1 if u > 0 else -1
            j = nb[side]
            across = 0.42 * abs(u) ** 1.5
            if (i, j) in ((3, 4), (4, 3)):  # the front is slit, so the legs can stride through
                across = 0.0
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
            if r == 0:
                return {"hips": 1.0}
            return out
        b.shell(rows, w, CLOTH, thick=0.010)
    # Hip plates hang on the robe's top bones and swing with it.
    for i, a0 in ((2, -58), (5, 58), (1, -104), (6, 104)):
        rows = []
        for t in np.linspace(0, 1, 5):
            row = []
            for u in np.linspace(-1, 1, 7):
                p = _robe_point(a0 + 21 * u * (1 - 0.35 * t ** 2), 0.01 + (0.30 - 0.07 * abs(u)) * t)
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


# ------------------------------------------------------------------------------------- ember

def crack(b, bvh, start, direction, length, width, bone, rnd, branches=0, bend=0.5, step=0.022, raise_=0.004):
    """A glowing seam that wanders over the armour: a tapered strip lying just proud of it."""
    from mathutils import Matrix, Vector
    p, n, *_ = bvh.find_nearest(Vector(start))
    if n.dot(Vector(start) - p) < 0:
        n = -n
    d = Vector(direction).normalized()
    pts, nrm = [p], [n]
    for i in range(max(3, int(length / step))):
        d = (d - n * d.dot(n)).normalized()
        jag = rnd.uniform(0.4, 1.0) * bend * (1 if i % 2 else -1)
        e = (Matrix.Rotation(jag, 3, n) @ d).normalized()
        q, n2, *_ = bvh.find_nearest(p + e * step + n * 0.012)
        if q is None or (q - p).length < step * 0.3:
            break
        if n2.dot(n) < 0:
            n2 = -n2
        p, n = q, n2
        pts.append(p)
        nrm.append(n)
    m = len(pts)
    if m < 3:
        return
    top = []
    for i, (p, n) in enumerate(zip(pts, nrm)):
        t = i / (m - 1)
        dd = (pts[min(i + 1, m - 1)] - pts[max(i - 1, 0)]).normalized()
        side = n.cross(dd).normalized()
        w = width * (1.0 - 0.8 * t ** 1.5) * min(1.0, 0.45 + 4 * t) * (0.7 + 0.6 * rnd.random()) * 0.5
        c = p + n * raise_
        top.append([b.vert(c - side * w, bone), b.vert(c + n * 0.003, bone), b.vert(c + side * w, bone)])
    for r0, r1 in zip(top, top[1:]):
        b.face((r0[0], r1[0], r1[1], r0[1]), EMBER)
        b.face((r0[1], r1[1], r1[2], r0[2]), EMBER)
    for _ in range(branches):
        k = rnd.randint(max(1, m // 5), max(1, m * 4 // 5))
        t = (pts[min(k + 1, m - 1)] - pts[k - 1]).normalized()
        bd = Matrix.Rotation(rnd.choice((-1, 1)) * rnd.uniform(0.7, 1.15), 3, nrm[k]) @ t
        crack(b, bvh, pts[k] + nrm[k] * 0.01, bd, length * rnd.uniform(0.28, 0.45), width * 0.62, bone, rnd, 0, bend, step, raise_)


def embers(b, plate, caps):
    from mathutils import Vector
    from mathutils.bvhtree import BVHTree

    def tree(span):
        faces = b.f[span[0]:span[1]]
        return BVHTree.FromPolygons([Vector(v) for v in b.v], faces)
    rnd = random.Random(21)
    t = tree(plate)
    # Split like struck stone: one seam down from the collar, forking outwards as it falls.
    crack(b, t, (0.050, -0.30, 1.70), (-0.22, 0, -1), 0.45, 0.024, "chest", rnd, bend=0.42)
    for x, y0, dx, dz, ln, w, br in ((0.035, 1.665, 0.85, -0.75, 0.24, 0.016, 2), (0.015, 1.600, -0.95, -0.60, 0.24, 0.016, 2),
                                     (0.000, 1.535, 0.55, -0.90, 0.19, 0.014, 1), (-0.020, 1.470, -0.60, -0.90, 0.13, 0.012, 1),
                                     (-0.110, 1.690, -0.35, -1.0, 0.14, 0.012, 0)):
        crack(b, t, (x, -0.30, y0), (dx, 0, dz), ln, w, "chest", rnd, branches=br, bend=0.45)
    for side, span in caps.items():
        s = 1 if side == "L" else -1
        tr = tree(span)
        crack(b, tr, (0.33 * s, -0.24, 1.82), (0.10 * s, -0.3, -1), 0.26, 0.017, f"pauldron.{side}", rnd, branches=2, bend=0.42)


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
    base = len(b.v)
    ids = [[b.vert(p, "sword") for p in r] for r in rings]
    for i, (r0, r1) in enumerate(zip(ids, ids[1:])):
        for k in range(8):
            q = (k + 1) % 8
            hot = k in (0, 3, 4, 7) and i >= 3
            b.face((r0[k], r0[q], r1[q], r1[k]), EMBER if hot else METAL)
    tip = b.vert(X * R.BLADE_TIP, "sword")
    for k in range(8):
        b.face((ids[-1][k], ids[-1][(k + 1) % 8], tip), EMBER)
    b.face(ids[0][::-1], METAL)
    # Cut runes down the middle of both faces.
    for i, x in enumerate(np.linspace(0.30, 1.16, 9)):
        for sgn in (1, -1):
            for dx, dy in ((0.034, 0.024), (-0.034, 0.024)) if i % 3 else ((0.030, 0.0), (0.0, 0.026), (-0.030, 0.012)):
                d = unit(v3(dx, dy, 0) + v3(1e-6, 0, 0))
                n = v3(-d[1], d[0], 0) * 0.0042
                c, h = v3(x, 0, 0), v3(dx, dy, 0)
                q = [c - h - n, c + h - n, c + h + n, c - h + n]
                z = [sgn * (0.0125 * (1 - 0.28 * min(1, abs(p[1]) / 0.043)) + 0.0025) for p in q]
                f = [b.vert(p + Z * zz, "sword") for p, zz in zip(q, z)]
                b.face(f if sgn > 0 else f[::-1], EMBER)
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

LOOK = {"body": ((0.012, 0.010, 0.010), 0.85, 0.0), "metal": ((0.030, 0.027, 0.027), 0.42, 0.85),
        "cloth": ((0.020, 0.014, 0.013), 0.95, 0.0), "ember": ((1.0, 0.26, 0.04), 0.6, 0.0)}


def materials():
    import bpy
    out = []
    for name in MATS:
        m = bpy.data.materials.new(name)
        m.use_nodes = True
        col, rough, metal = LOOK[name]
        p = m.node_tree.nodes["Principled BSDF"]
        p.inputs["Base Color"].default_value = (*col, 1)
        p.inputs["Roughness"].default_value = rough
        p.inputs["Metallic"].default_value = metal
        if name == "ember":
            p.inputs["Emission Color"].default_value = (1.0, 0.20, 0.025, 1)
            p.inputs["Emission Strength"].default_value = 1.7
        m.diffuse_color = (*col, 1)
        out.append(m)
    return out


def to_mesh(name, b, mats, sharp=30):
    """One Blender mesh: outward faces, crisp plate edges, UVs in metres."""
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
    me.update()
    ob = bpy.data.objects.new(name, me)
    bpy.context.scene.collection.objects.link(ob)
    return ob


def build_lists():
    b = Build()
    plate = torso(b)
    head(b)
    caps = {}
    for side in "LR":
        caps[side] = pauldron(b, side)
        arm(b, side)
        leg(b, side)
    robe(b)
    cape(b)
    embers(b, plate, caps)
    s = Build()
    sword(s)
    return b, s
