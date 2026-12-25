#!/usr/bin/env python3
"""Generates every sound in the game from code, then checks the files that were written.

    python3 tools/audio/build.py              # everything
    python3 tools/audio/build.py parry jab    # only these
    python3 tools/audio/build.py --check      # measure the files on disk, write nothing
    python3 tools/audio/build.py --apart      # also print how far each gather is from the others

Needs only python3 and numpy. Output: src/ProjectFenrir/Assets/_Project/Resources/Audio/
A cue with several takes is written as name.wav, name_2.wav, name_3.wav. What each is for: CUES.md.
"""
import os
import re
import sys
import wave
from itertools import combinations
from typing import Callable, NamedTuple

import numpy as np

HERE = os.path.dirname(os.path.abspath(__file__))
sys.path.insert(0, HERE)
sys.dont_write_bytecode = True

import cues  # noqa: E402
import fire  # noqa: E402
import ravine  # noqa: E402
import revenant  # noqa: E402
import synth  # noqa: E402

PROJECT = os.path.abspath(os.path.join(HERE, "..", "..", "src", "ProjectFenrir", "Assets", "_Project"))
OUT = os.path.join(PROJECT, "Resources", "Audio")
CUE_FILE = os.path.join(PROJECT, "Scripts", "Presentation", "FeedbackCues.cs")
TABLE = os.path.join(HERE, "CUES.md")

MAX_TOTAL_BYTES = 12_000_000
MAX_DC = 0.001
MAX_EDGE = 0.003            # first and last samples of a one-shot
MAX_SECONDS, MAX_LOOP_SECONDS = 8, 30
MAX_LOUDNESS_ERROR = 1.0    # dB from the cue's place in the mix
MAX_SEAM = 1.2              # a pure tone may cross its seam at its steepest point, which reads as 1
IMPACT_FROM = 0.8           # a wind-up must be loudest in the last fifth of its clip
UNBLOCKABLE_RATIO = 3.0     # every other wind-up must sit at least this many times higher

# Each rate with the share of it a sound may fill. The lowest is only for what is truly dark.
RATES = {11025: 0.30, 16000: 0.46, 22050: 0.46, 32000: 0.46}
LOST_TREBLE = 10 ** (-27 / 10)  # a file is written at the lowest rate that leaves out less than this share of what is heard

GATHER_PEAK_WITHIN = 0.10   # seconds before contact in which a gather must be loudest
GATHER_HEARD = 0.45         # a short wind-up plays only this much of one, so this part must tell them apart
GATHER_CLEAR = 0.3          # by this long before contact a gather must stand out
MIN_GATHERS_APART = 6.0     # dB, averaged over the picture of the sound
MIN_TAKES_APART = 0.6       # below this two takes are the same recording
GUARD_STEP_RATIO = 1.25     # each step of its guard sounds at least this much higher than the last
CUT_THROUGH = 8.0          # dB a gather must stand above everything held, in at least two bands


class Cue(NamedTuple):
    make: Callable
    target: float
    loop: bool
    fade_in: float
    fade_out: float
    takes: int = 1


CUES = {name: Cue(*entry) for module in (cues, revenant, fire, ravine) for name, entry in module.CUES.items()}


def files_of(name):
    return [name] + [f"{name}_{take}" for take in range(2, CUES[name].takes + 1)]


def path_of(file):
    return os.path.join(OUT, file + ".wav")


# ── Files ─────────────────────────────────────────────────────────────────────

def rate_for(x):
    """Dark sounds need fewer samples. Judged as heard, so a loud low end does not hide lost treble."""
    f = np.fft.rfftfreq(len(x), 1 / synth.SR)
    heard = np.abs(np.fft.rfft(x)) ** 2 * synth.a_weight(f) ** 2
    for rate, filled in RATES.items():
        if np.sum(heard[f > rate * filled]) < LOST_TREBLE * np.sum(heard):
            return rate
    return max(RATES)


def write(file, x, loop):
    rate = rate_for(x)
    samples = np.round(np.clip(synth.resample(x, synth.SR, rate, loop), -1, 1) * 32767)
    if not loop:            # changing the rate can lift the very ends off zero
        samples[0] = samples[-1] = 0
    with wave.open(path_of(file), "wb") as f:
        f.setnchannels(1)
        f.setsampwidth(2)
        f.setframerate(rate)
        f.writeframes(samples.astype("<i2").tobytes())


def read(file):
    with wave.open(path_of(file), "rb") as f:
        assert (f.getnchannels(), f.getsampwidth()) == (1, 2) and f.getframerate() in RATES, file + ": wrong format"
        return np.frombuffer(f.readframes(f.getnframes()), "<i2") / 32767, f.getframerate()


# ── Measures ──────────────────────────────────────────────────────────────────

def centroid(x, rate):
    power = np.abs(np.fft.rfft(x)) ** 2
    return float(np.sum(np.fft.rfftfreq(len(x), 1 / rate) * power) / np.sum(power))


def loudest_at(x, rate):
    """Seconds from the start to the end of the loudest 50 ms."""
    size = rate // 20
    total = np.concatenate([[0.0], np.cumsum(x ** 2)])
    return (int(np.argmax(total[size:] - total[:-size])) + size) / rate


def seam_step(x):
    """The jump from the last sample to the first, against the steps inside the loop."""
    return abs(x[0] - x[-1]) / (np.percentile(np.abs(np.diff(x)), 99.9) + 1e-9)


BANDS = np.geomspace(110, 9000, 11)


def picture(x, rate, slots):
    """Energy in ten bands over a few slices of time, in dB, from A-weighted sound."""
    out = np.zeros((len(BANDS) - 1, slots))
    for i, part in enumerate(np.array_split(x, slots)):
        f = np.fft.rfftfreq(len(part), 1 / rate)
        power = np.abs(np.fft.rfft(part * np.hanning(len(part)))) ** 2 * synth.a_weight(f) ** 2 / len(part) ** 2
        for b in range(len(BANDS) - 1):
            out[b, i] = np.sum(power[(f >= BANDS[b]) & (f < BANDS[b + 1])])
    return 10 * np.log10(out + 1e-12)


def mean_power(x, rate):
    """Average A-weighted power in each band."""
    return 10 ** (picture(x, rate, 1)[:, 0] / 10) * len(x)


def apart(a, b, rate_a, rate_b, slots=8):
    """How different two sounds are once both are equally loud: average dB between their pictures."""
    first, second = (np.maximum(p - p.max(), -36) for p in (picture(a, rate_a, slots), picture(b, rate_b, slots)))
    return float(np.mean(np.abs(first - second)))


def constant(name):
    """A number the game uses, so the check and the mix cannot drift apart."""
    return float(re.search(rf"const float\s+{name}\s*=\s*([\d.]+)f", open(CUE_FILE).read()).group(1))


# ── Checks ────────────────────────────────────────────────────────────────────

def declared_cues():
    """The C# enum in snake case: the names the game will ask for."""
    body = re.search(r"enum SoundCue\s*\{(.*?)\n    \}", open(CUE_FILE).read(), re.S).group(1)
    names = re.findall(r"^\s*([A-Z]\w*),", re.sub(r"//.*", "", body), re.M)
    return {re.sub(r"(?<!^)(?=[A-Z])", "_", n).lower() for n in names if n != "None"}


def check_file(file, cue, x, rate, problems):
    peak = 20 * np.log10(np.max(np.abs(x)) + 1e-9)
    loud = synth.loudness(synth.resample(x, rate, synth.SR, cue.loop), cue.loop)
    dc = float(np.mean(x))
    if cue.loop:
        step = seam_step(x)
        ends = f"seam {step:.2f}"
        if step > MAX_SEAM:
            problems.append(f"{file}: the loop jumps at its seam")
    else:
        ends = f"{abs(x[0]):.4f} {abs(x[-1]):.4f}"
        if max(abs(x[0]), abs(x[-1])) > MAX_EDGE:
            problems.append(f"{file}: starts or ends on a click")
    print(f"{file:20}{len(x) / rate:6.2f}{rate / 1000:6.0f}{peak:9.1f}{loud:9.1f}{cue.target:6}{dc:10.5f}{ends:>16}{centroid(x, rate):11.0f}")

    if peak > -1.0:
        problems.append(f"{file}: peak {peak:.1f} dB")
    if abs(dc) > MAX_DC:
        problems.append(f"{file}: DC offset {dc:.4f}")
    if abs(loud - cue.target) > MAX_LOUDNESS_ERROR:
        problems.append(f"{file}: loudness {loud:.1f}, wants {cue.target}")
    if len(x) > rate * (MAX_LOOP_SECONDS if cue.loop else MAX_SECONDS):
        problems.append(f"{file}: too long")
    if file.startswith("windup_") and loudest_at(x, rate) < IMPACT_FROM * len(x) / rate:
        problems.append(f"{file}: does not build to the impact")
    if file.startswith("gather_") and loudest_at(x, rate) < len(x) / rate - GATHER_PEAK_WITHIN:
        problems.append(f"{file}: loudest {len(x) / rate - loudest_at(x, rate):.2f} s before contact")


def check_gathers(sounds, problems, show):
    """No two blows may sound alike in the part that is always heard, and none may drown in what is held."""
    blows = [n for n in CUES if n.startswith("gather_") and n not in ("gather_held", "gather_rush") and n in sounds]
    ends = {n: (sounds[n][0][-int(GATHER_HEARD * sounds[n][1]):], sounds[n][1]) for n in blows}
    closest = 99.0
    for a, b in combinations(blows, 2):
        gap = apart(ends[a][0], ends[b][0], ends[a][1], ends[b][1])
        closest = min(closest, gap)
        if show:
            print(f"  {a:16} {b:16}{gap:6.1f} dB")
        if gap < MIN_GATHERS_APART:
            problems.append(f"{a} and {b}: only {gap:.1f} dB apart")

    # The worst case: every layer of music, the ravine, the heart, a weapon in hand and both hands
    # pouring, or the player drawing, whichever is louder.
    def level(name, duck, times=1):
        return times * duck ** 2 * mean_power(*sounds[name]) if name in sounds else 0.0

    place, music, cast = constant("PlaceUnderWarning"), constant("MusicUnderWarning"), constant("CastUnderWarning")
    held = sum(level(n, place) for n in ("ambience_ravine", "guard_crackle", "near_death")) \
        + sum(level(n, music) for n in ("music_low", "music_pulse", "music_strain", "music_edge")) \
        + level("fire_weapon_rest", cast) + level("fire_rest_white", cast) + np.maximum(level("fire_stream", cast, 2), level("fire_draw", cast))
    thinnest = 99.0
    for name, (x, rate) in ends.items():
        over = 10 * np.log10(mean_power(x[-int(GATHER_CLEAR * rate):], rate) / (held + 1e-12))
        second = float(np.sort(over)[-2])
        thinnest = min(thinnest, second)
        if show:
            print(f"  {name:16} stands {second:5.1f} dB over everything held")
        if second < CUT_THROUGH:
            problems.append(f"{name}: only {second:.1f} dB over what is held")
    if blows:
        print(f"\nGathers: the closest two are {closest:.1f} dB apart; the least clear stands {thinnest:.1f} dB over everything held at once")


def check_names(on_disk, problems):
    asked, made = declared_cues(), set(CUES)
    wanted = {file for name in CUES for file in files_of(name)}
    problems += [f"{n}: in SoundCue but not generated" for n in sorted(asked - made)]
    problems += [f"{n}: generated but not in SoundCue" for n in sorted(made - asked)]
    problems += [f"{n}.wav: left over, no cue makes it" for n in sorted(on_disk - wanted)]
    table = set(re.findall(r"`([a-z_]+)`", open(TABLE).read())) if os.path.exists(TABLE) else set()
    duel = set(revenant.CUES) | set(fire.CUES) | set(ravine.CUES)
    problems += [f"{n}: not in CUES.md" for n in sorted(duel - table)]


def check(show=False):
    problems, sounds, total, files = [], {}, 0, 0
    print(f"{'cue':20}{'sec':>6}{'kHz':>6}{'peak dB':>9}{'loud dB':>9}{'want':>6}{'DC':>10}{'ends / seam':>16}{'centre Hz':>11}")
    for name, cue in CUES.items():
        takes = []
        for file in files_of(name):
            if not os.path.exists(path_of(file)):
                problems.append(f"{file}: no file")
                continue
            x, rate = read(file)
            total += os.path.getsize(path_of(file))
            files += 1
            takes.append((x, rate))
            check_file(file, cue, x, rate, problems)
        if takes:
            sounds[name] = takes[0]
        for (a, rate_a), (b, rate_b) in combinations(takes, 2):
            gap = apart(a, b, rate_a, rate_b)
            if gap < MIN_TAKES_APART:
                problems.append(f"{name}: two takes are nearly the same ({gap:.1f} dB)")

    others = [centroid(*sounds[n]) for n in ("windup_side", "windup_overhead", "windup_projectile") if n in sounds]
    if "windup_unblockable" in sounds and others and min(others) < centroid(*sounds["windup_unblockable"]) * UNBLOCKABLE_RATIO:
        problems.append("windup_unblockable: too close to another wind-up")

    steps = [centroid(*sounds[n]) for n in ("guard_solid", "guard_cracked", "guard_thin", "guard_failing") if n in sounds]
    if any(b < a * GUARD_STEP_RATIO for a, b in zip(steps, steps[1:])):
        problems.append("the four steps of its guard do not climb")

    check_gathers(sounds, problems, show)
    check_names({f[:-4] for f in os.listdir(OUT) if f.endswith(".wav")}, problems)
    if total > MAX_TOTAL_BYTES:
        problems.append(f"total {total} bytes")

    print(f"{len(sounds)} cues, {files} files, {total / 1e6:.2f} MB")
    print("\n".join("PROBLEM  " + p for p in problems) or "All checks pass.")
    return not problems


def main(args):
    show = "--apart" in args
    names = [a for a in args if not a.startswith("--")]
    if "--check" not in args:
        unknown = [a for a in names if a not in CUES]
        if unknown:
            sys.exit("Unknown cue: " + ", ".join(unknown))
        os.makedirs(OUT, exist_ok=True)
        for name in names or CUES:
            cue = CUES[name]
            for file in files_of(name):
                sound = synth.master(cue.make(synth.rng_for(file)), cue.target, cue.fade_in, cue.fade_out, cue.loop)
                write(file, sound, cue.loop)
    sys.exit(0 if check(show) else 1)


if __name__ == "__main__":
    main(sys.argv[1:])
