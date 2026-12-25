#!/usr/bin/env python3
"""App icon and launch image, composed from the masks already in Resources/Art.

    python3 tools/art/branding.py

Needs only python3 + numpy. Output: src/ProjectFenrir/Assets/_Project/Branding/
Run it again after the wolf's art changes.
"""
import os
import sys

import numpy as np

HERE = os.path.dirname(os.path.abspath(__file__))
sys.path.insert(0, HERE)
sys.dont_write_bytecode = True

import artlib as A  # noqa: E402

PROJECT = os.path.join(HERE, "..", "..", "src", "ProjectFenrir", "Assets", "_Project")
ART = os.path.join(PROJECT, "Resources", "Art")
OUT = os.path.join(PROJECT, "Branding")

# Ui.Ink and Ui.Ember, the game's own background and accent.
INK = np.array([0.030, 0.025, 0.030])
EMBER = np.array([1.000, 0.450, 0.120])
HOT = np.array([1.000, 0.800, 0.400])

ICON = 1024
LAUNCH_W, LAUNCH_H = 1600, 900


def alpha(name):
    return A.read_png(os.path.join(ART, name + ".png"))[..., 3].astype(float)


def radial(w, h, cx, cy, rx, ry):
    y, x = np.mgrid[0:h, 0:w]
    d = np.sqrt(((x - cx) / rx) ** 2 + ((y - cy) / ry) ** 2)
    return 1 - A.smoothstep(0.0, 1.0, d)


def place(mask, size, w, h, cx, cy):
    """The mask scaled to size x size and centred on (cx, cy) of a w x h canvas, cropped to it."""
    small = A.resize(mask, size, size)
    out = np.zeros((h, w))
    left, top = int(cx - size / 2), int(cy - size / 2)
    x0, y0 = max(0, left), max(0, top)
    x1, y1 = min(w, left + size), min(h, top + size)
    out[y0:y1, x0:x1] = small[y0 - top:y1 - top, x0 - left:x1 - left]
    return out


def compose(w, h, size, cx, cy, backlight, reach):
    light = radial(w, h, cx, cy - size * 0.10, size * reach, size * reach)[..., None]
    rgb = INK + (EMBER * backlight - INK) * light ** 1.6
    body = place(alpha("ash_wolf_body"), size, w, h, cx, cy)[..., None]
    glow = place(alpha("ash_wolf_glow"), size, w, h, cx, cy)[..., None]
    rgb = rgb * (1 - body) + INK * body
    rgb = rgb + EMBER * glow + (HOT - EMBER) * glow ** 3
    return np.clip(rgb, 0, 1)


def save(name, rgb):
    # Opaque: the App Store rejects an icon with transparency.
    A.write_png(os.path.join(OUT, name), np.dstack([rgb, np.ones(rgb.shape[:2])]))
    print("wrote", name)


def main():
    os.makedirs(OUT, exist_ok=True)
    save("icon.png", compose(ICON, ICON, 1650, 512, 470, 0.90, 0.52))
    # Fades to Ink at every edge, so it sits seamlessly on the launch screen's Ink background.
    save("launch.png", compose(LAUNCH_W, LAUNCH_H, 620, LAUNCH_W / 2, LAUNCH_H / 2, 0.45, 0.70))


if __name__ == "__main__":
    main()
