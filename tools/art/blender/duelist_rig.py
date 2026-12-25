"""Skeleton and pose solver for an upright two-handed swordsman, in plain numpy.

Metres; the figure faces -Y (towards the player), +X is its left side, which is the player's right,
+Z is up. A frame is described by a few readable channels (where the hips are, which way the chest
faces, where the grip is and where the blade points); `solve` turns them into a world transform for
every bone, with both arms reaching for the grip and both feet planted where they were put.

Angles are degrees about world axes: pitch + leans towards the player, roll + leans towards the
player's right, yaw + turns towards the player's right.
"""
import math

import numpy as np

UP = np.array((0.0, 0.0, 1.0))
FWD = np.array((0.0, -1.0, 0.0))


def v3(*a):
    return np.array(a, float)


def unit(v):
    return v / max(1e-9, math.sqrt(float(v @ v)))


def rx(a):
    c, s = math.cos(math.radians(a)), math.sin(math.radians(a))
    return np.array(((1, 0, 0), (0, c, -s), (0, s, c)), float)


def ry(a):
    c, s = math.cos(math.radians(a)), math.sin(math.radians(a))
    return np.array(((c, 0, s), (0, 1, 0), (-s, 0, c)), float)


def rz(a):
    c, s = math.cos(math.radians(a)), math.sin(math.radians(a))
    return np.array(((c, -s, 0), (s, c, 0), (0, 0, 1)), float)


def lean_turn(p):
    """(pitch, roll, yaw): the turn happens first, then the lean, so a lean is always read in the
    player's frame whichever way the body is turned."""
    return ry(p[1]) @ rx(p[0]) @ rz(p[2])


def axis_angle(axis, deg):
    a = unit(axis)
    c, s = math.cos(math.radians(deg)), math.sin(math.radians(deg))
    k = np.array(((0, -a[2], a[1]), (a[2], 0, -a[0]), (-a[1], a[0], 0)))
    return np.eye(3) + s * k + (1 - c) * (k @ k)


def rotvec(r):
    c = max(-1.0, min(1.0, (np.trace(r) - 1) / 2))
    a = math.acos(c)
    if a < 1e-6:
        return np.zeros(3)
    if a > math.pi - 1e-3:
        m = (r + np.eye(3)) / 2
        i = int(np.argmax(np.diag(m)))
        return unit(m[:, i]) * a
    w = np.array((r[2, 1] - r[1, 2], r[0, 2] - r[2, 0], r[1, 0] - r[0, 1]))
    return w * a / (2 * math.sin(a))


def slerp(a, b, t):
    w = rotvec(a.T @ b)
    n = math.sqrt(float(w @ w))
    return a if n < 1e-6 else a @ axis_angle(w, math.degrees(n) * t)


def frame(a, b):
    """Right-handed basis whose first axis is `a` and whose second leans to `b`."""
    x = unit(a)
    y = unit(b - x * (b @ x))
    return np.stack((x, y, np.cross(x, y)), 1)


def turn_to(a, b):
    """Shortest rotation taking direction a to direction b."""
    a, b = unit(a), unit(b)
    w = np.cross(a, b)
    s = math.sqrt(float(w @ w))
    if s < 1e-7:
        return np.eye(3)
    return axis_angle(w, math.degrees(math.atan2(s, float(a @ b))))


# --------------------------------------------------------------------------------- skeleton
# name -> (head, tail, parent); ".L" bones are mirrored. Tails only matter for display and for the
# chains: the solver works from the heads.

ARM_OUT = {"shoulder": (0.265, 0.02, 1.70), "elbow": (0.475, 0.06, 1.40), "wrist": (0.60, -0.06, 1.095)}
LEG = {"hip": (0.125, 0.0, 1.05), "knee": (0.135, -0.035, 0.58), "ankle": (0.14, 0.03, 0.115),
       "ball": (0.14, -0.13, 0.03)}

BODY = {
    "root": ((0, 0, 0), (0, 0, 0.15), None),
    "hips": ((0, 0, 1.08), (0, 0, 1.20), "root"),
    "spine1": ((0, 0, 1.20), (0, 0, 1.36), "hips"),
    "spine2": ((0, 0, 1.36), (0, 0, 1.50), "spine1"),
    "chest": ((0, 0, 1.50), (0, 0.02, 1.76), "spine2"),
    "neck": ((0, 0.02, 1.78), (0, 0.0, 1.89), "chest"),
    "head": ((0, 0.0, 1.89), (0, 0.0, 2.10), "neck"),
    "clav.L": ((0.05, 0.0, 1.70), ARM_OUT["shoulder"], "chest"),
    "pauldron.L": (ARM_OUT["shoulder"], (0.42, 0.02, 1.70), "clav.L"),
    "upperarm.L": (ARM_OUT["shoulder"], ARM_OUT["elbow"], "clav.L"),
    "forearm.L": (ARM_OUT["elbow"], ARM_OUT["wrist"], "upperarm.L"),
    "hand.L": (ARM_OUT["wrist"], (0.64, -0.10, 1.00), "forearm.L"),
    "fingers.L": ((0.638, -0.098, 1.005), (0.654, -0.114, 0.966), "hand.L"),
    "claws.L": ((0.654, -0.114, 0.966), (0.674, -0.134, 0.919), "fingers.L"),
    "thumb.L": ((0.608, -0.116, 1.076), (0.617, -0.150, 1.040), "hand.L"),
    "thigh.L": (LEG["hip"], LEG["knee"], "hips"),
    "shin.L": (LEG["knee"], LEG["ankle"], "thigh.L"),
    "foot.L": (LEG["ankle"], LEG["ball"], "shin.L"),
    "toe.L": (LEG["ball"], (0.14, -0.21, 0.025), "foot.L"),
}
GRIP_ALONG, GRIP_PALM = 0.085, 0.040   # grip centre from the wrist: along the hand, out of the palm
SWORD_BACK = 0.185                      # the left hand holds this far towards the pommel
BLADE_TIP = 1.44                        # tip distance from the right hand


def mirror_name(n):
    return n[:-2] + ".R" if n.endswith(".L") else n


def skeleton(chains):
    """All bones as arrays, with the right side, the sword and the cloth chains added."""
    out = {}
    for n, (h, t, p) in BODY.items():
        out[n] = (v3(*h), v3(*t), p)
    for n, (h, t, p) in BODY.items():
        if n.endswith(".L"):
            m = v3(-1, 1, 1)
            out[mirror_name(n)] = (v3(*h) * m, v3(*t) * m, mirror_name(p))
    for c in chains:
        for i in range(len(c["points"]) - 1):
            out[f"{c['name']}{i + 1}"] = (c["points"][i], c["points"][i + 1],
                                          c["parent"] if i == 0 else f"{c['name']}{i}")
    h0, g0, p0 = hand_rest("R")
    grip = v3(*ARM_OUT["wrist"]) * v3(-1, 1, 1) + h0 * GRIP_ALONG + p0 * GRIP_PALM
    out["sword"] = (grip, grip + g0 * 0.4, "hand.R")
    out["sword_tip"] = (grip + g0 * BLADE_TIP, grip + g0 * (BLADE_TIP + 0.08), "sword")
    return out


def _side(side):
    return v3(1 if side == "L" else -1, 1, 1)


def hand_rest(side):
    """(along the hand, thumb side of the fist, out of the palm) in the rest pose."""
    m = _side(side)
    h = unit((v3(*BODY["hand.L"][1]) - v3(*BODY["hand.L"][0])) * m)
    g = unit(FWD - h * (FWD @ h))
    p = np.cross(h, g) * (-1 if side == "L" else 1)
    if p[0] * m[0] > 0:
        p = -p
    return h, g, p


REST_HAND = {s: hand_rest(s) for s in "LR"}
REST_ARM = {}
REST_LEG = {}
for _s in "LR":
    _m = _side(_s)
    _a = [v3(*ARM_OUT[k]) * _m for k in ("shoulder", "elbow", "wrist")]
    _l = [v3(*LEG[k]) * _m for k in ("hip", "knee", "ankle", "ball")]
    REST_ARM[_s] = _a
    REST_LEG[_s] = _l
UPPER = float(np.linalg.norm(REST_ARM["L"][1] - REST_ARM["L"][0]))
FORE = float(np.linalg.norm(REST_ARM["L"][2] - REST_ARM["L"][1]))
THIGH = float(np.linalg.norm(REST_LEG["L"][1] - REST_LEG["L"][0]))
SHIN = float(np.linalg.norm(REST_LEG["L"][2] - REST_LEG["L"][1]))


def two_bone(a, target, l1, l2, pole):
    """Middle joint and reached end of a two-bone limb; also how far short it fell."""
    d = target - a
    dist = math.sqrt(float(d @ d))
    u = d / max(dist, 1e-9)
    reach = min(max(dist, abs(l1 - l2) + 0.02), (l1 + l2) * 0.9985)
    x = (l1 * l1 - l2 * l2 + reach * reach) / (2 * reach)
    h = math.sqrt(max(0.0, l1 * l1 - x * x))
    side = unit(pole - u * (pole @ u))
    return a + u * x + side * h, a + u * reach, max(0.0, dist - reach)


def limb_turns(rest, pose):
    """World turns of a two-bone limb from its three rest and three posed joints."""
    n0 = np.cross(rest[1] - rest[0], rest[2] - rest[1])
    n1 = np.cross(pose[1] - pose[0], pose[2] - pose[1])
    return [frame(q1 - q0, n1) @ frame(r1 - r0, n0).T
            for r0, r1, q0, q1 in ((rest[0], rest[1], pose[0], pose[1]), (rest[1], rest[2], pose[1], pose[2]))]


def blade_axes(b):
    """Blade direction and edge direction from (turn, height, roll). Turn 0 points at the player and
    + swings to the player's right; height 90 is straight up and may run past it; roll 0 cuts
    vertically, roll 90 flat."""
    t = rz(b[0])
    e = math.radians(b[1])
    f = t @ FWD
    d = f * math.cos(e) + UP * math.sin(e)
    edge = -f * math.sin(e) + UP * math.cos(e)
    return d, axis_angle(d, b[2]) @ edge


def show_flat(turn, height, near=0.0):
    """The roll nearest `near` that turns the blade's flat to the player."""
    a = [blade_axes((turn, height, r))[1][1] for r in (0, 90)]
    r = math.degrees(math.atan2(-a[0], a[1]))
    return r + 180 * round((near - r) / 180)


SWORD_REST = frame(REST_HAND["R"][1], REST_HAND["R"][0])


BOTH = 0.72  # metres from the left shoulder to a hilt it can still close on


class Solver:
    def __init__(self, bones):
        self.bones = bones
        self.h = {n: b[0] for n, b in bones.items()}
        self.notes = {}
        self.at = 0
        self.pitch = {}

    def note(self, key, v):
        self.notes[key] = max(self.notes.get(key, (0.0, 0)), (v, self.at))

    def solve(self, c, pitches=None, left=None, right=None):
        """One frame: channel dict -> {bone: (turn from rest, head position)} for the body. pitches:
        how far each foot is up on its toes, when that has already been settled; left and right:
        likewise where the hands hold, as the chest sees it."""
        H = self.h
        out = {}
        travel = v3(0, c["travel"][0], 0)
        out["root"] = (np.eye(3), travel)
        rh, rc = lean_turn(c["hr"]), lean_turn(c["c"])
        hips = H["hips"] + c["h"] + travel
        out["hips"] = (rh, hips)
        turns = {"hips": rh, "spine1": slerp(rh, rc, 0.33), "spine2": slerp(rh, rc, 0.7), "chest": rc}
        pos = hips
        for p, n in (("hips", "spine1"), ("spine1", "spine2"), ("spine2", "chest")):
            pos = pos + turns[p] @ (H[n] - H[p])
            out[n] = (turns[n], pos)
        chest = pos

        def on_chest(q):
            return chest + rc @ (q - H["chest"])

        # The eyes stay on the player as far as `look` allows and the neck can turn.
        head_guess = on_chest(H["head"])
        to = v3(0, -3.0, 1.70) - head_guess + v3(0, 0, -0.1) + travel * 0
        yaw = math.degrees(math.atan2(to[0], -to[1]))
        pitch = -math.degrees(math.atan2(to[2], math.hypot(to[0], to[1])))
        want = rz(yaw) @ rx(pitch)
        rel = rotvec(rc.T @ want)
        a = math.degrees(math.sqrt(float(rel @ rel)))
        # Full turn as far as a neck and shoulders go easily, then stiffer and stiffer.
        soft = 1.0 if a < 72 else (72 + 32 * math.tanh((a - 72) / 32)) / a
        rhead = lean_turn(c["n"]) @ slerp(rc, want, float(c["look"][0]) * soft)
        rneck = slerp(rc, rhead, 0.45)
        neck = on_chest(H["neck"])
        out["neck"] = (rneck, neck)
        out["head"] = (rhead, neck + rneck @ (H["head"] - H["neck"]))

        # Hands. The grip is placed relative to the upper chest but along the world's axes.
        centre = on_chest(v3(0, -0.02, 1.64))
        d, edge = blade_axes(c["b"])
        w = c["at"][3]
        gr = (centre + c["g"]) * (1 - w) + c["at"][:3] * w
        self.right = rc.T @ (gr - chest)
        if right is not None:
            gr = chest + rc @ right
        lw = float(np.clip(c["lw"][0], 0, 1))
        lw = lw * lw * (3 - 2 * lw)
        if lw > 0 and c["at"][3] < 0.5:  # a hilt held in both hands stays where both can reach it
            to = on_chest(H["upperarm.L"]) - (gr - d * SWORD_BACK)
            gr = gr + unit(to) * max(0.0, float(np.linalg.norm(to)) - BOTH) * lw
        if c["pierce"][0] < 0.5:  # the blade rides on the ground, or that far into it, and no deeper
            ground = 0.03 - c["pierce"][0]
            tip = gr + d * BLADE_TIP
            if tip[2] < ground:
                flat = math.hypot(d[0], d[1])
                s = max(-0.999, min(0.999, (ground - gr[2]) / BLADE_TIP))
                k = math.sqrt(1 - s * s) / max(flat, 1e-6)
                nd = v3(d[0] * k, d[1] * k, s)
                edge = turn_to(d, nd) @ edge
                d = nd
        w = c["lat"][3]
        free = (centre + c["l"]) * (1 - w) + c["lat"][:3] * w
        for side, grip, swivel in (("R", gr, c["e"][0]), ("L", free, c["e"][1])):
            sg = 1 if side == "L" else -1
            if side == "L":
                grip = free * (1 - lw) + (out["sword"][1] - d * SWORD_BACK) * lw
                self.left = rc.T @ (grip - chest)
                if left is not None:
                    grip = chest + rc @ left
            # The shoulder follows the hand a little: up when it is raised, forward when it reaches.
            s0 = on_chest(H[f"upperarm.{side}"])
            cl = on_chest(H[f"clav.{side}"])
            want_u = unit(grip - s0)
            local = rc.T @ want_u
            lift = max(0.0, local[2] + 0.15) * 26 + min(0.0, local[2] + 0.75) * 10
            reach = max(-0.4, -local[1]) * 16 + max(0.0, -local[0] * sg) * 14
            rcl = rc @ rz(-sg * -reach) @ ry(-sg * lift)
            shoulder = cl + rcl @ (H[f"upperarm.{side}"] - H[f"clav.{side}"])
            out[f"clav.{side}"] = (rcl, cl)
            pole = rc @ v3(sg * 0.62, 0.42, -0.66)
            along = abs(float(unit(pole) @ unit(grip - shoulder)))
            pole = pole - UP * 1.6 * max(0.0, along - 0.55)  # an elbow with nowhere to go drops
            pole = axis_angle(grip - shoulder, swivel * sg) @ pole
            rest = REST_ARM[side]
            h0, g0, p0 = REST_HAND[side]
            fwd = arm = unit(grip - shoulder)
            for _ in range(7):
                gripped = self._fist(side, fwd, arm, d, rc)
                turn = gripped if side == "R" else None
                if side == "L":
                    bend, twist = c["lo"]
                    base = limb_turns(rest, [shoulder, *self._elbow(shoulder, grip - fwd * 0.1, pole)])[1]
                    turn = axis_angle(base @ h0, twist * sg) @ base
                    turn = axis_angle(turn @ g0, bend * sg) @ turn
                    turn = slerp(turn, gripped, lw) if lw > 0 else turn
                wrist = grip - turn @ (h0 * GRIP_ALONG + p0 * GRIP_PALM)
                elbow, end, short = two_bone(shoulder, wrist, UPPER, FORE, pole)
                fwd = unit(unit(end - elbow) + fwd * 0.35)
            self.note(f"short.{side}", short * (lw if side == "L" else 1))
            tu, tf = limb_turns(rest, [shoulder, elbow, end])
            out[f"upperarm.{side}"] = (tu, shoulder)
            out[f"forearm.{side}"] = (tf, elbow)
            out[f"hand.{side}"] = (turn, end)
            hang = unit(rest[1] - rest[0])  # the plate lifts with the arm but never spins with it
            swing = turn_to(rcl @ hang, tu @ hang)
            out[f"pauldron.{side}"] = (slerp(np.eye(3), swing, 0.38) @ rcl, shoulder)
            curl = c["lc"][0] * (1 - lw) + lw if side == "L" else 1.0
            self._fingers(out, side, turn, end, curl)
            if side == "R":  # the sword stays in the hand even if the arm ran out of reach
                gr2 = end + turn @ (h0 * GRIP_ALONG + p0 * GRIP_PALM)
                rs = frame(d, edge) @ SWORD_REST.T
                out["sword"] = (rs, gr2)
                out["sword_tip"] = (rs, gr2 + d * BLADE_TIP)

        for side in "LR":
            self._leg(out, side, c[side], rh, hips, travel, None if pitches is None else pitches[side])
        return out

    @staticmethod
    def _elbow(shoulder, wrist, pole):
        e, w, _ = two_bone(shoulder, wrist, UPPER, FORE, pole)
        return e, w

    @staticmethod
    def _fist(side, f, arm, d, rc):
        """Hand turn that closes on a grip running along d while the wrist stays near the line of
        the forearm f."""
        h0, g0, _ = REST_HAND[side]
        cosang = float(f @ d)
        # Forearm, whole arm and the body's down each have a say, so the hand cannot spin when the
        # blade happens to run on in line with the forearm.
        inline = max(0.0, float(arm @ d) - 0.75) * 4
        lean = f + arm * 0.9 - rc @ UP * (0.40 + 1.1 * inline) + rc @ FWD * 0.15
        perp = unit(lean - d * float(lean @ d))
        ang = math.radians(min(122.0, max(58.0, math.degrees(math.acos(max(-1, min(1, cosang)))))))
        h = d * math.cos(ang) + perp * math.sin(ang)
        g = d - h * float(d @ h)
        return frame(h, g) @ frame(h0, g0).T

    def _fingers(self, out, side, turn, wrist, curl):
        H = self.h
        sg = 1 if side == "L" else -1
        h0, g0, p0 = REST_HAND[side]
        hand = H[f"hand.{side}"]
        axis = np.cross(h0, p0)  # curls the fingertips towards the palm
        r1 = axis_angle(axis, -10 + 88 * curl)
        r2 = axis_angle(axis, 14 + 176 * curl)
        p1 = wrist + turn @ (H[f"fingers.{side}"] - hand)
        out[f"fingers.{side}"] = (turn @ r1, p1)
        out[f"claws.{side}"] = (turn @ r2, p1 + turn @ r1 @ (H[f"claws.{side}"] - H[f"fingers.{side}"]))
        rt = axis_angle(axis, 70 * curl) @ axis_angle(h0, sg * -38 * curl)
        out[f"thumb.{side}"] = (turn @ rt, wrist + turn @ (H[f"thumb.{side}"] - hand))

    def _leg(self, out, side, f, rh, hips, travel, pitch=None):
        H = self.h
        sg = 1 if side == "L" else -1
        rest = REST_LEG[side]
        hip = hips + rh @ (rest[0] - H["hips"])
        ball = v3(f[0], f[1], f[2] + rest[3][2])
        yaw = rz(f[3])
        settled = pitch is not None
        pitch = pitch if settled else f[4]
        for _ in range(40):  # a leg at full stretch lifts its heel instead of dragging the foot
            turn = yaw @ rx(pitch)
            ankle = ball + turn @ (rest[2] - rest[3])
            gap = float(np.linalg.norm(ankle - hip)) - (THIGH + SHIN) * 0.985
            if settled or gap <= 0 or pitch >= 62:
                break
            more = min(62.0, pitch + max(0.4, min(6.0, gap * 160)))
            if np.linalg.norm(ball + yaw @ rx(more) @ (rest[2] - rest[3]) - hip) >= np.linalg.norm(ankle - hip):
                break  # a foot out in front gains nothing by it
            pitch = more
        self.pitch[side] = pitch
        pole = yaw @ FWD * 0.8 + rh @ FWD * 0.45 + v3(sg * 0.12, 0, 0) + rh @ v3(0, 0, 0.1)
        knee, end, short = two_bone(hip, ankle, THIGH, SHIN, pole)
        self.note(f"leg.{side}", short)
        tt, ts = limb_turns(rest, [hip, knee, end])
        out[f"thigh.{side}"] = (tt, hip)
        out[f"shin.{side}"] = (ts, knee)
        out[f"foot.{side}"] = (turn, end)
        out[f"toe.{side}"] = (yaw @ rx(min(pitch, 0) + max(0, pitch - 55)), end + turn @ (rest[3] - rest[2]))
