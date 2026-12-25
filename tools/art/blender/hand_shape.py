"""The shape of the caster's right hand as a distance field, and the bones inside it.

Game axes, metres, origin at the wrist: +y to the fingertips, +z out of the palm, so the back of the
hand faces the player when it is held up, and the thumb is at -x. The left hand is this one mirrored
by the game. `coarse` is what becomes the mesh; `fine` adds nails, wrinkles, tendons and veins, which
only the baked maps carry.
"""
import numpy as np


def _n(v):
    v = np.asarray(v, float)
    return v / np.linalg.norm(v)


# name, knuckle, direction, lengths of the three parts, radius at each joint and the tip
FINGERS = [
    ("index",  (-0.0285, 0.0900, -0.0035), (-0.105, 1.0, 0.030), (0.0455, 0.0275, 0.0215), (0.0106, 0.0089, 0.0078, 0.0064)),
    ("middle", (-0.0080, 0.0945, -0.0065), (-0.015, 1.0, 0.020), (0.0505, 0.0315, 0.0230), (0.0108, 0.0092, 0.0080, 0.0066)),
    ("ring",   ( 0.0125, 0.0895, -0.0045), ( 0.070, 1.0, 0.025), (0.0465, 0.0300, 0.0225), (0.0100, 0.0086, 0.0075, 0.0062)),
    ("pinky",  ( 0.0310, 0.0795,  0.0010), ( 0.175, 1.0, 0.035), (0.0365, 0.0215, 0.0195), (0.0090, 0.0075, 0.0066, 0.0055)),
]
THUMB = ("thumb", (-0.0190, 0.0210, 0.0095), (-0.66, 0.72, 0.22), (0.0480, 0.0345, 0.0270), (0.0140, 0.0112, 0.0098, 0.0072))
THUMB_BACK = (-0.62, -0.20, -0.76)      # the way its nail faces
FOREARM = 0.25
WRIST_BLEND = 0.026


class Finger:
    def __init__(self, spec, back=(0, 0, -1)):
        self.name, base, way, self.lengths, self.radii = spec
        self.way = _n(way)
        b = np.asarray(back, float)
        self.back = _n(b - self.way * np.dot(b, self.way))
        self.side = np.cross(self.way, self.back)
        self.joints = [np.asarray(base, float)]
        for length in self.lengths:
            self.joints.append(self.joints[-1] + self.way * length)


FINGER = [Finger(THUMB, THUMB_BACK)] + [Finger(f) for f in FINGERS]


def bones():
    """(name, parent, origin, along, back) in the order the game expects."""
    out = [("fore", -1, np.array([0.0, -FOREARM, 0.0]), np.array([0.0, 1, 0]), np.array([0.0, 0, -1])),
           ("hand", 0, np.zeros(3), np.array([0.0, 1, 0]), np.array([0.0, 0, -1]))]
    for f in FINGER:
        parent = 1
        for k in range(3):
            out.append((f"{f.name}{k + 1}", parent, f.joints[k], f.way, f.back))
            parent = len(out) - 1
    return out


# ------------------------------------------------------------------------------- distances

def smin(a, b, k):
    h = np.clip(0.5 + 0.5 * (b - a) / k, 0, 1)
    return b + (a - b) * h - k * h * (1 - h)


def smax(a, b, k):
    return -smin(-a, -b, k)


def cone(p, a, b, ra, rb):
    """A capsule whose radius runs from ra to rb."""
    a, b = np.asarray(a, float), np.asarray(b, float)
    ab = b - a
    t = np.clip(((p - a) @ ab) / (ab @ ab), 0, 1)
    return np.linalg.norm(p - a - t[:, None] * ab, axis=1) - (ra + (rb - ra) * t)


def blob(p, centre, radii, turn=None):
    q = p - np.asarray(centre, float)
    if turn is not None:
        q = q @ np.asarray(turn).T
    r = np.asarray(radii, float)
    k0 = np.linalg.norm(q / r, axis=1)
    k1 = np.linalg.norm(q / (r * r), axis=1)
    return k0 * (k0 - 1) / np.maximum(k1, 1e-9)


def _bump(x, width):
    return np.exp(-(x / width) ** 2)


def finger_field(p, f):
    j, r = f.joints, f.radii
    d = cone(p, j[0], j[1], r[0], r[1] * 0.93)
    d = smin(d, cone(p, j[1], j[2], r[1] * 0.96, r[2] * 0.95), 0.0035)
    tip = j[3] - f.way * r[3]
    d = smin(d, cone(p, j[2], tip, r[2] * 0.97, r[3] * 1.02), 0.0030)
    # Bone under the skin at the joints, flesh under the parts between them.
    for k, size in ((1, 0.62), (2, 0.52)):
        d = smin(d, blob(p, j[k] + f.back * r[k] * 0.42, (r[k] * 0.86, r[k] * 0.86, r[k] * size + 0.0012), None), 0.005)
    for k in range(3):
        mid = j[k] * 0.5 + (j[k + 1] if k < 2 else tip) * 0.5
        rk = (r[k] + r[k + 1]) * 0.5
        long = f.lengths[k] * (0.36 if k < 2 else 0.42)
        axes = np.stack([f.side, f.way, f.back])
        d = smin(d, blob(p, mid - f.back * rk * 0.42, (rk * 0.80, long, rk * 0.72), axes), 0.004)
    return d


def palm_field(p):
    d = cone(p, (-0.0115, 0.004, 0.002), (-0.0270, 0.086, 0.0015), 0.0150, 0.0112)
    d = smin(d, cone(p, (-0.0035, 0.004, 0.001), (-0.0080, 0.0905, -0.0008), 0.0155, 0.0118), 0.010)
    d = smin(d, cone(p, (0.0050, 0.004, 0.001), (0.0122, 0.0850, 0.0010), 0.0150, 0.0112), 0.010)
    d = smin(d, cone(p, (0.0120, 0.004, 0.002), (0.0290, 0.0745, 0.0050), 0.0145, 0.0105), 0.010)
    # The two cushions at the heel of the hand, and the hollow between them.
    axes = np.stack([_n((0.86, 0.50, 0)), _n((-0.50, 0.86, 0)), (0, 0, 1)])
    d = smin(d, blob(p, (-0.0215, 0.036, 0.0115), (0.0150, 0.0300, 0.0140), axes), 0.012)
    d = smin(d, blob(p, (0.0225, 0.034, 0.0100), (0.0120, 0.0320, 0.0125)), 0.012)
    d = smax(d, -blob(p, (0.0010, 0.052, 0.0310), (0.0190, 0.0270, 0.0180)), 0.010)
    # The web between thumb and index.
    d = smin(d, cone(p, (-0.022, 0.045, 0.006), (-0.034, 0.062, 0.006), 0.0100, 0.0065), 0.014)
    # Wrist and forearm: wider than deep.
    for x, ra, rb in ((-0.0105, 0.0162, 0.0225), (0.0105, 0.0160, 0.0225)):
        d = smin(d, cone(p, (x, 0.004, 0.0005), (x * 1.35, -0.130, 0.004), ra, rb), 0.012)
    d = smin(d, blob(p, (0.0215, -0.0165, -0.0085), (0.0068, 0.0095, 0.0070)), 0.010)
    return d


def parts(p):
    return palm_field(p), [finger_field(p, f) for f in FINGER]


def coarse(p):
    palm, fingers = parts(p)
    d = palm
    joined = [smin(f, palm, 0.0135 if i else 0.016) for i, f in enumerate(fingers)]
    d = joined[0]
    for other in joined[1:]:
        d = smin(d, other, 0.0022)
    # Knuckles stand up from the back of the hand.
    for f in FINGER[1:]:
        d = smin(d, blob(p, f.joints[0] + f.back * 0.0050 + f.way * -0.001, (0.0066, 0.0088, 0.0062)), 0.0085)
    return d


# ------------------------------------------------------------------------------- fine detail

def _hash(n):
    s = np.sin(n * 127.1 + 311.7) * 43758.5453
    return s - np.floor(s)


def noise(p):
    i = np.floor(p)
    f = p - i
    f = f * f * (3 - 2 * f)
    out = 0
    for dx in (0, 1):
        for dy in (0, 1):
            for dz in (0, 1):
                n = (i[:, 0] + dx) + (i[:, 1] + dy) * 57.0 + (i[:, 2] + dz) * 113.0
                w = (f[:, 0] if dx else 1 - f[:, 0]) * (f[:, 1] if dy else 1 - f[:, 1]) * (f[:, 2] if dz else 1 - f[:, 2])
                out = out + _hash(n) * w
    return out


def voronoi_edge(p, seed=0.0):
    """Distance from the nearest border between scattered cells, in cells."""
    i = np.floor(p)
    near = np.full(len(p), 9.0)
    second = np.full(len(p), 9.0)
    for dx in (-1, 0, 1):
        for dy in (-1, 0, 1):
            for dz in (-1, 0, 1):
                c = i + (dx, dy, dz)
                n = c[:, 0] + c[:, 1] * 57.0 + c[:, 2] * 113.0 + seed
                q = c + np.stack([_hash(n), _hash(n + 19.19), _hash(n + 47.7)], 1) * 0.9
                d = np.linalg.norm(q - p, axis=1)
                closer = d < near
                second = np.where(closer, near, np.minimum(second, d))
                near = np.where(closer, d, near)
    return second - near


def nails(p):
    """How much a point lies on a nail, and in the groove round it."""
    on, groove = np.zeros(len(p)), np.zeros(len(p))
    for f in FINGER:
        r = f.radii[3]
        long = f.lengths[2] * 0.27
        centre = f.joints[3] - f.way * (long * 0.92 + r * 0.16)
        q = p - centre
        x, y, z = q @ f.side, q @ f.way, q @ f.back
        wide = r * (0.74 if f.name != "thumb" else 0.82)
        # Square at the root, pointed a little at the end.
        s = np.sqrt((x / wide) ** 2 + (np.abs(y) / long) ** 3.0 * (1 + 0.25 * np.sign(y))) - 1.0
        facing = np.clip(z / r * 2.5, 0, 1)
        on = np.maximum(on, np.clip(-s * 9, 0, 1) * facing)
        groove = np.maximum(groove, _bump(s, 0.10) * facing * (y < long * 0.62))
    return on, groove


TENDON_FROM = (0.0005, 0.004, -0.0125)


def relief(p):
    """Everything too small for the mesh: metres the skin stands out (+) or sinks in (-)."""
    out = np.zeros(len(p))
    for f in FINGER:
        q = p - f.joints[0]
        along, x, z = q @ f.way, q @ f.side, q @ f.back
        total = sum(f.lengths)
        own = _bump(x, f.radii[0] * 1.5) * (along > -0.012) * (along < total)
        for k, spot in ((1, f.lengths[0]), (2, f.lengths[0] + f.lengths[1])):
            a = along - spot
            size = 1.0 if k == 1 else 0.7
            on_back = np.clip(z / f.radii[k] * 1.4 + 0.1, 0, 1)
            wave = np.sin(a * 2100 + 1.6 * np.sin(x * 420 + k) + 2.0 * noise(p * 260))
            out -= own * on_back * _bump(a, 0.0052 * size) * (0.5 + 0.5 * wave) * 0.00052 * size
            under = np.clip(-z / f.radii[k] * 1.4, 0, 1)
            for off in (-0.0011, 0.0013):
                out -= own * under * _bump(a - off + 0.0006 * np.sin(x * 300), 0.00055) * 0.0009
        a = along
        out -= own * np.clip(-z / f.radii[0] * 1.4, 0, 1) * _bump(a - 0.021, 0.0007) * 0.0009 * (f.name != "thumb")
    for f in FINGER[1:]:
        # A tendon from the wrist to each knuckle.
        a, b = np.asarray(TENDON_FROM), f.joints[0] + f.back * 0.0078
        ab = b - a
        t = np.clip(((p - a) @ ab) / (ab @ ab), 0, 1)
        gap = np.linalg.norm((p - a - t[:, None] * ab)[:, :2], axis=1)
        on_back = np.clip(-p[:, 2] / 0.008, 0, 1)
        out += _bump(gap, 0.0021) * on_back * np.sin(np.clip(t * 1.08, 0, 1) * np.pi) ** 0.6 * 0.00115
    # Veins wander over the back of the hand and up the wrist.
    q = p.copy()
    q[:, 0] += (noise(p * 60 + 3) - 0.5) * 0.016
    on_back = np.clip(-p[:, 2] / 0.008, 0, 1) * (p[:, 1] < 0.082) * (p[:, 1] > -0.09)
    edge = voronoi_edge(np.stack([q[:, 0] * 46, q[:, 1] * 21, np.zeros(len(p))], 1), 5.0)
    out += _bump(edge, 0.10) * on_back * 0.00050
    # Creases of the palm.
    palm = np.clip(p[:, 2] / 0.010, 0, 1)
    for (cx, cy, radius) in ((-0.052, 0.022, 0.047), (0.004, 0.150, 0.083), (0.030, 0.160, 0.082)):
        gap = np.hypot(p[:, 0] - cx, p[:, 1] - cy) - radius
        out -= palm * _bump(gap, 0.0009) * 0.0009 * (p[:, 1] < 0.088) * (p[:, 1] > 0.004)
    on, groove = nails(p)
    skin = 1 - on
    out += skin * (noise(p * 900) - 0.5) * 0.00016 + skin * (noise(p * 330 + 9) - 0.5) * 0.00034
    out += on * 0.00030 - groove * 0.00050
    return out


def cracks(p):
    """Where the element shows through: 1 in the middle of a crack. Densest at the fingertips."""
    warp = np.stack([noise(p * 150 + 2), noise(p * 150 + 31), noise(p * 150 + 77)], 1) - 0.5
    wide = voronoi_edge(p * 62 + warp * 0.75, 3.0)
    narrow = voronoi_edge(p * 135 + warp * 0.9, 11.0)
    tip = np.zeros(len(p))
    for f in FINGER:
        along = ((p - f.joints[0]) @ f.way) / sum(f.lengths)
        near = np.linalg.norm((p - f.joints[0]) - ((p - f.joints[0]) @ f.way)[:, None] * f.way, axis=1) < f.radii[0] * 1.25
        tip = np.maximum(tip, np.clip(along, 0, 1) * near)
    hollow = np.exp(-(((p[:, 0]) / 0.024) ** 2 + ((p[:, 1] - 0.052) / 0.030) ** 2)) * (p[:, 2] > 0.004)
    reach = np.clip(0.07 + 1.0 * tip ** 1.3 + 0.85 * hollow, 0, 1) * np.clip((p[:, 1] + 0.075) / 0.08, 0, 1)
    line = np.clip(1 - wide / 0.085, 0, 1) ** 1.4
    thin = np.clip(1 - narrow / 0.10, 0, 1) ** 1.4 * np.clip(tip * 2.0 - 0.75 + hollow * 0.6, 0, 1)
    # It breaks off here and there, or it would be a net.
    gaps = np.clip(noise(p * 95 + 50) * 2.6 - 0.75, 0, 1)
    return np.clip(np.maximum(line, thin * 0.8) * reach * gaps, 0, 1) * (1 - nails(p)[0]), tip


def gradient(field, p, e):
    out = np.zeros_like(p)
    for axis in range(3):
        step = np.zeros(3)
        step[axis] = e
        out[:, axis] = field(p + step) - field(p - step)
    return out / np.maximum(np.linalg.norm(out, axis=1, keepdims=True), 1e-12)
