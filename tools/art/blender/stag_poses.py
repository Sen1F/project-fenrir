"""Fight poses for the Ember Stag rig (conventions in rigkit's pose section). The stag fights with
single slow charges: it lowers the rack, paws, then drives it at the player. `glow` as for the wolf;
`hot` widens the bloom on the antler tips and blaze; `trim` cuts the mane back from the head.
"""
from rigkit import mirror, with_


# Alert and squared up, head high, one forefoot a little ahead.
STANCE = {
    "root": {"loc": (0, 0, 0), "rot": (0, 0, 0)},
    "bones": {"neck": (-4, 0, 0), "head": (8, 0, 0), "ear.L": (0, 6, 0)},
    "ik": {"ik_fore.L": (0.02, -0.04, 0), "ik_fore.R": (-0.01, 0.02, 0)},
}

# Head dropped to present the rack, weight back on the hind legs, one forefoot pawing.
LOWER = with_(STANCE, root={"loc": (0, 0.07, -0.07), "rot": (7, 0, 0)},
              bones={"neck": (18, 0, 0), "head": (18, 0, 0), "ear.L": (-10, 14, 0)},
              ik={"ik_fore.L": (0.02, -0.16, 0.07), "ik_fore.R": (-0.01, 0.0, 0),
                  "ik_hind.L": (0.02, 0.02, 0)},
              glow="hot", trim=0.5)

# Reared back before the straight charge: rack high, both forehooves off the ground. The side
# wind-ups and the charge itself carry the rack low, so this frame cannot be mistaken for either.
REAR = with_(STANCE, root={"loc": (0, 0.10, 0.02), "rot": (-13, 0, 0)},
             bones={"neck": (10, 0, 0), "head": (16, 0, 0), "ear.L": (-10, 14, 0)},
             ik={"ik_fore.L": (0.03, -0.16, 0.26), "ik_fore.R": (-0.02, -0.10, 0.17),
                 "ik_hind.L": (0.03, 0.02, 0)},
             glow="hot", trim=0.4)

# The charge: body thrown forward, the brow down behind the rack; the head stays at withers height,
# above the shoulders, so the rack tops the outline. The planted hoof stays far enough back to keep
# clear of the bottom edge of the image.
CHARGE = with_(STANCE, root={"loc": (0, -0.46, -0.08), "rot": (6, 0, 0)},
               bones={"neck": (24, 0, 0), "head": (28, 0, 0), "ear.L": (-20, 18, 0)},
               ik={"ik_fore.L": (0.03, -0.52, 0.14), "ik_fore.R": (-0.02, -0.26, 0),
                   "ik_hind.L": (0.02, -0.30, 0)},
               glow=1.0, hot=1.4, trim=0.6)

POSES = {
    "": STANCE,
    "_windup_center": REAR,
    # Rack cocked towards the side the charge will hook from (the viewer's left): that antler low,
    # the face turned with it, weight shifted onto that side. More roll than this stands the
    # other antler upright.
    "_windup_left": with_(LOWER, root={"loc": (-0.13, 0.06, -0.07), "rot": (7, -4, -10)},
                          bones={"neck": (16, 0, -10), "head": (16, -8, -10), "ear.L": (-10, 14, 0)}),
    "_windup_right": None,  # mirrored from left
    "_strike_center": CHARGE,
    # Charging with the rack rolled so its left side leads low across the frame.
    "_strike_left": with_(CHARGE, root={"loc": (0.04, -0.42, -0.08), "rot": (6, -4, -8)},
                          bones={"neck": (22, 0, -12), "head": (26, -10, -12)}),
    "_strike_right": None,
    # Spent after the charge: head hanging, rack low and forward, forelegs splayed.
    "_recover": with_(STANCE, root={"loc": (0, -0.14, -0.06), "rot": (8, 0, 0)},
                      bones={"neck": (44, 0, 0), "head": (12, 0, 0), "ear.L": (-16, 10, 0)},
                      ik={"ik_fore.L": (0.05, -0.18, 0), "ik_fore.R": (-0.05, -0.12, 0)},
                      glow=0.55, trim=0.3),
    # Hurt: knocked back on its haunches, head thrown up and aside so the rack tilts, one
    # forefoot off the ground.
    "_stagger": with_(STANCE, root={"loc": (0.05, 0.08, -0.03), "rot": (-6, 8, -8)},
                      bones={"neck": (-12, 0, -20), "head": (-14, 20, -22), "ear.L": (-14, 12, 0)},
                      ik={"ik_fore.L": (0.03, 0.02, 0), "ik_fore.R": (0.0, -0.02, 0.12)},
                      glow=0.45, trim=0.3),
}
POSES["_windup_right"] = mirror(POSES["_windup_left"])
POSES["_strike_right"] = mirror(POSES["_strike_left"])
