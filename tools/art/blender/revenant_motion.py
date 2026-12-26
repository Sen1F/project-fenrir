"""The Ash Revenant's fighting: held poses and every clip, as keys for duelist_motion.

Sides are the player's. Channels (angles in degrees, lengths in metres):
  h hips offset, hr hips (pitch, roll, yaw), c chest (pitch, roll, yaw), n head on top of its aim,
  look how firmly the eyes hold the player, L/R feet (x, y, lift, yaw, heel), g grip from the upper
  chest, b blade (turn, height, roll), l free left hand, lw left hand on the grip, lc its curl,
  e elbow swing, travel distance behind its mark, pierce lets the blade enter the ground, at and lat
  hold the grip and the free hand at a point of the world (x, y, z, how firmly).

Hips first, then shoulders, then steel; every blow drops the hips into the contact and swings the
chest through at least a right angle, and no blow shares its first third with another.

The bodies of the cuts start from revenant_takes.json (sources in tools/art/CREDITS.md); thrust,
blade paths and everything else are keyed here.
"""
import json
import math
import os

import numpy as np

from duelist_motion import Clip, Curve, key, smooth
from duelist_rig import show_flat

FOOT_L, FOOT_R = (0.22, -0.42, 0, 10, 0), (-0.29, 0.40, 0, -42, 4)

# Ready: left shoulder to the player, blade low and across, the left claw half raised.
READY = dict(h=(0.0, 0.02, -0.21), hr=(7, 0, -28), c=(27, -2, -22), n=(2, 3, 0), look=0.9,
             L=FOOT_L, R=FOOT_R, g=(-0.42, -0.16, -0.50), b=(-10, -36, 62), l=(0.44, -0.34, -0.34),
             lw=0, lo=(10, -20), lc=0.3, e=(0, 0), travel=0, pierce=0, at=(0, 0, 0, 0), lat=(0, 0, 0, 0))
# Guard: both hands low, the blade laid across the body from hip to the far shoulder.
GUARD = dict(READY, h=(0.0, 0.07, -0.24), hr=(4, 0, -14), c=(18, 0, -10), n=(4, 0, 0),
             g=(-0.04, -0.35, -0.29), b=(74, 58, 0), lw=1, e=(10, 6))
# Open: thrown back on the rear leg, arms wide, chest bare.
OPEN = dict(READY, h=(-0.05, 0.13, -0.19), hr=(-9, -5, -8), c=(-15, -11, -2), n=(-10, -14, -10), look=0.25,
            L=(0.28, -0.32, 0, 18, 0), R=(-0.33, 0.42, 0, -44, 0), g=(-0.62, 0.00, -0.44),
            b=(-62, -32, 40), l=(0.62, -0.06, -0.24), lw=0, lo=(-10, 10), lc=0.12, e=(-10, -10))

S, G, O = READY, GUARD, OPEN
two_pi = 2 * math.pi


def breathe(ch, amount, turns=1):
    def f(p):
        a = math.sin(two_pi * p * turns)
        b = math.sin(two_pi * p * turns - 0.9)
        d = math.sin(two_pi * p + 0.6) - math.sin(0.6)
        a0, b0 = 0.0, math.sin(-0.9)
        return ch(amount * (a - a0), amount * (b - b0), amount * d)
    return f


def wave(p, turns, late=0.0):
    return math.sin(two_pi * (p * turns - late)) + math.sin(two_pi * late)


def idle_sway(p):
    """Two breaths to one slow shift of the weight from the rear leg to the front and back; the
    shoulders answer late, the hanging blade last."""
    shift, breath = wave(p, 1), wave(p, 2)
    return dict(h=(0.045 * shift, -0.035 * wave(p, 1, 0.04), -0.014 * breath - 0.012 * shift * shift),
                hr=(0.8 * breath, 2.2 * shift, 4 * wave(p, 1, 0.05)),
                c=(-3.0 * wave(p, 2, 0.04), -1.6 * wave(p, 1, 0.08), 5 * wave(p, 1, 0.12)),
                n=(2.2 * wave(p, 2, 0.12), 3.0 * wave(p, 1, 0.18), 0), g=(-0.02 * wave(p, 1, 0.10), 0.02 * wave(p, 1, 0.12), 0.022 * wave(p, 2, 0.08)),
                b=(8 * wave(p, 1, 0.20), 3.5 * wave(p, 2, 0.16), 5 * wave(p, 1, 0.22)),
                l=(0.02 * wave(p, 2, 0.08), -0.035 * wave(p, 1, 0.12), 0.04 * wave(p, 2, 0.10)), lc=0.13 * wave(p, 2, 0.12),
                R=(0, 0, 0, 0, 5 * max(0.0, shift)))


guard_sway = breathe(lambda a, b, d: dict(
    h=(0.018 * d, 0, -0.012 * a), hr=(0, 0.6 * d, 2 * d), c=(-1.8 * a, 0.6 * d, 2.4 * b),
    g=(0.012 * d, 0, 0.012 * b), b=(2.5 * d, 1.8 * b, 0)), 1.0)
open_sway = breathe(lambda a, b, d: dict(
    h=(0.045 * d, 0.02 * a, -0.025 * b), hr=(2 * a, 3 * d, 3 * d), c=(5.5 * a, 5 * d, 5 * b),
    n=(8 * b, 9 * d, 4 * a), g=(0.02 * d, 0, 0.03 * b), b=(4 * b, 0, 0), l=(0.03 * d, 0.03 * a, 0.06 * b)), 1.0)


def flat(turn, height, near=0.0):
    """A blade key held flat to the player, so its glowing outline shows."""
    return turn, height, show_flat(turn, height, near)


def foot(base, x=None, y=None, lift=None, yaw=None, heel=None):
    return tuple(b if v is None else v for b, v in zip(base, (x, y, lift, yaw, heel)))


def behind(base, travel):
    return foot(base, y=base[1] + travel)


L, R_ = FOOT_L, FOOT_R


TAKES = json.load(open(os.path.join(os.path.dirname(os.path.abspath(__file__)), "revenant_takes.json")))


def spin(v, deg):
    a = math.radians(deg)
    c, s = math.cos(a), math.sin(a)
    return np.array((v[0] * c - v[1] * s, v[0] * s + v[1] * c, v[2]))


def mend(values, wanted):
    """Shift a sampled channel so that it passes through a few wanted values, spreading each
    correction smoothly to the next. wanted: {index: (value or None per component)}"""
    values = np.array(values, float)
    for k in range(values.shape[1]):
        at = {i: w[k] - values[i][k] for i, w in wanted.items() if w[k] is not None}
        if at:
            cv = Curve(sorted(at), [[at[i]] for i in sorted(at)], False)
            values[:, k] += [cv.at(i)[0] for i in range(len(values))]
    return values


def widened(feet):
    """The skirt hides a narrow stance: the same steps, set further apart."""
    return {f: (None if v[0] is None else v[0] * 1.3, *v[1:]) for f, v in feet.items()}


def take(name, hit, first, last, yaw, lean, go, sink, step, fix, arm=True):
    """Body motion of a sampled cut, reshaped: {frame relative to contact: channels}.

    hit: its sample at contact. yaw, lean (pitch, roll), go and sink scale the turn, the lean, the
    ground covered and the drop; step scales how high a foot is lifted. fix: values it must pass."""
    t = {k: np.array(v, float) for k, v in TAKES[name].items()}
    for ch in ("h", "hr", "c"):  # the original leaps between two frames at the blow; a heavy body cannot
        for _ in range(2):
            t[ch][1:-1] = (t[ch][:-2] + 2 * t[ch][1:-1] + t[ch][2:]) / 4
    t = {k: v[hit + first:hit + last + 1] for k, v in t.items()}
    for ch in ("hr", "c", "L", "R"):  # whole turns left over from the original's spins
        k = 3 if ch in "LR" else 2
        t[ch][:, k] -= 360 * round(TAKES[name][ch][hit][k] / 360)
    turned = t["c"][:, 2] * (yaw - 1)
    for ch in ("hr", "c"):
        t[ch] = t[ch] * (lean[0], lean[1], yaw)
    for ch in ("g", "l"):
        t[ch] = np.array([spin(v, a) for v, a in zip(t[ch], turned)])
    t["h"] = t["h"] * (0.7, go, sink)
    for ch in "LR":
        t[ch] = t[ch] * (0.8, go, step, yaw * 0.8, 1)
    fix = dict(fix, L=widened(fix["L"]), R=widened(fix["R"]))
    use = ["h", "hr", "c", "L", "R"] + (["g", "l"] if arm else [])
    for ch in use:
        t[ch] = mend(t[ch], {i - first: v for i, v in fix.get(ch, {}).items()})
    for ch in "LR":
        t[ch][:, 2] = np.maximum(0, t[ch][:, 2])
        t[ch][:, 4] = np.maximum(-10, t[ch][:, 4])  # toes tipped up further would push the heel into the ground
        for k in (0, 1):  # a planted foot stays where it was put
            at = {i: v[k] for i, v in fix[ch].items() if v[k] is not None}
            cv = Curve(sorted(at), [[at[i]] for i in sorted(at)], False)
            t[ch][:, k] = [cv.at(first + i)[0] for i in range(last - first + 1)]
    return {first + i: {ch: t[ch][i] for ch in use} for i in range(last - first + 1)}


# When each part moves within a gather or a settle, as fractions of it: nothing sets off together
# and nothing arrives together.
WIND = {"h": (0.0, 0.66), "hr": (0.02, 0.74), "c": (0.05, 0.88), "g": (0.05, 0.96), "b": (0.02, 1.0), "l": (0.04, 0.92),
        "R": (0.12, 0.58), "L": (0.50, 0.88)}
SETTLE = {"h": (0.0, 0.70), "hr": (0.0, 0.76), "c": (0.02, 0.86), "g": (0.03, 0.93), "b": (0.0, 1.0), "l": (0.02, 0.88),
          "R": (0.16, 0.54), "L": (0.56, 0.84)}


def travel_keys(a, b, f0, f1, when, via=None, over=0.05, dip=0.0, creep=0.0):
    """Keys that carry the body from pose a to pose b, each channel in its own window, passing the
    `via` values ({channel: {fraction: value}}) and running a little past the end before it rests, or
    with `creep`, stopping that share short of it and closing the rest slowly, like a spring wound."""
    n, keys, via = f1 - f0, [], via or {}
    for ch, (w0, w1) in when.items():
        p, q = np.atleast_1d(np.array(a[ch], float)), np.atleast_1d(np.array(b[ch], float))
        s, e = f0 + w0 * n, f0 + w1 * n
        keys += [key(f0, **{ch: p}), key(s, **{ch: p + (q - p) * 0.02 * (w0 > 0)})]
        if ch in "LR":
            far = math.hypot(*(q - p)[:2])
            if far > 0.05:
                up = (p + q) / 2
                up[2] = min(0.11, 0.05 + far * 0.10)
                up[4] = max(p[4], q[4]) * 0.4 + 16
                keys += [key(s + (e - s) * 0.52, **{ch: up})]
            keys += [key(e, **{ch: q}), key(f1, **{ch: q})]
            continue
        for at, v in via.get(ch, {}).items():
            keys.append(key(f0 + at * n, **{ch: v}))
        if ch == "h" and dip:
            mid = p + (q - p) * 0.55
            mid[2] = min(p[2], q[2]) - dip
            keys.append(key(s + (e - s) * 0.5, h=mid))
        if e < f1 - 0.5:
            keys += [key(e, **{ch: q + (q - p) * (-creep if creep else over)}), key(f1, **{ch: q})]
        else:
            keys.append(key(f1, **{ch: q}))
    return keys


class Blow:
    def __init__(self, name, contact, linked, tail, chain, strike, blade, via, head, two=False, link_fix=None, drive=None, **info):
        """strike: {frame relative to contact: channels}; blade: the same for (turn, height, roll);
        via: blade and grip on the way up; linked: contact when entered from another blow; drive: how
        many frames the feet and the body run ahead of the blade."""
        self.drive = drive
        self.name, self.contact, self.linked, self.tail, self.chain = name, contact, linked, tail, chain
        self.strike, self.blade, self.via, self.head, self.two = strike, blade, via, head, two
        self.link_fix, self.info = {ch: widened(v) for ch, v in (link_fix or {}).items()}, info


def near(turn, to):
    return turn + 360 * round((to - turn) / 360)


def blow_keys(b, start, contact, turn, link=False):
    first = min(b.strike)
    top = {ch: np.array(v, float) for ch, v in b.strike[first].items()}
    top["b"] = np.array(b.blade[min(b.blade)], float)
    start = {ch: np.array(v, float) for ch, v in start.items()}
    start["b"] = np.array((near(turn, top["b"][0] + b.info.get("way", 0)), *start["b"][1:]))
    strike = {f: dict(v) for f, v in b.strike.items()}
    if link:  # a foot already in front is drawn back only a little before it stamps
        for ch, wanted in b.link_fix.items():
            fr = sorted(f for f in strike if f <= 0)
            # The step still ends where the blow has it: without this the correction would run on
            # through the landing and drive the heel into the ground.
            wanted = {0: tuple(strike[0][ch]), **wanted}
            vals = mend([strike[f][ch] for f in fr], {fr.index(f): v for f, v in wanted.items()})
            vals[:, 4] = np.clip(vals[:, 4], -6, 60)
            for f, v in zip(fr, vals):
                strike[f][ch] = v
        top.update({ch: strike[first][ch] for ch in b.link_fix})
    # A front foot left far out by a lunge is drawn in at once, before the hips leave it behind.
    wind = dict(WIND, L=(0.14, 0.56), R=(0.58, 0.88)) if start["L"][1] < -0.8 else WIND
    if not link:
        wind = dict(wind, **b.info.get("wind", {}))
    via = {} if link else b.via
    keys = travel_keys(start, top, 0, contact + first, wind, via, dip=0.0 if "h" in via else 0.04, creep=0.16)
    if link:  # the grip is carried round by the chest: it goes from place to place as the body sees them
        turn = {f: v["c"] for f, v in keys if "c" in v}
        turn = Curve(sorted(turn), [turn[f] for f in sorted(turn)], False)
        p, q = (spin(start["g"], -start["c"][2]), spin(top["g"], -top["c"][2]))
        end = contact + first
        for f in range(2, end - 1, 2):
            w = smooth((f / end - 0.05) / 0.93)
            m = p + (q - p) * w
            if m[2] < 0.25:
                m[1] = min(m[1], -0.40 * max(0.0, 1 - abs(m[0]) / 0.34) ** 0.5)  # clear of the ribs
            keys.append(key(f, g=spin(m, turn.at(f)[2])))
    for f, v in strike.items():
        keys.append(key(contact + f, **v))
    for f, v in b.blade.items():
        keys.append(key(contact + f, b=v))
    hold = 1.0 if b.two else 0.0
    keys += [key(0, lw=start["lw"], look=start["look"], n=start["n"], e=start["e"], lo=start["lo"], lc=start["lc"]),
             key((contact + first) * 0.75, lw=hold), key(contact, lw=hold), key(contact + b.chain, lw=hold),
             key((contact + first) * 0.7, look=0.97, e=b.head.get("e", (0, 0)), lo=(0, 0), lc=0.9 if b.two else 0.12),
             key(contact + b.chain, look=0.95, lo=(0, 0), lc=0.9 if b.two else 0.2, e=(0, 0))]
    if b.info.get("buried"):
        keys += [key(contact, pierce=0), key(contact + 2, pierce=b.info["buried"]), key(contact + max(b.strike), pierce=b.info["buried"])]
    if start["pierce"].max() > 0:
        keys += [key(0, pierce=start["pierce"]), key(5, pierce=0)]
    n0, n1 = np.array(start["n"], float), np.array(b.head["n"][min(b.head["n"])], float)
    keys.append(key((contact + first) * 0.62, n=(n0 + n1) / 2 - (5, 0.8 * n1[1], 0.8 * n1[2])))  # the head sinks, then rises to aim
    for f, v in b.head["n"].items():
        keys.append(key(contact + f, n=v))
    return keys


def settle(b, contact):
    """From the end of the cut back to the ready stance: weight first, steel last."""
    last = max(b.strike)
    end = {ch: np.array(v, float) for ch, v in b.strike[last].items()}
    end["b"] = np.array(b.blade[max(b.blade)], float)
    rest = dict(S, b=(near(S["b"][0], end["b"][0] - b.info.get("way", 0) * 0), *S["b"][1:]))
    f0, f1 = contact + last, contact + b.tail
    low = np.array(S["c"], float)
    back = {"c": {0.60: low + (10, 0, 0)}, **b.info.get("back", {})}  # stays down behind the blade until its feet are home
    keys = travel_keys(end, rest, f0, f1, dict(SETTLE, **b.info.get("steps", {})), back, over=0.04,
                       dip=0.0 if "h" in back else 0.07)
    if b.info.get("buried"):
        keys += [key(f0, pierce=b.info["buried"]), key(f0 + (f1 - f0) * 0.30, pierce=0)]
    if "eyes" in b.info:
        keys.append(key(f0 + (f1 - f0) * 0.40, n=b.info["eyes"]))
    return keys + [key(f0 + (f1 - f0) * 0.25, lw=1.0 if b.two else 0.0), key(f0 + (f1 - f0) * 0.6, lw=0.0),
                   key(f0 + (f1 - f0) * 0.8, lc=S["lc"], lo=S["lo"])]


N = None
# Across to the player's right: coiled right round over the rear leg, then thrown over a passing
# step of the right foot, one-handed, the left arm flung back against it.
CUT_LEFT = take("across_right", 11, -5, 8, 0.56, (0.62, 0.60), 0.42, 0.85, 1.6, {
    "h": {-5: (-0.10, 0.13, -0.27), -3: (-0.06, 0.02, N), 0: (0.02, -0.30, -0.27), 2: (0.05, -0.42, -0.30), 8: (0.05, -0.44, -0.29)},
    "L": {-5: (0.18, -0.36, 0, -24, 0), 0: (0.23, -0.36, 0, 18, 12), 8: (0.24, -0.35, 0, 44, 26)},
    "R": {-5: (-0.27, 0.32, 0, -58, 4), -4: (-0.27, 0.32, 0, N, N), -3: (-0.26, 0.28, 0.03, N, N), -1: (N, N, 0.10, N, N), 0: (-0.18, -0.52, 0.01, -6, 0), 1: (-0.14, -0.62, 0, 6, 0),
          8: (-0.12, -0.62, 0, 14, 0)},
    "g": {-5: (-0.40, 0.18, 0.06), -4: (-0.43, 0.17, 0.05), -3: (-0.50, 0.08, 0.04), -2: (-0.55, -0.12, 0.02), -1: (-0.42, -0.44, -0.03), 0: (-0.10, -0.58, -0.08), 2: (0.46, -0.34, -0.22), 8: (0.44, 0.02, -0.26)},
    "l": {-5: (0.30, -0.52, 0.0), -4: (0.34, -0.50, 0.0), -3: (0.46, -0.40, -0.04), -2: (0.58, -0.20, -0.09), -1: (0.62, 0.04, -0.13), 0: (0.54, 0.26, -0.18),
          1: (0.38, 0.42, -0.22), 2: (0.22, 0.50, -0.26), 3: (0.10, 0.52, -0.30), 8: (0.02, 0.46, -0.36)},
})
CUT_RIGHT = take("across_left", 11, -5, 8, 0.62, (0.52, 0.50), 0.42, 0.85, 1.0, {
    "h": {-5: (0.09, -0.22, -0.26), 0: (0.0, -0.40, -0.31), 3: (-0.05, -0.44, -0.30), 8: (-0.05, -0.43, -0.30)},
    "L": {-5: (0.24, -0.34, 0, 40, 10), 0: (0.24, -0.34, 0, 12, 24), 8: (0.23, -0.33, 0, 4, 34)},
    "R": {-5: (-0.14, -0.56, 0, 12, 0), 8: (-0.18, -0.62, 0, -12, 0)},
    "g": {-5: (0.34, -0.12, 0.10), -4: (0.36, -0.13, 0.09), -3: (0.38, -0.20, 0.06), -2: (0.36, -0.34, 0.02), -1: (0.20, -0.50, -0.03), 0: (-0.15, -0.52, -0.08), 2: (-0.60, -0.24, -0.05), 8: (-0.56, 0.12, 0.04)},
    "l": {-5: (0.36, 0.06, -0.40), -4: (0.32, -0.04, -0.40), -3: (0.26, -0.20, -0.40), -2: (0.24, -0.36, -0.38), -1: (0.30, -0.42, -0.36), 0: (0.42, -0.36, -0.33), 1: (0.54, -0.24, -0.28), 3: (0.60, -0.14, -0.20), 8: (0.56, -0.20, -0.28)},
})
CUT_LOW = take("low_left", 11, -6, 8, 0.58, (0.55, 0.55), 0.40, 1.0, 1.4, {
    "h": {-6: (0.08, 0.10, -0.42), -2: (0.04, -0.06, -0.46), 0: (0.0, -0.26, -0.48), 3: (-0.05, -0.36, -0.48), 8: (-0.05, -0.34, -0.46)},
    "hr": {-6: (10, N, N), 0: (14, N, N), 8: (12, N, N)},
    "c": {-6: (32, 16, N), 0: (42, 2, N), 3: (34, -14, N), 8: (30, -16, N)},
    "L": {-6: (0.26, -0.06, 0, 34, 0), -4: (0.26, -0.06, 0.02, N, N), -1: (N, N, 0.09, N, N), 0: (0.28, -0.62, 0.01, 12, 0), 1: (0.29, -0.70, 0, 8, 0), 8: (0.29, -0.70, 0, 4, 0)},
    "R": {-6: (-0.24, 0.24, 0, -10, 8), 0: (-0.24, 0.26, 0, -30, 34), 8: (-0.24, 0.26, 0, -44, 46)},
    "g": {-6: (0.40, -0.14, -0.38), -4: (0.42, -0.14, -0.39), -3: (0.42, -0.22, -0.40), -2: (0.38, -0.36, -0.42), -1: (0.24, -0.47, -0.42), 0: (-0.08, -0.51, -0.42), 1: (-0.34, -0.40, -0.42), 2: (-0.48, -0.22, -0.40), 4: (-0.44, 0.08, -0.38), 8: (-0.38, 0.20, -0.36)},
    "l": {-6: (0.30, 0.20, -0.42), 0: (0.44, -0.14, -0.30), 8: (0.56, -0.26, -0.18)},
})
CUT_DOWN = take("down", 15, -6, 9, 0.30, (0.95, 0.12), 0.49, 1.0, 0.35, {
    "h": {-6: (0.0, 0.14, -0.04), -4: (0.0, 0.10, 0.03), -2: (0.0, -0.08, -0.02), 0: (0.0, -0.30, -0.26), 2: (0.0, -0.38, -0.40), 5: (0.0, -0.37, -0.50), 9: (0.0, -0.36, -0.47)},
    "hr": {-6: (-9, 3, -36), -3: (-6, 2, -14), 0: (14, 0, 10), 2: (20, -2, 20), 9: (19, -2, 22)},
    "c": {-6: (-17, -7, -32), -4: (-19, -7, -30), -1: (8, -2, -8), 0: (28, 1, 4), 2: (52, 6, 20), 5: (57, 5, 21), 9: (54, 6, 17)},
    "L": {-6: (0.18, -0.34, 0, 4, 0), 0: (0.19, -0.34, 0, 14, 26), 9: (0.19, -0.33, 0, 18, 42)},
    "R": {-6: (-0.25, 0.30, 0.0, -34, 20), -4: (-0.25, 0.30, 0.03, N, N), -2: (N, N, 0.15, N, N), 0: (-0.20, -0.60, 0.0, -4, 0), 9: (-0.20, -0.62, 0, -2, 0)},
}, arm=False)
CUT_HEAVY = take("down", 15, -9, 12, 0.34, (1.0, 0.15), 0.49, 1.0, 0.75, {
    "h": {-9: (0.0, 0.34, -0.16), -6: (0.0, 0.26, -0.10), -3: (0.0, 0.02, 0.06), -2: (0.0, -0.08, 0.0), -1: (0.0, -0.19, -0.13), 0: (0.0, -0.30, -0.29), 1: (0.0, -0.37, -0.43),
          2: (0.0, -0.40, -0.52), 5: (0.0, -0.39, -0.46), 12: (0.0, -0.38, -0.50)},
    "hr": {-9: (-8, 3, -36), -4: (-10, 2, -20), 0: (20, 0, 10), 2: (28, -2, 20), 12: (26, -2, 22)},
    "c": {-9: (-22, -8, -30), -4: (-26, -8, -28), -3: (-20, -7, -25), -2: (-6, -4, -17), -1: (14, -2, -8), 0: (36, 1, 4), 1: (55, 4, 14), 2: (67, 6, 20), 5: (57, 5, 21), 12: (64, 6, 17)},
    "L": {-9: (0.20, -0.10, 0, 6, 0), 0: (0.21, -0.20, 0, 14, 34), 12: (0.21, -0.18, 0, 18, 56)},
    "R": {-9: (-0.26, 0.42, 0.0, -36, 16), -5: (-0.26, 0.42, 0.04, N, N), -3: (N, N, 0.26, N, N), 0: (-0.22, -0.66, 0.0, -6, 0), 12: (-0.22, -0.68, 0, -4, 0)},
}, arm=False)


def grips(strike, keys):
    """The same cut with some channels on an arc of their own: the hands of a two-handed one, say."""
    cv = {ch: Curve(sorted(k), [k[f] for f in sorted(k)], False) for ch, k in keys.items()}
    return {f: dict(v, **{ch: c.at(f) for ch, c in cv.items()}) for f, v in strike.items()}


# The two flat cuts in which the sample turned hips and chest together, or the chest first: here the
# hips open, the chest is dragged after them, and the arm after the chest.
CUT_LEFT = grips(CUT_LEFT, {
    "hr": {-5: (2, -3, -58), -4: (4, -3, -51), -3: (8, -1, -30), -2: (11, 3, 0), -1: (12, 6, 27), 0: (10, 6, 45), 1: (7, 3, 55), 2: (6, 0, 60), 4: (6, -3, 65), 8: (3, -2, 67)},
    "c": {-5: (-4, -32, -56), -4: (-1, -30, -53), -3: (2, -25, -42), -2: (8, -15, -16), -1: (17, 3, 23), 0: (21, 17, 60), 1: (15, 18, 82), 2: (6, 14, 93), 4: (-7, 7, 102), 8: (-15, 4, 103)}})
CUT_LOW = grips(CUT_LOW, {
    "hr": {-6: (10, 2, 58), -5: (10, 2, 55), -4: (11, 2, 44), -3: (12, 2, 23), -2: (13, 2, -1), -1: (14, 3, -20), 0: (14, 4, -33), 1: (15, 5, -41), 2: (16, 5, -46), 4: (16, 4, -53), 8: (13, 0, -64)},
    "c": {-6: (33, 16, 75), -5: (38, 17, 73), -4: (41, 17, 66), -3: (44, 16, 50), -2: (47, 13, 24), -1: (48, 7, -8), 0: (43, 1, -38), 1: (38, -5, -58), 2: (35, -10, -70), 4: (35, -16, -80), 8: (31, -17, -92)},
    "l": {-6: (0.30, 0.20, -0.42), -4: (0.36, 0.17, -0.42), -2: (0.50, 0.02, -0.36), 0: (0.50, -0.22, -0.30), 2: (0.48, -0.32, -0.25), 8: (0.54, -0.28, -0.18)}})
CUT_DOWN = grips(CUT_DOWN, {
    "g": {-6: (-0.07, -0.08, 0.50), -4: (-0.08, 0.00, 0.54), -3: (-0.07, -0.08, 0.58), -2: (-0.06, -0.26, 0.56), -1: (-0.05, -0.46, 0.36),
          0: (-0.05, -0.55, 0.02), 1: (-0.04, -0.54, -0.28), 2: (-0.03, -0.50, -0.44), 5: (-0.03, -0.49, -0.37), 9: (-0.03, -0.48, -0.39)},
    "l": {-6: (0.1, -0.3, 0.3), 9: (0.1, -0.4, -0.4)}})
CUT_HEAVY = grips(CUT_HEAVY, {
    "g": {-9: (-0.06, -0.04, 0.52), -5: (-0.07, 0.03, 0.55), -3: (-0.07, -0.06, 0.60), -2: (-0.06, -0.24, 0.58), -1: (-0.05, -0.46, 0.38),
          0: (-0.05, -0.56, -0.02), 1: (-0.04, -0.55, -0.34), 2: (-0.03, -0.52, -0.42), 5: (-0.03, -0.49, -0.40), 12: (-0.03, -0.50, -0.43)},
    "l": {-9: (0.1, -0.3, 0.3), 12: (0.4, -0.36, -0.36)}})
# The thrust: side-on behind a level point, the left claw aimed; the rear leg drives a long lunge.
_thrust = {
    "h": {-6: (-0.04, 0.26, -0.27), -4: (-0.03, 0.20, -0.30), -2: (0.0, -0.06, -0.27), 0: (0.02, -0.30, -0.33), 2: (0.03, -0.42, -0.40),
          4: (0.03, -0.43, -0.41), 10: (0.02, -0.40, -0.38)},
    "hr": {-6: (-2, -5, -66), -4: (2, -3, -52), -2: (8, 0, -18), 0: (14, 2, 14), 2: (17, 3, 26), 10: (15, 2, 20)},
    "c": {-6: (2, -14, -92), -4: (4, -12, -90), -2: (14, -4, -52), 0: (24, 2, 30), 2: (32, 6, 62), 4: (31, 6, 64), 10: (27, 4, 50)},
    "g": {-6: (-0.22, 0.40, 0.02), -4: (-0.24, 0.43, 0.02), -2: (-0.32, 0.02, -0.04), -1: (-0.24, -0.44, -0.04), 0: (-0.06, -0.72, 0.0),
          1: (0.0, -0.80, 0.0), 3: (0.02, -0.79, -0.02), 10: (-0.02, -0.70, -0.06)},
    "l": {-6: (0.06, -0.70, 0.10), -4: (0.08, -0.70, 0.08), -2: (0.40, -0.40, -0.06), 0: (0.58, 0.10, -0.20), 2: (0.40, 0.42, -0.22), 10: (0.40, 0.34, -0.30)},
    "L": {-6: (0.22, -0.36, 0, 8, -10), -4: (0.22, -0.40, 0.06, 8, -16), -2: (0.22, -0.66, 0.13, 6, -16), 0: (0.21, -0.94, 0.0, 4, 0), 10: (0.21, -0.94, 0, 4, 0)},
    "R": {-6: (-0.29, 0.36, 0, -52, 0), -2: (-0.29, 0.36, 0, -40, 26), 0: (-0.29, 0.34, 0, -24, 44), 2: (-0.29, 0.26, 0, -14, 54), 10: (-0.29, 0.26, 0, -14, 52)},
}
LUNGE = grips({f: {} for f in range(-6, 11)}, _thrust)

BLOWS = [
    Blow("left", 25, 18, 37, 7, CUT_LEFT,
         {-5: (*flat(-150, 46, 10),), -4: (-163, 38, 53), -3: (-164, 28, 60), -2: (-136, 18, 72), -1: (-78, 9, 82), 0: (-6, 2, 88),
          1: (62, -5, 92), 2: (104, -9, 94), 4: (136, -10, 95), 6: (147, -8, 94), 8: (145, -11, 92)},
         {"b": {0.26: (-34, -22, 58), 0.56: flat(-88, 28, 20), 0.82: flat(-130, 50, 10)}, "g": {0.54: (-0.50, -0.02, -0.06)}},
         {"n": {-5: (4, 6, 6), 0: (-6, 0, 0), 4: (-6, -8, 0), 8: (-4, -6, 0)}},
         link_fix={"R": {-5: (-0.24, -0.22, 0, -30, 6), -4: (-0.24, -0.22, 0.01, N, 14), -3: (-0.24, -0.24, 0.06, N, 18), -1: (-0.21, -0.40, 0.08, N, 8)}},
         drive={"h": 2.5, "R": 3.0, "L": 2.0},
         back={"b": {0.35: (128, -26, 84), 0.62: (62, -36, 74)}, "g": {0.55: (0.06, -0.44, -0.44)}}),
    Blow("right", 25, 18, 37, 7, CUT_RIGHT,
         {-5: (*flat(142, 46, 130),), -4: (156, 38, 132), -3: (158, 28, 122), -2: (130, 18, 108), -1: (74, 9, 97), 0: (6, 2, 88),
          1: (-60, -2, 92), 2: (-102, 2, 94), 4: (-134, 9, 95), 6: (-146, 11, 94), 8: (-143, 7, 92)},
         {"b": {0.24: (18, -24, 50), 0.54: flat(76, 28, 110), 0.82: flat(122, 50, 130)}, "g": {0.26: (-0.26, -0.38, -0.40), 0.55: (0.08, -0.46, -0.06)}},
         {"n": {-5: (4, -6, -8), 0: (-4, 0, 0), 4: (-6, 8, 0), 8: (-4, 6, 0)}, "e": (16, 0)},
         back={"b": {0.35: (-120, -18, 84), 0.62: (-60, -40, 74)}, "g": {0.55: (-0.56, 0.04, -0.44)}}),
    Blow("overhead", 28, 20, 40, 8, CUT_DOWN,
         {-6: flat(-4, 122, 90), -5: (-3, 136, 74), -4: (-2, 143, 52), -3: (-1, 146, 28), -2: (0, 128, 8), -1: (0, 78, 0), 0: (0, 14, 0),
          1: (0, -20, 0), 2: (0, -34, 0), 4: (0, -36, 0), 9: (0, -35, 0)},
         # It settles on the front heel, point and hem swinging past; sinks on to the rear boot with the
         # chest wound and the hilt drawn up beside the hood; then the legs push it all up tall.
         {"h": {0.17: (0.05, -0.06, -0.25), 0.54: (-0.05, 0.25, -0.40), 0.62: (-0.05, 0.25, -0.38)},
          "hr": {0.17: (10, 1, -20), 0.52: (5, -5, -52)},
          "c": {0.19: (32, 2, -16), 0.56: (14, -9, -62)},
          "g": {0.18: (-0.40, -0.20, -0.53), 0.36: (-0.36, -0.36, -0.26), 0.58: (-0.36, -0.20, 0.14)},
          "b": {0.18: (-22, -39, 60), 0.38: (-8, 6, 50), 0.60: flat(16, 74, 60)}},
         {"n": {-6: (18, 0, 0), -1: (4, 0, 0), 0: (-8, 0, 0), 2: (-20, 0, 0), 5: (-25, 0, 0), 9: (-18, 0, 0)}, "e": (-18, -18)}, two=True,
         wind={"h": (0.0, 0.97), "hr": (0.0, 0.97), "c": (0.02, 0.97)},
         link_fix={"R": {-6: (-0.22, -0.16, 0, -16, 12), -4: (-0.22, -0.16, 0.01, N, 18), -3: (-0.22, -0.20, 0.07, N, 20), -1: (-0.21, -0.44, 0.09, N, 8)}},
         # Buried, it kneels on the blade; the hips rise first and lever the hilt clear, the eyes come up
         # before the shoulders, and the point is dragged home last.
         drive={"h": 1.2, "R": 2.0}, buried=0.11, eyes=(8, 0, 0), steps={"h": (0.0, 0.62), "hr": (0.0, 0.70), "c": (0.16, 0.92), "g": (0.02, 0.90), "b": (0.10, 1.0)},
         back={"b": {0.36: (-2, -46, 6), 0.62: (-5, -40, 40)}, "g": {0.32: (-0.08, -0.46, -0.26), 0.62: (-0.26, -0.38, -0.44)},
               "h": {0.30: (0.0, -0.27, -0.34)}, "c": {0.34: (47, 4, 10), 0.64: (37, 0, -10)}}),
    Blow("low", 25, 19, 39, 7, CUT_LOW,
         {-6: (138, -10, 90), -4: (152, -9, 90), -3: (152, -10, 90), -2: (126, -13, 90), -1: (76, -15, 90), 0: (8, -15, 90),
          1: (-58, -14, 90), 2: (-100, -11, 90), 4: (-132, -6, 90), 6: (-144, -3, 90), 8: (-141, -6, 90)},
         {"b": {0.24: (18, -28, 70), 0.52: (70, -22, 80), 0.80: (118, -14, 90)}, "g": {0.26: (-0.20, -0.36, -0.46), 0.54: (0.12, -0.46, -0.44)}},
         {"n": {-6: (-16, -8, -6), 0: (-18, 0, 0), 4: (-14, 6, 0), 8: (-12, 6, 0)}, "e": (10, 0)},
         drive={"h": 2.2, "L": 3.0},
         back={"b": {0.35: (-120, -20, 84), 0.62: (-62, -38, 74)}, "g": {0.55: (-0.48, -0.08, -0.48)}}),
    Blow("thrust", 25, 19, 37, 9, LUNGE,
         {-6: (5, 4, 84), -4: (4, 6, 88), -2: (3, 7, 90), 0: (-1, 9, 90), 2: (-1, 10, 91), 4: (-1, 8, 91), 10: (-2, 4, 89)},
         {"b": {0.45: (9, 4, 76)}, "g": {0.45: (-0.42, 0.12, -0.10)}},
         {"n": {-6: (2, 7, 6), 0: (-4, 0, 0), 10: (-4, 0, 0)}, "e": (34, 0)},
         drive={"h": 1.2, "L": 2.0}, steps={"L": (0.30, 0.62), "R": (0.66, 0.90)},
         back={"b": {0.30: (6, -22, 80), 0.62: (18, -34, 74)}, "g": {0.35: (-0.20, -0.52, -0.34), 0.62: (-0.34, -0.36, -0.46)},
               "h": {0.45: (-0.03, -0.20, -0.36)}, "c": {0.40: (36, -2, 8), 0.70: (31, -4, -20)}}),
    Blow("heavy", 52, 36, 48, 12, CUT_HEAVY,
         {-9: flat(-3, 136, 90), -7: (-2, 147, 78), -5: (-2, 154, 50), -4: (-1, 156, 34), -3: (0, 156, 18), -2: (0, 134, 5), -1: (0, 80, 0), 0: (0, 8, 0),
          1: (0, -16, 0), 2: (0, -24, 0), 5: (0, -19, 0), 12: (0, -22, 0)},
         {"b": {0.24: flat(-58, -8, 40), 0.50: flat(-42, 74, 60), 0.72: flat(-36, 90, 60)},
          "g": {0.24: (-0.60, -0.06, -0.36), 0.50: (-0.36, -0.12, 0.54), 0.72: (-0.31, -0.10, 0.62)},
          "c": {0.24: (20, -8, -38), 0.55: (-14, -4, -18)}, "h": {0.24: (-0.02, 0.18, -0.22), 0.55: (-0.02, 0.26, 0.02)},
          "l": {0.30: (0.60, -0.22, -0.18), 0.55: (0.68, -0.08, 0.08), 0.74: (0.70, -0.06, 0.12)}},
         {"n": {-20: (-10, 2, 0), -9: (20, 0, 0), -1: (4, 0, 0), 0: (-14, 0, 0), 2: (-22, 0, 0), 12: (-15, 0, 0)}, "e": (-20, -20)}, two=True,
         link_fix={"R": {-9: (-0.24, 0.02, 0, -20, 14), -5: (-0.24, 0.02, 0.01, N, 20), -4: (-0.24, -0.01, 0.10, N, 24), -1: (-0.22, -0.44, 0.13, N, 8)}}, drive={"h": 1.4, "R": 1.5}, unguardable=True,
         back={"b": {0.5: (-3, -30, 24)}, "g": {0.5: (-0.18, -0.42, -0.47)}}),
]
# Pairs whose first blow leaves the blade where the second can use it.
LINKS = [("left", "right"), ("left", "low"), ("left", "overhead"), ("left", "thrust"), ("left", "heavy"),
         ("right", "left"), ("right", "overhead"), ("right", "thrust"), ("right", "heavy"),
         ("low", "left"), ("low", "overhead"), ("low", "thrust"), ("low", "heavy"),
         ("overhead", "low"), ("overhead", "left"), ("overhead", "right"), ("overhead", "thrust"),
         ("thrust", "left"), ("thrust", "right"), ("thrust", "overhead"), ("thrust", "low"),
         ("rush", "left"), ("rush", "right"), ("rush", "overhead"), ("rush", "low"), ("rush", "thrust"), ("rush", "heavy")]

# The rush ends low and running, the blade trailing at arm's length: every blow can start from it.
RUSHED = dict(READY, h=(0.02, -0.10, -0.30), hr=(16, -4, -34), c=(40, -8, -44), n=(-14, 4, 4), look=0.97,
              L=(0.18, -0.46, 0, 4, 0), R=(-0.22, 0.34, 0, -26, 40), g=(-0.50, 0.26, -0.26), b=(-152, -8, 88),
              l=(0.44, -0.46, -0.24), lc=0.05, lo=(-10, 30))


def gait(way, speed, length, feet, pose, bob, sway, blade):
    """A walk on the spot: a planted foot runs back at exactly the ground speed, so it stands still
    once the game moves the body. way: unit direction (x, y); speed in m/s."""
    stand = 0.62
    cycle = speed * length / 30
    base = dict(READY, **pose)

    def foot(p, home, yaw):
        p %= 1.0
        if p < stand:
            along, lift, heel = 0.5 - p / stand, 0.0, 14 * max(0.0, p / stand - 0.72) / 0.28
        else:
            q = (p - stand) / (1 - stand)
            # Leaves and lands at ground speed, quick in between.
            back = -(1 - stand) / stand
            along = -0.5 + (3 * q * q - 2 * q ** 3) + back * (q * (1 - q) ** 2 + q * q * (q - 1))
            lift, heel = 0.085 * math.sin(math.pi * q) ** 1.3, 14 * (1 - q) ** 2 * (1 + 2 * q) + 9 * math.sin(math.pi * q)
        along *= cycle * stand
        return (home[0] + way[0] * along, home[1] + way[1] * along, lift, yaw, heel)

    def at(p):
        def w(turns, late=0.0):
            return math.sin(two_pi * (p * turns - late))
        hx, hy, hz = base["h"]
        c, hr, g, b, l, n = (base[k] for k in ("c", "hr", "g", "b", "l", "n"))
        return dict(base,
                    L=foot(p, feet[0], feet[0][2]), R=foot(p + 0.5, feet[1], feet[1][2]),
                    h=(hx + sway * w(1, 0.06), hy, hz - bob * math.cos(two_pi * (2 * p - 0.16))),
                    hr=(hr[0] + 1.5 * w(2, 0.1), hr[1] + 3.0 * w(1, 0.02), hr[2] - 7 * math.cos(two_pi * p)),
                    c=(c[0] + 2.5 * w(2, 0.20), c[1] - 2.5 * w(1, 0.10), c[2] + 6 * math.cos(two_pi * (p - 0.07))),
                    n=(n[0] - 1.5 * w(2, 0.28), n[1] + 2 * w(1, 0.2), n[2]),
                    g=(g[0] + 0.02 * w(1, 0.2), g[1] + 0.035 * math.cos(two_pi * (p - 0.12)), g[2] + 0.018 * w(2, 0.26)),
                    b=(b[0] + blade * w(1, 0.24), b[1] + 0.35 * blade * w(2, 0.3), b[2] + 4 * w(1, 0.3)),
                    l=(l[0], l[1] - 0.07 * math.cos(two_pi * (p - 0.10)), l[2] + 0.025 * w(2, 0.24)))
    return [key(f, at(f / length)) for f in range(length + 1)]


def step(side, f0, f1, a, b, high=0.10):
    """Keys that lift one foot from a and set it down at b."""
    up = tuple((p + q) / 2 for p, q in zip(a, b))
    return [key(f0, **{side: a}), key((f0 + f1) / 2, **{side: (*up[:2], high, up[3], up[4] + 12)}), key(f1, **{side: b})]


def blow(name):
    return next(b for b in BLOWS if b.name == name)


def clips():
    out = []

    def add(name, start, end, length, *keys, **kw):
        poses = {"ready": S, "guard": G, "open": O, "rushed": RUSHED}
        ks = [key(0, poses[start])] if start in poses else []
        ks += list(keys)
        if end in poses and not kw.get("loop"):
            ks.append(key(length, poses[end]))
        out.append(Clip(name, start, end, ks, length, **kw))

    add("idle", "ready", "ready", 150, loop=True, sway=idle_sway)
    # Prowl: a crossing pace to one side and back, eyes fixed, the point trailing behind.
    def pace(p, x, y, z=0.0, yaw=0.0, heel=0.0):
        return tuple(a + b for a, b in zip(p, (x, y, z, yaw, heel)))
    add("prowl", "prowl", "prowl", 120,
        key(0, S),
        key(12, L=S["L"], h=(-0.10, 0.04, -0.13), c=(17, -4, -24)),
        key(19, L=pace(S["L"], -0.16, 0.05, 0.08, 4, 16), h=(-0.17, 0.05, -0.10), b=(4, -38, 58)),
        key(27, L=pace(S["L"], -0.34, 0.02, 0, 4), h=(-0.25, 0.05, -0.15), hr=(5, 3, -20), c=(16, 3, -14), g=(-0.38, -0.20, -0.49)),
        key(32, R=S["R"]),
        key(40, R=pace(S["R"], -0.20, 0.03, 0.08, 6, 20), h=(-0.36, 0.05, -0.11), b=(10, -37, 56), c=(18, -3, -18)),
        key(49, R=pace(S["R"], -0.38, 0.0), h=(-0.38, 0.05, -0.15), hr=(4, -2, -30), c=(15, -4, -24), g=(-0.43, -0.14, -0.50)),
        key(62, R=pace(S["R"], -0.38, 0.0), L=pace(S["L"], -0.34, 0.02, 0, 4), h=(-0.36, 0.0, -0.13), c=(13, -2, -28), b=(-8, -35, 62)),
        key(70, R=pace(S["R"], -0.38, 0.0)),
        key(78, R=pace(S["R"], -0.18, 0.04, 0.08, -4, 18), h=(-0.24, 0.02, -0.10), b=(-24, -35, 66), c=(17, 3, -28)),
        key(86, R=S["R"], h=(-0.14, 0.04, -0.15), hr=(4, 3, -32), c=(16, 4, -30), g=(-0.45, -0.10, -0.50), L=pace(S["L"], -0.34, 0.02, 0, 4)),
        key(91, L=pace(S["L"], -0.34, 0.02, 0, 4)),
        key(99, L=pace(S["L"], -0.15, 0.04, 0.08, 2, 16), h=(-0.03, 0.05, -0.10), b=(-28, -35, 68)),
        key(107, L=S["L"], h=(0.02, 0.04, -0.14), hr=(4, -2, -30), c=(15, -4, -24)),
        key(120, S), loop=True, lead=0)
    add("guard", "guard", "guard", 60, loop=True, sway=guard_sway)
    add("open", "open", "open", 60, loop=True, sway=open_sway)

    # ------------------------------------------------------------------------------- blows
    for b in BLOWS:
        contact, tail = b.contact, b.tail
        keys = blow_keys(b, S, contact, S["b"][0]) + settle(b, contact)
        add("blow_" + b.name, "ready", "ready", contact + tail, *keys, contact=contact,
            chain=contact + b.chain, lead=0, drive=b.drive, **b.info)
    # From range: swings the blade up across itself, rakes the claw along it until a burning shard
    # tears loose, and slings that over a long step. Contact is the moment the shard leaves the claw.
    add("blow_thrown", "ready", "ready", 84,
        key(4, b=(-6, -30, 62), h=(0.0, 0.05, -0.14), g=(-0.41, -0.20, -0.47)),
        key(10, h=(-0.02, 0.08, -0.10), hr=(-2, 0, -20), c=(2, -2, -20), n=(2, 4, 0), g=(-0.40, -0.44, -0.10),
            b=flat(40, 12, 60), l=(0.16, -0.52, -0.06), lc=0.2, lo=(0, 0)),
        key(15, h=(-0.02, 0.10, -0.07), hr=(-4, 0, -18), c=(-5, -2, -16), g=(-0.40, -0.46, 0.05), b=flat(78, 9, 80),
            l=(-0.08, -0.50, 0.08), lc=0.85, lo=(20, 0)),
        key(20, h=(-0.02, 0.10, -0.10), hr=(-3, -1, -20), c=(1, -4, -22), g=(-0.42, -0.45, 0.04), b=flat(80, 8, 80),
            l=(0.06, -0.50, 0.08), lc=0.95, n=(6, 6, 0)),
        key(24, h=(0.0, 0.11, -0.13), c=(4, -3, -14), g=(-0.43, -0.44, 0.02), b=flat(80, 7, 80), l=(0.24, -0.48, 0.08), lc=1.0),
        key(27, h=(0.03, 0.14, -0.12), hr=(-4, 3, 6), c=(-4, 5, 18), g=(-0.50, -0.34, -0.06), b=(56, 2, 80), l=(0.62, -0.30, 0.16),
            lc=0.95, L=L, R=R_, n=(0, 0, 0)),
        key(32, h=(0.05, 0.22, -0.19), hr=(-6, 6, 40), c=(-10, 12, 66), g=(-0.38, -0.44, -0.20), b=(20, -14, 76),
            l=(0.46, 0.34, 0.30), lo=(-30, 0), L=foot(L, yaw=34), R=foot(R_, heel=24), n=(4, -6, -4)),
        key(35, h=(0.05, 0.22, -0.21), hr=(-6, 6, 42), c=(-11, 13, 70), g=(-0.37, -0.45, -0.22), b=(16, -16, 76),
            l=(0.44, 0.37, 0.32), L=foot(L, yaw=36), R=foot(R_, heel=26)),
        key(37.4, h=(0.02, -0.02, -0.16), hr=(4, 2, 10), c=(2, 6, 44), R=(-0.24, -0.20, 0.13, -14, 10), l=(0.56, 0.12, 0.38),
            g=(-0.46, -0.30, -0.26), b=(-10, -22, 74)),
        key(40, h=(-0.02, -0.28, -0.22), hr=(12, -2, -24), c=(24, -6, -22), R=(-0.24, -0.62, 0, -10, 0), l=(0.24, -0.72, 0.16),
            lc=0.35, lo=(10, 0), g=(-0.56, 0.02, -0.34), b=(-60, -26, 72), n=(-4, 0, 0)),
        key(43, h=(-0.05, -0.38, -0.29), hr=(16, -5, -46), c=(36, -13, -66), l=(-0.20, -0.62, -0.30), lc=0.0,
            g=(-0.52, 0.26, -0.30), b=(-108, -20, 74), L=foot(L, yaw=6, heel=36), n=(-8, 4, 0)),
        key(48, h=(-0.05, -0.39, -0.30), hr=(16, -5, -50), c=(38, -14, -74), l=(-0.30, -0.50, -0.40), lc=0.1,
            g=(-0.49, 0.30, -0.32), b=(-122, -20, 76)),
        key(54, h=(-0.04, -0.34, -0.26), hr=(13, -4, -46), c=(33, -11, -64), l=(-0.18, -0.52, -0.42),
            g=(-0.51, 0.24, -0.36), b=(-116, -24, 74), R=(-0.24, -0.62, 0, -10, 0), L=foot(L, yaw=6, heel=30)),
        key(61, R=(-0.25, -0.14, 0.10, -24, 18), h=(-0.02, -0.12, -0.19), hr=(7, -1, -34), c=(22, -5, -42)),
        key(67, R=R_, h=(0.0, 0.05, -0.16), l=(0.34, -0.40, -0.40)),
        key(72, g=(-0.46, -0.06, -0.49), b=(-34, -36, 66), L=L, c=(16, -2, -26)),
        contact=40, chain=54, ranged=True)

    # The rush: sinks right down, claw to the ground and blade drawn out behind, holds a breath, and
    # is gone; three long strides carry it in from 3.2 m behind its mark.
    T = 3.2
    add("rush", "ready", "rushed", 30,
        key(0, L=behind(L, T), R=behind(R_, T), travel=T),
        key(7, h=(-0.03, 0.12, -0.44), hr=(20, -5, -44), c=(52, -10, -52), n=(-24, 6, 4), look=1.0, g=(-0.46, 0.34, -0.12),
            b=(-160, 10, 70), l=(0.30, -0.56, -0.52), lc=0.0, lo=(0, 0), R=(-0.29, T + 0.42, 0, -40, 14), travel=T),
        key(12, h=(-0.03, 0.16, -0.48), hr=(22, -5, -48), c=(56, -10, -58), g=(-0.45, 0.37, -0.10), b=(-166, 14, 70),
            l=(0.28, -0.58, -0.56), L=behind(L, T), R=(-0.29, T + 0.42, 0, -40, 24), travel=T),
        key(15, h=(0.0, -0.06, -0.30), hr=(24, 0, -20), c=(54, -4, -34), R=(-0.21, T - 0.36, 0.20, -14, 30), L=foot(behind(L, T), heel=30),
            travel=T - 0.55, g=(-0.50, 0.34, -0.20)),
        key(18, h=(-0.03, -0.12, -0.26), hr=(22, 4, 2), c=(50, 4, -20), R=(-0.19, T - 1.42, 0, -8, 0), L=(0.17, T - 1.10, 0.22, 6, 50),
            travel=T - 1.36, l=(0.50, -0.10, -0.40), b=(-158, 2, 80)),
        key(21, h=(0.03, -0.12, -0.25), hr=(20, -4, -30), c=(48, -6, -44), L=(0.17, 0.62, 0.05, 4, 0), R=(-0.19, 1.56, 0.12, -10, 56),
            travel=0.98, l=(0.44, -0.40, -0.30)),
        key(22, L=(0.17, 0.42, 0, 4, 0)),
        key(24.5, h=(-0.02, -0.12, -0.27), hr=(18, 3, -8), c=(44, 3, -28), R=(-0.21, 0.26, 0.10, -14, 16), L=(0.17, 0.42, 0, 4, 40),
            travel=0.34),
        key(26, R=(-0.22, 0.30, 0, -22, 10), travel=0.12),
        key(28.5, L=(0.18, -0.30, 0.07, 4, -6), travel=0.02),
        key(30, RUSHED), lead=0.5, travel=T, opens=True, chain=30, moves=(12, 29))

    # The stalk: circling, closing and drawing off, on the spot; the game supplies the ground speed.
    low = dict(h=(0.0, 0.0, -0.22), c=(23, -1, -20), hr=(5, 0, -20))
    for name, way, speed, feet, pose, sway, blade in (
            ("stalk_left", (-1, 0), 0.55, ((0.24, -0.30, 4), (-0.29, 0.28, -34)), dict(low, b=(4, -34, 60), hr=(5, 0, -14), n=(2, 4, 0)), 0.03, 9),
            ("stalk_right", (1, 0), 0.55, ((0.24, -0.30, 16), (-0.29, 0.28, -30)), dict(low, b=(-34, -34, 66), hr=(5, 0, -28), n=(2, 0, 0)), 0.03, 9),
            ("stalk_forward", (0, -1), 0.80, ((0.20, -0.10, 8), (-0.23, 0.10, -24)),
             dict(low, c=(24, -2, -20), g=(-0.50, 0.04, -0.46), b=(-112, -30, 72), n=(-4, 2, 0)), 0.05, 12),
            ("stalk_back", (0, 1), 0.65, ((0.20, -0.08, 8), (-0.24, 0.12, -30)),
             dict(low, h=(0.0, 0.02, -0.22), c=(14, 0, -24), g=(-0.22, -0.40, -0.34), b=(24, 26, 40), n=(4, 2, 0)), 0.04, 7)):
        add(name, name, name, 42, *gait(way, speed, 42, feet, pose, 0.026, sway, blade), loop=True, lead=0,
            speed=speed, wind=(-way[0] * speed * 3, -way[1] * speed * 3))

    # Links: the same blows entered from where another one has just ended, for strings.
    done = {c.name: c for c in out}
    for first, second in LINKS:
        b, before = blow(second), done.get("blow_" + first) or done[first]
        pose = before.channels(before.chain)
        contact = b.linked
        keys = blow_keys(b, pose, contact, float(pose["b"][0]), link=True) + settle(b, contact)
        add(f"{first}_to_{second}", "after_" + first, "ready", contact + b.tail, *keys, contact=contact,
            chain=contact + b.chain, lead=0, drive=b.drive, follows=before.name, becomes="blow_" + second, **b.info)
    met = {n: done["blow_" + n].channels(done["blow_" + n].contact) for n in ("left", "right", "overhead")}

    # Reactions. Sides are where the blade or the body is thrown. A second take (`_b`) means the same
    # and lasts as long. Every one leaves its stance: the weight goes first and a foot has to catch it.
    OL, OR = O["L"], O["R"]

    # ------------------------------------------------------- its blade knocked away by a parry
    # Each opens where the blow it answers meets the parry.
    add("aside_left", "met_left", "open", 32,
        key(0, met["left"]),
        key(3, h=(-0.06, -0.16, -0.20), hr=(0, -6, -18), c=(0, -14, -34), g=(-0.60, -0.30, 0.16), b=(-84, 30, 60),
            l=(0.26, -0.54, -0.05), n=(-14, -16, -16), look=0.5),
        key(7, h=(-0.16, 0.14, -0.17), hr=(-12, -13, -42), c=(-22, -28, -78), g=(-0.60, 0.26, 0.16),
            b=(-150, 20, 40), lw=0, l=(0.10, -0.62, 0.04), lc=0.0, R=(-0.32, 0.02, 0.15, -26, 14),
            n=(-20, -20, -16), look=0.3),
        key(12, h=(-0.16, 0.30, -0.28), hr=(-8, -12, -44), c=(-14, -24, -76), g=(-0.56, 0.36, -0.10),
            b=(-162, -4, 40), l=(0.44, -0.48, 0.14), R=(-0.46, 0.68, 0, -52, 0), L=foot(met["left"]["L"], heel=6)),
        key(18, h=(-0.14, 0.26, -0.27), hr=(-8, -9, -30), c=(-13, -18, -46), g=(-0.66, 0.20, -0.34), b=(-126, -26, 40),
            n=(-6, -14, -10)),
        *step("L", 13, 19, foot(met["left"]["L"], heel=6), OL), *step("R", 22, 30, (-0.46, 0.68, 0, -52, 0), OR),
        snap=True, knocks="left")
    # The blade's weight takes it along: it folds over the point and staggers out sideways after it.
    add("aside_left_b", "met_left", "open", 32,
        key(0, met["left"]),
        key(3, h=(-0.10, -0.22, -0.24), hr=(4, -10, -8), c=(8, -22, -18), g=(-0.62, -0.28, -0.08), b=(-80, 0, 70),
            l=(0.38, -0.50, 0.0), n=(4, -24, -10), look=0.5),
        key(7, h=(-0.30, -0.06, -0.32), hr=(6, -18, -22), c=(22, -42, -44), g=(-0.64, -0.06, -0.36), b=(-106, -20, 80),
            lw=0, l=(0.34, -0.44, 0.28), lc=0.0, R=(-0.56, -0.16, 0.13, -40, 12), look=0.35),
        key(12, h=(-0.40, 0.06, -0.42), hr=(8, -18, -30), c=(32, -46, -56), g=(-0.56, 0.12, -0.46), b=(-122, -30, 80),
            l=(0.54, 0.04, 0.38), R=(-0.80, 0.22, 0, -58, 0), L=foot(met["left"]["L"], heel=26), n=(4, -10, -14)),
        key(18, h=(-0.36, 0.08, -0.38), hr=(4, -15, -26), c=(20, -34, -40), g=(-0.60, 0.08, -0.48), l=(0.60, -0.04, 0.10),
            R=(-0.80, 0.22, 0, -58, 0), b=(-112, -32, 70)),
        *step("R", 19, 27, (-0.80, 0.22, 0, -58, 0), OR), *step("L", 26, 31, foot(met["left"]["L"], heel=8), OL),
        snap=True, knocks="left", take_of="aside_left")
    add("aside_right", "met_right", "open", 32,
        key(0, met["right"]),
        key(3, h=(0.07, -0.16, -0.20), hr=(0, 6, 8), c=(0, 14, 34), g=(0.40, -0.44, 0.14), b=(80, 30, 60),
            l=(0.56, -0.10, -0.20), n=(-14, 16, 16), look=0.5),
        key(7, h=(0.18, 0.12, -0.17), hr=(-12, 14, 34), c=(-22, 28, 76), g=(0.36, -0.26, 0.22),
            b=(138, 24, 40), lw=0, l=(0.50, 0.30, -0.08), lc=0.0, n=(-20, 20, 16), look=0.3,
            L=foot(met["right"]["L"], heel=8), R=(-0.30, 0.0, 0.15, -18, 14), e=(20, 0)),
        key(12, h=(0.16, 0.28, -0.28), hr=(-8, 12, 32), c=(-14, 25, 68), g=(0.32, -0.32, 0.04),
            b=(134, 2, 40), R=(-0.32, 0.66, 0, -34, 0), l=(0.52, 0.24, -0.10), e=(10, 0)),
        key(19, h=(0.06, 0.24, -0.26), hr=(-8, 5, 12), c=(-12, 11, 32), g=(-0.10, -0.54, -0.32), b=(70, -24, 40), n=(-6, 6, 4)),
        key(25, g=(-0.52, -0.26, -0.44), b=(-26, -32, 40)),
        *step("L", 13, 19, foot(met["right"]["L"], heel=8), OL), *step("R", 22, 30, (-0.32, 0.66, 0, -34, 0), OR),
        snap=True, knocks="right")
    # Spun half round on the front foot, back to the player, and wrenches itself about again.
    add("aside_right_b", "met_right", "open", 32,
        key(0, met["right"]),
        key(3, h=(0.05, -0.20, -0.22), hr=(4, 5, 28), c=(4, 10, 50), g=(0.42, -0.36, 0.06), b=(94, 14, 60),
            l=(0.52, 0.16, -0.20), n=(0, 10, 16), look=0.5),
        key(7, h=(0.16, -0.06, -0.24), hr=(4, 8, 64), c=(8, 14, 112), g=(0.42, 0.20, 0.06), b=(164, 14, 60),
            lw=0, l=(0.20, 0.60, 0.02), lc=0.0, n=(0, 6, 16), look=0.35, R=(-0.16, -0.56, 0.05, 24, 12), L=foot(met["right"]["L"], yaw=34, heel=30)),
        key(12, h=(0.20, 0.04, -0.33), hr=(6, 9, 78), c=(18, 14, 130), g=(0.38, 0.34, -0.12), b=(186, -6, 60),
            l=(0.06, 0.62, -0.02), R=(0.0, -0.54, 0, 50, 0), L=foot(met["right"]["L"], yaw=48, heel=34), n=(4, 0, 10), look=0.5),
        key(17, h=(0.16, 0.08, -0.31), hr=(4, 6, 60), c=(14, 8, 100), g=(0.44, 0.14, -0.26), b=(158, -18, 50), l=(0.36, 0.44, -0.12)),
        key(24, h=(0.0, 0.14, -0.24), hr=(-4, -2, 14), c=(-4, -4, 28), g=(-0.12, -0.52, -0.40), b=(56, -28, 40), l=(0.64, 0.06, -0.10)),
        key(28, g=(-0.50, -0.24, -0.45), b=(-22, -32, 40)),
        *step("R", 15, 24, (0.0, -0.54, 0, 50, 0), OR, 0.14), *step("L", 24, 30, foot(met["right"]["L"], yaw=40, heel=16), OL),
        snap=True, knocks="right", take_of="aside_right")
    add("aside_up", "met_overhead", "open", 34,
        key(0, met["overhead"]),
        key(3, h=(0.0, -0.16, -0.10), hr=(-4, 0, -4), c=(-10, 0, -4), g=(-0.10, -0.42, 0.50), b=(-4, 84, 0),
            lw=0.7, n=(-24, 0, 0), look=0.4),
        key(7, h=(-0.02, 0.14, -0.08), hr=(-18, -2, -10), c=(-38, -4, -12), g=(-0.26, 0.06, 0.60),
            b=(-14, 134, 0), lw=0, l=(0.60, -0.16, 0.34), lc=0.0, R=(-0.30, 0.08, 0.16, -26, 14),
            n=(-28, 0, 0), look=0.2),
        key(12, h=(-0.04, 0.36, -0.26), hr=(-14, -4, -14), c=(-32, -8, -18), g=(-0.52, 0.14, 0.34),
            b=(-66, 104, 20), R=(-0.38, 0.80, 0, -46, 0), l=(0.68, -0.06, 0.12), L=foot(met["overhead"]["L"], heel=-16)),
        key(19, h=(-0.06, 0.32, -0.28), hr=(-9, -5, -12), c=(-16, -12, -12), g=(-0.68, 0.06, -0.18),
            b=(-84, 8, 40), n=(-8, -10, -6)),
        key(26, g=(-0.63, 0.0, -0.44), b=(-66, -30, 40), c=(-14, -12, -4)),
        *step("L", 13, 19, foot(met["overhead"]["L"], heel=-10), OL), *step("R", 23, 32, (-0.38, 0.80, 0, -46, 0), OR),
        snap=True, knocks="up")
    # The blade goes right over its shoulder and bites the ground behind; it hangs there, bent back
    # over the hilt, and has to heave the whole weight over again.
    add("aside_up_b", "met_overhead", "open", 34,
        key(0, met["overhead"]),
        key(3, h=(0.0, -0.16, -0.12), hr=(-4, 0, -6), c=(-10, 0, -8), g=(-0.12, -0.38, 0.52), b=(-6, 90, 0),
            lw=0.5, n=(-20, 0, 0), look=0.5),
        key(7, h=(0.02, 0.10, -0.16), hr=(-16, 2, -18), c=(-34, 5, -26), g=(-0.26, 0.16, 0.50), b=(-10, 158, 0), lw=0,
            l=(0.52, -0.44, 0.16), lc=0.0, R=(-0.34, 0.10, 0.15, -30, 14), n=(-8, 6, 0)),
        key(12, h=(0.04, 0.26, -0.35), hr=(-20, 5, -26), c=(-42, 12, -44), g=(-0.42, 0.42, 0.10), b=(-12, 204, 0),
            l=(0.42, -0.60, 0.10), R=(-0.44, 0.74, 0, -56, 0), L=foot(met["overhead"]["L"], heel=-14), look=0.6, n=(4, 6, 4)),
        key(17, h=(0.04, 0.28, -0.38), hr=(-18, 5, -28), c=(-37, 12, -46), g=(-0.42, 0.43, 0.06), b=(-13, 206, 0), l=(0.46, -0.56, 0.02)),
        key(22, h=(0.0, 0.20, -0.30), hr=(-10, 0, -18), c=(-20, 2, -30), g=(-0.56, 0.16, 0.38), b=(-28, 140, 14), l=(0.60, -0.28, -0.02)),
        key(27, h=(-0.05, 0.12, -0.22), c=(-8, -10, -10), g=(-0.70, -0.06, 0.0), b=(-56, 40, 34)),
        key(31, g=(-0.63, -0.02, -0.45), b=(-63, -30, 40)),
        *step("L", 15, 20, foot(met["overhead"]["L"], heel=-10), OL), *step("R", 24, 32, (-0.44, 0.74, 0, -56, 0), OR),
        snap=True, knocks="up", take_of="aside_up")

    # ------------------------------------------------------------------------------- guard
    # Held, but driven back: the front foot gives a step and takes it again.
    add("guard_hit", "guard", "guard", 20,
        key(2, h=(0.02, 0.26, -0.24), hr=(-8, 2, -26), c=(-18, 6, -34), g=(0.01, -0.20, -0.10), b=(44, 82, 0),
            n=(-14, 6, -8), L=foot(L, heel=-14), R=foot(R_, heel=12)),
        key(5, h=(0.02, 0.38, -0.36), hr=(-4, 2, -28), c=(-4, 6, -30), g=(-0.02, -0.26, -0.18), b=(54, 74, 0), n=(4, 4, -6),
            L=(0.24, -0.22, 0.07, 12, 0), R=foot(R_, heel=20)),
        key(8, h=(0.02, 0.36, -0.40), hr=(6, 1, -22), c=(16, 3, -20), g=(-0.06, -0.38, -0.30), b=(68, 60, 0), L=(0.26, -0.04, 0, 14, 0)),
        key(11, L=(0.26, -0.04, 0, 14, 0), R=foot(R_, heel=16)),
        key(14, h=(0.0, 0.14, -0.28), hr=(9, 0, -12), c=(26, -1, -6), g=(-0.09, -0.40, -0.33), b=(80, 52, 0),
            L=(0.24, -0.24, 0.06, 12, 0), n=(0, 0, 0)),
        key(17, L=L, R=R_, h=(0.0, 0.05, -0.24)),
        snap=True)
    add("guard_hit_left", "guard", "guard", 20,
        key(2, h=(-0.12, 0.12, -0.24), hr=(0, -9, -30), c=(-4, -20, -40), g=(-0.26, -0.32, -0.20), b=(22, 72, 0),
            n=(-4, -14, -10), L=foot(L, heel=10)),
        key(5, h=(-0.26, 0.14, -0.33), hr=(2, -13, -38), c=(4, -28, -56), g=(-0.36, -0.22, -0.26), b=(-6, 66, 0), n=(4, -10, -10),
            R=(-0.48, 0.40, 0.08, -52, 0), L=foot(L, heel=20)),
        key(8, h=(-0.28, 0.14, -0.37), hr=(5, -11, -34), c=(12, -24, -48), R=(-0.62, 0.38, 0, -58, 0), g=(-0.34, -0.28, -0.30), b=(2, 62, 0)),
        key(14, h=(-0.10, 0.09, -0.27), hr=(6, -3, -18), c=(20, -6, -14), g=(-0.12, -0.39, -0.33), b=(66, 54, 0), L=foot(L, heel=6), n=(2, 0, 0)),
        *step("R", 11, 17, (-0.62, 0.38, 0, -58, 0), R_), key(17, L=L),
        snap=True, take_of="guard_hit", side="left")
    add("guard_hit_right", "guard", "guard", 20,
        key(2, h=(0.12, 0.12, -0.24), hr=(0, 8, 4), c=(-4, 18, 24), g=(0.12, -0.40, -0.24), b=(100, 52, 0),
            n=(-4, 14, 10), R=foot(R_, heel=12)),
        key(5, h=(0.24, 0.13, -0.33), hr=(2, 12, 16), c=(4, 26, 44), g=(0.22, -0.40, -0.28), b=(122, 40, 0), n=(4, 10, 10),
            L=(0.44, -0.40, 0.08, 20, 0), R=foot(R_, heel=24)),
        key(8, h=(0.26, 0.13, -0.37), hr=(5, 10, 13), c=(12, 22, 38), g=(0.20, -0.42, -0.32), b=(118, 38, 0), L=(0.58, -0.38, 0, 26, 0)),
        key(14, h=(0.10, 0.09, -0.27), hr=(6, 2, -6), c=(20, 5, 2), g=(-0.03, -0.41, -0.33), b=(84, 52, 0), R=foot(R_, heel=8), n=(2, 0, 0)),
        *step("L", 11, 17, (0.58, -0.38, 0, 26, 0), L), key(17, R=R_),
        snap=True, take_of="guard_hit", side="right")
    # Burst open: both arms thrown up and apart, two steps lost before it finds its feet.
    add("guard_break", "guard", "open", 30,
        key(2, h=(0.0, 0.20, -0.14), hr=(-8, 0, -18), c=(-18, 2, -18), g=(-0.24, -0.28, 0.18), b=(18, 92, 0),
            lw=0.7, n=(-18, 6, 0), look=0.5, l=(0.30, -0.36, 0.10)),
        key(6, h=(-0.03, 0.32, -0.17), hr=(-18, -3, -16), c=(-40, -5, -16), g=(-0.56, 0.06, 0.40),
            b=(-58, 108, 20), lw=0, l=(0.66, -0.10, 0.30), lc=0.0, R=(-0.36, 0.64, 0.11, -46, 12), L=foot(L, heel=-18),
            n=(-26, -4, 0), look=0.2),
        key(10, h=(-0.04, 0.48, -0.27), hr=(-12, -4, -14), c=(-28, -8, -14), g=(-0.72, 0.08, 0.10), b=(-92, 40, 40),
            R=(-0.38, 0.92, 0, -48, 0), L=(0.27, -0.18, 0.10, 16, -4), l=(0.72, -0.02, 0.06)),
        key(14, h=(-0.05, 0.48, -0.34), hr=(-4, -5, -14), c=(-6, -9, -14), n=(6, -8, -4), g=(-0.66, 0.06, -0.38), b=(-82, -22, 40),
            L=(0.28, 0.10, 0, 18, 0), l=(0.66, -0.12, -0.20)),
        key(21, h=(-0.06, 0.28, -0.26), c=(-14, -12, -6), n=(-8, -12, -8), g=(-0.64, 0.02, -0.44), b=(-68, -32, 40)),
        *step("L", 16, 23, (0.28, 0.10, 0, 18, 0), OL), *step("R", 21, 29, (-0.38, 0.92, 0, -48, 0), OR),
        snap=True)
    # Torn out to the side, the arm going after the blade and the body after the arm.
    add("guard_break_left", "guard", "open", 30,
        key(2, h=(-0.08, 0.14, -0.22), hr=(-2, -8, -34), c=(-6, -16, -48), g=(-0.46, -0.30, -0.10), b=(-24, 56, 20),
            lw=0.5, n=(-6, -16, -12), look=0.5, l=(0.20, -0.52, -0.16)),
        key(6, h=(-0.24, 0.20, -0.26), hr=(-6, -15, -56), c=(-10, -30, -98), g=(-0.46, 0.38, -0.04), b=(-138, 22, 40),
            lw=0, l=(0.34, -0.58, 0.10), lc=0.0, R=(-0.56, 0.46, 0.12, -60, 10), L=foot(L, heel=18), n=(-6, -20, -16), look=0.25),
        key(11, h=(-0.34, 0.28, -0.37), hr=(0, -16, -62), c=(8, -32, -106), g=(-0.34, 0.48, -0.26), b=(-176, -6, 40),
            R=(-0.76, 0.60, 0, -68, 0), l=(0.28, -0.62, 0.02), n=(8, -14, -14)),
        key(17, h=(-0.28, 0.26, -0.33), hr=(-2, -13, -42), c=(2, -26, -66), g=(-0.58, 0.28, -0.40), b=(-138, -26, 40), l=(0.56, -0.34, -0.10)),
        key(24, h=(-0.10, 0.16, -0.23), c=(-12, -14, -14), g=(-0.65, 0.04, -0.45), b=(-76, -32, 40)),
        *step("R", 18, 27, (-0.76, 0.60, 0, -68, 0), OR), *step("L", 12, 18, foot(L, heel=18), OL),
        snap=True, take_of="guard_break", side="left")
    add("guard_break_right", "guard", "open", 30,
        key(2, h=(0.08, 0.14, -0.22), hr=(-2, 8, 10), c=(-6, 16, 32), g=(0.18, -0.46, -0.08), b=(112, 44, 20),
            lw=0.6, n=(-6, 16, 12), look=0.5, l=(0.40, -0.40, -0.10)),
        key(6, h=(0.24, 0.20, -0.26), hr=(-6, 15, 36), c=(-10, 30, 84), g=(0.42, -0.26, 0.04), b=(150, 24, 40),
            lw=0, l=(0.40, 0.46, 0.0), lc=0.0, L=(0.50, -0.24, 0.12, 30, 10), R=foot(R_, heel=26), n=(-6, 20, 16), look=0.25, e=(16, 0)),
        key(11, h=(0.32, 0.26, -0.37), hr=(0, 15, 42), c=(10, 32, 92), g=(0.44, -0.24, -0.16), b=(158, 0, 40),
            L=(0.70, -0.10, 0, 40, 0), l=(0.34, 0.52, -0.10), n=(8, 14, 14)),
        key(17, h=(0.22, 0.22, -0.32), hr=(-2, 8, 22), c=(0, 18, 52), g=(0.20, -0.50, -0.34), b=(104, -24, 40), l=(0.56, 0.24, -0.16)),
        key(24, h=(0.0, 0.15, -0.23), hr=(-8, -2, -2), c=(-12, -4, 10), g=(-0.50, -0.26, -0.46), b=(-24, -32, 40), e=(0, 0)),
        *step("L", 17, 26, (0.70, -0.10, 0, 40, 0), OL), *step("R", 12, 18, foot(R_, heel=26), OR),
        snap=True, take_of="guard_break", side="right")

    # ------------------------------------------------------------------ hit while defenceless
    # Named for the way the body is thrown. The blow whips the head round, but the eyes come back to
    # the player long before the body does, and the shoulder that is driven forward stays below them.
    add("reel_left", "open", "open", 24,
        key(2, h=(-0.16, 0.14, -0.21), hr=(-4, -14, -22), c=(-2, -28, -36), n=(0, -22, -18), look=0.3,
            g=(-0.58, 0.14, -0.40), b=(-92, -24, 40), l=(0.34, -0.54, -0.04)),
        key(5, h=(-0.32, 0.16, -0.30), hr=(-2, -20, -30), c=(8, -38, -46), n=(6, -18, -8), look=0.55,
            g=(-0.48, 0.24, -0.48), b=(-112, -24, 40), l=(0.24, -0.56, -0.16), R=(-0.56, 0.40, 0.10, -52, 0),
            L=foot(OL, heel=24)),
        key(8, h=(-0.38, 0.16, -0.36), hr=(-2, -18, -30), c=(10, -36, -43), n=(4, -10, -2), look=0.8, R=(-0.78, 0.38, 0, -60, 0),
            l=(0.26, -0.54, -0.22)),
        key(14, h=(-0.28, 0.15, -0.29), hr=(-6, -12, -18), c=(-2, -24, -24), l=(0.52, -0.32, -0.24), n=(0, -14, -6), look=0.6, L=foot(OL, heel=12)),
        *step("R", 13, 21, (-0.78, 0.38, 0, -60, 0), OR), key(21, L=OL),
        snap=True)
    # Turned right about by it: back to the player, knees going, the blade trailing round.
    add("reel_left_b", "open", "open", 24,
        key(2, h=(-0.10, 0.15, -0.24), hr=(0, -8, -36), c=(6, -14, -58), n=(4, -18, -14), look=0.4,
            g=(-0.44, 0.38, -0.36), b=(-116, -22, 50), l=(0.10, -0.60, 0.0)),
        key(5, h=(-0.18, 0.18, -0.38), hr=(6, -10, -52), c=(22, -18, -88), n=(8, -10, -4), look=0.8,
            g=(-0.22, 0.50, -0.34), b=(-164, -22, 60), l=(0.02, -0.58, -0.28), L=(0.16, -0.36, 0.07, -16, 12), R=foot(OR, yaw=-64, heel=16)),
        key(8, h=(-0.20, 0.18, -0.45), hr=(8, -10, -56), c=(30, -20, -92), L=(0.04, -0.40, 0, -34, 0), n=(8, -8, 0), look=0.95,
            g=(-0.18, 0.52, -0.38), l=(0.00, -0.54, -0.40), R=foot(OR, yaw=-68, heel=22)),
        key(13, h=(-0.16, 0.17, -0.38), hr=(4, -9, -40), c=(22, -16, -64), n=(4, -8, 0), look=0.9, g=(-0.40, 0.42, -0.42), b=(-140, -26, 50), l=(0.24, -0.52, -0.30)),
        key(19, h=(-0.08, 0.14, -0.25), hr=(-6, -6, -18), c=(-6, -12, -18), look=0.5, g=(-0.62, 0.08, -0.46), b=(-78, -32, 40), l=(0.60, -0.16, -0.24)),
        *step("L", 12, 20, (0.04, -0.40, 0, -34, 0), OL), key(20, R=OR),
        snap=True, take_of="reel_left")
    add("reel_right", "open", "open", 24,
        key(2, h=(0.06, 0.14, -0.21), hr=(-4, 10, 12), c=(-2, 20, 26), n=(0, 22, 18), look=0.3,
            g=(-0.36, -0.42, -0.28), b=(-30, -26, 40), l=(0.56, 0.24, -0.20)),
        key(5, h=(0.24, 0.15, -0.30), hr=(-2, 17, 24), c=(8, 34, 44), n=(6, 18, 8), look=0.55,
            g=(-0.06, -0.58, -0.32), b=(22, -22, 40), l=(0.42, 0.44, -0.28), L=(0.52, -0.32, 0.10, 28, 0),
            R=foot(OR, heel=26)),
        key(8, h=(0.30, 0.15, -0.36), hr=(-2, 16, 23), c=(10, 32, 41), n=(4, 10, 2), look=0.8, L=(0.72, -0.30, 0, 36, 0),
            g=(-0.08, -0.56, -0.38)),
        key(14, h=(0.20, 0.14, -0.29), hr=(-6, 7, 12), c=(-2, 16, 20), g=(-0.36, -0.42, -0.42), b=(-18, -28, 40), n=(0, 8, 4), look=0.6, R=foot(OR, heel=14)),
        *step("L", 13, 21, (0.72, -0.30, 0, 36, 0), OL), key(21, R=OR),
        snap=True)
    # Beaten down on to its free claw; hangs over it and shoves itself up again.
    add("reel_right_b", "open", "open", 24,
        key(2, h=(0.06, 0.08, -0.28), hr=(8, 10, 6), c=(18, 24, 18), n=(12, 16, 10), look=0.35,
            g=(-0.60, -0.02, -0.22), b=(-78, -10, 40), l=(0.52, -0.34, -0.40), lat=(0.70, -0.44, 0.60, 0)),
        key(5, h=(0.24, 0.0, -0.48), hr=(20, 14, 12), c=(52, 32, 22), n=(10, 6, 4), look=0.65,
            g=(-0.52, 0.30, 0.10), b=(-124, 24, 50), lat=(0.74, -0.46, 0.20, 0.7), l=(0.44, -0.30, -0.60), lc=0.1, L=(0.46, -0.36, 0.06, 28, 0), R=foot(OR, heel=34)),
        key(7, L=(0.52, -0.34, 0, 32, 0), lat=(0.74, -0.46, 0.13, 1)),
        key(10, h=(0.26, -0.01, -0.51), hr=(21, 14, 12), c=(55, 32, 20), g=(-0.52, 0.32, 0.02), b=(-130, 16, 50), lat=(0.74, -0.46, 0.13, 1), n=(2, 4, 2), look=0.9),
        key(13, lat=(0.74, -0.46, 0.13, 1), h=(0.20, 0.03, -0.44), c=(46, 26, 16)),
        key(17, lat=(0.72, -0.40, 0.60, 0), l=(0.56, -0.24, -0.36), h=(0.06, 0.11, -0.29), hr=(2, 2, 0), c=(10, 4, 6), g=(-0.64, 0.10, -0.32), b=(-90, -20, 40)),
        *step("L", 14, 21, (0.52, -0.34, 0, 32, 0), OL), key(20, R=OR),
        snap=True, take_of="reel_right")
    add("reel_up", "open", "open", 24,
        key(2, h=(-0.05, 0.20, -0.14), hr=(-16, -3, -8), c=(-38, -5, -4), n=(-36, -4, 0), look=0.0,
            g=(-0.62, 0.04, -0.12), b=(-68, -4, 40), l=(0.60, -0.10, 0.24)),
        key(5, h=(-0.05, 0.38, -0.16), hr=(-20, -3, -8), c=(-50, -4, -4), n=(-26, -4, 0), look=0.3,
            g=(-0.66, 0.10, 0.08), b=(-78, 14, 40), l=(0.62, -0.02, 0.40), L=foot(OL, heel=-18), R=(-0.36, 0.66, 0.11, -46, 10)),
        key(9, h=(-0.05, 0.46, -0.31), hr=(-10, -4, -8), c=(-26, -8, -3), n=(-4, -8, -4), look=0.7, g=(-0.68, 0.06, -0.24), b=(-74, -16, 40),
            l=(0.68, -0.04, 0.06), R=(-0.37, 0.90, 0, -48, 0), L=foot(OL, heel=-6)),
        key(15, h=(-0.05, 0.32, -0.29), hr=(-6, -5, -8), c=(-6, -11, -2), n=(2, -12, -8), g=(-0.62, 0.01, -0.44), b=(-63, -31, 40), L=OL),
        *step("R", 14, 22, (-0.37, 0.90, 0, -48, 0), OR),
        snap=True)
    # Struck in the face: the claw goes to the hood and the blade sweeps blind to keep the player off.
    add("reel_up_b", "open", "open", 24,
        key(2, h=(-0.04, 0.20, -0.17), hr=(-12, 2, -10), c=(-32, 6, 6), n=(-34, 12, 10), look=0.0,
            g=(-0.62, -0.06, -0.14), b=(-60, 0, 40), l=(0.52, -0.26, 0.10)),
        key(5, h=(0.02, 0.28, -0.26), hr=(-8, 4, -16), c=(-18, 10, -18), n=(-8, 12, 4), g=(-0.56, -0.34, -0.06), b=(-62, 14, 60),
            l=(0.14, -0.36, 0.20), lc=0.55, lo=(30, 0), R=(-0.36, 0.60, 0.08, -48, 8), L=foot(OL, heel=-10)),
        key(8, h=(0.04, 0.32, -0.31), hr=(-2, 5, -18), c=(4, 12, -24), n=(16, 8, -8), l=(0.10, -0.34, 0.16), lc=0.7, R=(-0.38, 0.74, 0, -50, 0)),
        key(12, h=(0.03, 0.30, -0.31), hr=(0, 4, -4), c=(8, 8, 18), n=(20, 4, 8), g=(-0.12, -0.60, -0.14), b=(24, 6, 84),
            l=(0.12, -0.34, 0.14)),
        key(16, h=(0.0, 0.24, -0.27), c=(0, 0, 14), n=(6, -8, 0), g=(-0.18, -0.58, -0.28), b=(20, -14, 70), l=(0.40, -0.34, -0.02), lc=0.2),
        key(20, g=(-0.54, -0.20, -0.42), b=(-34, -30, 50), l=(0.60, -0.14, -0.20), lo=(0, 6)),
        *step("R", 14, 22, (-0.38, 0.74, 0, -50, 0), OR), key(14, L=OL),
        snap=True, take_of="reel_up")
    add("reel_down", "open", "open", 26,
        key(2, h=(-0.03, 0.06, -0.31), hr=(14, -2, -8), c=(34, -4, -2), n=(24, 0, 0), look=0.2,
            g=(-0.52, -0.22, -0.40), b=(-50, -26, 40), l=(0.48, -0.36, -0.38)),
        key(5, h=(-0.02, -0.04, -0.46), hr=(24, -1, -8), c=(60, -2, -2), n=(16, 0, 0), look=0.6,
            g=(-0.46, -0.20, -0.44), b=(-58, -18, 40), l=(0.40, -0.26, -0.50), R=foot(OR, heel=36), L=(0.29, -0.44, 0.05, 18, 0)),
        key(8, L=(0.30, -0.54, 0, 18, 0), h=(-0.02, -0.06, -0.49), c=(62, -3, -2), n=(6, 0, 0), look=0.88),
        key(12, h=(-0.02, 0.0, -0.44), hr=(18, -1, -8), c=(50, -4, -2), n=(2, -2, 0), look=0.9, R=foot(OR, heel=26), L=(0.30, -0.54, 0, 18, 0)),
        key(19, h=(-0.04, 0.12, -0.26), hr=(-2, -4, -8), c=(2, -10, -2), n=(4, -12, -8), R=OR, g=(-0.61, -0.04, -0.45)),
        *step("L", 13, 21, (0.30, -0.54, 0, 18, 0), OL),
        snap=True)
    # The leg gives: down on one knee, the blade out for balance, and up again at once.
    knee = (-0.30, 0.70, 0, -24, 74)
    add("reel_down_b", "open", "open", 26,
        key(2, h=(-0.04, 0.12, -0.30), hr=(4, -4, -10), c=(16, -8, -10), n=(24, -4, 0), look=0.2,
            g=(-0.62, -0.10, -0.26), b=(-74, -14, 40), l=(0.44, -0.44, -0.28)),
        key(4, R=(-0.32, 0.56, 0.07, -34, 50)),
        key(7, h=(-0.05, 0.17, -0.55), hr=(8, -5, -12), c=(40, -8, -14), n=(18, -4, 0), look=0.6, g=(-0.66, 0.08, -0.14), b=(-100, -14, 60),
            l=(0.30, -0.50, -0.36), lc=0.5, R=knee, L=OL),
        key(9, h=(-0.05, 0.17, -0.52), c=(34, -8, -14), n=(8, -4, 0), look=0.8),
        key(13, h=(-0.05, 0.17, -0.53), hr=(6, -5, -12), c=(32, -8, -12), n=(2, -4, 0), look=0.9, R=knee, l=(0.34, -0.46, -0.40)),
        key(19, h=(-0.05, 0.16, -0.33), hr=(-2, -5, -9), c=(6, -10, -4), n=(0, -12, -8), g=(-0.64, 0.02, -0.38), b=(-72, -28, 40), l=(0.58, -0.18, -0.26), lc=0.2),
        *step("R", 14, 22, knee, OR, 0.05),
        snap=True, take_of="reel_down")

    # The blow that ends the exchange: folded, driven back, caught on one knee against the blade.
    add("finisher_hit", "open", "open", 58,
        key(2, h=(-0.02, 0.22, -0.16), hr=(4, 0, -10), c=(26, 4, -4), n=(30, 0, 0), look=0.0,
            g=(-0.46, -0.44, -0.26), b=(-40, -14, 40), l=(0.34, -0.60, -0.26)),
        key(6, h=(-0.02, 0.46, -0.24), hr=(-10, -2, -10), c=(-24, -4, -8), n=(-34, -6, 0),
            g=(-0.60, -0.20, 0.10), b=(-58, 30, 40), l=(0.64, -0.30, 0.14), lc=0.0,
            L=(0.24, -0.02, 0.10, 16, -14), R=(-0.30, 0.62, 0.06, -42, 10)),
        key(11, h=(0.0, 0.50, -0.40), hr=(2, 0, -14), c=(10, 0, -12), n=(4, 0, 0), L=(0.24, 0.12, 0, 14, 0),
            R=(-0.24, 0.94, 0, -20, 50), g=(-0.36, -0.46, -0.16), b=flat(-24, -48, 90), l=(0.40, -0.44, -0.10)),
        key(17, h=(0.0, 0.48, -0.56), hr=(10, 0, -16), c=(38, 0, -12), n=(26, 0, 0), pierce=0,
            g=(-0.14, -0.50, -0.06), b=flat(-6, -66, 90), l=(0.10, -0.46, -0.10), lw=1, lc=0.8,
            R=(-0.22, 0.98, 0, -14, 60)),
        key(30, h=(0.0, 0.48, -0.54), hr=(9, 0, -16), c=(33, 0, -12), n=(16, 0, 0), g=(-0.14, -0.50, -0.04),
            b=flat(-6, -66, 90), lw=1, L=(0.24, 0.12, 0, 14, 0), R=(-0.22, 0.98, 0, -14, 60)),
        key(40, h=(-0.02, 0.36, -0.26), hr=(2, -2, -12), c=(12, -4, -8), n=(4, -8, -4), g=(-0.40, -0.28, -0.34),
            b=(-30, -44, 20), lw=0, R=(-0.26, 0.66, 0.06, -34, 20), l=(0.52, -0.24, -0.28), look=0.15),
        key(46, R=O["R"], L=(0.24, 0.12, 0, 14, 4)),
        key(51, L=(0.24, -0.10, 0.05, 16, 0), h=(-0.05, 0.20, -0.17), c=(-10, -9, -4)),
        key(55, L=O["L"]),
        snap=True)

    # Gathers itself: drags the blade back in front, rolls the shoulders, eyes come up last.
    add("recover", "open", "ready", 28,
        key(7, h=(-0.02, 0.10, -0.20), hr=(2, -3, -14), c=(12, -6, -10), n=(18, -4, -4), look=0.3,
            g=(-0.56, -0.12, -0.52), b=(-48, -30, 50), l=(0.54, -0.26, -0.34)),
        key(12, L=(0.20, -0.32, 0.05, 10, 0)),
        key(16, h=(0.0, 0.06, -0.17), hr=(5, -1, -26), c=(20, -3, -20), n=(10, 0, 0), look=0.7, L=L,
            g=(-0.46, -0.18, -0.54), b=(-20, -30, 60), R=(-0.25, 0.34, 0.02, -40, 0)),
        key(21, R=R_))

    # ----------------------------------------------------------------------- the rest
    # Walks in from 2.4 m behind its mark, blade scoring the ground, and brings it round to face.
    T = 2.4
    def at(f, y, yaw, x):
        return (x, T + y, f, yaw, 0)
    walk = dict(S, travel=T, L=behind(L, T), R=behind(R_, T))
    add("approach", "ready", "ready", 84,
        key(0, L=walk["L"], R=walk["R"], travel=T, h=S["h"]),
        key(8, h=(-0.02, 0.0, -0.12), hr=(5, -2, -26), c=(16, -4, -26), g=(-0.56, 0.08, -0.46), b=(-104, -30, 70),
            R=walk["R"], travel=T - 0.10, l=(0.42, -0.20, -0.50), lc=0.4),
        key(14, R=(-0.20, 2.08, 0.12, -20, 16), travel=T - 0.42, g=(-0.56, 0.14, -0.44), b=(-142, -30, 74),
            h=(0.04, 0.0, -0.08), c=(17, 3, -18), hr=(5, 3, -14)),
        key(20, R=(-0.18, 1.46, 0, -12, 0), L=walk["L"], travel=T - 0.76, h=(0.0, 0.0, -0.17), c=(19, 0, -8)),
        key(26, h=(-0.05, 0.0, -0.08), c=(17, -4, -12), hr=(5, -4, -6), l=(0.40, -0.34, -0.44)),
        key(27, L=(0.17, 1.46, 0.12, 6, 14), travel=T - 1.08),
        key(34, L=(0.17, 0.74, 0, 6, 0), R=(-0.18, 1.46, 0, -12, 10), travel=T - 1.46, h=(0.0, 0.0, -0.17),
            c=(19, 0, -26), l=(0.42, -0.10, -0.50)),
        key(41, h=(0.05, 0.0, -0.08), c=(17, 4, -20), hr=(5, 4, -18), R=(-0.20, 0.86, 0.12, -22, 14), travel=T - 1.80),
        key(48, R=R_, L=(0.17, 0.74, 0, 6, 8), travel=T - 2.12, h=(0.0, 0.0, -0.17),
            c=(19, 0, -14), g=(-0.56, 0.12, -0.44), b=(-138, -30, 74), l=(0.40, -0.30, -0.44)),
        key(55, L=(0.17, 0.12, 0.11, 8, 10), travel=T - 2.30, h=(-0.04, 0.0, -0.09), c=(17, -3, -20),
            g=(-0.56, 0.0, -0.44), b=(-112, -24, 70)),
        key(62, L=L, R=R_, travel=0.0, h=(0.0, -0.03, -0.19), hr=(6, 0, -28), c=(20, 0, -24), g=(-0.52, -0.16, -0.40),
            b=(-46, -20, 66), l=(0.44, -0.34, -0.38)),
        key(72, h=(0, 0.02, -0.12), g=(-0.43, -0.17, -0.50), b=(-13, -37, 62), c=(16, -2, -22)),
        travel=T)

    # Opens its arms to show the burning chest, then levels the blade at the player.
    add("taunt", "ready", "ready", 84,
        key(12, h=(0.0, 0.12, -0.10), hr=(-4, 0, -14), c=(-10, 0, -8), n=(-10, 4, 0), g=(-0.62, -0.10, -0.12),
            b=(-84, 14, 30), l=(0.64, -0.12, -0.10), lo=(-20, 60), lc=0.05),
        key(22, h=(0.0, 0.14, -0.09), hr=(-7, 0, -8), c=(-22, 0, -2), n=(-22, 6, 0), look=0.6, g=(-0.66, -0.06, 0.10),
            b=(-88, 34, 30), l=(0.68, -0.08, 0.12), lo=(-20, 80), lc=0.0),
        key(32, h=(0.0, 0.14, -0.10), c=(-20, 2, 0), n=(-18, -8, 0), look=0.6, g=(-0.66, -0.06, 0.09),
            b=(-90, 32, 30), l=(0.68, -0.08, 0.11), lc=0.25),
        key(42, h=(-0.01, 0.02, -0.12), hr=(4, -1, -24), c=(12, -3, -6), n=(8, 6, 4), look=1.0,
            g=(-0.20, -0.66, -0.04), b=(4, 11, 88), l=(0.46, -0.06, -0.42), lc=0.7, lo=(0, 0)),
        key(48, g=(-0.19, -0.68, -0.05), b=(2, 8, 90), c=(14, -3, -2)),
        key(60, g=(-0.19, -0.67, -0.06), b=(-1, 9, 88), n=(8, 9, 4), h=(0.0, 0.0, -0.13), c=(14, -4, -4),
            l=(0.46, -0.10, -0.42)),
        key(72, g=(-0.42, -0.30, -0.36), b=(-16, -24, 70), n=(4, 4, 0)))

    # Thrown back two steps, it comes on once more and tries to lift the blade. It cannot: the point
    # sinks, bites, and it goes down behind it on one knee. It looks up at the player a last time,
    # then the head goes, the claw slips off the hilt, and it stays there, kneeling at its own sword.
    kneel = dict(L=(0.30, -0.50, 0, 12, 0), R=(-0.26, 0.54, 0, -14, 74))
    add("death", "open", "down", 144,
        key(2, h=(-0.04, 0.20, -0.17), hr=(-12, -3, -10), c=(-30, -6, -6), n=(-30, 4, 0), look=0.0,
            g=(-0.66, 0.04, -0.20), b=(-74, -12, 40), l=(0.62, -0.16, 0.10)),
        key(5, h=(-0.02, 0.36, -0.20), hr=(-13, -2, -12), c=(-27, -2, -14), n=(-24, 8, 4), R=(-0.34, 0.58, 0.10, -46, 14),
            L=foot(O["L"], heel=-14), g=(-0.70, 0.06, -0.10), b=(-92, 2, 40)),
        key(8.5, R=(-0.34, 0.86, 0, -48, 4), L=foot(O["L"], heel=10)),
        key(12, h=(0.02, 0.52, -0.27), hr=(0, 3, -20), c=(8, 6, -26), n=(16, 6, 6), L=(0.30, -0.10, 0.10, 18, 4),
            g=(-0.60, -0.06, -0.44), b=(-78, -36, 40), l=(0.52, -0.30, -0.22)),
        key(16, h=(0.04, 0.56, -0.34), hr=(10, 4, -22), c=(36, 7, -28), n=(26, 2, 6), L=(0.30, 0.16, 0, 16, 0), R=(-0.34, 0.86, 0, -48, 4),
            g=(-0.50, -0.20, -0.52), b=(-58, -38, 46), l=(0.24, -0.40, -0.42), lc=0.6),
        key(23, h=(0.05, 0.52, -0.31), hr=(8, 3, -20), c=(33, 5, -26), n=(20, 0, 4), L=(0.30, 0.16, 0, 16, 0),
            R=(-0.34, 0.86, 0, -48, 16), l=(0.22, -0.40, -0.40)),
        key(28, L=(0.31, -0.16, 0.13, 14, 14), h=(0.02, 0.30, -0.25), c=(28, -4, -20), n=(4, -4, 2), look=0.6,
            g=(-0.44, -0.22, -0.52), b=(-44, -38, 54)),
        key(33, L=kneel["L"], R=(-0.34, 0.86, 0, -40, 34), h=(-0.02, 0.05, -0.30), hr=(10, -2, -16), c=(32, -5, -14), look=0.8,
            g=(-0.30, -0.36, -0.46), b=(-26, -36, 64), l=(0.22, -0.46, -0.34), lc=0.2),
        key(37, R=(-0.32, 0.72, 0.09, -34, 26)),
        key(42, R=(-0.29, 0.54, 0, -28, 14), L=kneel["L"], h=(-0.01, 0.06, -0.25), hr=(4, 0, -16), c=(18, 0, -14), n=(2, 0, 0), look=0.95,
            g=(-0.12, -0.44, -0.30), b=(-8, -14, 78), lw=1, lc=0.9, l=(0.10, -0.46, -0.30)),
        key(49, h=(0.0, 0.08, -0.21), hr=(0, 0, -14), c=(6, 0, -12), n=(4, 2, 0), g=(-0.09, -0.46, -0.10), b=(-3, 14, 84)),
        key(52, g=(-0.09, -0.46, -0.07), b=(-4, 19, 84), c=(4, 1, -12)),
        key(54, g=(-0.08, -0.46, -0.10), b=(-1, 14, 85), c=(7, -1, -11)),
        key(56, g=(-0.08, -0.47, -0.07), b=(-3, 18, 86), c=(5, 1, -11), h=(0.0, 0.07, -0.20), look=0.95, n=(2, 0, 0), at=(0, -0.60, 1.36, 0)),
        key(61, h=(0.0, 0.05, -0.23), hr=(4, 0, -12), c=(16, 0, -8), n=(14, 0, 0), look=0.5, b=(-1, -34, 88), g=(-0.06, -0.46, 0.0)),
        key(64, at=(0.0, -0.60, 1.36, 1), b=flat(0, -72, 90), pierce=1, c=(28, 0, -6), h=(0.0, 0.0, -0.25), n=(24, 0, 0), look=0.2),
        key(70, at=(0.0, -0.61, 1.31, 1), b=flat(0, -72, 90), h=(0.0, 0.01, -0.28), hr=(6, 1, -10), c=(26, 2, -6), n=(22, 4, 0),
            R=(-0.29, 0.54, 0, -26, 26)),
        key(77, R=kneel["R"], h=(-0.02, 0.02, -0.545), hr=(8, -2, -8), c=(38, -3, -4), n=(34, 0, 0), look=0.0,
            at=(0.0, -0.69, 1.04, 1), b=flat(0, -73, 90)),
        key(80, h=(-0.02, 0.02, -0.515), c=(33, -2, -4), n=(22, 0, 0)),
        key(85, h=(-0.02, 0.02, -0.53), c=(36, -2, -4), n=(28, 2, 0)),
        key(97, h=(-0.01, 0.03, -0.515), hr=(5, -1, -8), c=(22, -1, -4), n=(0, 3, 0), look=0.9),
        key(106, h=(-0.01, 0.03, -0.515), c=(21, -1, -4), n=(-3, 5, 2), look=0.95, lw=1, lc=0.9, l=(0.16, -0.44, -0.10)),
        key(113, c=(27, 0, -4), n=(8, 5, 2), look=0.5, lw=0.9),
        key(119, h=(-0.02, 0.0, -0.535), hr=(9, -1, -6), c=(40, 3, -2), n=(38, 6, 2), look=0.0, lw=0, l=(0.28, -0.34, -0.40), lc=0.45),
        key(124, l=(0.27, -0.06, -0.66), c=(43, 4, -2), n=(42, 8, 2), lc=0.2, lo=(0, 0)),
        key(129, l=(0.27, -0.16, -0.65), n=(38, 8, 2)),
        key(134, h=(-0.02, -0.02, -0.54), hr=(10, -1, -6), c=(44, 5, -1), n=(41, 9, 2), l=(0.27, -0.11, -0.66), at=(0.0, -0.70, 1.02, 1),
            b=flat(0, -74, 90), lc=0.25, **kneel),
        snap=True)
    return out
