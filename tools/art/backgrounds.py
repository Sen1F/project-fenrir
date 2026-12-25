"""Parallax forest layers (2048x1024). bg_far and bg_mid tile horizontally."""
import numpy as np

import artlib as A
from common import Layer

W, H = 2048, 1024
S = A.spline


def _ground(base, amps, seed, n=512):
    """Periodic ground profile: closed polygon from the ground line down past the bottom."""
    rng = np.random.RandomState(seed)
    x = np.linspace(-64, W + 64, n)
    y = np.full_like(x, float(base))
    for k, a in amps:
        y += a * np.sin(2 * np.pi * k * x / W + rng.uniform(0, 2 * np.pi))
    pts = np.stack([x, y], 1)
    return np.vstack([pts, [[W + 64, H + 10], [-64, H + 10]]]), (lambda xq: np.interp(xq % W, x, y))


def _wrap(polys):
    """Repeat polygons one tile left and right so the layer tiles seamlessly."""
    out = []
    for p in polys:
        for dx in (-W, 0, W):
            out.append(A.transform(p, dx=dx))
    return out


def _pine(rng, x, y, h, w, burnt=0.0):
    """Conifer: drooping tiers; burnt ones lose tiers and go ragged."""
    tiers = int(rng.uniform(9, 14))
    left, right = [], []
    for i in range(tiers):
        t0 = i / tiers
        yy = y - h * (0.12 + 0.88 * (1 - t0))
        half = w * (0.12 + 0.88 * t0 ** 0.9) * rng.uniform(0.65, 1.15)
        if burnt and rng.rand() < burnt:
            half *= rng.uniform(0.25, 0.5)
        droop = h * rng.uniform(0.03, 0.07)
        left += [(x - half * 0.35, yy), (x - half, yy + droop + rng.uniform(0, 4))]
        right += [(x + half, yy + droop + rng.uniform(0, 4)), (x + half * 0.35, yy)]
    tip = (x + rng.uniform(-2, 2), y - h)
    # outline: tip -> right side down -> trunk -> left side up
    poly = [tip]
    for i in range(tiers):
        yy = left[2 * i][1]
        poly += [(right[2 * i + 1][0], yy), (right[2 * i][0], right[2 * i][1])]
    tw = max(w * 0.08, 2)
    poly += [(x + tw, y - h * 0.1), (x + tw, y + 4), (x - tw, y + 4), (x - tw, y - h * 0.1)]
    for i in reversed(range(tiers)):
        poly += [(left[2 * i + 1][0], left[2 * i + 1][1]), (left[2 * i][0], left[2 * i][1])]
    return np.array(poly, float)


def _snag(rng, x, y, h, w, lean=0.0):
    """Dead burnt tree: tapering trunk with a few snapped limbs."""
    polys = []
    top = (x + lean * h, y - h)
    trunk = [(x, y + 6), (x + lean * h * 0.5 + rng.uniform(-w, w) * 0.3, y - h * 0.5), top]
    polys += A.stroke(trunk, w, max(w * 0.18, 1.2), n=8, cap=False)
    for _ in range(rng.randint(2, 6)):
        t = rng.uniform(0.3, 0.9)
        bx = x + lean * h * t; by = y - h * t
        side = rng.choice([-1, 1])
        ang = -np.pi / 2 + side * rng.uniform(0.6, 1.3)
        ln = h * rng.uniform(0.12, 0.3) * (1 - t * 0.5)
        pts = [(bx, by), (bx + np.cos(ang) * ln * 0.5, by + np.sin(ang) * ln * 0.5 + ln * 0.08),
               (bx + np.cos(ang) * ln, by + np.sin(ang) * ln)]
        polys += A.stroke(pts, w * 0.45 * (1 - t * 0.4), max(w * 0.12, 1), n=6, cap=False)
    return polys


def bg_far():
    L = Layer(W, H)
    ground, gy = _ground(800, [(1, 14), (3, 9), (7, 5)], seed=101)
    L.add(ground)
    rng = np.random.RandomState(102)
    x = 0.0
    trees = []
    while x < W:
        x += rng.uniform(14, 40)
        if x >= W:
            break
        y = gy(x) + 4
        if rng.rand() < 0.22:
            trees += _snag(rng, x, y, rng.uniform(70, 150), rng.uniform(4, 7), rng.uniform(-0.08, 0.08))
        else:
            h = rng.uniform(70, 170)
            trees.append(_pine(rng, x, y, h, h * rng.uniform(0.26, 0.34), burnt=0.25))
    L.add(_wrap(trees))
    return {"bg_far": (L.mask(), None, None)}


def bg_mid():
    L = Layer(W, H)
    ground, gy = _ground(880, [(1, 10), (2, 8), (5, 6)], seed=201)
    L.add(ground)
    rng = np.random.RandomState(202)
    x = 0.0
    trees = []
    while x < W:
        x += rng.choice([rng.uniform(60, 120), rng.uniform(160, 300)])
        if x >= W - 30:
            break
        y = gy(x) + 6
        r = rng.rand()
        if r < 0.55:
            trees += _snag(rng, x, y, rng.uniform(300, 620), rng.uniform(14, 26), rng.uniform(-0.07, 0.07))
        elif r < 0.85:
            h = rng.uniform(280, 520)
            trees.append(_pine(rng, x, y, h, h * rng.uniform(0.22, 0.3), burnt=0.2))
        else:  # broken stump
            trees += _snag(rng, x, y, rng.uniform(80, 160), rng.uniform(24, 34), rng.uniform(-0.05, 0.05))
    # charred undergrowth along the ground
    for i in range(70):
        gx = rng.uniform(0, W)
        trees.append(A.ellipse(gx, gy(gx) + 6, rng.uniform(18, 46), rng.uniform(8, 20), n=40))
    L.add(_wrap(trees))
    return {"bg_mid": (L.mask(), None, None)}


def bg_near():
    L = Layer(W, H)
    rng = np.random.RandomState(301)
    for side in (1, -1):
        X = lambda x, s=side: x if s > 0 else W - x
        # Two big trunks per side, one leaning in, plus a slimmer one behind.
        L.add(A.wobble(S([(X(-40), H + 20), (X(-40), -20), (X(150), -20), (X(176), 300), (X(190), 640),
                          (X(230), 900), (X(300), H + 20)]), 3, 4, 310 + side))
        L.add(A.stroke([(X(300), H + 20), (X(298), 700), (X(320), 360), (X(352), -20)], 1, n=10, cap=False,
                       profile=lambda t: 74 - 30 * t))
        # Limbs reaching inward, stopping well short of the centre opening.
        for y0, ln, ang, w in ((220, 190, -0.35, 40), (470, 160, -0.15, 30), (110, 190, 0.25, 34),
                               (640, 120, -0.5, 22)):
            sx = X(170 if y0 < 400 else 200)
            a = ang if side > 0 else np.pi - ang
            pts = [(sx, y0)]
            for k in range(1, 4):
                t = k / 3
                pts.append((sx + np.cos(a) * ln * t, y0 + np.sin(a) * ln * t + 30 * t * t))
            L.add(A.stroke(pts, w, 4, n=8, cap=False))
            ex, ey = pts[2]
            L.add(A.stroke([(ex, ey), (ex + np.cos(a - 0.7) * ln * 0.35, ey + np.sin(a - 0.7) * ln * 0.35)],
                           w * 0.35, 2, cap=False))
        # Foreground dead grass and fern clumps at the foot.
        for i in range(40):
            gx = X(rng.uniform(0, 380))
            h = rng.uniform(40, 150)
            lean = rng.uniform(-40, 40)
            L.add(A.stroke([(gx, H + 4), (gx + lean * 0.4, H - h * 0.5), (gx + lean, H - h)], 1, n=6, cap=False,
                           profile=lambda t: 10 * (1 - t) ** 0.9 + 0.4))
        L.add(A.ellipse(X(200), H + 10, 260, 70))
    m = L.mask()
    xs = np.arange(W)
    open_ = (xs >= int(W * 0.2)) & (xs < int(np.ceil(W * 0.8)))
    m[:, open_] = 0.0
    return {"bg_near": (m, None, None)}
