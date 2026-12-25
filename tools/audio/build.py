#!/usr/bin/env python3
"""Generates every sound in the game from code, then checks the files that were written.

    python3 tools/audio/build.py              # everything
    python3 tools/audio/build.py parry jab    # only these
    python3 tools/audio/build.py --check      # measure the files on disk, write nothing

Needs only python3 and numpy. Output: src/ProjectFenrir/Assets/_Project/Resources/Audio/
"""
import os
import re
import sys
import wave

import numpy as np

HERE = os.path.dirname(os.path.abspath(__file__))
sys.path.insert(0, HERE)
sys.dont_write_bytecode = True

import synth  # noqa: E402
from cues import CUES  # noqa: E402

PROJECT = os.path.abspath(os.path.join(HERE, "..", "..", "src", "ProjectFenrir", "Assets", "_Project"))
OUT = os.path.join(PROJECT, "Resources", "Audio")
CUE_ENUM = os.path.join(PROJECT, "Scripts", "Presentation", "FeedbackCues.cs")

MAX_TOTAL_BYTES = 10_000_000
MAX_DC = 0.001
MAX_EDGE = 0.003            # first and last samples of a one-shot
MAX_SECONDS, MAX_LOOP_SECONDS = 8, 30
MAX_LOUDNESS_ERROR = 1.0    # dB from the cue's place in the mix
MAX_SEAM = 1.2              # a pure tone may cross its seam at its steepest point, which reads as 1
IMPACT_FROM = 0.8           # a wind-up must be loudest in the last fifth of its clip
UNBLOCKABLE_RATIO = 3.0     # every other wind-up must sit at least this many times higher


def path_of(name):
    return os.path.join(OUT, name + ".wav")


def write(name, x):
    samples = np.round(np.clip(x, -1, 1) * 32767).astype("<i2")
    with wave.open(path_of(name), "wb") as f:
        f.setnchannels(1)
        f.setsampwidth(2)
        f.setframerate(synth.SR)
        f.writeframes(samples.tobytes())


def read(name):
    with wave.open(path_of(name), "rb") as f:
        assert (f.getnchannels(), f.getsampwidth(), f.getframerate()) == (1, 2, synth.SR), name + ": wrong format"
        return np.frombuffer(f.readframes(f.getnframes()), "<i2") / 32767


def centroid(x):
    power = np.abs(np.fft.rfft(x)) ** 2
    return float(np.sum(np.fft.rfftfreq(len(x), 1 / synth.SR) * power) / np.sum(power))


def loudest_at(x):
    """Where the loudest 50 ms sits, 0 to 1."""
    size = synth.SR // 20
    energy = np.add.reduceat(x ** 2, np.arange(0, len(x) - size, size))
    return (int(np.argmax(energy)) + 1) * size / len(x)


def seam_step(x):
    """The jump from the last sample to the first, against the steps inside the loop."""
    return abs(x[0] - x[-1]) / (np.percentile(np.abs(np.diff(x)), 99.9) + 1e-9)


def declared_cues():
    """The C# enum in snake case: the names the game will ask for."""
    body = re.search(r"enum SoundCue\s*\{(.*?)\n    \}", open(CUE_ENUM).read(), re.S).group(1)
    names = re.findall(r"^\s*([A-Z]\w*),", re.sub(r"//.*", "", body), re.M)
    return {re.sub(r"(?<!^)(?=[A-Z])", "_", n).lower() for n in names if n != "None"}


def check():
    problems, total = [], 0
    print(f"{'cue':20}{'sec':>6}{'peak dB':>9}{'loud dB':>9}{'want':>6}{'DC':>10}{'ends / seam':>16}{'centre Hz':>11}")
    centres = {}
    for name, (_, target, loop, _, _) in CUES.items():
        if not os.path.exists(path_of(name)):
            problems.append(f"{name}: no file")
            continue
        x = read(name)
        total += os.path.getsize(path_of(name))
        peak = 20 * np.log10(np.max(np.abs(x)) + 1e-9)
        loud = synth.loudness(x, loop)
        dc = float(np.mean(x))
        centres[name] = centroid(x)
        if loop:
            step = seam_step(x)
            ends = f"seam {step:.2f}"
            if step > MAX_SEAM:
                problems.append(f"{name}: the loop jumps at its seam")
        else:
            ends = f"{abs(x[0]):.4f} {abs(x[-1]):.4f}"
            if max(abs(x[0]), abs(x[-1])) > MAX_EDGE:
                problems.append(f"{name}: starts or ends on a click")
        print(f"{name:20}{len(x) / synth.SR:6.2f}{peak:9.1f}{loud:9.1f}{target:6}{dc:10.5f}{ends:>16}{centres[name]:11.0f}")

        if name.startswith("windup_") and loudest_at(x) < IMPACT_FROM:
            problems.append(f"{name}: does not build to the impact")
        if peak > -1.0:
            problems.append(f"{name}: peak {peak:.1f} dB")
        if abs(dc) > MAX_DC:
            problems.append(f"{name}: DC offset {dc:.4f}")
        if abs(loud - target) > MAX_LOUDNESS_ERROR:
            problems.append(f"{name}: loudness {loud:.1f}, wants {target}")
        if len(x) > synth.SR * (MAX_LOOP_SECONDS if loop else MAX_SECONDS):
            problems.append(f"{name}: too long")

    others = [centres[n] for n in ("windup_side", "windup_overhead", "windup_projectile") if n in centres]
    low = centres.get("windup_unblockable")
    if low and others and min(others) < low * UNBLOCKABLE_RATIO:
        problems.append("windup_unblockable: too close to another wind-up")

    asked, made = declared_cues(), set(CUES)
    on_disk = {f[:-4] for f in os.listdir(OUT) if f.endswith(".wav")}
    problems += [f"{n}: in SoundCue but not generated" for n in sorted(asked - made)]
    problems += [f"{n}: generated but not in SoundCue" for n in sorted(made - asked)]
    problems += [f"{n}.wav: left over, no cue makes it" for n in sorted(on_disk - made)]
    if total > MAX_TOTAL_BYTES:
        problems.append(f"total {total} bytes")

    print(f"\n{len(centres)} files, {total / 1e6:.2f} MB")
    print("\n".join("PROBLEM  " + p for p in problems) or "All checks pass.")
    return not problems


def main(args):
    if "--check" not in args:
        unknown = [a for a in args if a not in CUES]
        if unknown:
            sys.exit("Unknown cue: " + ", ".join(unknown))
        os.makedirs(OUT, exist_ok=True)
        for name in args or CUES:
            make, target, loop, fade_in, fade_out = CUES[name]
            write(name, synth.master(make(synth.rng_for(name)), target, fade_in, fade_out, loop))
    sys.exit(0 if check() else 1)


if __name__ == "__main__":
    main(sys.argv[1:])
