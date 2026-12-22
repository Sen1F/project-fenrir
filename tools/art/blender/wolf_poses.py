"""Fight poses for the Ash Wolf rig.

Every rotation is Euler degrees about world axes, applied at the bone's head on top of its parent:
+x tips a forward-pointing part down, +y leans the top towards the viewer's right, +z turns a
forward-pointing part towards the viewer's right. `root` moves the chest (and everything on it);
`ik` moves the foot targets, so feet stay planted unless a pose lifts them. `glow` scales the glow
layer the same way the code-drawn creatures do (hotter wind-up, dim opening).
"""
import math

from mathutils import Euler, Vector

STANCE = {
    "root": {"loc": (0, 0.0, -0.05), "rot": (5, 0, 0)},
    "bones": {"neck": (12, 0, 0), "head": (-16, 0, 0), "jaw": (14, 0, 0),
              "ear.L": (-6, 8, 0), "tail1": (15, 0, 0), "tail2": (-10, 0, 0)},
    "ik": {"ik_fore.L": (0.05, 0.0, 0), "ik_hind.L": (0.04, 0, 0)},
}


def _with(base, **over):
    """Copy of `base` with some bones, IK targets or root values replaced."""
    out = dict(base)
    out.update({"root": dict(base["root"]), "bones": dict(base["bones"]), "ik": dict(base["ik"])})
    for k, v in over.items():
        if k in ("bones", "ik"):
            out[k].update(v)
        elif k == "root":
            out["root"].update(v)
        else:
            out[k] = v
    return out


# Wind-ups and strikes keep the head and ears up out of a trimmed ruff, and the forelegs set wide of
# the chest, so the outline reads as a wolf with no glow at all.
CROUCH = _with(STANCE, root={"loc": (0, 0.06, -0.13), "rot": (9, 0, 0)},
               bones={"neck": (-14, 0, 0), "head": (-6, 0, 0), "jaw": (20, 0, 0),
                      "ear.L": (-6, 12, 0)},
               ik={"ik_fore.L": (0.13, 0, 0), "ik_hind.L": (0.05, 0, 0)}, glow="hot", trim=0.6)

# A lunge, not a rear: chest low and level, neck stretched forward, the head turned a little off
# the axis so the open jaw shows in three-quarter and cuts the outline.
LUNGE = {
    "root": {"loc": (0, -0.70, -0.20), "rot": (3, 0, 0)},
    "bones": {"neck": (-28, 0, -8), "head": (0, -10, -16), "jaw": (44, 0, 0),
              "ear.L": (-22, 14, 0), "paw.L": (-75, 0, 0), "tail1": (30, 0, 0), "tail2": (20, 0, 0),
              "back": (-6, 0, 0)},
    "ik": {"ik_fore.L": (0.16, -1.0, 0.26), "ik_hind.L": (0.03, -0.30, 0)},
    "glow": 1.0,
    "maw": 1.35,
    "trim": 0.7,
}

POSES = {
    "": STANCE,
    "_windup_center": CROUCH,
    # Coiled towards the side the strike will come from: weight shifted and leaning that way,
    # the head counter-turned so the eyes stay on the player.
    "_windup_left": _with(CROUCH, root={"loc": (-0.13, 0.05, -0.12), "rot": (8, -7, -7)},
                          bones={"neck": (0, 0, 2), "head": (-14, -4, 9), "jaw": (20, 0, 0),
                                 "ear.L": (-6, 12, 0)},
                          ik={"ik_fore.L": (0.06, 0, 0), "ik_fore.R": (-0.17, 0.02, 0)}),
    "_windup_right": None,  # mirrored from left
    "_strike_center": LUNGE,
    # Lunging low from the viewer's left, both forepaws ahead of the head, which is turned in
    # three-quarter towards the strike side so its open jaw stands out of the outline.
    "_strike_left": _with(LUNGE, root={"loc": (0.06, -0.62, -0.20), "rot": (3, -6, -6)},
                          bones={"neck": (-28, 0, -16), "head": (0, -14, -22)},
                          ik={"ik_fore.L": (0.20, -0.94, 0.26), "ik_fore.R": (0.0, -0.90, 0.22),
                              "ik_hind.L": (0.04, -0.28, 0), "ik_hind.R": (-0.06, -0.28, 0)}),
    "_strike_right": None,
    # Landed and open: head low, jaws slack, weight sunk forward.
    "_recover": _with(STANCE, root={"loc": (0, -0.10, -0.08), "rot": (7, 0, 0)},
                      bones={"neck": (22, 0, 0), "head": (-4, 0, 0), "jaw": (6, 0, 0),
                             "ear.L": (-14, 10, 0), "tail1": (-5, 0, 0)},
                      ik={"ik_fore.L": (0.04, -0.12, 0)}, glow=0.55),
    # Hurt: knocked back and leaning onto one foreleg, the other lifted, head snapped up and away.
    # The chest stays level so it reels rather than rears.
    "_stagger": _with(STANCE, root={"loc": (0.07, 0.10, -0.05), "rot": (2, 9, -10)},
                      bones={"neck": (6, 0, -22), "head": (-12, 14, -20), "jaw": (14, 0, 0),
                             "ear.L": (-30, 20, 0), "tail1": (-10, 0, 0)},
                      ik={"ik_fore.L": (0.06, 0.02, 0), "ik_fore.R": (0.04, -0.02, 0.15)}, glow=0.45,
                      trim=0.5),
}


def _mirror(p):
    p = symmetric(p)

    def m3(v):
        return (v[0], -v[1], -v[2])

    def mloc(v):
        return (-v[0], v[1], v[2])

    def mname(n):
        return n[:-2] + (".R" if n.endswith(".L") else ".L") if n[-2:] in (".L", ".R") else n

    out = dict(p)
    out.update({"root": {"loc": mloc(p["root"]["loc"]), "rot": m3(p["root"]["rot"])},
                "bones": {mname(k): m3(v) for k, v in p["bones"].items()},
                "ik": {mname(k): mloc(v) for k, v in p["ik"].items()}})
    return out


def symmetric(p):
    """Fill in a missing side from the named one (most poses only name the left)."""
    out = dict(p)
    out.update({"bones": dict(p["bones"]), "ik": dict(p["ik"])})
    for key, mirror_vec in (("bones", lambda v: (v[0], -v[1], -v[2])), ("ik", lambda v: (-v[0], v[1], v[2]))):
        for n, v in list(p[key].items()):
            if n[-2:] in (".L", ".R"):
                other = n[:-2] + (".R" if n.endswith(".L") else ".L")
                if other not in p[key]:
                    out[key][other] = mirror_vec(v)
    return out


POSES["_windup_right"] = _mirror(POSES["_windup_left"])
POSES["_strike_right"] = _mirror(POSES["_strike_left"])


def apply(rig, pose):
    """Reset the rig and set one pose. World-axis values are converted into each bone's space."""
    pose = symmetric(pose)
    for pb in rig.pose.bones:
        pb.location = (0, 0, 0)
        pb.rotation_euler = (0, 0, 0)
    for name, rot in list(pose["bones"].items()) + [("chest", pose["root"]["rot"])]:
        pb = rig.pose.bones[name]
        b = pb.bone.matrix_local.to_3x3()
        rw = Euler([math.radians(a) for a in rot], "XYZ").to_matrix()
        pb.rotation_euler = (b.inverted() @ rw @ b).to_euler("XYZ")
    moves = list(pose["ik"].items()) + [("chest", pose["root"]["loc"])]
    for name, d in moves:
        pb = rig.pose.bones[name]
        pb.location = pb.bone.matrix_local.to_3x3().inverted() @ Vector(d)
