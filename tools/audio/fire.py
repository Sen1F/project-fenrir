"""Fire in bare hands: breath and cloth first, then a roar that never holds still and coals that crack.

A light cast is a strike of the body that throws flame, so each begins with the breath going out and
the sleeve snapping straight. The fire's material is its flicker: nothing here is a note except where
it meets steel, burns white or becomes a blade.
"""
import numpy as np

from cues import LOOP, ONCE, thump
from revenant import plates, steel
from synth import (SR, band, count, decay, glide, looped_pulse, noise_like, place, pops, ramp, struck, sweep, swell,
                   tone, turbulence, unit, vary)


def flame(rng, s, centre, q=0.75, flicker=0.6):
    """Moving flame: a wide roar whose level is torn, with a hiss riding on it."""
    roar = unit(sweep(noise_like(rng, s), centre, q)) * turbulence(rng, s, 6, 32, flicker)
    hiss = unit(band(noise_like(rng, s), 3200, 8500)) * turbulence(rng, s, 12, 60, 0.95) ** 2
    return roar + 0.16 * hiss


def coals(rng, s, rate, fall=1.0):
    return unit(pops(rng, s, rate, 1100, 7500, 0.005, density=lambda u: (1 - u) ** fall))


def burst(rng, s, size=1.0):
    """Fire striking: the soft heavy push of heat, and what it throws off."""
    push = thump(210 / size, 62 / size, s, 0.05 * size, 2.5)
    splash = flame(rng, s, glide(2400 / size, 420, ramp(s) ** 0.5), 0.7) * decay(s, 0.075 * size, 0.002)
    return 0.8 * push + splash + 0.35 * coals(rng, s, 120, 1.5) * decay(s, 0.16 * size, 0.004)


def exhale(rng, s, sharp=1.0):
    """The player's own breath, close and human: shorter and higher than anything the enemy does."""
    air = noise_like(rng, s)
    mouth = unit(band(air, 520, 980)) + 0.8 * unit(band(air, 1500, 2300)) + 0.35 * unit(band(air, 3200, 6000))
    return unit(mouth) * decay(s, 0.055 / sharp, 0.012)


def sleeve(rng, s, low=900, high=5200):
    """Cloth pulled straight at the end of a punch."""
    return unit(band(noise_like(rng, s), low * vary(rng, 0.12), high)) * decay(s, 0.013 * vary(rng, 0.2), 0.0015)


def strike_out(rng, s, at, weight=1.0):
    """What every light cast begins with: the sleeve as the arm locks. The breath is a cue of its own, so that it does not tire."""
    out = place(np.zeros(count(s)), 0.75 * weight * sleeve(rng, s - at), at)
    return place(out, 0.35 * weight * thump(190 * vary(rng, 0.06), 90, s - at, 0.025), at)


# ── Light casts ───────────────────────────────────────────────────────────────

def fire_bolt(rng):
    """A punch or a palm: straight, and over at once."""
    s, lock = 0.4, 0.035
    rest = s - lock
    u = ramp(rest)
    jet = flame(rng, rest, 620 + 2100 * vary(rng, 0.1) * np.exp(-((u - 0.14) / 0.15) ** 2), 0.9, 0.45) * swell(rest, 0.12)
    push = 0.6 * thump(260 * vary(rng, 0.06), 88, rest, 0.035)
    return place(strike_out(rng, s, lock), jet + push + 0.2 * coals(rng, rest, 60), lock)


def fire_sweep(rng):
    """A backfist across the body: the cloth travels, the flame opens wide and leaves sparks behind."""
    s, lock = 0.52, 0.06
    u = ramp(s)
    arc = flame(rng, s, 360 + 1700 * vary(rng, 0.1) * np.sin(np.pi * u) ** 2, 0.8, 0.7) * swell(s, 0.36)
    travel = unit(band(noise_like(rng, s), 500, 2600)) * turbulence(rng, s, 20, 60, 0.8) * swell(s, 0.16)
    return strike_out(rng, s, lock, 0.7) + 0.35 * travel + arc + 0.3 * coals(rng, s, 90) * u


def fire_rise(rng):
    """A palm driven up."""
    s, lock = 0.52, 0.05
    u = ramp(s)
    climb = flame(rng, s, glide(260, 3400 * vary(rng, 0.08), u ** 0.8), 1.0, 0.55) * swell(s, 0.58)
    return strike_out(rng, s, lock, 0.7) + climb + 0.3 * coals(rng, s, 80, 0.3) * u


def fire_fall(rng):
    """The heel of the hand brought down, with the weight behind it."""
    s, lock = 0.52, 0.05
    u = ramp(s)
    drop = flame(rng, s, glide(3600 * vary(rng, 0.08), 240, u ** 0.7), 1.0, 0.55) * swell(s, 0.42)
    return strike_out(rng, s, lock, 0.7) + drop + 0.45 * place(np.zeros(count(s)), thump(170, 65, s - 0.2, 0.06, 3), 0.2)


def fire_breath(rng):
    """The breath behind a punch. The game puts it on every third light cast."""
    return exhale(rng, 0.26, vary(rng, 0.2))


# ── Paid casts ────────────────────────────────────────────────────────────────

POUR_STEP = 0.4     # seconds; the rules pay for a pour in steps this long


def fire_stream_start(rng):
    """Both palms, breath out."""
    s = 0.4
    u = ramp(s)
    return flame(rng, s, glide(300, 1500, u ** 0.6), 0.7, 0.5) * np.minimum(u / 0.25, 1) + 0.8 * thump(180, 70, s, 0.06) + 0.5 * exhale(rng, s, 0.5)


def fire_stream_end(rng):
    s = 0.6
    u = ramp(s)
    return flame(rng, s, glide(1500, 210, u ** 0.6), 0.7, 0.7) * (1 - u) ** 1.8 + 0.4 * coals(rng, s, 70, 1.3)


def fire_pour_step(rng):
    """One step of the pour biting. The game raises its pitch with each, so four can be counted."""
    s = 0.34
    bite = unit(tone(glide(262, 196, ramp(s)), s, [1, 0.5, 0.3])) * decay(s, 0.05, 0.002)
    return burst(rng, s, 0.95) + 0.5 * bite


def fire_pour_burst(rng):
    """The hands closed on the pour at the end of an opening: everything still in it goes at once."""
    s = 0.95
    roll = flame(rng, s, 300 + 1900 * np.exp(-ramp(s) / 0.13), 0.65, 0.6) * decay(s, 0.2, 0.004)
    return 0.6 * exhale(rng, s, 0.7) + burst(rng, s, 1.4) + roll + 0.35 * coals(rng, s, 110, 1.5)


def fire_kindle(rng):
    """Struck inward: the hands close, catch, and stay lit. A fifth says the next one will be more."""
    s, catches = 0.8, 0.24
    before = np.minimum(np.arange(count(s)) / SR / catches, 1)
    drawn = flame(rng, s, glide(2600, 500, before), 1.1, 0.4) * before ** 2 * np.exp(-np.maximum(0, np.arange(count(s)) / SR - catches) / 0.05)
    rest = s - catches
    lit = unit(tone(147, rest, [1, 0.7, 0.5, 0.3]) + 0.8 * tone(220, rest, [1, 0.5, 0.3])) * decay(rest, 0.17, 0.01) * turbulence(rng, rest, 10, 30, 0.4)
    return place(0.6 * drawn, 0.8 * burst(rng, rest, 1.0) + 0.7 * lit, catches)


def fire_great(rng):
    """Both hands, all of it."""
    s = 1.5
    u = ramp(s)
    roll = flame(rng, s, 220 + 1500 * np.exp(-u / 0.16), 0.6, 0.65) * decay(s, 0.34, 0.006)
    after = coals(rng, s, 110, 1.6)
    return 0.5 * exhale(rng, s, 0.5) + burst(rng, s, 1.7) + 1.1 * roll + 0.4 * after + 0.9 * thump(105, 34, s, 0.26, 4)


# ── The guard ─────────────────────────────────────────────────────────────────

def fire_ward_up(rng):
    """A curtain drawn: comes up from below and settles."""
    s = 0.42
    u = ramp(s)
    return flame(rng, s, glide(200, 950 * vary(rng, 0.08), u ** 0.5), 0.8, 0.4) * swell(s, 0.3) + 0.4 * thump(120, 75, s, 0.07)


def fire_ward_struck(rng):
    s = 0.5
    return burst(rng, s, 1.25) + 0.45 * steel(rng, s, 0.8 * vary(rng, 0.03), 0.6, 0.07)


def fire_ward_perfect(rng):
    """Raised at the last moment: the fire snaps shut on the blade and rings like hot iron."""
    s = 0.85
    iron = unit(struck([587, 880, 1467, 2349, 3520], [1, 0.8, 0.5, 0.35, 0.2], [0.24, 0.2, 0.13, 0.08, 0.05], s, 0.002, rng))
    lit = iron * turbulence(rng, s, 14, 40, 0.5)
    return lit + 0.7 * burst(rng, s, 0.8) * decay(s, 0.09, 0.0008)


def fire_deflect(rng):
    """The forearm splits the blow with a burst: the greatsword's own ring, with fire up its length."""
    s = 0.8
    u = ramp(s)
    ring = steel(rng, s, 1.5 * vary(rng, 0.02), 1.35, 0.26, 0.0006)
    up = flame(rng, s, glide(700, 4200, np.minimum(1, u * 2.2)), 1.0, 0.5) * decay(s, 0.12, 0.004)
    return ring + 0.35 * sleeve(rng, s) + 0.7 * up + 0.5 * thump(420, 140, s, 0.03) + 0.2 * coals(rng, s, 80, 1.4)


# ── The conjured greatsword ───────────────────────────────────────────────────

def ember_note(s, start=98.0, end=98.0):
    """The blade's hum: low, slightly sour, alive."""
    u = ramp(s)
    return unit(tone(glide(start, end, u), s, [1, 0.8, 0.6, 0.45, 0.3, 0.2]) + 0.7 * tone(glide(start * 1.006, end * 1.006, u), s, [1, 0.7, 0.5, 0.3]))


def fire_conjure(rng):
    """Sparks run together, the edge draws itself, and the weight arrives in the hand."""
    s, lands = 0.95, 0.6
    before = np.minimum(np.arange(count(s)) / SR / lands, 1)
    after = np.exp(-np.maximum(0, np.arange(count(s)) / SR - lands) / 0.13)
    shape = before ** 2 * after
    run = unit(pops(rng, s, 260, 900, 7000, 0.004, density=lambda u: min(1, u / 0.6) ** 1.5)) * after
    draw = flame(rng, s, glide(320, 2600, before), 1.2, 0.4) * shape
    out = 0.5 * run + draw + 0.6 * ember_note(s, 62, 98) * shape
    return place(out, 0.8 * thump(150, 60, s - lands, 0.08, 3) + 0.4 * steel(rng, s - lands, 0.7, 0.5, 0.16), lands)


def fire_cut(rng):
    s, meets = 0.36, 0.07
    u = ramp(s)
    swing = flame(rng, s, 520 + 1900 * vary(rng, 0.1) * np.exp(-((u - 0.2) / 0.16) ** 2), 1.1, 0.35) * swell(s, 0.2)
    hum = ember_note(s, 156 * vary(rng, 0.04), 87) * swell(s, 0.2)
    return place(swing + 0.6 * hum, 0.8 * burst(rng, s - meets, 0.9), meets)


def fire_weapon_thin(rng):
    """The blade is nearly spent: its hum catches and drops, and sparks come away. Shatter it now."""
    s = 0.7
    t = np.arange(count(s)) / SR
    catches = 0.35 + 0.65 * (np.cos(2 * np.pi * 7 * t) > -0.2)
    note = ember_note(s, 196, 147) * band(catches, high=90, order=1)
    return note * decay(s, 0.28, 0.006) + 0.5 * coals(rng, s, 130, 1.0) + 0.35 * unit(tone(glide(784, 587, ramp(s)), s)) * decay(s, 0.16, 0.005)


def fire_shatter(rng):
    """Broken on the enemy, on purpose: the blade goes everywhere."""
    s = 1.4
    shards = np.zeros(count(s))
    for _ in range(14):
        at = 0.6 * rng.random() ** 1.8
        f = rng.uniform(700, 2900)
        place(shards, (1 - at) ** 2 * unit(struck([f, f * 1.52, f * 2.2], [1, 0.6, 0.3], [0.06, 0.04, 0.025], 0.3, 0.0008, rng)), at)
    crack = unit(band(noise_like(rng, s), 700, 7000)) * decay(s, 0.018, 0.0004)
    return 0.9 * crack + burst(rng, s, 1.6) + 0.5 * unit(shards) + 0.5 * ember_note(s, 147, 37) * decay(s, 0.22, 0.002) \
        + 0.5 * coals(rng, s, 160, 1.6) + 0.7 * thump(120, 36, s, 0.18, 4)


def fire_dissipate(rng):
    """Not broken, only used up: it goes out in the hand like breath off glass."""
    s = 0.95
    u = ramp(s)
    ash = unit(band(noise_like(rng, s), 500, 3000)) * swell(s, 0.3) * (1 - u)
    return 0.6 * band(ember_note(s, 131, 73), low=90) * (1 - u) ** 2.5 + 0.7 * ash + 0.4 * coals(rng, s, 90, 0.8)


def fire_let_go(rng):
    """The hand opens while there is still blade left: the hum drops out, short and dry."""
    s = 0.42
    u = ramp(s)
    return 0.7 * band(ember_note(s, 131, 55), low=90) * (1 - u) ** 2 + 0.6 * coals(rng, s, 150, 0.8) + 0.4 * sleeve(rng, s, 600, 3000)


def fire_fizzle(rng):
    """A match in the wind."""
    s = 0.36
    u = ramp(s)
    puff = unit(sweep(noise_like(rng, s), glide(2100, 330, u ** 0.6), 1.4)) * swell(s, 0.1) * turbulence(rng, s, 18, 50, 0.9)
    return puff + 0.35 * coals(rng, s, 22, 0.6)


# ── Landing ───────────────────────────────────────────────────────────────────

def fire_hit_armour(rng):
    """It gets in: heat, a dull plate, a lick of flame that stays."""
    s = 0.45
    stays = flame(rng, s, np.full(count(s), 480.0), 0.8, 0.9) * decay(s, 0.16, 0.03)
    return burst(rng, s, 1.1) + 0.5 * plates(rng, s, 2, 0.05, 0.8 * vary(rng, 0.08)) + 0.4 * stays


def fire_hit_heavy(rng):
    """A great cast or a finisher biting: the plate itself gives."""
    s = 1.0
    ringing = 0.35 * steel(rng, s, 0.62, 0.6, 0.22)
    return burst(rng, s, 1.8) + 0.9 * thump(125, 40, s, 0.14, 4) + 0.7 * plates(rng, s, 5, 0.3, 0.75) + ringing


def fire_hit_guard(rng):
    """It does not: the splash goes sideways off the steel, thin and quickly over."""
    s = 0.36
    splash = unit(band(flame(rng, s, glide(3800, 1500, ramp(s) ** 0.5) * vary(rng, 0.15), 0.9 * vary(rng, 0.3)), 900)) * decay(s, 0.045 * vary(rng, 0.25), 0.001)
    return splash + 0.6 * steel(rng, s, 1.15 * vary(rng, 0.03), 0.9, 0.05)


# ── Held: loops, built on a circle ────────────────────────────────────────────

def calmest_first(x):
    """A loop may start anywhere on its circle; it starts where least is happening."""
    size = count(0.004)
    around = np.concatenate([x[-size:], x, x[:size]])
    total = np.concatenate([[0.0], np.cumsum(np.abs(np.diff(around)))])
    return np.roll(x, -int(np.argmin(total[2 * size:2 * size + len(x)] - total[:len(x)])))


def looped_flame(rng, s, low, high, flicker, crackle, hiss=0.12):
    body = unit(band(noise_like(rng, s), low, high, wrap=True)) * turbulence(rng, s, 5, 26, flicker, wrap=True)
    air = unit(band(noise_like(rng, s), 3000, 8000, wrap=True)) * turbulence(rng, s, 9, 40, 0.9, wrap=True) ** 2
    return body + hiss * air + crackle * unit(pops(rng, s, 14, 1300, 7000, 0.004, wrap=True))


def fire_rest_cold(rng):
    """Heat, cold: coals under ash. Hardly there, and a tick now and then."""
    s = 2.5
    bed = unit(band(noise_like(rng, s), 110, 320, wrap=True)) * turbulence(rng, s, 1, 6, 0.8, wrap=True)
    return calmest_first(0.6 * bed + unit(pops(rng, s, 5, 700, 3200, 0.006, wrap=True)))


def fire_rest_flame(rng):
    """Heat, flame: small flames lapping in open hands."""
    return calmest_first(looped_flame(rng, 2.5, 150, 700, 0.75, 0.6))


def fire_rest_white(rng):
    """Heat, white: no lapping any more, a tight steady jet with a thin high note in it."""
    s = 2.5
    jet = unit(band(noise_like(rng, s), 650, 1500, wrap=True)) * turbulence(rng, s, 14, 45, 0.25, wrap=True)
    thin = unit(tone(880, s) + 0.8 * tone(880 + 2 / 2.5, s)) * looped_pulse(s, 20, 0.35)
    return jet + 0.4 * unit(band(noise_like(rng, s), 2800, 6500, wrap=True)) + 0.45 * thin


def fire_stream(rng):
    """Six steps of the pour, each surging and easing, so its price is felt as it is paid."""
    s = 6 * POUR_STEP
    phase = (np.arange(count(s)) / SR % POUR_STEP) / POUR_STEP
    surge = 0.62 + 0.38 * np.sin(np.pi * phase ** 0.6) ** 1.5
    # Kept below the enemy's steel, which has to be heard over it.
    pour = looped_flame(rng, s, 200, 1150, 0.35, 0.3, 0.12)
    return (pour + 0.5 * unit(band(noise_like(rng, s), 70, 230, wrap=True)) * turbulence(rng, s, 8, 24, 0.5, wrap=True)) * surge


def fire_gather(rng):
    """Fire drawn inward. The player's charge raises its level and pitch, so the sound says how full it is."""
    s = 2.0
    drawn = looped_flame(rng, s, 260, 1300, 0.3, 0.35) * looped_pulse(s, 9, 0.45)
    return drawn + 0.5 * unit(tone(110, s, [1, 0.7, 0.5, 0.35]) + tone(110.5, s, [1, 0.6, 0.4])) * looped_pulse(s, 9, 0.3)


def fire_weapon_rest(rng):
    """The blade held still: its hum, and heat running along the edge. Quiet, it may be there all fight."""
    s = 2.5
    t = np.arange(count(s)) / SR
    hum = unit(tone(98, s, [1, 0.8, 0.6, 0.4, 0.25]) + 0.7 * tone(98 + 1 / s, s, [1, 0.7, 0.5, 0.3]))
    return hum * (0.85 + 0.15 * np.cos(2 * np.pi * 2 * t / s)) + 0.45 * looped_flame(rng, s, 900, 2400, 0.8, 0.5)


# ── Heat ──────────────────────────────────────────────────────────────────────

def fire_heat_up(rng):
    """Cold to flame: it catches."""
    s = 0.45
    u = ramp(s)
    return flame(rng, s, glide(240, 1500, u ** 0.7), 0.9, 0.5) * swell(s, 0.4) + 0.6 * unit(tone(glide(147, 294, u), s, [1, 0.5, 0.3])) * swell(s, 0.45)


def fire_heat_white(rng):
    """Flame to white: the roar closes up into a jet, and a note an octave higher stands on it."""
    s = 0.65
    u = ramp(s)
    closing = unit(sweep(noise_like(rng, s), glide(500, 3000, u ** 0.8), 1.0 + 0 * u)) * swell(s, 0.45)
    note = unit(tone(glide(294, 880, np.minimum(1, u / 0.45) ** 1.5), s, [1, 0.35, 0.2])) * swell(s, 0.55)
    return closing + 0.7 * note + 0.6 * thump(200, 70, s, 0.05)


def fire_heat_down(rng):
    """One state colder."""
    s = 0.5
    u = ramp(s)
    return flame(rng, s, glide(1100, 200, u ** 0.7), 0.9, 0.8) * (1 - u) ** 1.5 + 0.45 * unit(tone(glide(247, 147, u), s, [1, 0.4, 0.2])) * (1 - u) ** 2


def fire_white_ending(rng):
    """White is about to flare out: the thin note stutters faster and faster. One second."""
    s = 1.0
    u = ramp(s)
    stutter = band(np.where(np.cos(2 * np.pi * np.cumsum(5 + 13 * u) / SR) > -0.15, 1.0, 0.12), high=120, order=1)
    note = unit(tone(glide(880, 988, u), s, [1, 0.4, 0.2]))
    hiss = unit(band(noise_like(rng, s), 2400, 7000))
    return (note + 0.4 * hiss) * stutter * (0.5 + 0.5 * u)


def fire_white_out(rng):
    """It flares and is gone: a bright gasp, then only smoke."""
    s = 0.8
    u = ramp(s)
    flare = flame(rng, s, glide(4200, 260, u ** 0.45), 0.9, 0.5) * decay(s, 0.11, 0.004)
    smoke = unit(band(noise_like(rng, s), 300, 1300)) * swell(s, 0.35) * (1 - u)
    return flare + 0.35 * smoke + 0.5 * unit(tone(glide(880, 147, u ** 0.5), s, [1, 0.3])) * decay(s, 0.12, 0.003)


# ── Drawing energy in ─────────────────────────────────────────────────────────

def fire_draw(rng):
    """One long breath, in and out, with embers flying to the hands. Two seconds: four steps of the rules."""
    s = 2.0
    v = np.arange(count(s)) / count(s)
    inward = np.where(v < 0.5, np.sin(np.pi * v / 0.5) ** 2, 0)
    out = np.where(v >= 0.5, np.sin(np.pi * (v - 0.5) / 0.5) ** 2, 0)
    air = noise_like(rng, s)
    nose = unit(band(air, 1500, 3200, wrap=True)) + 0.5 * unit(band(air, 600, 900, wrap=True))
    mouth = unit(band(air, 420, 800, wrap=True)) + 0.5 * unit(band(air, 1200, 1900, wrap=True))
    drawn = looped_flame(rng, s, 180, 760, 0.45, 0.8, 0.08)
    note = unit(tone(110, s, [1, 0.6, 0.4, 0.25]) + tone(165, s, [0.7, 0.4, 0.2]) + 0.8 * tone(110.5, s, [1, 0.5, 0.3]))
    return 0.5 * nose * inward + 0.42 * mouth * out + (0.5 + 0.5 * inward) * drawn + 0.55 * note * (0.55 + 0.45 * inward)


CUES = {
    # the hands at rest, by heat, and the heat changing
    "fire_rest_cold":    (fire_rest_cold,    -44, LOOP, 0, 0, 1),
    "fire_rest_flame":   (fire_rest_flame,   -38, LOOP, 0, 0, 1),
    "fire_rest_white":   (fire_rest_white,   -34, LOOP, 0, 0, 1),
    "fire_heat_up":      (fire_heat_up,      -25, ONCE, 0.004, 0.06, 1),
    "fire_heat_white":   (fire_heat_white,   -21, ONCE, 0.004, 0.08, 1),
    "fire_heat_down":    (fire_heat_down,    -28, ONCE, 0.006, 0.06, 1),
    "fire_white_ending": (fire_white_ending, -21, ONCE, 0.004, 0.03, 1),
    "fire_white_out":    (fire_white_out,    -19, ONCE, 0.002, 0.1, 1),
    # light casts
    "fire_bolt":         (fire_bolt,         -21, ONCE, 0.001, 0.05, 4),
    "fire_sweep":        (fire_sweep,        -21, ONCE, 0.002, 0.06, 4),
    "fire_rise":         (fire_rise,         -21, ONCE, 0.002, 0.06, 2),
    "fire_fall":         (fire_fall,         -21, ONCE, 0.002, 0.06, 2),
    "fire_breath":       (fire_breath,       -27, ONCE, 0.001, 0.05, 3),
    # paid casts
    "fire_stream_start": (fire_stream_start, -21, ONCE, 0.002, 0.12, 1),
    "fire_stream":       (fire_stream,       -27, LOOP, 0, 0, 1),
    "fire_stream_end":   (fire_stream_end,   -25, ONCE, 0.01, 0.1, 1),
    "fire_pour_step":    (fire_pour_step,    -19, ONCE, 0.001, 0.05, 2),
    "fire_pour_burst":   (fire_pour_burst,   -15, ONCE, 0.001, 0.12, 1),
    "fire_gather":       (fire_gather,       -27, LOOP, 0, 0, 1),
    "fire_great":        (fire_great,        -14, ONCE, 0.001, 0.2, 1),
    "fire_kindle":       (fire_kindle,       -19, ONCE, 0.004, 0.1, 1),
    # the guard
    "fire_ward_up":      (fire_ward_up,      -25, ONCE, 0.004, 0.06, 2),
    "fire_ward_struck":  (fire_ward_struck,  -18, ONCE, 0.0008, 0.07, 2),
    "fire_ward_perfect": (fire_ward_perfect, -15, ONCE, 0.0008, 0.12, 1),
    "fire_deflect":      (fire_deflect,      -14, ONCE, 0.0006, 0.1, 2),
    # the conjured greatsword
    "fire_conjure":      (fire_conjure,      -19, ONCE, 0.01, 0.08, 1),
    "fire_weapon_rest":  (fire_weapon_rest,  -38, LOOP, 0, 0, 1),
    "fire_cut":          (fire_cut,          -18, ONCE, 0.002, 0.05, 3),
    "fire_weapon_thin":  (fire_weapon_thin,  -21, ONCE, 0.002, 0.08, 1),
    "fire_shatter":      (fire_shatter,      -13, ONCE, 0.0005, 0.2, 1),
    "fire_dissipate":    (fire_dissipate,    -22, ONCE, 0.004, 0.15, 1),
    "fire_let_go":       (fire_let_go,       -25, ONCE, 0.004, 0.08, 1),
    # drawing, and the empty hand
    "fire_draw":         (fire_draw,         -29, LOOP, 0, 0, 1),
    "fire_fizzle":       (fire_fizzle,       -22, ONCE, 0.003, 0.05, 1),
    # landing
    "fire_hit_armour":   (fire_hit_armour,   -18, ONCE, 0.0008, 0.06, 3),
    "fire_hit_heavy":    (fire_hit_heavy,    -14, ONCE, 0.0008, 0.15, 1),
    "fire_hit_guard":    (fire_hit_guard,    -21, ONCE, 0.0008, 0.05, 3),
}
