"""Fight poses for the Ash Wolf rig (conventions in rigkit's pose section). `glow` scales the glow
layer the way the code-drawn creatures do (hotter wind-up, dim opening); `hot` widens the maw's
bloom; `trim` cuts the ruff back.
"""
from rigkit import mirror, with_ as _with


STANCE = {
    "root": {"loc": (0, 0.0, -0.05), "rot": (5, 0, 0)},
    "bones": {"neck": (12, 0, 0), "head": (-16, 0, 0), "jaw": (14, 0, 0),
              "ear.L": (-6, 8, 0), "tail1": (15, 0, 0), "tail2": (-10, 0, 0)},
    "ik": {"ik_fore.L": (0.05, 0.0, 0), "ik_hind.L": (0.04, 0, 0)},
}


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
    "hot": 1.35,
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


POSES["_windup_right"] = mirror(POSES["_windup_left"])
POSES["_strike_right"] = mirror(POSES["_strike_left"])
