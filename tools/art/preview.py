"""Composite masks the way the game will tint them, for visual checks."""
import numpy as np

import artlib as A

BODY = np.array([0x0d, 0x0a, 0x0c]) / 255.0
GLOW = np.array([0xff, 0x6a, 0x1a]) / 255.0
TOP = np.array([0x3a, 0x12, 0x08]) / 255.0
BOT = np.array([0xe0, 0x66, 0x1a]) / 255.0


def gradient(w, h):
    t = np.linspace(0, 1, h)[:, None, None]
    g = TOP * (1 - t) + BOT * t
    return np.broadcast_to(g, (h, w, 3)).copy()


def over(dst, rgba, tint, additive=False):
    a = rgba[..., 3:4]
    col = rgba[..., :3] * tint
    if additive:
        return np.clip(dst + col * a, 0, 1)
    return dst * (1 - a) + col * a


def creature(body, glow):
    h, w = body.shape[:2]
    img = gradient(w, h)
    img = over(img, body, BODY)
    if glow is not None:
        img = over(img, glow, GLOW)
        img = over(img, glow, GLOW * 0.35, additive=True)
    return img


def scene(layers, tints):
    h, w = layers[0].shape[:2]
    img = gradient(w, h)
    for l, t in zip(layers, tints):
        img = over(img, l, t)
    return img


def save(path, rgb):
    h, w = rgb.shape[:2]
    out = np.ones((h, w, 4))
    out[..., :3] = rgb
    A.write_png(path, out)


def check_sheet(path, rgb):
    """Full composite with a true-size 128 px thumbnail and a 2x enlargement of it."""
    h, w = rgb.shape[:2]
    f = w // 128
    th = A.downsample(rgb, f)
    big = np.repeat(np.repeat(th, 2, 0), 2, 1)
    sheet = np.full((h, w + 300, 3), 0.15)
    sheet[:, :w] = rgb
    sheet[10:10 + th.shape[0], w + 20:w + 20 + th.shape[1]] = th
    sheet[200:200 + big.shape[0], w + 20:w + 20 + big.shape[1]] = big
    save(path, sheet)
