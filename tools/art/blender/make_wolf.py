#!/usr/bin/env python3
"""Render the Ash Wolf's fight frames from a 3D model, in the game's silhouette-and-glow format.

    python3 tools/art/blender/make_wolf.py              # all frames, checks, comparison sheets
    python3 tools/art/blender/make_wolf.py _stagger     # one state (no sheets)

Run with plain python3 it relaunches itself inside Blender (headless). Blender defaults to
/Applications/Blender.app; set BLENDER to the executable to use another. Output goes to
tools/art/preview/blender_wolf/ only; the game's Resources/Art is read, never written.

Each frame is two renders: a body pass (coverage, with camera depth as an emission grey) and a
glow pass (eyes, maw and ember seams emit; the body is a holdout so it hides what is behind it).
numpy then turns them into the same files the code-drawn creatures use.
"""
import math
import os
import subprocess
import sys
import tempfile
import time

HERE = os.path.dirname(os.path.abspath(__file__))
ART = os.path.dirname(HERE)
ROOT = os.path.abspath(os.path.join(ART, "..", ".."))
OUT = os.path.join(ART, "preview", "blender_wolf")
GAME_ART = os.path.join(ROOT, "src", "ProjectFenrir", "Assets", "_Project", "Resources", "Art")

try:
    import bpy
except ImportError:
    bpy = None

if bpy is None:
    if __name__ == "__main__":
        exe = os.environ.get("BLENDER", "/Applications/Blender.app/Contents/MacOS/Blender")
        cmd = [exe, "-b", "--factory-startup", "--python-exit-code", "1", "--python", __file__, "--"]
        sys.exit(subprocess.call(cmd + sys.argv[1:]))
    raise ImportError("make_wolf runs inside Blender")

import numpy as np  # noqa: E402  (Blender bundles numpy)
from mathutils import Vector  # noqa: E402
from bpy_extras.object_utils import world_to_camera_view  # noqa: E402

sys.path[:0] = [HERE, ART]
sys.dont_write_bytecode = True
import artlib as A  # noqa: E402
import preview as P  # noqa: E402
import wolf_model  # noqa: E402
import wolf_poses  # noqa: E402

N = 1024
ID = "ash_wolf"
STATES = ["", "_windup_left", "_windup_center", "_windup_right", "_strike_left", "_strike_center",
          "_strike_right", "_recover", "_stagger"]
DEPTH_RANGE = (1.5, 6.0)  # metres encoded in the body pass grey
SHADE_NEAR, SHADE_FAR = 2.2, 3.6  # nearer parts full white, farther ones down to 0.8
GROUND_ROW = 964  # feet line, as in the code-drawn creatures


# ------------------------------------------------------------------------------- scene setup

def clear():
    for coll in (bpy.data.objects, bpy.data.meshes, bpy.data.materials, bpy.data.armatures,
                 bpy.data.cameras, bpy.data.lights, bpy.data.metaballs):
        for x in list(coll):
            coll.remove(x)


def _nodes(name):
    m = bpy.data.materials.new(name)
    m.use_nodes = True
    nt = m.node_tree
    for n in list(nt.nodes):
        nt.nodes.remove(n)
    out = nt.nodes.new("ShaderNodeOutputMaterial")
    return m, nt, out


def emission(name, colour):
    m, nt, out = _nodes(name)
    e = nt.nodes.new("ShaderNodeEmission")
    e.inputs["Color"].default_value = (*colour, 1)
    e.inputs["Strength"].default_value = 1.0
    nt.links.new(e.outputs[0], out.inputs["Surface"])
    return m


def depth_material(name, fur):
    """Red carries camera depth; green flags fur, which separation lines leave alone."""
    m, nt, out = _nodes(name)
    cam = nt.nodes.new("ShaderNodeCameraData")
    mr = nt.nodes.new("ShaderNodeMapRange")
    mr.inputs["From Min"].default_value, mr.inputs["From Max"].default_value = DEPTH_RANGE
    rgb = nt.nodes.new("ShaderNodeCombineColor")
    rgb.inputs["Green"].default_value = 1.0 if fur else 0.0
    e = nt.nodes.new("ShaderNodeEmission")
    nt.links.new(cam.outputs["View Z Depth"], mr.inputs["Value"])
    nt.links.new(mr.outputs["Result"], rgb.inputs["Red"])
    nt.links.new(rgb.outputs[0], e.inputs["Color"])
    nt.links.new(e.outputs[0], out.inputs["Surface"])
    return m


def holdout_material():
    m, nt, out = _nodes("holdout")
    nt.links.new(nt.nodes.new("ShaderNodeHoldout").outputs[0], out.inputs["Surface"])
    return m


def setup_scene():
    sc = bpy.context.scene
    sc.render.engine = "BLENDER_EEVEE_NEXT"
    sc.eevee.taa_render_samples = 16
    sc.render.resolution_x = sc.render.resolution_y = N
    sc.render.resolution_percentage = 100
    sc.render.film_transparent = True
    sc.render.filter_size = 1.2
    sc.view_settings.view_transform = "Raw"  # data passes: no tone mapping
    sc.view_settings.look = "None"
    sc.render.image_settings.file_format = "PNG"
    sc.render.image_settings.color_mode = "RGBA"
    sc.render.image_settings.color_depth = "16"
    if sc.world is None:
        sc.world = bpy.data.worlds.new("World")
    sc.world.use_nodes = False
    sc.world.color = (0, 0, 0)

    cam_data = bpy.data.cameras.new("Cam")
    cam_data.lens = 85
    cam = bpy.data.objects.new("Cam", cam_data)
    sc.collection.objects.link(cam)
    sc.camera = cam
    # A little above the wolf's head, so the hunched shoulders and back show behind it.
    cam.location = (0, -3.1, 0.74)
    target = Vector((0, 0, 0.40))
    cam.rotation_euler = (target - cam.location).to_track_quat("-Z", "Y").to_euler()
    return sc, cam


def frame_ground(sc, cam):
    """Shift the lens so the standing forepaws touch GROUND_ROW, like the drawn creatures."""
    bpy.context.view_layer.update()
    v = world_to_camera_view(sc, cam, Vector((0.2, -0.24, 0.0))).y
    cam.data.shift_y += v - (1 - GROUND_ROW / N)


# ----------------------------------------------------------------------------------- render

def render(sc, path):
    sc.render.filepath = path
    bpy.ops.render.render(write_still=True)


def load(path):
    img = bpy.data.images.load(path)
    img.colorspace_settings.name = "Non-Color"
    w, h = img.size
    px = np.empty(w * h * 4, np.float32)
    img.pixels.foreach_get(px)
    bpy.data.images.remove(img)
    return px.reshape(h, w, 4)[::-1].astype(np.float64)


def trim(parts, value):
    for ob in parts:
        if ob.data.shape_keys and "trim" in ob.data.shape_keys.key_blocks:
            ob.data.shape_keys.key_blocks["trim"].value = value


def render_passes(sc, parts, mats, path):
    """Body pass then glow pass of whatever pose the rig is in."""
    bpy.context.view_layer.update()
    out = []
    for key in ("pass_body", "pass_glow"):
        for ob in parts:
            m = ob[key]
            ob.hide_render = m is None
            if m:
                ob.material_slots[0].material = mats[m]
        f = f"{path}_{key}.png"
        render(sc, f)
        out.append(load(f))
    return out


# ------------------------------------------------------------------------------ finishing

def min_filter(x, r):
    out = x.copy()
    p = np.pad(x, r, mode="edge")
    for dy in range(-r, r + 1):
        for dx in range(-r, r + 1):
            if dx * dx + dy * dy <= r * r:
                out = np.minimum(out, p[r + dy:r + dy + x.shape[0], r + dx:r + dx + x.shape[1]])
    return out


def finish(raw_body, raw_glow, glow_mode, maw_k=1.0):
    """Raw passes -> (body alpha, shade, glow alpha) in the code-drawn creatures' conventions."""
    alpha = raw_body[..., 3]
    depth = DEPTH_RANGE[0] + raw_body[..., 0] * (DEPTH_RANGE[1] - DEPTH_RANGE[0])
    solid = (alpha > 0.5) & (raw_body[..., 1] < 0.5)
    # Thin gaps where a nearer part overlaps a farther one (legs over chest, head over shoulders),
    # the same role A.separation plays in the drawn art. Fur takes no part, or it would outline
    # every tuft.
    d = np.where(solid, depth, 1e3)
    step = d - min_filter(d, 3)
    edge = ((step > 0.07) & solid).astype(float)
    alpha = alpha * (1 - 0.5 * np.clip(A.blur(edge, 0.7) * 1.6, 0, 1))
    shade = 1.0 - 0.2 * np.clip((depth - SHADE_NEAR) / (SHADE_FAR - SHADE_NEAR), 0, 1)
    shade = np.where(raw_body[..., 3] > 0.002, shade, 1.0)

    ga = raw_glow[..., 3]
    eyes, maw, cracks = (ga * raw_glow[..., i] for i in range(3))
    teeth = ga * np.clip(1 - raw_glow[..., :3].max(axis=2), 0, 1)
    # maw_k > 1 widens and brightens the maw's bloom, so a strike's open jaws carry at fight size.
    glow = np.maximum.reduce([A.glowify(eyes, halo_sigma=14, halo=0.8),
                              A.glowify(maw, halo_sigma=12 * maw_k, halo=min(0.55 * maw_k, 0.9)),
                              A.glowify(cracks, halo_sigma=10, halo=0.5)])
    glow = glow * (1 - teeth * 0.95)  # teeth stay dark in front of the maw light
    if glow_mode == "hot":
        glow = A.glow_k(glow, 1.3, 10)
    elif glow_mode != 1.0:
        # Dimmed frames still keep the eye cores near full, so the glow stays the brightest
        # thing on screen even while the rest of it signals the opening.
        glow = np.maximum(A.glow_k(glow, glow_mode), A.blur(eyes, 0.8) * 0.85)
    return np.clip(alpha, 0, 1), shade, np.clip(glow, 0, 1)


def _runs(mask, axis):
    """Length of the horizontal (axis=1) or vertical (axis=0) run each mask pixel sits in."""
    m = mask if axis == 1 else mask.T
    out = np.zeros(m.shape)
    for r in range(m.shape[0]):
        row = np.concatenate([[0], m[r].astype(np.int8), [0]])
        d = np.diff(row)
        for a, b in zip(np.flatnonzero(d == 1), np.flatnonzero(d == -1)):
            out[r, a:b] = b - a
    return out if axis == 1 else out.T


def readability(raw_glow):
    """Typical stroke thickness in px of each readable feature (the narrower of its horizontal and
    vertical extent, median over the feature): the target is about 20 px or more."""
    ga = raw_glow[..., 3]
    masks = {"eyes": ga * raw_glow[..., 0] > 0.5, "seams": ga * raw_glow[..., 2] > 0.5,
             "teeth": ga * (1 - raw_glow[..., :3].max(axis=2)) > 0.5}
    out = {}
    for k, m in masks.items():
        if m.any():
            out[k] = float(np.median(np.minimum(_runs(m, 0), _runs(m, 1))[m]))
    return out


def audit(states):
    """Every frame at 300 px tall as black on white: does the outline alone read? Rows as in
    sheet_versions()."""
    rows = []
    for folder in sheet_versions():
        cells = []
        for st in states:
            a = A.read_png(os.path.join(folder, f"{ID}{st}_body.png"))[..., 3]
            a = A.downsample(A.resize((a > 0.25).astype(float), 1200, 1200), 4)
            cells.append(np.pad(1 - a, ((6, 6), (6, 6)), constant_values=1.0))
        rows.append(np.concatenate(cells, 1))
    grey = np.concatenate(rows, 0)
    P.save(os.path.join(OUT, "audit_300.png"), np.repeat(grey[..., None], 3, axis=2))


def rgba(alpha, shade=None):
    out = np.ones(alpha.shape + (4,))
    if shade is not None:
        out[..., :3] = np.clip(shade, 0, 1)[..., None]
    out[..., 3] = alpha
    return out


def write_state(state, alpha, shade, glow):
    A.write_png(os.path.join(OUT, f"{ID}{state}_body.png"), rgba(alpha, shade))
    A.write_png(os.path.join(OUT, f"{ID}{state}_glow.png"), rgba(glow))


# ---------------------------------------------------------------------------- checks, sheets

def validate():
    """build.validate(), unchanged, pointed at these files; the shared background and effect
    files it also checks are read from the game's art folder."""
    import build
    real_load = build.load
    build.load = lambda n: A.read_png(os.path.join(OUT if n.startswith(ID) else GAME_ART, n + ".png"))
    build.CREATURES, build.PROPS = [ID], []
    try:
        return build.validate()
    finally:
        build.load = real_load


SHEET_KEEP = 2  # earlier Blender versions shown on the sheets; older ones stay on disk only


def sheet_versions():
    """Folders for the sheets' rows: the drawn wolf, the last few Blender renders kept in v<n>/
    subfolders, then the current one."""
    old = sorted((d for d in os.listdir(OUT) if d[:1] == "v" and d[1:].isdigit()
                  and os.path.isdir(os.path.join(OUT, d))), key=lambda d: int(d[1:]))
    return [GAME_ART] + [os.path.join(OUT, d) for d in old[-SHEET_KEEP:]] + [OUT]


def comparison():
    """One row per version from sheet_versions(), same frame order."""
    versions = sheet_versions()

    def cell(folder, f):
        rd = lambda s: A.read_png(os.path.join(folder, f"{ID}{f}{s}.png"))
        return A.downsample(P.creature(rd("_body"), rd("_glow")), 4)
    rows = [[cell(v, s) for s in STATES] for v in versions]
    sheet = np.full((len(rows) * 262 + 6, len(STATES) * 262 + 6, 3), 0.05)
    for r, row in enumerate(rows):
        for i, c in enumerate(row):
            sheet[6 + r * 262:6 + r * 262 + 256, 6 + i * 262:6 + i * 262 + 256] = c
    P.save(os.path.join(OUT, "compare.png"), sheet)

    # Fight size in the duel scene: idle and centre strike, one row per version.
    rd = lambda n: A.read_png(os.path.join(GAME_ART, n + ".png"))
    far, mid, near = rd("bg_far"), rd("bg_mid"), rd("bg_near")
    vig2 = np.repeat(rd("vignette"), 2, axis=1)
    base = P.gradient(2048, 1024)
    base = P.over(base, far, np.array([0x6e, 0x2a, 0x12]) / 255)
    base = P.over(base, mid, np.array([0x30, 0x12, 0x0b]) / 255)
    fit = 922
    top = 940 - round(964 * fit / 1024)
    rows = []
    for folder in versions:
        shots = []
        for f in ("", "_strike_center"):
            scr = base.copy()
            for suffix, tint in (("_body", P.BODY), ("_glow", P.GLOW)):
                img = np.zeros((1024, 2048, 4))
                src = A.read_png(os.path.join(folder, f"{ID}{f}{suffix}.png"))
                img[top:top + fit, 1024 - fit // 2:1024 - fit // 2 + fit] = A.resize(src, fit, fit)
                scr = P.over(scr, img, tint)
                if suffix == "_glow":
                    scr = P.over(scr, img, P.GLOW * 0.35, additive=True)
            scr = P.over(scr, near, P.BODY)
            scr = P.over(scr, vig2, np.array([0.02, 0.01, 0.01]))
            shots.append(np.pad(A.downsample(scr, 2), ((0, 4), (0, 4), (0, 0)), constant_values=0.05))
        rows.append(np.concatenate(shots, 1))
    P.save(os.path.join(OUT, "duel_compare.png"), np.concatenate(rows, 0))


def turnaround(sc, rig, parts, mats, tmp):
    """The idle pose seen from five angles, to show the model is whole, not a front card."""
    wolf_poses.apply(rig, wolf_poses.POSES[""])
    trim(parts, wolf_poses.POSES[""].get("trim", 0.0))
    cells = []
    cam = sc.camera
    home, lens = cam.matrix_world.copy(), cam.data.lens
    cam.data.lens = lens * 0.62  # wide enough for the side view
    centre = Vector((0, 0.1, 0))
    for ang in (0, 45, 90, 135, 180):
        r = math.radians(ang)
        off = home.translation - centre
        cam.location = centre + Vector((off.x * math.cos(r) - off.y * math.sin(r),
                                        off.x * math.sin(r) + off.y * math.cos(r), off.z))
        cam.rotation_euler = (Vector((0, 0.1, 0.40)) - cam.location).to_track_quat("-Z", "Y").to_euler()
        raw_b, raw_g = render_passes(sc, parts, mats, os.path.join(tmp, f"turn{ang}"))
        alpha, shade, glow = finish(raw_b, raw_g, 1.0)
        cells.append(A.downsample(P.creature(rgba(alpha, shade), rgba(glow)), 2))
    cam.matrix_world = home
    cam.data.lens = lens
    P.save(os.path.join(OUT, "turnaround.png"), np.concatenate(cells, 1))


# ------------------------------------------------------------------------------------- main

def main(argv):
    os.makedirs(OUT, exist_ok=True)
    states = [s for s in argv if s != "turnaround"] if argv else STATES
    t0 = time.time()
    clear()
    sc, cam = setup_scene()
    mats = {"depth": depth_material("depth", False), "depth_fur": depth_material("depth_fur", True),
            "holdout": holdout_material(), "ember": emission("ember", (0, 0, 1)),
            "eye": emission("eye", (1, 0, 0)), "maw": emission("maw", (0, 1, 0)),
            "teeth": emission("teeth", (0, 0, 0))}
    rig, parts = wolf_model.build()
    wolf_poses.apply(rig, wolf_poses.POSES[""])
    frame_ground(sc, cam)
    print(f"model: {time.time() - t0:.1f}s")
    with tempfile.TemporaryDirectory() as tmp:
        for s in states:
            t = time.time()
            wolf_poses.apply(rig, wolf_poses.POSES[s])
            trim(parts, wolf_poses.POSES[s].get("trim", 0.0))
            raw_b, raw_g = render_passes(sc, parts, mats, os.path.join(tmp, s or "idle"))
            pose = wolf_poses.POSES[s]
            write_state(s, *finish(raw_b, raw_g, pose.get("glow", 1.0), pose.get("maw", 1.0)))
            sizes = ", ".join(f"{k} {v:.0f}px" for k, v in readability(raw_g).items())
            print(f"{ID}{s}: feature thickness {sizes}")
            print(f"{ID}{s}: {time.time() - t:.1f}s")
    if "_strike_center" in states:
        for suffix in ("_body", "_glow"):
            img = A.read_png(os.path.join(OUT, f"{ID}_strike_center{suffix}.png"))
            A.write_png(os.path.join(OUT, f"{ID}_attack{suffix}.png"), img)
        if not argv or "turnaround" in argv:
            turnaround(sc, rig, parts, mats, tmp)
    if argv:
        return 0
    comparison()
    audit(STATES)
    problems = validate()
    print("\n".join(problems) if problems else "validate: all files OK")
    print(f"total: {time.time() - t0:.1f}s")
    return 1 if problems else 0


if __name__ == "__main__":
    args = sys.argv[sys.argv.index("--") + 1:] if "--" in sys.argv else []
    sys.exit(main(args))
