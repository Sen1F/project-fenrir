"""Ash Wolf as a 3D model: armature, metaball body with fur tufts, glow parts.

Runs inside Blender. Metres; the wolf faces -Y (towards the camera), +X is its left side, which is
the viewer's right. Everything is built from code, deterministic for a given seed.
"""
import math
import random

import bmesh
from mathutils import Matrix, Vector

import rigkit as K
from rigkit import Meta

V = Vector

# Bones: name -> (head, tail, parent). Right-side bones are mirrored from these at build time.
BONES = {
    "chest": ((0, 0.02, 0.64), (0, -0.26, 0.68), None),
    "back": ((0, 0.02, 0.64), (0, 0.42, 0.62), "chest"),
    "neck": ((0, -0.26, 0.68), (0, -0.44, 0.67), "chest"),
    "head": ((0, -0.44, 0.67), (0, -0.74, 0.60), "neck"),
    "jaw": ((0, -0.49, 0.605), (0, -0.74, 0.545), "head"),
    "tail1": ((0, 0.44, 0.62), (0, 0.62, 0.50), "back"),
    "tail2": ((0, 0.62, 0.50), (0, 0.70, 0.30), "tail1"),
    "ear.L": ((0.065, -0.49, 0.735), (0.12, -0.47, 0.93), "head"),
    "upperarm.L": ((0.145, -0.20, 0.58), (0.155, -0.15, 0.36), "chest"),
    "forearm.L": ((0.155, -0.15, 0.36), (0.16, -0.20, 0.10), "upperarm.L"),
    "paw.L": ((0.16, -0.20, 0.10), (0.16, -0.29, 0.025), "forearm.L"),
    "thigh.L": ((0.12, 0.40, 0.58), (0.13, 0.30, 0.38), "back"),
    "shin.L": ((0.13, 0.30, 0.38), (0.13, 0.46, 0.18), "thigh.L"),
    "hock.L": ((0.13, 0.46, 0.18), (0.13, 0.44, 0.045), "shin.L"),
    "hpaw.L": ((0.13, 0.44, 0.045), (0.13, 0.35, 0.02), "hock.L"),
    # IK targets, unparented so the feet stay planted while the body moves.
    "ik_fore.L": ((0.16, -0.20, 0.10), (0.16, -0.20, 0.18), None),
    "ik_hind.L": ((0.13, 0.46, 0.18), (0.13, 0.46, 0.26), None),
}
IK = {"forearm": "ik_fore", "shin": "ik_hind"}
# Bones that may pull on the fused body mesh (the jaw and ears are separate rigid parts).
BODY_BONES = ["chest", "back", "neck", "head", "tail1", "tail2", "upperarm", "forearm", "paw",
              "thigh", "shin", "hock", "hpaw"]

EYE_X, EYE_Z = 0.044, 0.678


def body_metaballs():
    m = Meta("WolfBody")
    # Deep, narrow ribcage under high, heavy shoulders; the loin tucks up towards the hips.
    m.ell((0, -0.05, 0.60), (0.125, 0.25, 0.16))
    m.ell((0, -0.24, 0.53), (0.10, 0.09, 0.12))                # brisket
    m.ell((0.105, -0.16, 0.66), (0.07, 0.10, 0.11), (0, -10, 0))  # shoulder blades, hunched
    m.ell((0, -0.08, 0.735), (0.085, 0.16, 0.05))              # withers
    m.cap((0, 0.06, 0.60), (0, 0.36, 0.62), 0.09)               # loin
    m.ell((0, 0.40, 0.61), (0.11, 0.10, 0.10))                 # croup
    # Neck: thick but lower than the shoulders, so the head is carried low between them.
    m.cap((0, -0.20, 0.64), (0, -0.44, 0.66), 0.085)
    m.ell((0, -0.32, 0.64), (0.12, 0.09, 0.10))
    m.ell((0, -0.50, 0.675), (0.092, 0.09, 0.078))             # skull
    m.ell((0.064, -0.52, 0.632), (0.055, 0.05, 0.048))         # cheeks
    m.ell((0.036, -0.58, 0.706), (0.032, 0.024, 0.017), (0, 14, 0))  # brow ridges
    m.cap((0, -0.55, 0.652), (0, -0.725, 0.618), 0.044)         # upper muzzle
    m.ell((0.022, -0.66, 0.612), (0.03, 0.06, 0.03))           # upper lips, flared
    m.ell((0, -0.75, 0.624), (0.027, 0.022, 0.021))             # nose
    # Forelegs.
    m.ell((0.14, -0.17, 0.49), (0.055, 0.07, 0.12))            # upper arm muscle
    m.cap((0.15, -0.15, 0.40), (0.155, -0.15, 0.36), 0.04)
    m.cap((0.155, -0.15, 0.36), (0.16, -0.20, 0.11), 0.033)
    m.cap((0.16, -0.20, 0.11), (0.16, -0.235, 0.04), 0.028)     # pastern
    m.ell((0.16, -0.245, 0.028), (0.042, 0.058, 0.027))         # forepaw
    for dx in (-0.024, -0.008, 0.008, 0.024):
        m.ball((0.16 + dx, -0.286 + abs(dx) * 0.4, 0.02), 0.017)
    # Hind legs.
    m.ell((0.115, 0.36, 0.50), (0.06, 0.10, 0.13))
    m.cap((0.12, 0.30, 0.38), (0.13, 0.46, 0.18), 0.032)
    m.cap((0.13, 0.46, 0.18), (0.13, 0.44, 0.05), 0.024)
    m.ell((0.13, 0.40, 0.025), (0.036, 0.05, 0.024))
    # Tail.
    m.cap((0, 0.44, 0.62), (0, 0.62, 0.50), 0.045)
    m.cap((0, 0.62, 0.50), (0, 0.70, 0.30), 0.04)
    return m.to_mesh()


def jaw_metaballs():
    m = Meta("WolfJaw")
    m.cap((0, -0.52, 0.585), (0, -0.71, 0.552), 0.03)
    m.ell((0.04, -0.54, 0.588), (0.03, 0.06, 0.03))
    m.ell((0.02, -0.66, 0.566), (0.022, 0.05, 0.022))
    m.ball((0, -0.716, 0.553), 0.025)
    return m.to_mesh()


# ------------------------------------------------------------------------------ explicit parts

def ear_mesh(side):
    """Tall pointed ear: a flattened cone, cupped towards the front."""
    bm = bmesh.new()
    s = 1 if side == "L" else -1
    base = V((0.064 * s, -0.49, 0.72))
    tip = V((0.12 * s, -0.47, 0.935))
    n = 10
    ring = []
    for k in range(n):
        t = 2 * math.pi * k / n
        x = math.cos(t) * 0.044
        y = math.sin(t) * 0.02 + (0.006 if math.sin(t) < 0 else 0)
        ring.append(bm.verts.new(base + V((x * s, y, 0))))
    midc = base.lerp(tip, 0.55)
    mid = [bm.verts.new(midc + (v.co - base) * 0.5) for v in ring]
    tv = bm.verts.new(tip)
    for k in range(n):
        k2 = (k + 1) % n
        bm.faces.new((ring[k], ring[k2], mid[k2], mid[k]))
        bm.faces.new((mid[k], mid[k2], tv))
    bm.faces.new(list(reversed(ring)))
    return bm


# Readability at phone size: a feature the player must read (fang, claw, eye, seam) is at least
# about 0.022 m across, roughly 20 px in the 1024 frame at fight distance; anything that would come
# out under about 10 px (incisors, fine teeth) is left out rather than drawn as noise.

def teeth_mesh(bm_upper, bm_jaw):
    """Fangs and a few big cheek teeth: dark against the maw glow."""
    for s in (1, -1):
        K.cone(bm_upper, V((0.025 * s, -0.708, 0.592)), V((0.1 * s, -0.25, -1)), 0.062, 0.013, sides=6)
        K.cone(bm_jaw, V((0.022 * s, -0.69, 0.552)), V((0.05 * s, -0.2, 1)), 0.046, 0.011, sides=6)
        # Cheek teeth along the jaw edges: they make the open maw jagged instead of a clean slot.
        for k, y in enumerate((-0.668, -0.625)):
            x = 0.036 + k * 0.009
            K.cone(bm_upper, V((x * s, y, 0.588 + k * 0.004)), V((0.15 * s, 0, -1)), 0.042 - k * 0.006, 0.011,
                  sides=5)
            K.cone(bm_jaw, V((x * s, y + 0.01, 0.57 + k * 0.004)), V((0.15 * s, 0, 1)), 0.036 - k * 0.005,
                  0.011, sides=5)


def claws(bm):
    for s in (1, -1):
        for dx in (-0.027, -0.009, 0.009, 0.027):
            base = V(((0.16 + dx) * s, -0.292 + abs(dx) * 0.4, 0.028))
            K.cone(bm, base, V((dx * 2 * s, -1, -0.45)), 0.056, 0.012, sides=5, bend=V((0, 0, -0.7)))


# --------------------------------------------------------------------------------------- fur

def clump_specs(seed=5):
    """Where the coat gathers into clumps: (point near the surface, flow, length, width, trim).
    `trim` is how far the clump shrinks in poses that need the head and legs clear of the coat.

    Placed by hand region by region, so the outline carries a few bold points rather than noise:
    a collar ruff, cheek tufts, a chest bib, hackles, elbow and thigh feathering, the tail brush."""
    rnd = random.Random(seed)
    j = lambda v, k=0.12: v * rnd.uniform(1 - k, 1 + k)
    out = []
    for s in (1, -1):
        # Kept below the ears (no clumps over the top of the neck) so the head keeps its outline.
        for y, thetas, ln, w in ((-0.40, (-40, -15, 10, 34), 0.065, 0.042),
                                 (-0.33, (-55, -28, 0, 24, 46), 0.085, 0.05),
                                 (-0.25, (-30, 0, 28, 52), 0.075, 0.048)):
            for th in thetas:
                t = math.radians(th + rnd.uniform(-6, 6))
                out.append(((s * math.cos(t) * 0.22, y, 0.645 + math.sin(t) * 0.2),
                            (s * math.cos(t) * 0.5, 0.9, math.sin(t) * 0.35 - 0.2), j(ln), j(w), 0.6))
        for z in (0.60, 0.635, 0.668):
            out.append(((s * 0.14, -0.52, z), (s, 0.4, -0.25), j(0.058), j(0.032), 0.35))
        for z in (0.40, 0.46):
            out.append(((s * 0.21, -0.12, z), (s * 0.4, 0.7, -0.7), j(0.055), j(0.03), 0.7))
        for y in (0.38, 0.46):
            for z in (0.44, 0.53):
                out.append(((s * 0.19, y, z), (s * 0.4, 0.8, -0.6), j(0.06), j(0.036), 0.0))
        for k, y in enumerate((0.0, 0.09, 0.18, 0.27)):
            out.append(((s * 0.035, y, 0.9), (s * 0.3, 0.8, 0.8), j(0.06 - k * 0.006), j(0.04), 0.5))
        for y in (0.0, 0.1, 0.2, 0.3):
            out.append(((s * 0.04, y, 0.38), (0, 0.3, -1), j(0.05), j(0.032), 0.0))
    for x, z, ln in ((-0.07, 0.49, 0.085), (-0.035, 0.48, 0.1), (0, 0.47, 0.11), (0.035, 0.48, 0.1),
                     (0.07, 0.49, 0.085), (-0.05, 0.42, 0.08), (0, 0.41, 0.09), (0.05, 0.42, 0.08)):
        out.append(((x, -0.36, z), (x * 2, -0.35, -1), j(ln, 0.08), j(0.046), 0.6))
    tail = [V((0, 0.44, 0.62)), V((0, 0.62, 0.50)), V((0, 0.70, 0.30))]
    for k in range(5):
        t = 0.25 + k * 0.4
        a, b = (tail[0], tail[1]) if t < 1 else (tail[1], tail[2])
        c = a.lerp(b, t if t < 1 else t - 1)
        along = (b - a).normalized()
        for ang in (0, 90, 180, 270):
            r = math.radians(ang + k * 30)
            radial = V((math.cos(r), 0, math.sin(r)))
            radial = (radial - along * radial.dot(along)).normalized()
            out.append((tuple(c + radial * 0.12), tuple(along * 0.8 + radial * 0.6), j(0.08), j(0.045), 0.0))
    return out


# ------------------------------------------------------------------------------------- embers

CRACKS = [  # (start, direction, length, branches), left side; mirrored for the right
    ((0.17, -0.24, 0.70), (0.0, -0.3, -1), 0.30, 2),   # shoulder down the upper arm
    ((0.17, -0.21, 0.32), (0.05, -0.1, -1), 0.20, 1),  # foreleg
    ((0.19, 0.34, 0.60), (0.0, 0.4, -1), 0.24, 1),     # haunch
]


# --------------------------------------------------------------------------------- assembly

def build(seed=5):
    """Create the rig and every part. Returns (rig, parts); each part names its pass materials:
    `depth` or `depth_fur` in the body pass, `holdout`, `teeth`, `ember`, `eye` or `maw` in the
    glow pass."""
    bones = K.all_bones(BONES)
    rig = K.build_armature("WolfRig", bones, IK)

    # Skin: metaballs fused into one mesh.
    bm = bmesh.new()
    bm.from_mesh(body_metaballs())
    bmesh.ops.recalc_face_normals(bm, faces=bm.faces)
    bm.faces.ensure_lookup_table()
    fur_bm = bmesh.new()
    roots, trims = K.add_fur(bm, fur_bm, clump_specs(seed), seed + 1)
    claws(fur_bm)
    ember_bm = bmesh.new()
    ember_roots = K.add_cracks(bm, ember_bm, CRACKS, 7)
    body = K.part("WolfBody", bm, rig, "depth", "holdout")
    K.skin(body, bones, BODY_BONES)
    # Fur and claws: kept apart so separation lines ignore them; clumps follow their root point.
    fur = K.part("WolfFur", fur_bm, rig, "depth_fur", "holdout")
    K.skin(fur, bones, BODY_BONES, roots)
    K.trim_key(fur, roots, trims)  # lets the attack frames cut the ruff back
    # Ember seams: glow only, riding the skin beneath them.
    embers = K.part("WolfEmbers", ember_bm, rig, None, "ember")
    K.skin(embers, bones, BODY_BONES, ember_roots)

    upper, lower = bmesh.new(), bmesh.new()
    teeth_mesh(upper, lower)
    parts = [body, fur, embers,
             K.part("WolfTeethUpper", upper, rig, "depth", "teeth", "head"),
             K.part("WolfTeethLower", lower, rig, "depth", "teeth", "jaw")]
    jbm = bmesh.new()
    jbm.from_mesh(jaw_metaballs())
    parts.append(K.part("WolfJaw", jbm, rig, "depth", "holdout", "jaw"))
    for side in ("L", "R"):
        parts.append(K.part(f"WolfEar.{side}", ear_mesh(side), rig, "depth", "holdout", f"ear.{side}"))

    # Eyes: slanted almonds set just proud of the skull surface, found by ray casting.
    for s in (1, -1):
        x, z = EYE_X * s, EYE_Z
        hit, loc, *_ = K.ray(body, V((x, -2.0, z)), V((0, 1, 0)))
        y = loc.y + 0.007 if hit else -0.57
        ebm = bmesh.new()
        bmesh.ops.create_uvsphere(ebm, u_segments=24, v_segments=12, radius=1.0)
        m = (Matrix.Translation((x, y, z)) @ Matrix.Rotation(math.radians(-24 * s), 4, "Y")
             @ Matrix.Diagonal((0.03, 0.008, 0.019, 1)))
        bmesh.ops.transform(ebm, matrix=m, verts=ebm.verts)
        parts.append(K.part(f"WolfEye.{'L' if s > 0 else 'R'}", ebm, rig, None, "eye", "head"))

    # Maw: a slab inside the mouth, wide at the corners and narrow at the incisors; its top rides
    # the head and its bottom the jaw, so it opens with the jaw.
    mbm = bmesh.new()
    for y, hw in ((-0.53, 0.07), (-0.62, 0.05), (-0.70, 0.03)):
        for x in (-hw, 0.0, hw):
            for zt in (0.60, 0.566):
                mbm.verts.new((x, y, zt))
    bmesh.ops.convex_hull(mbm, input=mbm.verts)
    maw = K.part("WolfMaw", mbm, rig, None, "maw")
    gh = maw.vertex_groups.new(name="head")
    gj = maw.vertex_groups.new(name="jaw")
    for v in maw.data.vertices:
        (gh if v.co.z > 0.582 else gj).add([v.index], 1.0, "REPLACE")
    parts.append(maw)
    return rig, parts

