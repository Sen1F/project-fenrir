#!/usr/bin/env python3
"""Regenerate every Fenrir slice PNG from source, plus the preview sheets.

    python3 tools/art/build.py              # everything
    python3 tools/art/build.py ash_wolf     # one subject (still writes its preview)

Needs only python3 + numpy. Output: src/ProjectFenrir/Assets/_Project/Resources/Art/
"""
import os
import sys
import time

import numpy as np

HERE = os.path.dirname(os.path.abspath(__file__))
sys.path.insert(0, HERE)
sys.dont_write_bytecode = True

import artlib as A  # noqa: E402
import preview as P  # noqa: E402
import creatures  # noqa: E402
import props  # noqa: E402
import backgrounds  # noqa: E402
import fx  # noqa: E402

ROOT = os.path.abspath(os.path.join(HERE, "..", ".."))
OUT = os.path.join(ROOT, "src", "ProjectFenrir", "Assets", "_Project", "Resources", "Art")
PREV = os.path.join(HERE, "preview")
CHECK = os.path.join(PREV, "check")

SUBJECTS = {
    "ash_wolf": creatures.ash_wolf,
    "ember_stag": creatures.ember_stag,
    "ash_revenant": creatures.ash_revenant,
    "emberlord": creatures.emberlord,
    "flame_sprite": creatures.flame_sprite,
    "inferno_wisp": creatures.inferno_wisp,
    "shrine": props.shrine,
    "waystone": props.waystone,
    "lore_tree": props.lore_tree,
    "lore_camp": props.lore_camp,
    "lore_doctrine": props.lore_doctrine,
    "bg_far": backgrounds.bg_far,
    "bg_mid": backgrounds.bg_mid,
    "bg_near": backgrounds.bg_near,
    "glow_soft": fx.glow_soft,
    "ember": fx.ember,
    "slash": fx.slash,
    "vignette": fx.vignette,
}


def rgba(alpha, shade=None):
    h, w = alpha.shape
    out = np.ones((h, w, 4))
    if shade is not None:
        out[..., :3] = np.clip(shade, 0, 1)[..., None]
    out[..., 3] = np.clip(alpha, 0, 1)
    return out


def emit(name, body, shade, glow):
    files = {}
    if glow is None:
        files[name] = rgba(body, shade)
    else:
        files[name + "_body"] = rgba(body, shade)
        files[name + "_glow"] = rgba(glow)
    for fn, img in files.items():
        A.write_png(os.path.join(OUT, fn + ".png"), img)
    return files


CREATURES = ["ash_wolf", "flame_sprite", "ember_stag", "ash_revenant", "inferno_wisp", "emberlord"]
PROPS = ["shrine", "waystone", "lore_tree", "lore_camp", "lore_doctrine"]
SIZES = {"bg_far": (2048, 1024), "bg_mid": (2048, 1024), "bg_near": (2048, 1024),
         "glow_soft": (256, 256), "ember": (64, 64), "slash": (512, 128), "vignette": (1024, 1024)}
FAR, MID, NEAR = np.array([0x6e, 0x2a, 0x12]) / 255, np.array([0x30, 0x12, 0x0b]) / 255, P.BODY


def load(name):
    return A.read_png(os.path.join(OUT, name + ".png"))


def validate():
    """Sizes, alpha, tiling seams and the bg_near opening; returns a list of problems."""
    problems = []
    names = []
    for k in CREATURES + PROPS:
        names += [k + "_body", k + "_glow"] if k not in ("lore_tree", "lore_camp", "lore_doctrine") else [k]
    names += list(SIZES)
    for n in names:
        img = load(n)
        h, w = img.shape[:2]
        want = SIZES.get(n, (1024, 1024))
        if (w, h) != want:
            problems.append(f"{n}: size {w}x{h}, want {want}")
        a = img[..., 3]
        if a.max() < 0.99 or a.min() > 0:
            problems.append(f"{n}: alpha range {a.min():.2f}..{a.max():.2f}")
        if n not in ("bg_far", "bg_mid", "bg_near", "vignette") and (a[0].max() > 0.004 or a[:, 0].max() > 0.004
                                                                       or a[:, -1].max() > 0.004):
            problems.append(f"{n}: touches the top/left/right edge")
        if img[..., :3].min() < 0xb0 / 255 - 1e-6:
            problems.append(f"{n}: grey darker than #b0b0b0")
    for n in ("bg_far", "bg_mid"):
        a = load(n)[..., 3]
        seam = np.abs(a[:, 0] - a[:, -1]).mean()
        inner = np.abs(np.diff(a, axis=1)).mean(axis=0).max()
        if seam > inner + 1e-6:
            problems.append(f"{n}: tiling seam {seam:.4f} > max inner step {inner:.4f}")
    a = load("bg_near")[..., 3]
    if a[:, int(2048 * 0.2):int(np.ceil(2048 * 0.8))].max() > 0:
        problems.append("bg_near: centre 60% not fully transparent")
    return problems


def previews():
    os.makedirs(PREV, exist_ok=True)
    # Contact sheet: every creature composite, 512 px each, with its 128 px read underneath.
    tiles = []
    for k in CREATURES + PROPS:
        if k in ("lore_tree", "lore_camp", "lore_doctrine"):
            rgb = P.creature(load(k), None)
        else:
            rgb = P.creature(load(k + "_body"), load(k + "_glow"))
        half = A.downsample(rgb, 2)
        small = A.downsample(rgb, 8)
        cell = np.full((512 + 148, 512, 3), 0.12)
        cell[:512] = half
        cell[522:650, 192:320] = small
        tiles.append(cell)
    cols = 4
    rows = (len(tiles) + cols - 1) // cols
    sheet = np.full((rows * 670, cols * 522, 3), 0.08)
    for i, t in enumerate(tiles):
        r, c = divmod(i, cols)
        sheet[r * 670:r * 670 + 660, c * 522:c * 522 + 512] = t
    P.save(os.path.join(PREV, "contact_sheet.png"), sheet)

    far, mid, near = load("bg_far"), load("bg_mid"), load("bg_near")
    # Background stack, shown twice side by side to prove the far/mid tiling.
    stack = P.scene([far, mid], [FAR, MID])
    P.save(os.path.join(PREV, "bg_tiling.png"), A.downsample(np.concatenate([stack, stack], 1), 2))

    # Scene mock at the 2048x1024 layer size: gradient, layers, wolf centred, vignette.
    img = P.gradient(2048, 1024)
    img = P.over(img, far, FAR)
    img = P.over(img, mid, MID)
    body = np.zeros((1024, 2048, 4)); glow = np.zeros((1024, 2048, 4))
    body[:, 512:1536] = load("ash_wolf_body"); glow[:, 512:1536] = load("ash_wolf_glow")
    img = P.over(img, body, P.BODY)
    img = P.over(img, glow, P.GLOW)
    img = P.over(img, glow, P.GLOW * 0.35, additive=True)
    img = P.over(img, near, NEAR)
    vig = load("vignette")
    vig2 = np.repeat(vig, 2, axis=1)
    img = P.over(img, vig2, np.array([0.02, 0.01, 0.01]))
    P.save(os.path.join(PREV, "scene_mock.png"), img)

    # Effects on a dark ground.
    fxs = np.full((300, 1320, 3), 0.06)
    def put(img4, x, y, tint):
        h, w = img4.shape[:2]
        fxs[y:y + h, x:x + w] = P.over(fxs[y:y + h, x:x + w], img4, tint, additive=True)
    put(load("glow_soft"), 20, 20, P.GLOW)
    put(load("ember"), 300, 40, P.GLOW)
    e4 = load("ember"); e4 = np.repeat(np.repeat(e4, 3, 0), 3, 1)
    put(e4, 280, 96, P.GLOW)
    put(load("slash"), 520, 60, np.array([1.0, 0.85, 0.6]))
    v = A.downsample(load("vignette"), 4)
    patch = P.over(np.full((256, 256, 3), 0.7), v, np.array([0, 0, 0]))
    fxs[20:276, 1050:1306] = patch
    P.save(os.path.join(PREV, "fx_sheet.png"), fxs)


def main(argv):
    os.makedirs(OUT, exist_ok=True)
    os.makedirs(CHECK, exist_ok=True)
    names = argv or list(SUBJECTS)
    for key in names:
        t = time.time()
        results = SUBJECTS[key]()
        for name, (body, shade, glow) in results.items():
            files = emit(name, body, shade, glow)
            if name in SIZES:
                continue
            b = files.get(name + "_body", files.get(name))
            g = files.get(name + "_glow")
            P.check_sheet(os.path.join(CHECK, name + ".png"), P.creature(b, g))
        print(f"{key}: {time.time() - t:.1f}s")
    if not argv:
        previews()
        problems = validate()
        print("\n".join(problems) if problems else "validate: all files OK")
        return 1 if problems else 0
    return 0


if __name__ == "__main__":
    sys.exit(main(sys.argv[1:]))
