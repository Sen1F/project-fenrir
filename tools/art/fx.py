"""Effect sprites: soft glow, ember, slash streak, vignette."""
import numpy as np

import artlib as A


def _grid(w, h):
    yy, xx = np.mgrid[0:h, 0:w]
    return (xx + 0.5), (yy + 0.5)


def glow_soft():
    x, y = _grid(256, 256)
    r = np.hypot(x - 128, y - 128) / 128
    a = np.clip(1 - r * r, 0, 1) ** 2.2
    return {"glow_soft": (a, None, None)}


def ember():
    x, y = _grid(64, 64)
    # slightly taller than wide, hot core and a soft skirt, zero at the border
    r = np.hypot((x - 32) / 32, (y - 32) / 36)
    core = np.exp(-(r / 0.16) ** 2)
    skirt = 0.55 * np.exp(-(r / 0.42) ** 2)
    a = np.maximum(core, skirt) * np.clip(1 - r * r, 0, 1) ** 1.5
    return {"ember": (a / a.max(), None, None)}


def slash():
    w, h = 512, 128
    x, y = _grid(w, h)
    x0, x1 = 14.0, 498.0
    t = np.clip((x - x0) / (x1 - x0), 0, 1)
    inside = (x > x0) & (x < x1)
    # gently arced centreline, lens-shaped width pointed at both ends
    yc = 70 - 16 * np.sin(np.pi * t) + 6 * (t - 0.5)
    half = 30 * np.sin(np.pi * t) ** 1.1 * (1 - 0.25 * t)
    d = np.abs(y - yc)
    body = np.where(inside, np.clip(1 - (d / np.maximum(half, 1e-3)) ** 2, 0, 1), 0) ** 0.8
    core = np.where(inside, np.clip(1 - d / np.maximum(half * 0.28, 1e-3), 0, 1), 0)
    along = 0.45 + 0.55 * np.sin(np.pi * t) ** 0.7
    a = np.maximum(body * along * 0.85, core * (0.6 + 0.4 * np.sin(np.pi * t)))
    halo = A.blur(a, 6) * 0.45
    a = np.clip(np.maximum(a, halo), 0, 1)
    # guarantee a clear border so the sprite never shows a hard edge
    edge = np.minimum.reduce([x / 8, (w - x) / 8, y / 8, (h - y) / 8])
    a *= np.clip(edge, 0, 1)
    return {"slash": (a, None, None)}


def vignette():
    x, y = _grid(1024, 1024)
    u = np.abs(x - 512) / 512
    v = np.abs(y - 512) / 512
    p = 3.2
    r = (u ** p + v ** p) ** (1 / p)
    a = A.smoothstep(0.5, 1.0, r) ** 1.15
    return {"vignette": (a, None, None)}
