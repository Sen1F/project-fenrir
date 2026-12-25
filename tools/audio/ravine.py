"""The player's own body, the ravine the duel is fought in, and the music under it."""
import numpy as np

from cues import LOOP, ONCE, bell, chord, looped_noise, thump
from synth import (SR, band, count, decay, drive, glide, looped_pulse, noise_like, place, pops, ramp, room, struck,
                   sweep, swell, tone, turbulence, unit, vary)

# ── The player ────────────────────────────────────────────────────────────────


def scuff(rng, s, low, high, tau):
    """A foot over ash and loose stone."""
    grit = unit(pops(rng, s, 260, low, high, 0.004, density=lambda u: (1 - u) ** 2))
    return unit(band(noise_like(rng, s), low, high)) * decay(s, tau, 0.012) + 0.7 * grit


def sidestep(rng):
    s = 0.32
    u = ramp(s)
    air = unit(sweep(noise_like(rng, s), 520 + 1300 * vary(rng, 0.08) * np.sin(np.pi * u), 1.1)) * swell(s, 0.35)
    return air + 0.5 * scuff(rng, s, 700, 3800, 0.05)


def duck(rng):
    """Down: the air closes over the head and the cloth folds."""
    s = 0.34
    u = ramp(s)
    fold = unit(sweep(noise_like(rng, s), glide(1500 * vary(rng, 0.08), 260, u ** 0.7), 1.3)) * swell(s, 0.28)
    return fold * turbulence(rng, s, 10, 40, 0.5) + 0.35 * thump(130, 70, s, 0.04)


def step_back(rng):
    """Two feet, not one."""
    s = 0.38
    out = scuff(rng, s, 380, 2600, 0.04) + 0.3 * thump(150, 80, s, 0.025)
    return place(out, 0.75 * scuff(rng, 0.2, 380, 2600, 0.03) + 0.25 * thump(140, 80, 0.2, 0.025), rng.uniform(0.13, 0.16))


def player_hurt(rng):
    """Steel, the body behind it, and the breath knocked out."""
    s = 0.7
    blow = thump(165 * vary(rng, 0.05), 52, s, 0.1, 4) + 0.7 * unit(band(noise_like(rng, s), 140, 1500)) * decay(s, 0.045, 0.0008)
    edge = unit(band(noise_like(rng, s), 2400, 7000)) * decay(s, 0.014, 0.0005)
    air = noise_like(rng, s)
    gasp = (unit(band(air, 480, 820)) + 0.6 * unit(band(air, 1250, 1900))) * swell(s, 0.3)
    ears = unit(struck([2950, 2963], [1, 1], [0.2, 0.2], s, 0.05))
    return unit(blow) + 0.35 * edge + 0.22 * gasp + 0.08 * ears


def near_death(rng):
    """A heart, close and muffled. Overtones carry it on a small speaker."""
    s = 1.6
    out = 0.05 * looped_noise(rng, s, 90, 420)
    for at, size in ((0.0, 1.0), (0.30, 0.65)):
        place(out, size * band(thump(96, 48, 0.36, 0.06, 5), high=520), at, wrap=True)
    return out


def player_ward_break(rng):
    """The player's own guard gives way: it is close, so it is mostly low."""
    s = 0.95
    blow = thump(150, 40, s, 0.16, 4) + 0.7 * unit(band(noise_like(rng, s), 180, 2400)) * decay(s, 0.07, 0.0008)
    torn = unit(sweep(noise_like(rng, s), glide(2800, 240, ramp(s) ** 0.5), 1.0)) * decay(s, 0.2, 0.004)
    return blow + 0.7 * torn * turbulence(rng, s, 9, 40, 0.7)


def charge_full(rng):
    """The great cast is ready: one soft low note, the same for every element."""
    return bell(196, 0.6, 0.16, 0.45) + 0.5 * bell(294, 0.6, 0.13, 0.3)


# ── Energy and choice: the same for every element, because they are the rules speaking ──

def draw_step(rng):
    """One step drawn. The game raises its pitch for each of the four, and the last stays up."""
    s = 0.34
    return bell(220, s, 0.075, 0.5) + 0.25 * unit(sweep(noise_like(rng, s), glide(600, 1700, ramp(s)), 2.5)) * swell(s, 0.3)


# A mark is a small hard point of light: glass over ember. The number of strokes is the number of marks.
MARK_NOTES = (587.33, 698.46, 880.0, 1174.66)
MARK_GAP = 0.075


def mark_count(rng, marks):
    s = 0.34 + MARK_GAP * (marks - 1)
    out = np.zeros(count(s))
    for i in range(marks):
        f = MARK_NOTES[i]
        last = i == marks - 1
        point = unit(struck([f, f * 2.76, f * 5.4], [1, 0.45, 0.2], [0.085 if last else 0.03, 0.03, 0.012], 0.34, 0.0008, rng))
        place(out, (1.0 if last else 0.62) * point, i * MARK_GAP)
    return out + 0.12 * unit(pops(rng, s, 50, 2000, 7000, 0.002, density=lambda u: 1 - u))


def mark_one(rng):
    return mark_count(rng, 1)


def mark_two(rng):
    return mark_count(rng, 2)


def mark_three(rng):
    return mark_count(rng, 3)


def mark_four(rng):
    """All four: the chord is left ringing."""
    out = mark_count(rng, 4)
    s = len(out) / SR
    ring = sum(tone(f, s) for f in MARK_NOTES)
    return out + 0.4 * unit(ring) * np.clip((np.arange(count(s)) / SR - 3 * MARK_GAP) / 0.01, 0, 1) * np.clip(1 - np.arange(count(s)) / count(s), 0, 1)


def mark_lost(rng):
    """One goes out."""
    s = 0.3
    u = ramp(s)
    return unit(tone(glide(880, 440, u ** 0.6), s, [1, 0.3])) * decay(s, 0.05, 0.002) + 0.4 * unit(band(noise_like(rng, s), 1500, 5000)) * decay(s, 0.03, 0.004)


def draw_full(rng):
    """Nothing more to draw: the held note closes on its fifth."""
    s = 0.8
    return bell(220, s, 0.2, 0.45) + place(np.zeros(count(s)), 0.8 * bell(330, s, 0.22, 0.35), 0.09)


def draw_broken(rng):
    """The thread snaps and what was not caught falls away."""
    s = 0.5
    u = ramp(s)
    snap = unit(band(noise_like(rng, s), 900, 5200)) * decay(s, 0.008, 0.0005)
    falling = unit(tone(glide(330, 139, u ** 0.6), s, [1, 0.5, 0.3])) * decay(s, 0.1, 0.002)
    return 0.8 * snap + falling + 0.4 * unit(sweep(noise_like(rng, s), glide(1800, 300, u), 1.2)) * (1 - u) ** 2 * u


def energy_low(rng):
    """Two notes down, hollow. Heard once as the hands start to run dry."""
    s = 0.6
    hollow = [1, 0, 0.4, 0, 0.18]
    out = unit(tone(392, s, hollow)) * decay(s, 0.09, 0.006)
    return place(out, unit(tone(294, s, hollow)) * decay(s, 0.14, 0.006), 0.13)


def energy_empty(rng):
    """A knock on something with nothing in it. Goes under the element's own fizzle."""
    s = 0.3
    out = np.zeros(count(s))
    for at, size in ((0.0, 1.0), (0.095, 0.7)):
        place(out, size * unit(struck([294, 466, 880], [1, 0.6, 0.25], [0.035, 0.025, 0.012], 0.2, 0.0012, rng)), at)
    return out


def choice(rng, s, notes_, level=1.0):
    """A small dry sound in the palm: (when, pitch, how long it rings)."""
    out = np.zeros(count(s))
    for at, f, tau in notes_:
        place(out, level * unit(struck([f, f * 2.01, f * 3.4], [1, 0.4, 0.15], [tau, tau * 0.6, tau * 0.3], s, 0.0015)), at)
    return out


def choose_bolt(rng):
    """One quick tick."""
    return choice(rng, 0.16, ((0, 880, 0.022),))


def choose_stream(rng):
    """A short pour that does not stop on a note."""
    s = 0.26
    return unit(sweep(noise_like(rng, s), glide(700, 1500, ramp(s)), 5)) * swell(s, 0.5) + 0.4 * unit(tone(glide(523, 784, ramp(s)), s)) * swell(s, 0.5)


def choose_great(rng):
    """Low, and it leans forward."""
    s = 0.3
    return unit(tone(glide(165, 220, ramp(s)), s, [1, 0.6, 0.35, 0.2])) * swell(s, 0.7)


def choose_ward(rng):
    """Two closing together."""
    return choice(rng, 0.28, ((0, 392, 0.03), (0.07, 392, 0.06)))


def choose_spell(rng):
    """Three climbing."""
    return choice(rng, 0.32, ((0, 587, 0.03), (0.055, 784, 0.035), (0.11, 1175, 0.06)))


# ── The ravine ────────────────────────────────────────────────────────────────

def ambience_ravine(rng):
    s = 12.0
    t = np.arange(count(s)) / SR
    gusts = 0.6 + 0.25 * np.sin(2 * np.pi * 2 * t / s) + 0.15 * np.sin(2 * np.pi * 5 * t / s + 0.8)
    wind = looped_noise(rng, s, 110, 420) * gusts
    howl = looped_noise(rng, s, 560, 690) * gusts ** 3 * (0.5 + 0.5 * looped_noise(rng, s, 0.2, 0.9))
    burning = looped_noise(rng, s, 170, 1000) * turbulence(rng, s, 3, 16, 0.65, wrap=True)
    out = wind + 0.35 * howl + 0.8 * burning + 0.55 * unit(pops(rng, s, 9, 900, 6000, 0.006, wrap=True))
    for at in (2.7, 7.9):       # something large settling, far off
        place(out, 0.35 * band(thump(72, 38, 1.1, 0.3, 3), high=260), at, wrap=True)
    return out


# ── The music ─────────────────────────────────────────────────────────────────
# Four layers in D, on a beat of 0.75 s and a bar of 3 s. Each loop is a different number of bars, so
# together they take three minutes to repeat. All four run from the start of a fight; the game only
# moves their levels.

BEAT, BAR = 0.75, 3.0


def held_note(rng, f, s, harmonics, detune=0.35):
    """Three players on one note, never quite together. Whole cycles, so the loop closes."""
    out = np.zeros(count(s))
    for spread in (-detune, 0, detune):
        out += tone(round((f + spread) * s) / s, s, harmonics, rng.uniform(0, 2 * np.pi))
    return unit(out)


def music_low(rng):
    """Always there: D and A, breathing once in five bars."""
    s = 5 * BAR
    t = np.arange(count(s)) / SR
    slow = 0.72 + 0.28 * np.sin(2 * np.pi * t / s - 1.2)
    root = held_note(rng, 73.42, s, [1, 0.7, 0.45, 0.3, 0.18])
    fifth = held_note(rng, 110.0, s, [1, 0.5, 0.3, 0.15]) * (0.5 + 0.5 * np.sin(2 * np.pi * 2 * t / s))
    bow = looped_noise(rng, s, 220, 900) * slow ** 2
    return root * slow + 0.6 * fifth + 0.12 * bow


def music_pulse(rng):
    """A skin drum, low and dry: the first beat, and the one before the third."""
    s = 2 * BAR
    out = np.zeros(count(s))
    for at, size in ((0, 1), (1.5, 0.55), (4, 0.9), (5.5, 0.55), (6.5, 0.4), (7.5, 0.7)):
        skin = drive(tone(glide(118, 72, np.sqrt(ramp(0.7))), 0.7) * decay(0.7, 0.13, 0.004), 2.4)
        hand = unit(band(noise_like(rng, 0.7), 240, 900)) * decay(0.7, 0.02, 0.002)
        place(out, size * (skin + 0.22 * hand), at * BEAT, wrap=True)
    return out


def music_strain(rng):
    """Bowed close together: A against B flat, D leaning to E flat. The bow shivers in sixteenths."""
    s = 4 * BAR
    t = np.arange(count(s)) / SR
    out = np.zeros(count(s))
    for f, turn, level in ((220.0, 0.0, 1.0), (233.08, 0.5, 0.75), (293.66, 0.25, 0.6), (311.13, 0.75, 0.5)):
        rise = 0.5 + 0.5 * np.cos(2 * np.pi * (t / s - turn))
        out += level * rise ** 1.5 * held_note(rng, f, s, [1, 0.55, 0.42, 0.28, 0.18, 0.1], 0.5)
    shiver = 0.62 + 0.38 * np.cos(2 * np.pi * t / (BEAT / 4)) ** 2
    return unit(out) * shiver + 0.1 * looped_noise(rng, s, 900, 2600) * shiver


def music_edge(rng):
    """The last step before something gives: a quick dry tick and a high cluster swelling every bar."""
    s = 3 * BAR
    t = np.arange(count(s)) / SR
    bar = (t % BAR) / BAR
    surge = np.sin(0.5 * np.pi * bar) ** 3 * np.clip((1 - bar) / 0.04, 0, 1)
    high = held_note(rng, 587.33, s, [1, 0.4, 0.22, 0.1], 0.8) + 0.8 * held_note(rng, 622.25, s, [1, 0.4, 0.2], 0.8)
    out = 0.6 * unit(high) * surge
    for i in range(int(round(s / (BEAT / 2)))):
        size = 1.0 if i % 8 == 0 else 0.7 if i % 2 == 0 else 0.42
        stick = unit(struck([410, 733, 1190], [1, 0.7, 0.4], [0.03, 0.022, 0.014], 0.2, 0.0015, rng))
        place(out, size * (0.8 * stick + 0.5 * thump(140, 85, 0.2, 0.03)), i * BEAT / 2, wrap=True)
    return out


def victory_ending(rng):
    """D minor turns its face up: the third becomes major on the way out."""
    s = 4.2
    out = 0.6 * thump(98, 40, s, 0.3, 3)
    for at, notes_, level in ((0.0, (146.8, 220.0), 0.8), (0.7, (174.6, 293.7), 0.7), (1.5, (146.8, 220.0, 370.0, 587.3), 1.0)):
        length = s - at
        place(out, level * chord(notes_, length, swell(length, 0.12) if at else decay(length, 0.8, 0.02)), at)
    place(out, 0.35 * bell(1174.7, s - 1.5, 0.6), 1.5)
    return room(out, rng, 1.6, 0.28)


def defeat_ending(rng):
    """The fifth sinks a half step and is left there."""
    s = 3.8
    u = ramp(s)
    low = unit(tone(73.4, s, [1, 0.7, 0.5, 0.3]) + tone(73.8, s, [1, 0.6, 0.4]))
    sinking = unit(tone(glide(220, 207.65, np.clip((u - 0.25) / 0.2, 0, 1)), s, [1, 0.4, 0.2]))
    embers = unit(pops(rng, s, 12, 1000, 5000, density=lambda v: 1 - v))
    return room((low + 0.6 * sinking) * swell(s, 0.18) + 0.12 * embers, rng, 1.4, 0.3)


CUES = {
    "sidestep":          (sidestep,          -25, ONCE, 0.005, 0.04, 2),
    "duck":              (duck,              -25, ONCE, 0.004, 0.04, 2),
    "step_back":         (step_back,         -25, ONCE, 0.002, 0.04, 2),
    "player_hurt":       (player_hurt,       -14, ONCE, 0.0008, 0.1, 3),
    "player_ward_break": (player_ward_break, -14, ONCE, 0.0008, 0.12, 1),
    "near_death":        (near_death,        -32, LOOP, 0, 0, 1),
    "charge_full":       (charge_full,       -23, ONCE, 0.002, 0.08, 1),
    "mark_one":          (mark_one,          -22, ONCE, 0.0008, 0.05, 1),
    "mark_two":          (mark_two,          -22, ONCE, 0.0008, 0.05, 1),
    "mark_three":        (mark_three,        -21, ONCE, 0.0008, 0.05, 1),
    "mark_four":         (mark_four,         -20, ONCE, 0.0008, 0.08, 1),
    "mark_lost":         (mark_lost,         -25, ONCE, 0.001, 0.04, 1),
    "draw_step":         (draw_step,         -24, ONCE, 0.002, 0.04, 1),
    "draw_full":         (draw_full,         -22, ONCE, 0.002, 0.1, 1),
    "draw_broken":       (draw_broken,       -20, ONCE, 0.0008, 0.06, 1),
    "energy_low":        (energy_low,        -21, ONCE, 0.003, 0.08, 1),
    "energy_empty":      (energy_empty,      -22, ONCE, 0.001, 0.04, 1),
    "choose_bolt":       (choose_bolt,       -28, ONCE, 0.001, 0.03, 1),
    "choose_stream":     (choose_stream,     -28, ONCE, 0.005, 0.03, 1),
    "choose_great":      (choose_great,      -28, ONCE, 0.005, 0.03, 1),
    "choose_ward":       (choose_ward,       -28, ONCE, 0.001, 0.03, 1),
    "choose_spell":      (choose_spell,      -28, ONCE, 0.001, 0.04, 1),
    "ambience_ravine":   (ambience_ravine,   -36, LOOP, 0, 0, 1),
    "music_low":         (music_low,         -37, LOOP, 0, 0, 1),
    "music_pulse":       (music_pulse,       -35, LOOP, 0, 0, 1),
    "music_strain":      (music_strain,      -36, LOOP, 0, 0, 1),
    "music_edge":        (music_edge,        -34, LOOP, 0, 0, 1),
    "victory_ending":    (victory_ending,    -20, ONCE, 0.002, 1.0, 1),
    "defeat_ending":     (defeat_ending,     -21, ONCE, 0.03, 0.9, 1),
}
