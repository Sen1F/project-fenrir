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
                 snap=False, sway=None, lead=1.0, **info):
        """start, end: names of the held poses it begins and ends in. snap: the clip opens at full
        speed (a body being hit). sway: extra motion added per frame, f(phase 0..1) -> channels."""
        self.name, self.start, self.end, self.length = name, start, end, length
        self.loop, self.contact, self.chain, self.snap, self.sway = loop, contact, chain, snap, sway
        self.info, self.lead = info, lead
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
        if self.snap:
            ease = smooth((self.length - frame) / 6) * min(1.0, frame / 2)
        for ch, cv in self.curves.items():
            v = cv.at(frame + LEAD.get(ch, 0.0) * self.lead * ease)
            if ch in ARC:
                v = v[:3] / max(1e-6, np.linalg.norm(v[:3])) * v[3]
            out[ch] = v
        if self.sway:
            for ch, add in self.sway(frame / self.length).items():
                out[ch] = out[ch] + np.array(add, float)
        return out


# ------------------------------------------------------------------------------------- cloth

def calm_elbow(frames, side, limit=26.0):
    """A nearly straight arm can swing its elbow round in a frame; spread such a swing out. The
    shoulder, the hand and the first and last frames are left alone."""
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
        turn = np.array([(turn[i - 1] + 2 * t + turn[i + 1]) / 4 if i in busy and 0 < i < n - 1 else t for i, t in enumerate(turn)])
    for i, b in enumerate(frames):
        if abs(turn[i] - was[i]) < 0.01:
            continue
        u, ref, side_, x, r, _ = around[i]
        t = math.radians(turn[i])
        a, w = b[up][1], b[hand][1]
        elbow = a + u * x + (ref * math.cos(t) + side_ * math.sin(t)) * r
        tu, tf = R.limb_turns(R.REST_ARM[side], [a, elbow, w])
        b[up], b[low] = (tu, a), (tf, elbow)


def calm_hand(frames, side="L", limit=38.0):
    """Letting go of the grip or taking it can ask the wrist for half a turn at once; spread any such
    turn over the frames around it. The forearm and the first and last frames are left alone."""
    arm, hand = f"forearm.{side}", f"hand.{side}"
    held = [f"fingers.{side}", f"claws.{side}", f"thumb.{side}"]
    loc = [b[arm][0].T @ b[hand][0] for b in frames]
    n = len(loc)
    for _ in range(60):
        step = [math.degrees(np.linalg.norm(R.rotvec(loc[i].T @ loc[i + 1]))) for i in range(n - 1)]
        if max(step) <= limit:
            break
        busy = {j for i, s in enumerate(step) if s > limit for j in range(i - 1, i + 3)}
        loc = [R.slerp(m, R.slerp(loc[i - 1], loc[i + 1], 0.5), 0.5) if i in busy and 0 < i < n - 1 else m
               for i, m in enumerate(loc)]
    for b, m in zip(frames, loc):
        old, wrist = b[hand]
        turn = b[arm][0] @ m
        fix = turn @ old.T
        b[hand] = (turn, wrist)
        for k in held:
            b[k] = (fix @ b[k][0], wrist + fix @ (b[k][1] - wrist))


def steady(frames):
    for side in "LR":
        calm_elbow(frames, side)
    calm_hand(frames, "L")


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
        solver.notes = {}
        frames = []
        for f in range(clip.length + 1):
            solver.at = f
            frames.append(solver.solve(clip.channels(f)))
        steady(frames)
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
