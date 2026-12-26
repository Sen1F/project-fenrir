#!/usr/bin/env python3
"""Cuts recorded fights into what a reviewer needs: a folder for each moment with its pictures, contact
sheets and motion table, the side view of those that are judged by it, a film, and a blind set of warnings.

  cut.py out/raw/good-1 [out/raw/poor-1 ...] --out out --pictures path/to/the/picture/tool

The first run with a won fight gives the film. A moment comes from the first run that shows it whole."""
import argparse
import csv
import json
import math
import os
import random
import shutil
import subprocess
import sys
from collections import defaultdict

RATE = 60
AFTER_RECOVERY = 30          # frames: half a second
BEFORE_CAST = 14             # a cast is released this long after the hand began to move
NEAR_CONTACT, ELSEWHERE = 10, 3
LONGEST = 6 * RATE
STALK = 3 * RATE
ANSWER_TIME = 0.35           # seconds before contact at which a blind warning ends
BLIND, BLIND_FRAMES = 20, 6
# What must be among them, and how many of each: the rest is drawn from all the others.
BLIND_ASKED = {"red": 1, "fake": 2, "thrown": 1, "after_perfect": 4}
AFTER_PERFECT = 6            # frames between a perfect guard and the next warning that still make it "right after"

# A foot should stand still while it is low in its clip and the clip itself does not move it.
FOOT_LOW = 0.03              # metres above the lowest this foot gets
FOOT_STILL = 0.25            # metres a second over the ground the clip walks on

# What the enemy's body must do, and how often it may fail to.
SLIDE = 0.05                 # metres a foot may move over the ground while it is down
ON_GROUND = 0.015            # metres above where it usually rests, heel and toe, that still count as down
DOWN_FOR = 4                 # frames, at least: shorter than that it only touches
MOST_SLIDES = 0
FALLING = ("death", "finisher")      # a body that goes down drags its feet, and is not counted
FLINCH, FLINCH_FRAMES = 0.04, 4      # metres its chest moves within so many frames of a cast that lands
MOST_UNMOVED = 0

THROWN = 2                   # StringUse
RED_STRING = "last_rites"    # it comes only after half health
ANSWERS = {"StrikeHitPlayer", "StrikeBlocked", "StrikePerfectBlocked", "StrikeParried", "StrikeDodged"}


def number(text, otherwise=0.0):
    try:
        return float(text)
    except ValueError:
        return otherwise


class Blow:
    """One warning and what became of it."""

    def __init__(self, event, string):
        self.start, self.fight = event["frame"], event["fight"]
        self.side, self.heavy, self.fake = event["side"].lower(), event["flag"], event["fake"]
        self.side = {"center": "overhead"}.get(self.side, self.side)
        self.base = event["base"]
        self.string, self.index, self.of = string, event["detail"], event["count"]
        self.contact = None          # the frame it landed, was met or was avoided in
        self.answer = self.pulled = None
        self.evasion = None
        self.thrown = False
        self.after_perfect = False   # it begins as the one before is perfectly guarded, whose light may hide it
        self.end = None              # the first frame after which nothing of it is left


class Run:
    def __init__(self, folder):
        self.folder, self.name = folder, os.path.basename(folder.rstrip("/"))
        whole = os.path.join(folder, "recorded.txt")
        if not os.path.exists(whole):
            raise SystemExit(f"{folder} is not a whole recording: the app did not get to close it.")
        with open(whole) as f:
            self.about = dict(line.rstrip("\n").partition(" ")[::2] for line in f)
        with open(os.path.join(folder, "motion.csv"), newline="") as f:
            self.rows = list(csv.DictReader(f))
        # An older recording has no table of the player's arms.
        arms = os.path.join(folder, "hands.csv")
        self.hands = {}
        if os.path.exists(arms):
            with open(arms, newline="") as f:
                self.hands = {int(row["frame"]): row for row in csv.DictReader(f)}
        with open(os.path.join(folder, "events.csv"), newline="") as f:
            self.events = [self._event(row) for row in csv.DictReader(f)]
        if not self.rows:
            raise SystemExit(f"{folder} holds no frames.")
        self.last = len(self.rows) - 1
        self.events = [e for e in self.events if e["frame"] <= self.last]
        self._plant()
        self._read_blows()

    @staticmethod
    def _event(row):
        return {"frame": int(row["frame"]), "fight": int(row["fight"]), "type": row["event"], "side": row["side"], "amount": number(row["amount"]),
                "flag": row["flag"] == "1", "detail": int(row["detail"]), "count": int(row["count"]), "string": row["string"], "base": row["base"],
                "fake": row["fake"] == "1", "words": row["words"]}

    # ── Feet ──────────────────────────────────────────────────────────────────

    def _plant(self):
        clips = defaultdict(list)
        with open(os.path.join(self.folder, "clips.csv"), newline="") as f:
            for row in csv.DictReader(f):
                clips[row["clip"]].append(row)
        lowest = {}
        for part in ("foot_l", "toe_l", "foot_r", "toe_r"):
            heights = [number(r[part + "_y"], 9.0) for rows in clips.values() for r in rows]
            lowest[part] = sorted(heights)[len(heights) // 50] if heights else 0.0
        stands = {}
        for clip, rows in clips.items():
            for side in "lr":
                low, moving = [], []
                for i, row in enumerate(rows):
                    a, b = rows[max(0, i - 1)], rows[min(len(rows) - 1, i + 1)]
                    seconds = max(1e-4, number(b["time"]) - number(a["time"]))
                    moving.append(tuple((number(b[f"foot_{side}_{x}"]) - number(a[f"foot_{side}_{x}"])) / seconds for x in "xz"))
                    low.append(all(number(row[f"{part}_{side}_y"], 9.0) < lowest[f"{part}_{side}"] + FOOT_LOW for part in ("foot", "toe")))
                # Steps on the spot: the ground goes by at the speed the low foot has most of the time.
                ground = (0.0, 0.0)
                if clip.startswith("stalk_") and any(low):
                    ground = tuple(sorted(m[x] for m, l in zip(moving, low) if l)[sum(low) // 2] for x in (0, 1))
                stands[clip, side] = [l and ((m[0] - ground[0]) ** 2 + (m[1] - ground[1]) ** 2) ** 0.5 < FOOT_STILL for l, m in zip(low, moving)]
        self.clips = dict(clips)
        for row in self.rows:
            for side in "lr":
                # While one clip goes over into the next, the new one may want a foot down that is still in the air.
                down = all(number(row[f"{part}_{side}_y"], 9.0) < lowest[f"{part}_{side}"] + FOOT_LOW for part in ("foot", "toe"))
                known = stands.get((row["clip"], side))
                at = round(number(row["clip_time"]) * RATE)
                # A foot that the fight itself lifts to put it down elsewhere takes a step; it does not slide.
                row["planted_" + side] = "" if not known else int(known[min(at, len(known) - 1)] and down)

    # ── Blows ─────────────────────────────────────────────────────────────────

    def _read_blows(self):
        self.blows, self.strings = [], []
        blow = string = evasion = None
        for e in self.events:
            kind = e["type"]
            if kind == "StringStarted":
                string = {"start": e["frame"], "base": e["base"], "name": e["string"], "other": e["flag"], "count": e["count"], "thrown": e["detail"] == THROWN, "blows": [], "end": None, "whole": False}
                self.strings.append(string)
            elif kind == "TelegraphStarted":
                blow = Blow(e, e["string"])
                self.blows.append(blow)
                if string:
                    # The ending is chosen after the first blow.
                    string["other"] = string["other"] or e["string"] != string["base"]
                    string["name"] = e["string"]
                    string["blows"].append(blow)
                    blow.thrown = string["thrown"]
            elif kind == "PlayerDodged":
                evasion = ("left", "right", "duck", "back")[e["detail"]]
            elif kind in ANSWERS and blow and blow.contact is None:
                blow.contact, blow.answer = e["frame"], kind
                blow.evasion = evasion if kind == "StrikeDodged" else None
            elif kind == "BlowFeinted" and blow:
                blow.pulled = e["frame"]
            elif kind == "StringEnded" and string:
                string["end"], string["whole"] = e["frame"], True
        for before, blow in zip(self.blows, self.blows[1:]):
            blow.after_perfect = (before.fight == blow.fight and before.answer == "StrikePerfectBlocked"
                                  and 0 <= blow.start - before.contact <= AFTER_PERFECT)
        for i, blow in enumerate(self.blows):
            following = next((b.start for b in self.blows[i + 1:] if b.fight == blow.fight), None)
            done = blow.contact if blow.contact is not None else blow.pulled if blow.pulled is not None else blow.start
            blow.end = self._recovered(done, following)

    def _recovered(self, frame, following):
        """The first frame it stands ready again, or begins something else."""
        clip = None
        for i in range(min(frame + 1, self.last), min(self.last, frame + LONGEST)):
            row = self.rows[i]
            clip = clip or row["clip"]
            if row["clip"] in ("guard", "idle", "prowl", "open") or row["clip"].startswith("stalk_") or (following is not None and i >= following):
                return i
        return min(self.last, frame + RATE)

    def after(self, frame, *kinds, within=LONGEST, **fields):
        for e in self.events:
            if e["frame"] >= frame and e["type"] in kinds and e["frame"] - frame <= within and all(e[k] == v for k, v in fields.items()):
                return e
        return None

    def all(self, kind, **fields):
        return [e for e in self.events if e["type"] == kind and all(e[k] == v for k, v in fields.items())]


# ── What the enemy's body does ───────────────────────────────────────────────

def place(row, part, axes="xyz"):
    return tuple(number(row[f"{part}_{a}"]) for a in axes)


def far(a, b):
    return sum((x - y) ** 2 for x, y in zip(a, b)) ** 0.5


def slides(run):
    """Every time a foot went further over the ground than it may while it was down, whatever its clip wanted."""
    found = []
    for side in "lr":
        parts = [f"{part}_{side}_y" for part in ("foot", "toe")]
        rests = {part: sorted(number(row[part], 9.0) for row in run.rows)[len(run.rows) // 10] for part in parts}
        start = None
        for i, row in enumerate(run.rows + [None]):
            down = row is not None and all(number(row[part], 9.0) < rests[part] + ON_GROUND for part in parts)
            if down and start is None:
                start = i
            elif not down and start is not None:
                rest = place(run.rows[start], "foot_" + side, "xz")
                gone = max(far(rest, place(run.rows[k], "foot_" + side, "xz")) for k in range(start, i))
                if i - start >= DOWN_FOR and gone > SLIDE:
                    found.append((start, i - 1, side, gone, run.rows[start]["clip"]))
                start = None
    return sorted(found)


def by_itself(run, i, k):
    """Where its chest would be k frames after frame i if nothing had struck it: where the clip and the
    walk of that moment take it. None if the recording is too old to know the chest of its clips."""
    row, before = run.rows[i], run.rows[max(0, i - 1)]
    rows = run.clips.get(row["clip"])
    if not rows or "chest_x" not in rows[0] or "root_yaw" not in row:
        return None
    rate = number(row["clip_time"]) - number(before["clip_time"]) if before["clip"] == row["clip"] else 1 / RATE
    now, turn = number(row["clip_time"]), math.radians(number(row["root_yaw"]))

    def chest(time):
        return place(rows[max(0, min(len(rows) - 1, round(time * RATE)))], "chest")
    x, y, z = (b - a for a, b in zip(chest(now), chest(now + rate * k)))
    turned = (x * math.cos(turn) + z * math.sin(turn), y, z * math.cos(turn) - x * math.sin(turn))
    walked = [(a - b) * k for a, b in zip(place(row, "root"), place(before, "root"))]
    return tuple(c + t + w for c, t, w in zip(place(row, "chest"), turned, walked))


def flinches(run):
    """For each cast that landed: how far its chest was thrown off its own way, at most, in the next frames.
    Without that, a blow of its own under way would pass for a flinch."""
    found = []
    for e in run.events:
        i = e["frame"]
        if e["type"] != "CastLanded" or i + FLINCH_FRAMES > run.last:
            continue
        # The frame of the landing already shows its answer; the one before is the last that does not.
        i = max(0, i - 1)
        thrown = []
        for k in range(1, FLINCH_FRAMES + 2):
            own = by_itself(run, i, k)
            thrown.append(far(own or place(run.rows[i], "chest"), place(run.rows[i + k], "chest")))
        found.append((e["frame"], max(thrown), e["words"]))
    return found


def measures(runs):
    """Lines for the index, and whether all of it is within its limit."""
    lines, good = [], True
    for run in runs:
        found, hit = slides(run), flinches(run)
        fell = [f for f in found if f[4].startswith(FALLING)]
        slid = [f for f in found if f not in fell]
        still = [h for h in hit if h[1] < FLINCH]
        for failed, line in ((len(slid) > MOST_SLIDES, f"{len(slid)} slides of a foot on the ground over {SLIDE * 100:.0f} cm (limit {MOST_SLIDES}), and {len(fell)} more as it fell"),
                             (len(still) > MOST_UNMOVED, f"{len(still)} of {len(hit)} casts that landed threw its chest less than {FLINCH * 100:.0f} cm off its way in {FLINCH_FRAMES} frames (limit {MOST_UNMOVED})")):
            good &= not failed
            lines.append(f"{'FAIL' if failed else 'pass'}  {run.name}: {line}")
        lines += [f"        slide   frames {a}-{b}, {'left' if side == 'l' else 'right'} foot, {gone * 100:.0f} cm, {clip}" for a, b, side, gone, clip in slid]
        lines += [f"        unmoved frame {i}, {gone * 100:.1f} cm, {words}" for i, gone, words in still]
    return lines, good


# ── Which frames show what ────────────────────────────────────────────────────

def moments(run):
    """Yields name, first frame, last frame, the frames that decide, and what it is."""
    blows = [b for b in run.blows if b.contact is not None]

    def window(b):
        return b.start, b.end + AFTER_RECOVERY

    # The last of its string shows its recovery; one in the middle goes over into the next.
    for side in ("left", "right", "overhead", "low", "thrust"):
        for b in sorted((b for b in blows if b.side == side and not b.heavy), key=lambda b: (b.index != b.of - 1, b.answer == "StrikeParried")):
            yield f"blow_{side}", *window(b), [b.contact], f"the {side} blow, {b.answer}, blow {b.index + 1} of {b.of}"
    # Of the string it keeps for after half health its other ending comes first.
    for b in sorted((b for b in blows if b.heavy), key=lambda b: b.side != "overhead"):
        yield "blow_red_late" if b.base == RED_STRING else "blow_red", *window(b), [b.contact], f"a red {b.side} blow, {b.answer}, blow {b.index + 1} of {b.of} of {b.string}"
    for b in run.blows:
        if b.fake and b.pulled is not None:
            yield "blow_fake", b.start, b.end + AFTER_RECOVERY, [b.pulled], f"the {b.side} blow as a fake; the mark is where it was pulled"

    def string(s):
        hits = [b.contact if b.contact is not None else b.pulled for b in s["blows"]]
        return s["start"], max(s["end"], s["blows"][-1].end) + AFTER_RECOVERY, [h for h in hits if h is not None]

    whole = [s for s in run.strings if s["whole"] and len(s["blows"]) == s["count"] and s["blows"]]
    for s in sorted(whole, key=lambda s: s["count"] != 3):
        if s["count"] >= 3:
            yield "string_of_three", *string(s), f"the string {s['name']}, {s['count']} blows"
    for s in whole:
        partner = next((o for o in whole if o["base"] == s["base"] and o["other"] and not s["other"]), None)
        if partner:
            yield "string_fork_usual", *string(s), f"{s['base']} with its usual ending"
            yield "string_fork_other", *string(partner), f"{s['base']} with its other ending"
            break

    for name, kind in (("parry", "StrikeParried"), ("guard", "StrikeBlocked"), ("guard_perfect", "StrikePerfectBlocked"), ("clean_hit", "StrikeHitPlayer")):
        for b in blows:
            if b.answer == kind:
                yield name, *window(b), [b.contact], f"{kind} against the {b.side}"
    for name, ways in (("sidestep", ("left", "right")), ("duck", ("duck",)), ("step_back", ("back",))):
        for b in blows:
            if b.evasion in ways:
                yield name, *window(b), [b.contact], f"a {b.evasion} step past the {b.side}"

    shapes = {"tap": (0, None), "flick_left": (1, 0), "flick_right": (1, 1), "flick_up": (1, 2), "flick_down": (1, 3)}
    for name, (shape, way) in shapes.items():
        taken = 0
        for e in run.all("CastReleased", detail=shape):
            if way is not None and e["count"] != way:
                continue
            lands = e["frame"] + round(e["amount"] * RATE)
            taken += 1
            label = f"tap_{taken}" if name == "tap" else name
            yield label, e["frame"] - BEFORE_CAST, lands + AFTER_RECOVERY, [e["frame"], lands], f"{e['words']}; the marks are where it leaves the hand and lands"
            if name == "tap" and taken == 3:
                break

    for e in run.all("GuardBroken"):
        yield "guard_break", e["frame"] - 20, e["frame"] + RATE, [e["frame"]], "its guard breaks"
    for e in run.all("StreamStarted"):
        over = run.after(e["frame"], "StreamEnded")
        end = run.after(e["frame"], "Finisher", within=3 * RATE)
        if over and end and end["frame"] >= over["frame"] - 5:
            yield "pour_to_finisher", e["frame"] - BEFORE_CAST, end["frame"] + RATE, [over["frame"], end["frame"]], "the pour, let go, and its finisher"
    draws = [(e, run.after(e["frame"], "ChannelEnded")) for e in run.all("ChannelStarted")]
    for e, over in draws:
        warned = over and any(b.start <= over["frame"] <= (b.contact or b.start) for b in run.blows)
        if over and (over["flag"] or warned):
            yield "draw_broken_off", e["frame"] - 10, over["frame"] + RATE, [over["frame"]], "drawing, broken off " + ("by a blow" if over["flag"] else "for a blow")
    for e, over in draws:
        if over:
            yield "draw", e["frame"] - 10, over["frame"] + RATE, [over["frame"]], "drawing to its end"
    for name, shape in (("great_cast", 3), ("weapon_cut", 6)):
        for e in run.all("CastReleased", detail=shape):
            lands = e["frame"] + round(e["amount"] * RATE)
            yield name, e["frame"] - RATE, lands + AFTER_RECOVERY, [e["frame"], lands], e["words"]
    for e in run.all("WeaponConjured"):
        yield "conjure", e["frame"] - 10, e["frame"] + RATE, [e["frame"]], "the weapon is conjured"

    # Three seconds of stalking and then the way in, up to the first contact.
    ways = []
    for s in run.strings:
        first = next((b.contact for b in s["blows"] if b.contact is not None), None)
        calm = 0
        while calm < STALK and s["start"] - calm > 0 and run.rows[s["start"] - calm - 1]["clip"].startswith(("stalk_", "prowl", "idle", "guard")):
            calm += 1
        if first is not None:
            ways.append((calm, s, first))
    # It seldom waits for the whole three seconds; the longest wait there was has to do.
    for calm, s, first in sorted(ways, key=lambda w: -w[0])[:1]:
        yield "stalk_and_close_in", s["start"] - calm, first + AFTER_RECOVERY, [s["start"], first], f"stalking for {calm / RATE:.1f} s, then closing in with {s['name']}"
    for e in run.all("EnemyChanged"):
        yield "half_health", e["frame"] - 30, e["frame"] + 2 * RATE, [e["frame"]], "it changes at half health"
    for e in run.all("EnemyDied"):
        yield "enemy_dies", e["frame"] - RATE, e["frame"] + 3 * RATE, [e["frame"]], "the enemy falls"
    for e in run.all("PlayerDied"):
        yield "player_dies", e["frame"] - RATE, e["frame"] + 3 * RATE, [e["frame"]], "the player falls"


WANTED = ["blow_left", "blow_right", "blow_overhead", "blow_low", "blow_thrust", "blow_red", "blow_red_late", "blow_fake", "string_of_three",
          "string_fork_usual", "string_fork_other", "parry", "guard", "clean_hit", "sidestep", "duck", "step_back",
          "tap_1", "tap_2", "tap_3", "flick_left", "flick_right", "flick_up", "flick_down", "guard_break", "pour_to_finisher",
          "draw_broken_off", "stalk_and_close_in", "half_health", "enemy_dies", "player_dies"]
FROM_THE_SIDE = {"blow_left", "blow_right", "blow_overhead", "blow_low", "blow_thrust", "blow_red", "blow_red_late", "string_of_three", "stalk_and_close_in"}


def choose(runs):
    chosen = {}
    for run in runs:
        for name, first, last, marks, what in moments(run):
            if name in chosen:
                continue
            chosen[name] = (run, max(0, first), min(run.last, last, max(0, first) + LONGEST), marks, what)
    return chosen


def missing(chosen):
    return [name for name in WANTED if name not in chosen]


# ── Writing ───────────────────────────────────────────────────────────────────

def frame(run, kind, i):
    return os.path.join(run.folder, kind, f"{i:05d}.jpg")


def lay(source, target):
    # The same picture serves several moments: one copy on the disk, however many names.
    try:
        os.link(source, target)
    except OSError:
        shutil.copyfile(source, target)


def sheet(run, kind, first, last, marks, title, out):
    near = {i for m in marks for i in range(m - NEAR_CONTACT, m + NEAR_CONTACT + 1)}
    centre = marks[0]
    cells = []
    for i in range(first, last + 1):
        if i not in near and (i - centre) % ELSEWHERE:
            continue
        cells.append({"file": frame(run, kind, i), "mark": i in marks,
                      "text": f"{(i - centre) / RATE * 1000:+.0f} ms   fight {number(run.rows[i]['fight_time']):.2f} s   {run.rows[i]['clip']}"})
    return {"kind": "sheet", "out": out, "columns": 4, "rows": 3, "wide": 480, "title": title, "cells": cells}


def write_moment(name, chosen, out):
    run, first, last, marks, what = chosen
    marks = [m for m in marks if first <= m <= last] or [first]
    jobs = []
    folder = os.path.join(out, "moments", name)
    os.makedirs(os.path.join(folder, "frames"))
    for i in range(first, last + 1):
        lay(frame(run, "main", i), os.path.join(folder, "frames", f"{i - first:04d}.jpg"))
    title = f"{name}: {what}. {run.name}, 0 ms at the first yellow time"
    jobs.append(sheet(run, "main", first, last, marks, title, os.path.join(folder, "sheet.jpg")))
    if name in FROM_THE_SIDE:
        os.makedirs(os.path.join(folder, "side"))
        for i in range(first, last + 1):
            lay(frame(run, "side", i), os.path.join(folder, "side", f"{i - first:04d}.jpg"))
        jobs.append(sheet(run, "side", first, last, marks, "From the side. " + title, os.path.join(folder, "side_sheet.jpg")))
    with open(os.path.join(folder, "motion.csv"), "w", newline="") as f:
        fields = ["picture"] + [k for k in run.rows[0] if k != "events"] + ["events"]
        table = csv.DictWriter(f, fields)
        table.writeheader()
        for i in range(first, last + 1):
            table.writerow({"picture": f"{i - first:04d}", **run.rows[i]})
    if run.hands:
        with open(os.path.join(folder, "hands.csv"), "w", newline="") as f:
            table = csv.DictWriter(f, ["picture"] + list(next(iter(run.hands.values()))))
            table.writeheader()
            for i in range(first, last + 1):
                if i in run.hands:
                    table.writerow({"picture": f"{i - first:04d}", **run.hands[i]})
    return jobs


def seen_whole(name, run, first, last):
    """How much of a moment the side view shows the whole body in, from its feet to its blade."""
    if name not in FROM_THE_SIDE or "side_whole" not in run.rows[0]:
        return ""
    n = sum(run.rows[i]["side_whole"] == "1" for i in range(first, last + 1))
    return f"; from the side, whole in {n} of {last - first + 1} frames"


def blind_warnings(runs):
    pool = []
    for run in runs:
        for b in run.blows:
            stop = b.contact if b.contact is not None else b.pulled
            if stop is None:
                continue
            # A fake never lands, so nobody has to have answered it before it is pulled.
            shown = [i for i in range(b.start, stop) if b.fake or run.rows[i]["to_contact"] and number(run.rows[i]["to_contact"]) >= ANSWER_TIME]
            if len(shown) >= BLIND_FRAMES:
                pool.append((run, b, shown[-BLIND_FRAMES:]))
    return pool


def kinds(b):
    """Which of the asked kinds a warning is of."""
    return {kind for kind, is_so in (("red", b.heavy), ("fake", b.fake), ("thrown", b.thrown), ("after_perfect", b.after_perfect)) if is_so}


def blind_lacks(warnings):
    """The asked kinds there are too few of, as names for what is missing."""
    lacks = ["blind_set"] if len(warnings) < BLIND else []
    return lacks + ["blind_" + kind for kind, asked in BLIND_ASKED.items() if sum(kind in kinds(b) for _, b, _ in warnings) < asked]


def pick_blind(pool, chance):
    pool = list(pool)
    chance.shuffle(pool)
    picked = []

    def take(item):
        pool.remove(item)
        picked.append(item)

    def rarest(items):
        # Of the blow there is least of so far; the shuffle decides between equals.
        return min(items, key=lambda item: sum(p[1].side == item[1].side for p in picked))

    # The asked kinds first, and of a fake or a throw no more than asked: more would give the answers a pattern.
    for kind, asked in BLIND_ASKED.items():
        while sum(kind in kinds(p[1]) for p in picked) < asked:
            of_it = [item for item in pool if kind in kinds(item[1])]
            if not of_it:
                break
            # One that is of no other kind, where there is one, so that each stands for itself.
            take(rarest([item for item in of_it if len(kinds(item[1])) == 1] or of_it))
    while len(picked) < BLIND:
        rest = [item for item in pool if not kinds(item[1]) & {"fake", "thrown"}] or pool
        if not rest:
            break
        take(rarest(rest))
    chance.shuffle(picked)
    return picked


def write_blind(runs, out, chance):
    picked = pick_blind(blind_warnings(runs), chance)
    folder = os.path.join(out, "blind")
    os.makedirs(folder)
    jobs, key = [], []
    for n, (run, b, frames) in enumerate(picked, 1):
        os.makedirs(os.path.join(folder, f"{n:02d}"))
        for k, i in enumerate(frames, 1):
            shutil.copyfile(frame(run, "main", i), os.path.join(folder, f"{n:02d}", f"{k}.jpg"))
        jobs.append({"kind": "sheet", "out": os.path.join(folder, f"{n:02d}.jpg"), "columns": 3, "rows": 2, "wide": 640,
                     "cells": [{"file": frame(run, "main", i), "text": str(k)} for k, i in enumerate(frames, 1)]})
        key.append([f"{n:02d}", b.side, "red" if b.heavy else "", "fake" if b.fake else "", "thrown" if b.thrown else "", "after a perfect guard" if b.after_perfect else "", b.string, f"{b.index + 1} of {b.of}", run.name, frames[0], frames[-1],
                    f"{number(run.rows[frames[-1]]['to_contact']):.3f}", f"{(frames[-1] - b.start) / RATE:.3f}"])
    with open(os.path.join(out, "blind-key.csv"), "w", newline="") as f:
        table = csv.writer(f)
        table.writerow(["warning", "blow", "red", "fake", "thrown", "after", "string", "place", "run", "first_frame", "last_frame", "seconds_to_contact", "seconds_of_warning_seen"])
        table.writerows(key)
    return jobs, picked


def cull(runs):
    """Deletes the pictures nothing is cut from, so that there is room for another run."""
    keep = defaultdict(set)
    for run, first, last, _, _ in choose(runs).values():
        keep[run].update(range(first, last + 1))
    for run, _, frames in blind_warnings(runs):
        keep[run].update(frames)
    filmed = next((r for r in runs if won(r) is not None), None)
    if filmed:
        keep[filmed].update(range(*won(filmed)))
    for run in runs:
        for kind in ("main", "side"):
            for name in os.listdir(os.path.join(run.folder, kind)):
                if int(name[:5]) not in keep[run]:
                    os.remove(os.path.join(run.folder, kind, name))


def won(run):
    """The first frame of the first fight that was won, and the one after its last."""
    fight = next((e["fight"] for e in run.events if e["type"] == "EnemyDied"), None)
    if fight is None:
        return None
    mine = [i for i, row in enumerate(run.rows) if int(row["fight"]) == fight]
    # The way up to it belongs to the first fight; later ones begin where the last one ended.
    return (0 if fight == 1 else mine[0]), mine[-1] + 1


def film(run, out):
    if won(run) is None:
        return []
    first, last = won(run)
    last -= 1
    name = os.path.join(out, "film-made-from-fixed-steps-NOT-real-time")
    cells = [{"file": frame(run, "main", i), "text": f"{(i - first) / RATE:.1f} s   fight {number(run.rows[i]['fight_time']):.1f} s"} for i in range(first, last + 1, RATE // 2)]
    return [{"kind": "film", "out": name + ".mp4", "rate": RATE, "folder": os.path.join(run.folder, "main"), "first": first, "last": last,
             "sound": os.path.join(run.folder, "sound.wav")},
            {"kind": "sheet", "out": name + ".jpg", "columns": 6, "rows": 8, "wide": 320, "title": f"{run.name}, two pictures a second", "cells": cells}]


def main():
    ask = argparse.ArgumentParser(description=__doc__, formatter_class=argparse.RawDescriptionHelpFormatter)
    ask.add_argument("runs", nargs="+")
    ask.add_argument("--out")
    ask.add_argument("--pictures")
    ask.add_argument("--missing", action="store_true", help="only say which moments the runs do not show")
    ask.add_argument("--measure", action="store_true", help="only measure the enemy's body; leaves with 1 if a limit is broken")
    ask.add_argument("--cull", action="store_true", help="only delete the pictures nothing is cut from")
    ask.add_argument("--shuffle", type=int, help="for tests: the same blind set every time")
    asked = ask.parse_args()
    runs = [Run(folder) for folder in asked.runs]
    if asked.measure:
        lines, good = measures(runs)
        print("\n".join(lines))
        return 0 if good else 1
    chosen = choose(runs)
    if asked.cull:
        cull(runs)
        return 0
    if asked.missing:
        lacking = missing(chosen)
        lacking += blind_lacks(blind_warnings(runs))
        print(" ".join(lacking))
        return 0

    jobs = []
    for run in runs:
        made = film(run, asked.out)
        if made:
            jobs += made
            break
    for name in sorted(chosen):
        jobs += write_moment(name, chosen[name], asked.out)
    blind, picked = write_blind(runs, asked.out, random.Random(asked.shuffle) if asked.shuffle is not None else random.SystemRandom())
    jobs += blind
    with open(os.path.join(asked.out, "index.txt"), "w") as f:
        for run in runs:
            f.write(f"run      {run.name}: {len(run.rows)} frames, window {run.about.get('window')}, build {run.about.get('build')}\n")
            if run.about.get("trouble"):
                f.write(f"trouble  {run.about['trouble']}\n")
        f.write("\nTime went in fixed steps of 1/60 s, so nothing here says how smoothly the game runs.\n")
        f.write("planted_l and planted_r in the tables: 1 where the clip wants that foot to stand still and it is on the ground.\n")
        f.write("Positions are metres in the place's own space. The side camera stands still, and\nits pictures are brighter than the game.\n\n")
        for name in WANTED + sorted(set(chosen) - set(WANTED)):
            if name in chosen:
                run, first, last, marks, what = chosen[name]
                f.write(f"{name:20} {run.name:10} frames {first}-{last}, {(last - first + 1) / RATE:.1f} s: {what}{seen_whole(name, run, first, last)}\n")
            else:
                f.write(f"{name:20} NOT SEEN in these runs\n")
        among = ", ".join(f"{sum(kind in kinds(b) for _, b, _ in picked)} {kind.replace('_', ' ')} (asked: {asked})" for kind, asked in BLIND_ASKED.items())
        f.write(f"\nblind: {len(picked)} warnings, among them {among}. The answers are in blind-key.csv.\n")
        f.write(f"Each ends {ANSWER_TIME} s before the blow lands. A fake is shown until it is pulled: nothing lands, so there is that long to see it.\n")
    with open(os.path.join(asked.out, "body.txt"), "w") as f:
        f.write("\n".join(measures(runs)[0]) + "\n")
    todo = os.path.join(asked.out, "jobs.json")
    with open(todo, "w") as f:
        json.dump(jobs, f)
    code = subprocess.call([asked.pictures, todo])
    os.remove(todo)
    return code


if __name__ == "__main__":
    sys.exit(main())
