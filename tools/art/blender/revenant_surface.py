"""The Ash Revenant's worn plate, drawn with numbers: one tile, one metre square, that repeats.

Two images. ash_revenant_plate.png holds, in linear channels, r how bright and bare the metal is,
g how far the nearest crack is (0 in it, 1 well away), b and a the slope of the relief (0.5 is flat):
the order in which the game's own surface is packed. ash_revenant_rust.png holds the
colour. The cracks only burn where the model's vertex colour lets them.
"""
import math
import struct
import zlib

import numpy as np

SIZE = 1024
PLATE, RUST = "ash_revenant_plate.png", "ash_revenant_rust.png"


def png(path, px):
    """Writes rows of 0..1 values as an 8-bit PNG, first row at the top."""
    a = (np.clip(px, 0, 1) * 255 + 0.5).astype(np.uint8)
    h, w, n = a.shape
    raw = np.concatenate([np.zeros((h, 1), np.uint8), a.reshape(h, w * n)], 1).tobytes()

    def chunk(tag, data):
        return struct.pack(">I", len(data)) + tag + data + struct.pack(">I", zlib.crc32(tag + data))
    with open(path, "wb") as f:
        f.write(b"\x89PNG\r\n\x1a\n" + chunk(b"IHDR", struct.pack(">IIBBBBB", w, h, 8, {3: 2, 4: 6}[n], 0, 0, 0))
                + chunk(b"IDAT", zlib.compress(raw, 9)) + chunk(b"IEND", b""))


def noise(rnd, cells, size=SIZE):
    """Smooth noise in -1..1 that repeats at the edges."""
    g = rnd.uniform(-1, 1, (cells, cells))
    t = np.arange(size) * cells / size
    i = t.astype(int)
    f = t - i
    f = f * f * (3 - 2 * f)
    j = (i + 1) % cells
    a = g[np.ix_(i, i)] * (1 - f) + g[np.ix_(i, j)] * f
    b = g[np.ix_(j, i)] * (1 - f) + g[np.ix_(j, j)] * f
    return a * (1 - f)[:, None] + b * f[:, None]


def layers(rnd, cells, n):
    out, amp = 0, 0.5
    for _ in range(n):
        out = out + noise(rnd, cells) * amp
        cells, amp = cells * 2, amp / 2
    return out


def stroke(px, x0, y0, ang, length, width, depth):
    """Darkens or lightens a hair-thin line, wrapping round the tile."""
    n = int(length * 1.5)
    t = np.linspace(0, 1, n)
    k = depth * np.sin(np.pi * t) ** 0.5
    for w in np.arange(-width, width + 0.5, 0.7):
        x = np.round(x0 + np.cos(ang) * length * t - np.sin(ang) * w).astype(int) % SIZE
        y = np.round(y0 + np.sin(ang) * length * t + np.cos(ang) * w).astype(int) % SIZE
        px[y, x] += k * (1 - abs(w) / (width + 0.8))


def seams(rnd, cells, warp, keep):
    """Distance to the borders between scattered cells, in pixels, and how alight each border is."""
    pts = (np.stack(np.meshgrid(np.arange(cells), np.arange(cells)), -1) + rnd.uniform(0.05, 0.95, (cells, cells, 2))) / cells
    hot = rnd.uniform(0, 1, (cells, cells))
    v, u = np.mgrid[0:SIZE, 0:SIZE] / SIZE
    u, v = (u + warp[0]) % 1, (v + warp[1]) % 1
    ci, cj = (v * cells).astype(int), (u * cells).astype(int)
    best = np.full((3, SIZE, SIZE), 9.0)  # distance to the nearest and second nearest, heat of the pair
    near = np.zeros((2, SIZE, SIZE))
    for di in range(-2, 3):
        for dj in range(-2, 3):
            i, j = (ci + di) % cells, (cj + dj) % cells
            dx = pts[i, j, 0] - u
            dy = pts[i, j, 1] - v
            d = np.hypot(dx - np.round(dx), dy - np.round(dy))
            h = hot[i, j]
            first = d < best[0]
            second = ~first & (d < best[1])
            best[1] = np.where(first, best[0], np.where(second, d, best[1]))
            near[1] = np.where(first, near[0], np.where(second, h, near[1]))
            best[0] = np.where(first, d, best[0])
            near[0] = np.where(first, h, near[0])
    lit = np.clip((near[0] + near[1] - 2 * (1 - keep)) / 0.35, 0, 1)
    return (best[1] - best[0]) / 2 * SIZE, lit


def soften(a, n=1):
    for _ in range(n):
        a = (np.roll(a, 1, 0) + 2 * a + np.roll(a, -1, 0)) / 4
        a = (np.roll(a, 1, 1) + 2 * a + np.roll(a, -1, 1)) / 4
    return a


def draw():
    rnd = np.random.default_rng(12)
    broad, fine = layers(rnd, 4, 5), layers(rnd, 24, 5)
    dents = np.abs(layers(rnd, 9, 3))
    warp = [0.055 * layers(rnd, 6, 2) + 0.016 * layers(rnd, 32, 4) for _ in range(2)]  # torn, not cut
    far, lit = seams(rnd, 9, warp, 0.60)
    far2, lit2 = seams(rnd, 21, [1.3 * w for w in warp], 0.40)
    wide = 2.2 + 3.4 * layers(rnd, 14, 4)
    away = np.clip(far / np.maximum(0.9, wide) * 0.066, 0, 1)
    fork = np.clip(1.3 - far2 / 1.5, 0, 1) * lit2 * np.clip(1.6 - far / 46, 0, 1)
    near = np.maximum((1 - away) * np.minimum(1, lit * 1.4), 0.93 * fork)

    height = 0.55 * broad + 0.35 * fine - 1.1 * dents
    marks = np.zeros((SIZE, SIZE))
    for _ in range(520):  # scratches: most run the way a blade slides off a plate
        ang = rnd.normal(0.5, 0.35) if rnd.random() < 0.7 else rnd.uniform(0, math.pi)
        stroke(marks, *rnd.uniform(0, SIZE, 2), ang, rnd.uniform(18, 150) * rnd.uniform(0.4, 1), rnd.uniform(0.2, 1.3), rnd.uniform(0.2, 0.9))
    marks = np.clip(marks, 0, 1.2)
    rust = np.clip((broad * 1.5 + fine * 0.9 + 0.12) * 1.9, 0, 1) * np.clip(1.2 - marks, 0, 1)
    pits = np.clip((layers(rnd, 64, 3) - 0.18) * 4, 0, 1) * rust
    height = height * 5 - marks * 1.6 - pits * 2.4 + rust * 0.8 - np.clip(1.9 - far / 5, 0, 1.9) * lit * 3.2 - fork * 2.5
    height = soften(height, 1)
    sx = (np.roll(height, -1, 1) - np.roll(height, 1, 1)) / 2
    sy = (np.roll(height, 1, 0) - np.roll(height, -1, 0)) / 2

    bare = 0.50 + 0.22 * broad + 0.16 * fine + 0.42 * marks - 0.30 * rust - 0.35 * pits
    beside = np.maximum(np.clip(1.5 - far / 9, 0, 1) * np.clip(lit * 2, 0, 1), 0.8 * np.clip(1.5 - far2 / 4, 0, 1) * lit2)
    bare = bare + (np.maximum(bare, 0.60 + 0.12 * fine) - bare) * beside  # hollows go out: keep the cracks out of them
    plate = np.stack([np.clip(bare, 0.04, 1), 1 - near, 0.5 - 0.42 * np.tanh(sx * 0.8), 0.5 - 0.42 * np.tanh(sy * 0.8)], -1)
    iron = np.array((0.36, 0.35, 0.36)) * (0.75 + 0.35 * broad + 0.2 * fine)[..., None] + np.array((0.34, 0.33, 0.31)) * np.clip(marks, 0, 1)[..., None]
    ochre = np.array((0.34, 0.155, 0.075)) * (0.85 + 0.6 * fine - 0.4 * pits)[..., None]
    colour = iron * (1 - rust * 0.72)[..., None] + ochre * (rust * 0.72)[..., None]
    char = np.clip(1.3 - far / 16, 0, 1) * lit
    return plate, colour * (1 - 0.7 * char)[..., None]


def write(folder):
    import os
    plate, colour = draw()
    png(os.path.join(folder, PLATE), plate)
    small = colour.reshape(SIZE // 2, 2, SIZE // 2, 2, 3).mean((1, 3))
    png(os.path.join(folder, RUST), small)
    return os.path.join(folder, PLATE), os.path.join(folder, RUST)
