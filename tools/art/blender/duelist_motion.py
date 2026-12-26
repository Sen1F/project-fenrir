"""Turns keyed channels into frames for the duelist rig, and lets cloth trail behind them.

A clip is a list of keys, each naming only the channels it sets. Values run through the keys on
curves that never overshoot, so a hold stays a hold. The hips are read a little early and the chest
a little less early than the blade, which gives every blow its order: hips, shoulders, steel.
"""
import math

import numpy as np

import duelist_rig as R

FPS = 30
SUBSTEPS = 4
CHANNELS = {"h": 3, "hr": 3, "c": 3, "n": 3, "look": 1, "L": 5, "R": 5, "g": 3, "b": 3, "l": 3,
            "lw": 1, "lo": 2, "lc": 1, "e": 2, "travel": 1, "pierce": 1, "at": 4, "lat": 4}
LEAD = {"h": 1.7, "hr": 1.7, "c": 0.8, "n": -1.2, "l": -0.8}  # frames ahead of the blade
ARC = ("g", "l")  # hand positions swing around the chest instead of cutting across it


def key(frame, base=None, **over):
    """A key: every channel of `base` (if given) with some replaced."""
    ch = dict(base or {})
    ch.update(over)
    return frame, {k: np.atleast_1d(np.array(v, float)) for k, v in ch.items()}


def _slopes(t, y, free_start):
    h = np.diff(t)
    d = np.diff(y, axis=0) / h[:, None]
    m = np.zeros_like(y)
    for i in range(1, len(t) - 1):
        a, b = d[i - 1], d[i]
        w1, w2 = 2 * h[i] + h[i - 1], h[i] + 2 * h[i - 1]
        same = a * b > 0
        with np.errstate(divide="ignore", invalid="ignore"):
            hm = (w1 + w2) / (w1 / a + w2 / b)
        m[i] = np.where(same, hm, 0)
    if free_start:
        m[0] = d[0] * 1.25
    return m


class Curve:
    def __init__(self, ts, ys, free_start):
        self.t = np.array(ts, float)
        self.y = np.array(ys, float)
        self.m = _slopes(self.t, self.y, free_start) if len(ts) > 1 else None

    def at(self, t):
        if self.m is None or t <= self.t[0]:
            return self.y[0]
        if t >= self.t[-1]:
            return self.y[-1]
        i = int(np.searchsorted(self.t, t, side="right")) - 1
        h = self.t[i + 1] - self.t[i]
        s = (t - self.t[i]) / h
        return ((1 + 2 * s) * (1 - s) ** 2 * self.y[i] + s * (1 - s) ** 2 * h * self.m[i]
                + s * s * (3 - 2 * s) * self.y[i + 1] + s * s * (s - 1) * h * self.m[i + 1])


def smooth(x):
    x = min(1.0, max(0.0, x))
    return x * x * (3 - 2 * x)


class Clip:
    def __init__(self, name, start, end, keys, length, loop=False, contact=None, chain=None,
                 snap=False, sway=None, lead=1.0, drive=None, **info):
        """start, end: names of the held poses it begins and ends in. snap: the clip opens at full
        speed (a body being hit). sway: extra motion added per frame, f(phase 0..1) -> channels.
        drive: {channel: frames} by which a part runs ahead of the blade through a blow, so that the
        feet are down and the hips spent before the steel arrives; it has worn off by the chain."""
        self.name, self.start, self.end, self.length = name, start, end, length
        self.loop, self.contact, self.chain, self.snap, self.sway = loop, contact, chain, snap, sway
        self.info, self.lead, self.drive = info, lead, drive or {}
        self.curves = {}
        for ch in CHANNELS:
            at = {f: k[ch] for f, k in keys if ch in k}  # a later key at the same frame wins
            ts = sorted(at)
            ys = [at[t] for t in ts]
            if ch in ARC:
                ys = [np.append(y, np.linalg.norm(y)) for y in ys]
            self.curves[ch] = Curve(ts, ys, snap)

    def channels(self, frame):
        out = {}
        ease = smooth(frame / 6) * smooth((self.length - frame) / 6)
        if self.snap:  # struck: at speed from the first frame, but no joint gets there in one
            ease = smooth((self.length - frame) / 6) * min(1.0, frame / 5)
            frame -= 0.8 * min(1.0, frame / 1.6) * smooth((12 - frame) / 9)
        rush = 0.0
        if self.drive:
            f = frame - self.contact
            rush = smooth((f + 10) / 6) * smooth((min(7, self.chain - self.contact) - f) / 6)
        for ch, cv in self.curves.items():
            v = cv.at(frame + LEAD.get(ch, 0.0) * self.lead * ease + self.drive.get(ch, 0.0) * rush)
            if ch in ARC:
                v = v[:3] / max(1e-6, np.linalg.norm(v[:3])) * v[3]
            out[ch] = v
        if self.sway:
            for ch, add in self.sway(frame / self.length).items():
                out[ch] = out[ch] + np.array(add, float)
        return out


# ------------------------------------------------------------------------------------- cloth

def calm_elbow(frames, side, kept=(), limit=14.0):
    """A nearly straight arm can swing its elbow round in a frame; spread such a swing out. The
    shoulder, the hand, the first and last frames and those `kept` are left alone."""
    up, low, hand = f"upperarm.{side}", f"forearm.{side}", f"hand.{side}"
    ref, last, around = None, None, []
    for b in frames:
        a, e, w = b[up][1], b[low][1], b[hand][1]
        u = R.unit(w - a)
        ref = np.cross(u, R.UP) if ref is None else R.turn_to(last, u) @ ref
        ref = R.unit(ref - u * float(ref @ u))
        last = u
        side_ = np.cross(u, ref)
        out = (e - a) - u * float((e - a) @ u)
        around.append((u, ref, side_, float((e - a) @ u), math.sqrt(float(out @ out)), math.atan2(float(out @ side_), float(out @ ref))))
    turn = np.degrees(np.unwrap([x[5] for x in around]))
    n = len(turn)
    was = turn.copy()
    for _ in range(80):
        step = np.abs(np.diff(turn))
        if step.max() <= limit:
            break
        busy = {j for i in np.nonzero(step > limit)[0] for j in range(i - 1, i + 3)}
        turn = np.array([(turn[i - 1] + 2 * t + turn[i + 1]) / 4 if i in busy and 0 < i < n - 1 and i not in kept else t for i, t in enumerate(turn)])
    for i, b in enumerate(frames):
        if abs(turn[i] - was[i]) < 0.01:
            continue
        u, ref, side_, x, r, _ = around[i]
        t = math.radians(turn[i])
        a, w = b[up][1], b[hand][1]
        elbow = a + u * x + (ref * math.cos(t) + side_ * math.sin(t)) * r
        tu, tf = R.limb_turns(R.REST_ARM[side], [a, elbow, w])
        b[up], b[low] = (tu, a), (tf, elbow)


def calm_hand(frames, side="L", kept=(), limit=38.0):
    """Letting go of the grip or taking it can ask the wrist for half a turn at once; spread any such
    turn over the frames around it. The forearm, the first and last frames and those `kept` are left
    alone."""
    arm, hand = f"forearm.{side}", f"hand.{side}"
    held = [f"fingers.{side}", f"claws.{side}", f"thumb.{side}"]
    loc = [b[arm][0].T @ b[hand][0] for b in frames]
    n = len(loc)
    for _ in range(60):
        step = [math.degrees(np.linalg.norm(R.rotvec(loc[i].T @ loc[i + 1]))) for i in range(n - 1)]
        if max(step) <= limit:
            break
        busy = {j for i, s in enumerate(step) if s > limit for j in range(i - 1, i + 3)}
        loc = [R.slerp(m, R.slerp(loc[i - 1], loc[i + 1], 0.5), 0.5) if i in busy and 0 < i < n - 1 and i not in kept else m
               for i, m in enumerate(loc)]
    for b, m in zip(frames, loc):
        old, wrist = b[hand]
        turn = b[arm][0] @ m
        fix = turn @ old.T
        b[hand] = (turn, wrist)
        for k in held:
            b[k] = (fix @ b[k][0], wrist + fix @ (b[k][1] - wrist))


NEAR = 0.46  # metres from shoulder to grip: any closer and the elbow has to flip


def calm_reach(places, free, shoulder, limit):
    """Hands are judged from the chest that carries them: a swing too quick for a shoulder is spread
    over the frames around it. Frames that are not free stay as they are."""
    loc, n = list(places), len(places)
    for i, p in enumerate(loc):  # nor may a hand pass through its own shoulder: it goes round in front
        d = p - shoulder
        far = float(np.linalg.norm(d))
        if 0 < i < n - 1 and free[i] and far < NEAR:
            loc[i] = shoulder + R.unit(d - R.v3(0, NEAR - far, 0)) * (0.8 * NEAR + 0.2 * far)
    for _ in range(80):
        arm = [R.unit(p - shoulder) for p in loc]
        busy = {j for i in range(n - 1) if math.degrees(math.acos(max(-1.0, min(1.0, float(arm[i] @ arm[i + 1]))))) > limit
                for j in range(i - 1, i + 3) if 0 < j < n - 1 and free[j]}
        if not busy:
            break
        old = list(loc)
        for i in busy:
            loc[i] = (old[i - 1] + 2 * old[i] + old[i + 1]) / 4
    return loc


def calm_values(v, limit, kept=()):
    """Smooth a list of numbers only where it steps by more than limit; its ends and the `kept` stay."""
    v = np.array(v, float)
    for _ in range(80):
        busy = {j for i in np.nonzero(np.abs(np.diff(v)) > limit)[0] for j in range(i - 1, i + 3) if 0 < j < len(v) - 1 and j not in kept}
        if not busy:
            break
        old = v.copy()
        for i in busy:
            v[i] = (old[i - 1] + 2 * old[i] + old[i + 1]) / 4
    return v


def quickest(frames, bones):
    """The joint that turns most between two frames, against its parent: (degrees, bone, frame)."""
    worst = (0.0, "", 0)
    for n, (_, _, parent) in bones.items():
        if parent in frames[0] and n in frames[0] and not n.startswith("sword"):
            loc = [f[parent][0].T @ f[n][0] for f in frames]
            for i in range(len(loc) - 1):
                worst = max(worst, (math.degrees(np.linalg.norm(R.rotvec(loc[i].T @ loc[i + 1]))), n, i))
    return worst


STANDS = 0.03   # metres a foot may be off the ground by its ankle or its toes, whichever is lower: the stage's own measure
SLACK = 0.35    # frames by which two parts may peak out of order


def peak(speed, contact):
    """When a speed is greatest around a contact, in frames from it, read between the samples."""
    lo = max(0, contact - 9)
    w = speed[lo:contact + 5]
    i = int(np.argmax(w))
    bend = w[i - 1] - 2 * w[i] + w[i + 1] if 0 < i < len(w) - 1 else 0
    return lo + i + 0.5 - contact + (0.5 * (w[i - 1] - w[i + 1]) / bend if bend else 0)


def strikes_well(at, turn, heights, contact):
    """What is wrong with a blow, and its numbers in a line. at: {part: places per frame}, turn: {part: 3x3 per
    frame}, heights: {side: how high that foot is off its stand per frame}. Both feet must bear by the
    frame before contact and stay down, and the speeds peak in the order hips, chest, hand, blade."""
    wrong = []
    for side, h in heights.items():
        near = h[contact - 1:contact + 3]
        if max(near) > STANDS or min(h) < -STANDS - 0.01:
            wrong.append(f"foot {side} {max(near):.2f} m up at contact, lowest {min(h):.2f}")
    parts = ("hips", "chest", "hand.R", "sword_tip")
    when = [peak(np.linalg.norm(np.diff(np.array(at[n]), axis=0), axis=1), contact) for n in parts]
    turns = [peak(np.array([np.linalg.norm(R.rotvec(a.T @ b)) for a, b in zip(turn[n], turn[n][1:])]), contact) for n in parts[:2]]
    if any(a > b + SLACK for a, b in zip(when, when[1:])) or turns[0] > turns[1]:
        wrong.append("parts peak out of order")
    if abs(when[-1]) > 2.5:
        wrong.append("the blade is not at its fastest near contact")
    return wrong, "hips {:+.1f} chest {:+.1f} hand {:+.1f} blade {:+.1f}, turning hips {:+.1f} chest {:+.1f}".format(*when, *turns)


def solve_clip(clip, solver):
    """Every frame of a clip, with no joint asked to turn faster than it could."""
    channels = [clip.channels(f) for f in range(clip.length + 1)]
    pitch, left, right = {"L": [], "R": []}, [], []
    for c in channels:
        solver.solve(c)
        for s in "LR":
            pitch[s].append(solver.pitch[s])
        left.append(solver.left)
        right.append(solver.right)
    kept = (clip.contact, clip.chain)  # where other clips take over
    pitch = {s: calm_values(p, 18.0, kept) for s, p in pitch.items()}
    left = calm_reach(left, [f not in kept and c["lw"][0] < 0.98 and c["lat"][3] < 0.02 for f, c in enumerate(channels)],
                      R.v3(0.26, 0.02, 0.20), 15.0)
    right = calm_reach(right, [f not in kept and c["at"][3] < 0.02 for f, c in enumerate(channels)], R.v3(-0.26, 0.02, 0.20), 26.0)
    solver.notes, frames = {}, []
    for f, c in enumerate(channels):
        solver.at = f
        frames.append(solver.solve(c, {s: pitch[s][f] for s in "LR"}, left[f], right[f]))
    steady(frames, kept)
    return frames


def calm_plate(frames, side, kept=(), limit=22.0):
    """A shoulder plate follows its arm, but not the flip an arm makes on its way overhead."""
    clav, plate = f"clav.{side}", f"pauldron.{side}"
    loc = [b[clav][0].T @ b[plate][0] for b in frames]
    n = len(loc)
    for _ in range(80):
        step = [math.degrees(np.linalg.norm(R.rotvec(loc[i].T @ loc[i + 1]))) for i in range(n - 1)]
        busy = {j for i, s in enumerate(step) if s > limit for j in range(i - 1, i + 3) if 0 < j < n - 1 and j not in kept}
        if not busy:
            break
        old = list(loc)
        for i in busy:
            loc[i] = R.slerp(old[i], R.slerp(old[i - 1], old[i + 1], 0.5), 0.5)
    for b, m in zip(frames, loc):
        b[plate] = (b[clav][0] @ m, b[plate][1])


def steady(frames, kept=()):
    for side in "LR":
        calm_elbow(frames, side, kept)
        calm_plate(frames, side, kept)
    calm_hand(frames, "L", kept)
    calm_hand(frames, "R", kept)


class Cloth:
    """Hanging strips simulated as chains of points on springs, one group per garment."""

    def __init__(self, groups, bones):
        self.groups = groups
        self.h = {n: b[0] for n, b in bones.items()}

    def _goals(self, g, body):
        r, p = body[g["parent"]]
        return p + (g["pts"] - self.h[g["parent"]]) @ r.T, r

    @staticmethod
    def _capsules(g, body):
        out = []
        for a, b, rad in g["avoid"]:
            pa, pb = body[a][1], body[b][1]
            out.append((pa, pb, rad))
        return out

    def rest(self, body):
        return [self._goals(g, body)[0] for g in self.groups]

    def run(self, frames, state, wind, loops=0):
        """Simulate over body frames; returns one list of point arrays per frame."""
        x = [s.copy() for s in state]
        v = [np.zeros_like(s) for s in state]
        passes = []
        n = len(frames)
        for lap in range(loops + 1):
            res = [[a.copy() for a in x]]
            for f in range(1, n):
                for s in range(1, SUBSTEPS + 1):
                    t = s / SUBSTEPS
                    self._step(x, v, frames[f - 1], frames[f], t, wind, (f - 1 + t) / (n - 1), (n - 1))
                res.append([a.copy() for a in x])
            passes.append(res)
        return passes[-1]

    def _step(self, x, v, b0, b1, t, wind, phase, n):
        dt = 1.0 / FPS / SUBSTEPS
        for gi, g in enumerate(self.groups):
            q0, r0 = self._goals(g, b0)
            q1, r1 = self._goals(g, b1)
            q = q0 + (q1 - q0) * t
            p, vel = x[gi], v[gi]
            old = p.copy()
            C, m, _ = p.shape
            acc = np.zeros_like(p)
            acc[..., 2] = -9.81 * g["weight"]
            ang = 2 * math.pi * (phase * max(1, round(n / FPS * wind["rate"])) + np.arange(C) * 0.13)
            gust = wind["force"] * (0.6 + 0.4 * np.sin(ang))
            lvl = np.arange(m) / (m - 1)
            acc[..., 0] += gust[:, None] * lvl * wind["dir"][0]
            acc[..., 1] += gust[:, None] * lvl * wind["dir"][1]
            vel += acc * dt
            vel *= math.exp(-g["drag"] * dt)
            p += vel * dt
            p[:, 0] = q[:, 0]
            for i in range(1, m):
                L = g["len"][:, i - 1]
                # Spring towards the garment's cut, carried by the segment above.
                want = p[:, i - 1] + (q[:, i] - q[:, i - 1])
                p[:, i] += (want - p[:, i]) * g["stiff"][i - 1]
            for _ in range(2):
                for i in range(1, m):
                    self._avoid(p[:, i], b0, b1, t, g)
                if g["ring"] is not None:
                    a, b = p[g["ring"][0]], p[g["ring"][1]]
                    d = b - a
                    dist = np.linalg.norm(d, axis=2) + 1e-9
                    lo, hi = g["gap"] * 0.55, g["gap"] * 1.35
                    fix = (np.clip(dist, lo, hi) - dist) / dist * 0.5
                    fix[:, 0] = 0
                    np.add.at(p, g["ring"][0], -d * fix[..., None] * 0.6)
                    np.add.at(p, g["ring"][1], d * fix[..., None] * 0.6)
                    p[:, 0] = q[:, 0]
                for i in range(1, m):
                    d = p[:, i] - p[:, i - 1]
                    p[:, i] = p[:, i - 1] + d / (np.linalg.norm(d, axis=1)[:, None] + 1e-9) * g["len"][:, i - 1, None]
                    p[:, i, 2] = np.maximum(p[:, i, 2], 0.035)
            vel[:] = (p - old) / dt
            sp = np.linalg.norm(vel, axis=2, keepdims=True)
            vel *= np.minimum(1.0, 9.0 / (sp + 1e-9))
            x[gi], v[gi] = p, vel

    @staticmethod
    def _avoid(p, b0, b1, t, g):
        for a, b, rad in g["avoid"]:
            pa = b0[a][1] + (b1[a][1] - b0[a][1]) * t
            pb = b0[b][1] + (b1[b][1] - b0[b][1]) * t
            ab = pb - pa
            s = np.clip(((p - pa) @ ab) / (ab @ ab), 0, 1)
            d = p - (pa + s[:, None] * ab)
            dist = np.linalg.norm(d, axis=1) + 1e-9
            push = np.maximum(0, rad - dist) / dist
            p += d * push[:, None]

    def local(self, body, points):
        """Points relative to the bone each garment hangs from."""
        return [(p - body[g["parent"]][1]) @ body[g["parent"]][0] for g, p in zip(self.groups, points)]

    def world(self, body, loc):
        """Back into place, with every segment at its true length again after blending."""
        loc = [p.copy() for p in loc]
        for g, p in zip(self.groups, loc):
            for i in range(1, p.shape[1]):
                d = loc_d = p[:, i] - p[:, i - 1]
                d = d / (np.linalg.norm(d, axis=1)[:, None] + 1e-9) * g["len"][:, i - 1, None]
                p[:, i:] += (d - loc_d)[:, None]
        return [p @ body[g["parent"]][0].T + body[g["parent"]][1] for g, p in zip(self.groups, loc)]

    def bones(self, body, points):
        for g, p in zip(self.groups, points):
            r0 = body[g["parent"]][0]
            for c, name in enumerate(g["names"]):
                r = r0
                for i in range(p.shape[1] - 1):
                    rest = g["pts"][c, i + 1] - g["pts"][c, i]
                    r = R.turn_to(r @ rest, p[c, i + 1] - p[c, i]) @ r
                    body[f"{name}{i + 1}"] = (r, p[c, i])


WIND = {"force": 2.0, "rate": 0.9, "dir": (0.8, 0.6)}


def breeze(clip):
    """A walk done on the spot still meets the air it would walk through."""
    x, y = clip.info.get("wind", (0, 0))
    push = (WIND["dir"][0] * WIND["force"] + x, WIND["dir"][1] * WIND["force"] + y)
    size = math.hypot(*push)
    return dict(WIND, force=size, dir=(push[0] / size, push[1] / size))


def animate(clips, solver, cloth):
    """Solve every clip. Loops come first: the cloth of the pose they hold is where every other clip
    starts and ends, so clips can follow one another without a jump. Blows leave their cloth at the
    moment another blow may take over, and at contact, for the links and parries that start there."""
    held, done, report, local = {}, {}, {}, {}
    order = {c.name: (0 if c.loop else 1 if c.chain and "follows" not in c.info else 2) for c in clips}
    for clip in sorted(clips, key=lambda c: order[c.name]):
        frames = solve_clip(clip, solver)
        report[clip.name] = dict(solver.notes)
        n = clip.length
        if clip.loop:
            pts = cloth.run(frames, cloth.rest(frames[0]), breeze(clip), loops=3)
            loc = [cloth.local(b, p) for b, p in zip(frames, pts)]
            first, last = loc[0], loc[-1]
            for f in range(n + 1):  # spread the small leftover difference over the lap
                loc[f] = [a + (s - e) * (f / n) for a, s, e in zip(loc[f], first, last)]
            held[clip.start] = first
        else:
            start = held.get(clip.start) or cloth.local(frames[0], cloth.rest(frames[0]))
            pts = cloth.run(frames, cloth.world(frames[0], start), WIND)
            loc = [cloth.local(b, p) for b, p in zip(frames, pts)]
            same = local.get(clip.info.get("becomes"))
            if same:  # from here on this clip is that one, cloth included
                shift = len(same) - len(loc)
                for f in range(clip.contact, n + 1):
                    w = smooth((f - clip.contact) / (clip.chain - clip.contact))
                    loc[f] = [a * (1 - w) + b * w for a, b in zip(loc[f], same[f + shift])]
            elif clip.end in held:
                back = min(14, n // 2)
                for f in range(n + 1):
                    w = smooth((f - (n - back)) / back)
                    loc[f] = [a * (1 - w) + b * w for a, b in zip(loc[f], held[clip.end])]
            if clip.chain and not same:
                name = clip.name.replace("blow_", "")
                held["after_" + name], held["met_" + name] = loc[clip.chain], loc[clip.contact or 0]
        local[clip.name] = loc
        for b, l in zip(frames, loc):
            cloth.bones(b, cloth.world(b, l))
        done[clip.name] = frames
    return done, report
