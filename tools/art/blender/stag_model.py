"""Ember Stag as a 3D model: armature, metaball body with a shaggy throat mane, a wide many-tined
rack, glow parts.

Runs inside Blender. Built at about the wolf's scale (antler tips near 1.25 m), so the depth
encoding and the separation threshold carry over unchanged; the camera stands further back.
Metres; faces -Y, +X is its left side (the viewer's right).
"""
import math
import random

import bmesh
from mathutils import Vector

import rigkit as K
from rigkit import Meta

V = Vector

BONES = {
    "chest": ((0, -0.04, 0.62), (0, -0.24, 0.66), None),
    "back": ((0, -0.04, 0.62), (0, 0.40, 0.62), "chest"),
    "neck": ((0, -0.20, 0.68), (0, -0.30, 0.90), "chest"),
    "head": ((0, -0.30, 0.90), (0, -0.50, 0.80), "neck"),
    "ear.L": ((0.045, -0.31, 0.935), (0.17, -0.29, 0.965), "head"),
    "upperarm.L": ((0.10, -0.17, 0.58), (0.11, -0.12, 0.40), "chest"),
    "forearm.L": ((0.11, -0.12, 0.40), (0.11, -0.15, 0.22), "upperarm.L"),
    "cannon.L": ((0.11, -0.15, 0.22), (0.11, -0.15, 0.06), "forearm.L"),
    "hoof.L": ((0.11, -0.15, 0.06), (0.11, -0.19, 0.0), "cannon.L"),
    "thigh.L": ((0.075, 0.36, 0.58), (0.08, 0.28, 0.38), "back"),
    "shin.L": ((0.08, 0.28, 0.38), (0.08, 0.42, 0.22), "thigh.L"),
    "meta.L": ((0.08, 0.42, 0.22), (0.08, 0.40, 0.06), "shin.L"),
    "hhoof.L": ((0.08, 0.40, 0.06), (0.08, 0.36, 0.0), "meta.L"),
    # IK targets, unparented so the hooves stay planted while the body moves.
    "ik_fore.L": ((0.11, -0.15, 0.06), (0.11, -0.15, 0.14), None),
    "ik_hind.L": ((0.08, 0.42, 0.22), (0.08, 0.42, 0.30), None),
}
IK = {"cannon": "ik_fore", "shin": "ik_hind"}
BODY_BONES = ["chest", "back", "neck", "head", "upperarm", "forearm", "cannon", "hoof",
              "thigh", "shin", "meta", "hhoof"]

# Readability at fight size: this camera gives about 670 px per metre at the head, so a feature
# the player must read (eye, blaze, antler-tip ember, seam) is at least 0.03 m across.
EYE_X, EYE_Z = 0.042, 0.905


def body_metaballs():
    m = Meta("StagBody")
    # A brute of a stag: deep chest and heavy shoulders over a narrow waist.
    m.ell((0, 0.08, 0.58), (0.13, 0.30, 0.15))                 # barrel
    m.ell((0, -0.17, 0.55), (0.12, 0.10, 0.14))                # chest
    m.ell((0.08, -0.12, 0.65), (0.075, 0.11, 0.11), (0, -8, 0))  # shoulders
    m.ell((0, -0.08, 0.71), (0.07, 0.15, 0.05))                # withers
    m.ell((0, 0.36, 0.60), (0.11, 0.10, 0.10))                 # croup
    # Neck rising steeply from the chest to a narrow head.
    m.ell((0, -0.20, 0.70), (0.095, 0.085, 0.11))
    m.cap((0, -0.20, 0.70), (0, -0.30, 0.88), 0.066)
    m.ell((0, -0.33, 0.915), (0.058, 0.065, 0.055))            # skull
    m.ell((0.034, -0.37, 0.88), (0.03, 0.05, 0.036))           # cheeks
    m.cap((0, -0.36, 0.89), (0, -0.50, 0.81), 0.038)           # face
    m.ell((0, -0.515, 0.795), (0.03, 0.03, 0.028))             # nose
    m.ell((0.035, -0.33, 0.955), (0.024, 0.024, 0.018))        # antler bases (pedicles)
    # Forelegs: long and straight, a knee and fetlock showing.
    m.ell((0.10, -0.14, 0.50), (0.05, 0.065, 0.10))            # upper arm
    m.cap((0.11, -0.12, 0.40), (0.11, -0.15, 0.22), 0.029)
    m.ball((0.11, -0.15, 0.22), 0.028)                         # knee
    m.cap((0.11, -0.15, 0.22), (0.11, -0.15, 0.06), 0.02)
    m.ball((0.11, -0.155, 0.06), 0.023)                        # fetlock
    m.ell((0.11, -0.18, 0.022), (0.027, 0.036, 0.024))         # hoof
    # Hind legs, set inside the forelegs so they show between them head-on.
    m.ell((0.075, 0.32, 0.50), (0.06, 0.10, 0.12))
    m.cap((0.08, 0.28, 0.38), (0.08, 0.42, 0.22), 0.026)
    m.cap((0.08, 0.42, 0.22), (0.08, 0.40, 0.06), 0.019)
    m.ball((0.08, 0.40, 0.06), 0.021)
    m.ell((0.08, 0.375, 0.022), (0.024, 0.033, 0.022))
    return m.to_mesh()


def ear_mesh(side):
    """Broad leaf-shaped ear held out sideways, cupped to the front."""
    bm = bmesh.new()
    s = 1 if side == "L" else -1
    base = V((0.045 * s, -0.31, 0.935))
    tip = V((0.175 * s, -0.295, 0.975))
    n = 10
    ring = []
    for k in range(n):
        t = 2 * math.pi * k / n
        z = math.cos(t) * 0.032
        y = math.sin(t) * 0.012 + (0.005 if math.sin(t) < 0 else 0)
        ring.append(bm.verts.new(base + V((0, y, z))))
    mids = []
    for f, k in ((0.45, 1.05), (0.75, 0.6)):
        c = base.lerp(tip, f)
        mids.append([bm.verts.new(c + (v.co - base) * k) for v in ring])
    tv = bm.verts.new(tip)
    rings = [ring] + mids
    for r0, r1 in zip(rings, rings[1:]):
        for k in range(n):
            bm.faces.new((r0[k], r0[(k + 1) % n], r1[(k + 1) % n], r1[k]))
    for k in range(n):
        bm.faces.new((mids[-1][k], mids[-1][(k + 1) % n], tv))
    bm.faces.new(list(reversed(ring)))
    return bm


# ------------------------------------------------------------------------------------ antlers

# Left antler: the main beam (points, radii), then tines as (fraction along the beam, direction,
# length, root radius). Up and out, then the crown turns forward; the tines rise so the rack reads
# as a wide crown of points head-on. They lean back as well as up: when the head drops to charge,
# back turns into up, so the points still stand off the beam instead of vanishing end-on.
BEAM = ([(0.035, -0.33, 0.955), (0.085, -0.32, 1.005), (0.15, -0.30, 1.05), (0.215, -0.29, 1.10),
         (0.27, -0.31, 1.16), (0.295, -0.35, 1.215)],
        [0.031, 0.029, 0.026, 0.022, 0.018, 0.013])
TINES = [(0.10, (0.35, -0.85, 0.55), 0.14, 0.021),   # brow tine, forward over the face
         (0.32, (-0.35, 0.75, 0.90), 0.16, 0.018),
         (0.55, (-0.30, 0.75, 0.95), 0.18, 0.017),
         (0.76, (-0.35, 0.70, 0.90), 0.15, 0.015),
         (0.86, (0.85, 0.35, 0.35), 0.12, 0.014)]


def _along(pts, f):
    """Point and tangent at fraction f of a polyline's length."""
    seg = [(pts[i + 1] - pts[i]).length for i in range(len(pts) - 1)]
    goal = f * sum(seg)
    for i, L in enumerate(seg):
        if goal <= L or i == len(seg) - 1:
            t = min(goal / L, 1.0)
            return pts[i].lerp(pts[i + 1], t), i, t
        goal -= L


def antlers(bm, tips_out):
    """Both antlers into bm; the tip of every point is appended to tips_out."""
    for s in (1, -1):
        X = lambda p: V((p[0] * s, p[1], p[2]))
        pts = [X(p) for p in BEAM[0]]
        K.tube(bm, pts + [pts[-1] + (pts[-1] - pts[-2]).normalized() * 0.05], BEAM[1] + [0.0])
        tips_out.append(pts[-1] + (pts[-1] - pts[-2]).normalized() * 0.05)
        radii = BEAM[1]
        for f, d, length, r0 in TINES:
            p, i, t = _along(pts, f)
            d = V((d[0] * s, d[1], d[2])).normalized()
            mid = p + d * length * 0.5
            end = mid + (d + V((0, 0, 0.45))).normalized() * length * 0.5  # tines curl upward
            K.tube(bm, [p - d * 0.01, mid, end], [r0, r0 * 0.7, 0.0], sides=7)
            tips_out.append(end)


# --------------------------------------------------------------------------------------- fur

def clump_specs(seed=3):
    """(point near the surface, flow, length, width, trim). A shaggy mane hangs from the throat and
    the sides of the neck; a bib on the chest. Long, few, bold, so the outline carries them."""
    rnd = random.Random(seed)
    j = lambda v, k=0.12: v * rnd.uniform(1 - k, 1 + k)
    out = []
    for s in (1, -1):
        # Sides of the neck: three rows, swept down and back.
        for z, ln in ((0.80, 0.075), (0.74, 0.09), (0.68, 0.10)):
            for th in (20, 50, 80):
                t = math.radians(th + rnd.uniform(-6, 6))
                out.append(((s * math.sin(t) * 0.12, -0.25 - math.cos(t) * 0.06 + (0.80 - z) * 0.5, z),
                            (s * 0.55, 0.35, -1.0), j(ln), j(0.05), 0.5))
        # Shoulder points standing off the outline.
        for z in (0.62, 0.68):
            out.append(((s * 0.17, -0.14, z), (s * 0.8, 0.3, -0.6), j(0.07), j(0.04), 0.4))
    # Throat beard and chest bib, hanging straight down at the front.
    for x, z, ln in ((-0.04, 0.76, 0.10), (0.0, 0.74, 0.12), (0.04, 0.76, 0.10),
                     (-0.06, 0.62, 0.10), (-0.02, 0.60, 0.12), (0.02, 0.60, 0.12), (0.06, 0.62, 0.10),
                     (-0.05, 0.50, 0.08), (0.0, 0.48, 0.09), (0.05, 0.50, 0.08)):
        out.append(((x, -0.32, z), (x * 2, -0.3, -1), j(ln, 0.08), j(0.05), 0.5))
    return out


# ------------------------------------------------------------------------------------- embers

CRACKS = [  # (start, direction, length, branches), left side; mirrored for the right
    ((0.15, -0.20, 0.68), (0.1, -0.3, -1), 0.24, 1),    # front of the shoulder down the arm
    ((0.13, -0.15, 0.36), (0.0, -0.1, -1), 0.12, 0),    # forearm
]


# --------------------------------------------------------------------------------- assembly

def build(seed=3):
    """Create the rig and every part. Returns (rig, parts)."""
    bones = K.all_bones(BONES)
    rig = K.build_armature("StagRig", bones, IK)

    bm = bmesh.new()
    bm.from_mesh(body_metaballs())
    bmesh.ops.recalc_face_normals(bm, faces=bm.faces)
    bm.faces.ensure_lookup_table()
    fur_bm = bmesh.new()
    roots, trims = K.add_fur(bm, fur_bm, clump_specs(seed), seed + 1)
    ember_bm = bmesh.new()
    ember_roots = K.add_cracks(bm, ember_bm, CRACKS, seed + 2, width=0.046, branch_width=0.034, step=0.016)
    body = K.part("StagBody", bm, rig, "depth", "holdout")
    K.skin(body, bones, BODY_BONES)
    fur = K.part("StagFur", fur_bm, rig, "depth_fur", "holdout")
    K.skin(fur, bones, BODY_BONES, roots)
    K.trim_key(fur, roots, trims)  # lets the charge frames cut the mane back from the head
    embers = K.part("StagEmbers", ember_bm, rig, None, "ember")
    K.skin(embers, bones, BODY_BONES, ember_roots)
    parts = [body, fur, embers]

    abm = bmesh.new()
    tips = []
    antlers(abm, tips)
    parts.append(K.part("StagAntlers", abm, rig, "depth", "holdout", "head"))
    # Embers burning at every point of the rack: glow only, so the outline keeps its sharp tips.
    tbm = bmesh.new()
    for t in tips:
        K.ellipsoid(tbm, t, (0.02, 0.02, 0.02), segments=(12, 6))
    parts.append(K.part("StagTips", tbm, rig, None, "hot", "head"))
    for side in ("L", "R"):
        parts.append(K.part(f"StagEar.{side}", ear_mesh(side), rig, "depth", "holdout", f"ear.{side}"))

    # Eyes: slanted, set just proud of the face where it is seen head-on; a blaze up the brow.
    for s in (1, -1):
        x, z = EYE_X * s, EYE_Z
        hit, loc, *_ = K.ray(body, V((x, -2.0, z)), V((0, 1, 0)))
        y = loc.y + 0.009 if hit else -0.38
        ebm = bmesh.new()
        K.ellipsoid(ebm, (x, y, z), (0.036, 0.01, 0.027), (0, -28 * s, 0))
        parts.append(K.part(f"StagEye.{'L' if s > 0 else 'R'}", ebm, rig, None, "eye", "head"))
    hit, loc, *_ = K.ray(body, V((0, -2.0, 0.875)), V((0, 1, 0)))
    bbm = bmesh.new()
    K.ellipsoid(bbm, (0, (loc.y if hit else -0.42) + 0.004, 0.875), (0.016, 0.006, 0.05), (-25, 0, 0))
    parts.append(K.part("StagBlaze", bbm, rig, None, "hot", "head"))
    return rig, parts
