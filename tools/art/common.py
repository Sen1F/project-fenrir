"""Shared helpers for subject modules."""
import numpy as np

import artlib as A

N = 1024
GROUND = 964  # feet / base line: 60 px above the bottom edge


class Layer:
    """Accumulates polygons into a mask at canvas size."""

    def __init__(self, w=N, h=N):
        self.w, self.h = w, h
        self.polys = []

    def add(self, *polys):
        for p in polys:
            if isinstance(p, list):
                self.polys.extend(p)
            else:
                self.polys.append(p)
        return self

    def mask(self):
        return A.raster(self.polys, self.w, self.h)


def cut(mask, *holes):
    out = mask.copy()
    for h in holes:
        out *= 1 - h
    return out


def eye(cx, cy, w, h, tilt, sharp_inner=True):
    """Almond eye; tilt > 0 lowers the inner corner (angry) for a right-side eye."""
    pts = [(cx - w / 2, cy, "c"), (cx, cy - h / 2), (cx + w / 2, cy, "c"), (cx, cy + h / 2 * 0.7)]
    poly = A.spline(pts, n=20)
    return A.transform(poly, rot=tilt, ox=cx, oy=cy)


def crack(rng, start, angle, length, width, branches=2, depth=0, bend=0.5):
    """Branching tapered crack as a list of stroke polygons."""
    pts = [start]
    x, y = start
    a = angle
    n = 5
    for _ in range(n):
        a += rng.uniform(-bend, bend)
        x += np.cos(a) * length / n
        y += np.sin(a) * length / n
        pts.append((x, y))
    polys = A.stroke(pts, width, 0.6, n=8, cap=False)
    if depth < 2:
        for _ in range(branches):
            i = rng.randint(1, n)
            polys += crack(rng, pts[i], a + rng.choice([-1, 1]) * rng.uniform(0.5, 1.1),
                           length * rng.uniform(0.3, 0.55), width * 0.6, branches - 1, depth + 1, bend)
    return polys


def scale_pose(body, shade, glow, k, ax=512.0, ay=GROUND):
    """Scale a finished pose about (ax, ay) so that point (feet, centre line) stays put."""
    import artlib as A
    n = body.shape[0]
    out = []
    for img in (body, shade, glow):
        if img is None:
            out.append(None)
            continue
        size = int(round(n * k))
        big = A.resize(img, size, size)
        ox = int(round(ax * k - ax)); oy = int(round(ay * k - ay))
        out.append(big[oy:oy + n, ox:ox + n].copy())
    if out[1] is not None:
        out[1] = np.where(out[0] > 0.002, out[1], 1.0)
    return tuple(out)
