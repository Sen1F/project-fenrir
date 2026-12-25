"""The Ash Revenant: steel, plate, cloak and a voice of breath and ember.

Every gather ends at the moment of contact and is loudest there. A short wind-up starts part-way in,
so what tells one blow from another is all in the last half second, and does not rely on the side it
is panned to: a phone has one speaker.
"""
import numpy as np

from cues import LOOP, ONCE, thump
from synth import (SR, band, count, decay, drive, glide, noise_like, place, pops, ramp, room, struck, sweep,
                   swell, tone, turbulence, unit, vary)

# The greatsword's own ring. Everything its steel does uses these, so the ear learns the weapon.
STEEL = (311, 842, 1630, 2680, 3950, 5480)
PLATE = (236, 518, 905, 1420, 2130)


def steel(rng, s, pitch=1.0, bright=1.0, tau=0.3, attack=0.001):
    amps = [1.0, 0.8 * bright, 0.65 * bright, 0.45 * bright ** 2, 0.3 * bright ** 2, 0.18 * bright ** 3]
    taus = [tau, tau * 0.8, tau * 0.6, tau * 0.42, tau * 0.3, tau * 0.2]
    return unit(struck([f * pitch * vary(rng, 0.006) for f in STEEL], amps, taus, s, attack, rng))


def plates(rng, s, pieces, spread, pitch=1.0):
    """Loose armour settling: a few dull chinks, each quieter than the last."""
    out = np.zeros(count(s))
    for i in range(pieces):
        at = 0.0 if i == 0 else rng.uniform(0.1, 1.0) * spread
        size = pitch * rng.uniform(0.8, 1.5)
        chink = unit(struck([f * size * vary(rng, 0.03) for f in PLATE], [1, 0.8, 0.6, 0.4, 0.25],
                            [0.05, 0.045, 0.03, 0.02, 0.012], 0.25, 0.0008, rng))
        scrape = unit(band(noise_like(rng, 0.25), 900, 5200)) * decay(0.25, 0.012, 0.0008)
        place(out, (1 - 0.75 * at / max(spread, 0.01)) * (chink + 0.35 * scrape), at)
    return out


def cloth(rng, s, low=180, high=1900):
    return unit(band(noise_like(rng, s), low, high)) * turbulence(rng, s, 8, 34, 0.85)


def breath(rng, s, shape, open_mouth=0.5, rattle=0.5):
    """Air over embers in a hollow helm: no vowel, no word, only a throat."""
    air = noise_like(rng, s)
    first, second = 260 + 380 * open_mouth, 850 + 700 * open_mouth
    throat = unit(band(air, first * 0.75, first * 1.3)) + 0.55 * unit(band(air, second * 0.85, second * 1.2)) \
        + 0.18 * unit(band(air, 2400, 5200))
    grate = 1 - rattle * (0.5 + 0.5 * np.sin(2 * np.pi * np.cumsum(31 * turbulence(rng, s, 1, 6, 0.4)) / SR))
    coals = unit(pops(rng, s, 26, 1100, 5200, 0.004))
    return (unit(throat) * grate + 0.35 * coals) * shape


def growl(rng, s, pitch, shape, rough=2.2):
    """The voice when it strains: a very low note torn by its own breath."""
    wander = pitch * (1 + 0.05 * unit(band(noise_like(rng, s), 2, 11)))
    note = tone(wander, s, [1, 0.9, 0.8, 0.65, 0.5, 0.4, 0.3, 0.22])
    torn = drive(unit(note) * (0.6 + 0.4 * unit(band(noise_like(rng, s), 20, 90))), rough)
    return unit(band(torn, 110, 1500)) * shape


# ── Gathers ───────────────────────────────────────────────────────────────────

GATHER, HEAVY_GATHER = 1.2, 2.3


def left_until(s):
    """Seconds left before contact, sample by sample."""
    return s - np.arange(count(s)) / SR


def rush(s, tau, floor=0.08):
    """Grows all the way and fastest at the end."""
    return floor + (1 - floor) * np.exp(-left_until(s) / tau)


def gather_left(rng):
    """Dark and heavy: two swells, the steel's note sinking."""
    s, before = GATHER, left_until(GATHER)
    late = np.exp(-before / 0.22)
    air = unit(sweep(noise_like(rng, s), (260 + 1150 * late) * vary(rng, 0.09), 1.5 * vary(rng, 0.2)))
    twice = 0.3 + 0.7 * np.maximum(np.exp(-((before - 0.38) / 0.07) ** 2), np.exp(-(before / 0.19) ** 2))
    bend = vary(rng, 0.03)
    sing = unit(tone(glide(415, 262, late) * bend, s, [1, 0.5, 0.3]))
    edge = unit(sweep(noise_like(rng, s), 2500 * bend - 900 * late, 5)) * late ** 1.5
    return (air + 0.5 * sing + 0.6 * edge) * twice * rush(s, 0.5) + 0.25 * cloth(rng, s) * np.exp(-((before - 0.8) / 0.2) ** 2)


def gather_right(rng):
    """Brighter and quicker: a flutter that tightens, the steel's note climbing."""
    s, before = GATHER, left_until(GATHER)
    late = np.exp(-before / 0.24)
    air = unit(sweep(noise_like(rng, s), (700 + 2100 * late) * vary(rng, 0.09), 1.9 * vary(rng, 0.2)))
    flutter = 1 - 0.7 * (0.5 + 0.5 * np.cos(2 * np.pi * np.cumsum(9 * vary(rng, 0.15) + 15 * late) / SR))
    bend = vary(rng, 0.03)
    sing = unit(tone(glide(494, 988, late) * bend, s, [1, 0.4, 0.25]))
    return (air + 0.5 * sing) * flutter * rush(s, 0.34) + 0.22 * cloth(rng, s) * np.exp(-((before - 0.75) / 0.2) ** 2)


def gather_overhead(rng):
    """Climbs thin and high while the blade goes up, hangs, then falls through the whole range."""
    s, before = GATHER, left_until(GATHER)
    fall = 0.17 * vary(rng, 0.1)
    up = np.clip((s - before) / (s - fall), 0, 1)
    down = np.clip(1 - before / fall, 0, 1)
    centre = np.where(before > fall, glide(1300, 5600, up ** 1.6), glide(5600, 420, down))
    air = unit(sweep(noise_like(rng, s), centre * vary(rng, 0.13), 2.6 * vary(rng, 0.3)))
    ringing = unit(tone(np.where(before > fall, glide(880, 1319, up), glide(1319, 330, down)), s, [1, 0.35]))
    level = np.where(before > fall, 0.07 + 0.30 * up ** 1.5, 0.37 + 0.63 * down ** 1.2)
    weight = thump(150, 60, fall, 0.2, 3)[::-1] * ramp(fall) ** 2
    return (air + 0.35 * ringing) * level + 0.5 * place(np.zeros(count(s)), weight, s - fall)


def gather_low(rng):
    """The point dragged over stone: grit and sparks, no air at all."""
    s, before = GATHER, left_until(GATHER)
    grit = unit(pops(rng, s, 420, 170, 1500, 0.009, density=lambda u: 0.25 + 0.75 * u))
    teeth = 0.45 + 0.55 * unit(band(noise_like(rng, s), 18, 60))
    drag = unit(band(noise_like(rng, s), 110, 560)) * teeth
    sparks = unit(pops(rng, s, 90, 3000, 8500, 0.002, density=lambda u: u ** 2))
    scraped = unit(tone(178 * (1 + 0.04 * unit(band(noise_like(rng, s), 6, 30))), s, [1, 0.7, 0.6, 0.4, 0.3]))
    shriek = unit(sweep(noise_like(rng, s), 3700 * vary(rng, 0.08) + 900 * ramp(s), 6)) * teeth
    return (drag + 0.8 * grit + 0.7 * sparks + 0.65 * shriek + 0.3 * scraped * teeth) * rush(s, 0.33, 0.12) * (1 + 0.6 * np.exp(-before / 0.05))


def gather_thrust(rng):
    """A breath drawn in, a held silence, then one narrow line of steel."""
    s, before = GATHER, left_until(GATHER)
    gap, dart = 0.31, 0.23 * vary(rng, 0.08)
    drawn = np.where(before > gap, np.clip((s - before) / (s - gap), 0, 1) ** 2, 0)
    drawn = band(drawn, high=40, order=2)
    inhale = breath(rng, s, drawn, 0.75, 0.25)
    go = np.clip(1 - before / dart, 0, 1)
    line = unit(sweep(noise_like(rng, s), glide(2300, 6800, go) * vary(rng, 0.13), 7 * vary(rng, 0.2)))
    edge = unit(tone(glide(1760, 3520, go), s, [1, 0.2]))
    return 0.22 * inhale + (line + 0.4 * edge) * go ** 1.7


def gather_heavy(rng):
    """Cannot be guarded, and says so: the voice, the embers fanned, and a pulse that closes in."""
    s, before = HEAVY_GATHER, left_until(HEAVY_GATHER)
    u = ramp(s)
    voice = growl(rng, s, glide(49, 82, u ** 1.4), 0.25 + 0.75 * u ** 1.5, 2.6)
    roar = unit(sweep(noise_like(rng, s), glide(170, 900, u ** 1.5), 0.9)) * turbulence(rng, s, 5, 18, 0.5) * u ** 1.8
    out = 0.9 * voice + 0.7 * roar + 0.25 * unit(pops(rng, s, 60, density=lambda v: v ** 1.5)) * u
    out *= 0.15 + 0.85 * u ** 1.7
    beat, gap = 0.0, 0.085
    while beat < s:           # counted back from contact, so the last beats are always heard
        size = 0.75 * (1 - beat / s) ** 0.7
        place(out, size * thump(118, 62, 0.22, 0.05, 3), s - beat)
        beat, gap = beat + gap, gap * 1.36
    return out


def gather_thrown(rng):
    """A burning shard torn off and thrown: it catches, leaves the hand, and whistles all the way in."""
    s, before = 1.3, left_until(1.3)
    flight = 0.42
    torn = np.clip((s - before) / (s - flight), 0, 1)
    coming = np.clip(1 - before / flight, 0, 1)
    fanned = unit(band(noise_like(rng, s), 260, 1300)) * turbulence(rng, s, 9, 30, 0.8) * np.where(before > flight, torn ** 2, np.exp(-(flight - before) / 0.06))
    whistle = unit(tone(glide(1480, 2217, coming ** 2), s, [1, 0.3]) * (0.75 + 0.25 * np.sin(2 * np.pi * np.cumsum(28 + 30 * coming) / SR)))
    hiss = unit(sweep(noise_like(rng, s), glide(1700, 5200, coming ** 1.5), 2.2))
    sparks = unit(pops(rng, s, 120, 2200, 8000, 0.002, density=lambda u: u))
    away = np.where(before <= flight, 0.12 + 0.88 * coming ** 1.6, 0)
    return 0.30 * fanned + (0.55 * whistle + hiss) * band(away, high=60, order=1) + 0.4 * sparks * (0.1 + 0.9 * coming)


def gather_rush(rng):
    """It comes: a bark, then feet falling faster and faster while the ground closes. Ends as it arrives."""
    s, before = 1.0, left_until(1.0)
    u = ramp(s)
    out = place(np.zeros(count(s)), 0.75 * growl(rng, 0.34, glide(124, 82, ramp(0.34)), swell(0.34, 0.2), 2.6), 0)
    for at, size in ((0.32, 0.45), (0.54, 0.6), (0.71, 0.78), (0.85, 0.95), (0.955, 0.9)):
        place(out, size * (thump(180, 70, 0.3, 0.035, 5) + 0.7 * plates(rng, 0.3, 3, 0.06, 1.1)), at)
    wind = unit(sweep(noise_like(rng, s), glide(240, 1500, u ** 2), 1.1)) * np.exp(-before / 0.24)
    drag = unit(band(noise_like(rng, s), 1800, 4800)) * (0.4 + 0.6 * unit(band(noise_like(rng, s), 20, 70))) * np.exp(-before / 0.3)
    return out + 0.8 * wind + 0.4 * drag


def gather_held(rng):
    """The blow held at its height: one strained note that does not say when."""
    s = 0.5
    u = ramp(s)
    strain = growl(rng, s, 73.0, 1.0, 1.8)
    ring = unit(tone(1244.5, s, [1, 0.3])) * (0.8 + 0.2 * np.sin(2 * np.pi * 17 * u * s))
    air = unit(sweep(noise_like(rng, s), np.full(count(s), 1900.0), 7))
    return (0.45 * strain + 0.4 * ring + 0.5 * air) * (0.7 + 0.5 * np.clip((u - 0.8) / 0.2, 0, 1))


# ── Weight ────────────────────────────────────────────────────────────────────

def revenant_step(rng):
    s = 0.42
    pitch = vary(rng, 0.1)
    sole = band(thump(170 * pitch, 72 * pitch, s, 0.04, 5), low=60)
    ash = unit(band(noise_like(rng, s), 260, 2600)) * decay(s, 0.05, 0.006)
    return 0.6 * sole + 0.6 * ash + 0.6 * place(np.zeros(count(s)), plates(rng, s, 3, 0.13), rng.uniform(0.02, 0.05))


def revenant_step_far(rng):
    """The same foot across the ravine: no plate, no grit, only weight and the walls answering."""
    s = 0.6
    pitch = vary(rng, 0.08)
    sole = band(thump(104 * pitch, 50 * pitch, s, 0.05, 3), high=420)
    ash = unit(band(noise_like(rng, s), 200, 760)) * decay(s, 0.05, 0.01)
    return room(unit(sole) + 0.3 * ash, rng, 0.5, 0.45, 900)


def revenant_cloak(rng):
    s = 0.5
    return cloth(rng, s, 160 * vary(rng, 0.1), 1700 * vary(rng, 0.15)) * swell(s, rng.uniform(0.3, 0.45))


def blade_pass(rng):
    """It went by the face: the note drops as it passes."""
    s = 0.38
    u = ramp(s)
    near = np.exp(-((u - 0.27) / (0.15 * vary(rng, 0.3))) ** 2)
    passing = 1 / (1 + np.exp((u - 0.27) * 22))
    air = unit(sweep(noise_like(rng, s), (620 + 3300 * near) * vary(rng, 0.14) * (0.5 + 0.5 * passing), 1.7 * vary(rng, 0.25)))
    hum = unit(tone((236 + 130 * passing) * vary(rng, 0.03), s, [1, 0.7, 0.5, 0.3]))
    return (air + 0.45 * hum) * near


def shard_pass(rng):
    """The shard gone by and breaking on the rock behind."""
    s, breaks = 0.6, 0.2
    u = ramp(s)
    by = unit(sweep(noise_like(rng, s), glide(4600, 900, np.minimum(1, u * 3)), 2.0)) * np.exp(-u / 0.1)
    rock = np.zeros(count(s - breaks))
    for i in range(6):
        f = rng.uniform(700, 2400)
        place(rock, unit(struck([f, f * 1.61], [1, 0.5], [0.03, 0.02], 0.2, 0.0008, rng)) * (1 - 0.12 * i), 0.18 * rng.random() ** 1.5)
    return place(by, 0.4 * unit(rock) + 0.35 * unit(band(noise_like(rng, s - breaks), 400, 2600)) * decay(s - breaks, 0.05, 0.002), breaks)


def revenant_feint(rng):
    """The blow taken back: the air closes, and a dry breath through the teeth."""
    s = 0.36
    u = ramp(s)
    back = unit(sweep(noise_like(rng, s), glide(2600, 380, u ** 0.7), 2.2)) * (1 - u) ** 1.6
    return back + 0.5 * breath(rng, s, swell(s, 0.55), 0.9, 0.7)


# ── Its guard: four steps the ear can count ───────────────────────────────────

def guard_step(rng, note, loose, crack):
    """The same clash on a guard that is less and less solid, its note a step higher each time."""
    s = 0.42
    note *= vary(rng, 0.02)
    body = unit(struck([note, note * 2.76, note * 4.1], [1, 0.6 * vary(rng, 0.35), 0.35 * vary(rng, 0.35)], [0.09, 0.07, 0.045], s, 0.0008, rng))
    solid = thump(190, 85, s, 0.05) + 0.45 * vary(rng, 0.6) * unit(band(noise_like(rng, s), 400 * vary(rng, 0.3), 1500)) * decay(s, 0.03 * vary(rng, 0.5))
    out = (1 - 0.8 * loose) * solid + (0.6 + 0.3 * loose) * body
    out += 0.55 * loose * place(np.zeros(count(s)), plates(rng, s, 2 + int(4 * loose), 0.16, 1.2 + loose), 0.03)
    splinters = unit(pops(rng, s, 40 + 200 * crack, 1800, 8000, 0.003, density=lambda u: (1 - u) ** 2))
    return out + 0.6 * crack * splinters


def guard_solid(rng):
    return guard_step(rng, 220, 0.0, 0.0)


def guard_cracked(rng):
    return guard_step(rng, 294, 0.35, 0.35)


def guard_thin(rng):
    return guard_step(rng, 392, 0.7, 0.65)


def guard_failing(rng):
    """One more will do it: a high strained note goes on after the clash."""
    out = guard_step(rng, 523, 1.0, 1.0)
    s = len(out) / SR
    u = ramp(s)
    return out + 0.4 * unit(tone(glide(1047, 1175, u), s, [1, 0.25])) * swell(s, 0.35) * (0.7 + 0.3 * np.sin(2 * np.pi * 23 * u * s))


def guard_mends(rng):
    """Fire poured into its standing guard feeds it: the cracks close, downward and shut."""
    s = 0.5
    u = ramp(s)
    closing = unit(tone(glide(523, 220, u ** 0.7), s, [1, 0.6, 0.4, 0.2])) * swell(s, 0.3)
    drawn_in = unit(sweep(noise_like(rng, s), glide(3200, 400, u), 1.6)) * swell(s, 0.45)
    return closing + 0.6 * drawn_in + place(np.zeros(count(s)), 0.7 * thump(150, 75, 0.15, 0.03), 0.34)


def guard_break(rng):
    """Everything lets go at once, and then there is room."""
    s = 1.4
    blow = thump(170, 38, s, 0.2, 4) + 0.9 * unit(band(noise_like(rng, s), 300, 6500)) * decay(s, 0.045, 0.0005)
    shards = np.zeros(count(s))
    for _ in range(16):
        at = rng.uniform(0.01, 0.55) ** 1.3
        f = rng.uniform(900, 3600)
        place(shards, (1 - at) ** 2.5 * unit(struck([f, f * 1.47, f * 2.09], [1, 0.6, 0.35], [0.07, 0.05, 0.03], 0.35, 0.0006, rng)), at)
    falling = unit(tone(glide(622, 155, ramp(s) ** 0.6), s, [1, 0.5, 0.3])) * decay(s, 0.3, 0.004)
    return blow + 0.55 * unit(shards) + 0.45 * steel(rng, s, 0.84, 1.0, 0.4) + 0.4 * falling


# ── Its body and its voice ────────────────────────────────────────────────────

def revenant_stagger(rng):
    s = 0.7
    groan = growl(rng, s, glide(92, 61, ramp(s)), swell(s, 0.22), 2.0)
    return plates(rng, s, 7, 0.4, 0.85) + 0.8 * groan + 0.5 * thump(120, 50, s, 0.07)


def revenant_hurt(rng):
    s = 0.45
    pitch = vary(rng, 0.09)
    return growl(rng, s, glide(118 * pitch, 72 * pitch, ramp(s)), swell(s, 0.16), 2.6) + 0.5 * breath(rng, s, swell(s, 0.3), 0.8, 0.4)


def revenant_breath(rng):
    """In, a catch, and out."""
    s = 1.3
    first = rng.uniform(0.36, 0.42)
    u = ramp(s)
    inward = np.where(u < first, np.sin(np.pi * np.clip(u / first, 0, 1)) ** 1.5, 0) * 0.6
    v = np.clip((u - first - 0.06) / (0.94 - first), 0, 1)
    out = np.sin(np.pi * v ** 0.6) ** 1.4
    return breath(rng, s, inward, 0.85, 0.2) + breath(rng, s, out, 0.35, 0.65) + 0.35 * growl(rng, s, 52 * vary(rng, 0.06), out, 1.6)


def revenant_taunt(rng):
    """The blade let fall on the stone, and three short breaths that are almost a laugh."""
    s = 1.5
    out = 0.55 * steel(rng, s, 0.92, 0.8, 0.35) + 0.4 * thump(160, 70, s, 0.05)
    for i, at in enumerate((0.42, 0.68, 0.92)):
        length = 0.3
        shape = swell(length, 0.25) * (1 - 0.18 * i)
        place(out, 0.9 * growl(rng, length, (88 - 9 * i) * vary(rng, 0.03), shape, 2.2) + 0.6 * breath(rng, length, shape, 0.5, 0.5), at)
    return out


def revenant_changes(rng):
    """Half its life gone: the embers in it are blown on, and its voice comes up with them."""
    s = 1.9
    u = ramp(s)
    voice = growl(rng, s, glide(55, 98, np.minimum(1, u / 0.6)), swell(s, 0.5), 2.8)
    fanned = unit(sweep(noise_like(rng, s), 260 + 1900 * np.sin(np.pi * u ** 0.8) ** 2, 0.8)) * turbulence(rng, s, 6, 26, 0.6) * swell(s, 0.52)
    return voice + 0.9 * fanned + 0.4 * unit(pops(rng, s, 110, 1100, 7000, density=lambda v: np.sin(np.pi * v))) + 0.5 * thump(110, 44, s, 0.12, 3)


def revenant_death(rng):
    """The voice goes out of it, the armour comes down in pieces, the embers are the last thing."""
    s = 2.9
    long = 1.5
    out = place(np.zeros(count(s)), growl(rng, long, glide(104, 38, ramp(long)), swell(long, 0.2), 2.4)
                + 0.7 * breath(rng, long, swell(long, 0.35), 0.6, 0.7), 0)
    for at, size in ((0.0, 0.8), (0.95, 0.9), (1.32, 1.0), (1.55, 0.55)):
        place(out, size * (0.8 * thump(135, 42, 0.6, 0.09, 3.5) + plates(rng, 0.6, 5, 0.3, 0.8)), at)
    place(out, 0.5 * steel(rng, 1.2, 0.9, 0.9, 0.35), 1.6)
    embers = unit(pops(rng, s, 60, 1000, 6500, density=lambda u: np.sin(np.pi * u) ** 0.5))
    ash = unit(band(noise_like(rng, s), 250, 1500)) * swell(s, 0.55)
    return room(out + 0.3 * embers + 0.16 * ash, rng, 1.0, 0.18)


# name: (maker, loudness, loops, fade in, fade out, takes)
CUES = {
    "gather_left":       (gather_left,       -15, ONCE, 0.03, 0.006, 2),
    "gather_right":      (gather_right,      -15, ONCE, 0.03, 0.006, 2),
    "gather_overhead":   (gather_overhead,   -15, ONCE, 0.03, 0.006, 2),
    "gather_low":        (gather_low,        -15, ONCE, 0.03, 0.006, 2),
    "gather_thrust":     (gather_thrust,     -15, ONCE, 0.03, 0.006, 2),
    "gather_heavy":      (gather_heavy,      -13, ONCE, 0.03, 0.006, 1),
    "gather_thrown":     (gather_thrown,     -15, ONCE, 0.03, 0.006, 1),
    "gather_rush":       (gather_rush,       -15, ONCE, 0.002, 0.006, 1),
    "gather_held":       (gather_held,       -16, ONCE, 0.01, 0.006, 1),
    "blade_pass":        (blade_pass,        -18, ONCE, 0.004, 0.04, 3),
    "shard_pass":        (shard_pass,        -20, ONCE, 0.001, 0.06, 2),
    "revenant_step":     (revenant_step,     -27, ONCE, 0.001, 0.05, 4),
    "revenant_step_far": (revenant_step_far, -31, ONCE, 0.002, 0.12, 3),
    "revenant_cloak":    (revenant_cloak,    -31, ONCE, 0.01, 0.05, 2),
    "revenant_feint":    (revenant_feint,    -21, ONCE, 0.004, 0.04, 2),
    "revenant_breath":   (revenant_breath,   -29, ONCE, 0.03, 0.1, 3),
    "revenant_hurt":     (revenant_hurt,     -20, ONCE, 0.004, 0.06, 3),
    "revenant_stagger":  (revenant_stagger,  -19, ONCE, 0.001, 0.08, 2),
    "revenant_taunt":    (revenant_taunt,    -21, ONCE, 0.001, 0.1, 1),
    "revenant_changes":  (revenant_changes,  -17, ONCE, 0.004, 0.2, 1),
    "revenant_death":    (revenant_death,    -16, ONCE, 0.001, 0.4, 1),
    "guard_solid":       (guard_solid,       -21, ONCE, 0.0008, 0.05, 2),
    "guard_cracked":     (guard_cracked,     -20, ONCE, 0.0008, 0.05, 2),
    "guard_thin":        (guard_thin,        -19, ONCE, 0.0008, 0.05, 2),
    "guard_failing":     (guard_failing,     -18, ONCE, 0.0008, 0.05, 2),
    "guard_mends":       (guard_mends,       -21, ONCE, 0.004, 0.05, 1),
    "guard_break":       (guard_break,       -13, ONCE, 0.0005, 0.2, 1),
}
