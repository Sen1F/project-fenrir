"""Every sound in the game, one function each. CUES at the end gives its place in the mix.

A name here is the C# SoundCue in snake case, and the file it is loaded from.
"""
import numpy as np

from synth import (SR, band, count, decay, drive, glide, noise_like, place, pops, ramp, room, struck, sweep,
                   tone, unit)


# ── Shared shapes ─────────────────────────────────────────────────────────────

def thump(start, end, seconds, tau, amount=2.5):
    return drive(tone(glide(start, end, np.sqrt(ramp(seconds))), seconds) * decay(seconds, tau), amount)


def whoosh(rng, seconds, start, end, q=1.6):
    """A wind-up: rises, swells and flutters faster as the blow nears. Peaks at its last sample."""
    u = ramp(seconds)
    air = unit(sweep(noise_like(rng, seconds), glide(start, end, u ** 1.7), q))
    flutter = 1 - 0.4 * (0.5 + 0.5 * np.cos(2 * np.pi * np.cumsum(4 + 22 * u ** 2) / SR))
    return air * (0.10 + 0.90 * u ** 2.2) * flutter


def bell(freq, seconds, tau, bright=0.35):
    return struck([freq, freq * 2.0, freq * 2.99, freq * 4.16], [1, bright, bright * 0.5, bright * 0.25],
                  [tau, tau * 0.6, tau * 0.35, tau * 0.2], seconds, 0.004)


# ── Wind-ups: the clip ends at the moment of impact ───────────────────────────

def windup_side(rng):
    return whoosh(rng, 1.6, 420, 2400)


def windup_overhead(rng):
    return whoosh(rng, 1.6, 950, 5200, q=2.2)


def windup_projectile(rng):
    s = 1.6
    hiss = band(noise_like(rng, s), 5000, 11000) * (0.25 + 0.75 * ramp(s))
    return whoosh(rng, s, 600, 2900) + 0.45 * unit(hiss) + 0.5 * unit(pops(rng, s, 45, 2500, 9000)) * ramp(s)


def windup_unblockable(rng):
    """Low and grinding where the others are air. The overtones carry it on a phone speaker."""
    s = 2.5
    u = ramp(s)
    voice = tone(glide(46, 74, u), s, [1, 0.8, 0.7, 0.55, 0.45, 0.35, 0.25]) \
        + tone(glide(46.9, 76, u), s, [1, 0.8, 0.7, 0.55, 0.45])
    grind = unit(band(noise_like(rng, s), 60, 420))
    throb = 1 - 0.45 * (0.5 + 0.5 * np.cos(2 * np.pi * np.cumsum(6 + 8 * u) / SR))
    return band(drive(unit(voice) + 0.7 * grind, 2.2) * throb * (0.22 + 0.78 * u ** 1.6), high=900)


def windup_held(rng):
    """The whoosh caught on one note for the length of a delayed strike, then let go."""
    s = 0.35
    u = ramp(s)
    air = unit(sweep(noise_like(rng, s), np.full(count(s), 2400.0), 9))
    note = tone(1200, s, [1, 0.3])
    return (0.6 * air + 0.5 * note) * (0.75 + 0.5 * np.clip((u - 0.85) / 0.15, 0, 1))


# ── The player's answers ──────────────────────────────────────────────────────

def parry(rng):
    s = 1.0
    ring = struck([1870, 2793, 4127, 5236, 6891, 8423], [1, 0.8, 0.6, 0.45, 0.3, 0.2],
                  [0.30, 0.24, 0.17, 0.12, 0.08, 0.06], s, 0.0005, rng)
    click = band(noise_like(rng, s), 2500) * decay(s, 0.004, 0.0003)
    return unit(ring) + 1.2 * unit(click) + 0.5 * thump(900, 500, s, 0.012)


def perfect_block(rng):
    s = 1.0
    ring = struck([740, 1112, 1846, 2590], [1, 0.7, 0.35, 0.2], [0.34, 0.28, 0.18, 0.1], s, 0.006, rng)
    return unit(ring) + 0.25 * thump(300, 160, s, 0.05)


def block(rng):
    s = 0.3
    return thump(230, 95, s, 0.06) + 0.7 * unit(band(noise_like(rng, s), 120, 620)) * decay(s, 0.045)


def reflect(rng):
    s = 0.6
    ring = struck([1240, 1865, 2710], [1, 0.7, 0.4], [0.13, 0.11, 0.08], s, 0.001, rng)
    turned = np.zeros(count(s))
    place(turned, unit(ring)[:count(0.16)][::-1], 0)
    return turned + place(np.zeros(count(s)), unit(ring), 0.16)


def dodge(rng):
    s = 0.3
    u = ramp(s)
    return sweep(noise_like(rng, s), 700 + 1700 * np.sin(np.pi * u), 1.2) * np.sin(np.pi * u ** 0.6) ** 2


def strike_miss(rng):
    s = 0.34
    u = ramp(s)
    return sweep(noise_like(rng, s), glide(5200, 1300, u), 2.0) * np.sin(np.pi * u ** 0.5) ** 2


def hit_taken(rng):
    s = 1.0
    blow = thump(170, 58, s, 0.12, 4) + 0.8 * unit(band(noise_like(rng, s), 100, 1100)) * decay(s, 0.06)
    ears = struck([2950, 2963], [1, 1], [0.28, 0.28], s, 0.06)
    return unit(blow) + 0.10 * unit(ears)


# ── The player's attacks ──────────────────────────────────────────────────────

def cut(rng, seconds, start, end, swish, weight):
    """A blade's swish running into the hit it ends in."""
    out = np.zeros(count(seconds))
    u = ramp(swish)
    place(out, unit(sweep(noise_like(rng, swish), glide(start, end, u), 1.8)) * u ** 1.5, 0)
    rest = seconds - swish
    hit = unit(band(noise_like(rng, rest), 700, 6500)) * decay(rest, 0.028, 0.0008) + weight * thump(260, 110, rest, 0.045)
    return place(out, hit, swish)


def jab(rng):
    return cut(rng, 0.17, 2600, 5200, 0.018, 0.45)


def slash(rng):
    return cut(rng, 0.30, 1300, 5600, 0.055, 0.8)


def counter(rng):
    ring = struck([2210, 3320, 4710], [1, 0.6, 0.4], [0.10, 0.07, 0.05], 0.45, 0.001, rng)
    return cut(rng, 0.45, 1500, 7000, 0.05, 1.0) + 0.35 * place(np.zeros(count(0.45)), unit(ring), 0.05)


def heavy(rng):
    s = 0.7
    out = 1.2 * thump(150, 48, s, 0.14, 4)
    for at, level in ((0, 1.0), (0.028, 0.7), (0.061, 0.5), (0.10, 0.3)):    # the crunch: several breaks, not one
        place(out, level * unit(band(noise_like(rng, 0.12), 250, 3200)) * decay(0.12, 0.022, 0.0008), at)
    return out


def rend(rng):
    s = 0.75
    u = ramp(s)
    teeth = 0.5 + 0.5 * np.sign(np.sin(2 * np.pi * np.cumsum(glide(150, 45, u)) / SR))
    tear = unit(sweep(noise_like(rng, s), glide(5200, 1500, u), 1.3)) * band(teeth, high=1200) * decay(s, 0.13, 0.004)
    over = struck([3110, 4670, 6240], [1, 0.6, 0.35], [0.24, 0.17, 0.1], s, 0.003, rng)
    return unit(tear) + 0.35 * unit(over) + 0.6 * thump(190, 70, s, 0.09)


def cleave(rng):
    s = 1.0
    u = ramp(0.5)
    out = np.zeros(count(s))
    place(out, unit(sweep(noise_like(rng, 0.5), glide(5000, 330, u), 1.7)) * np.sin(np.pi * u ** 0.7) ** 1.5, 0)
    return place(out, 0.45 * tone(196, 0.8, [1, 0.5, 0.3]) * decay(0.8, 0.28, 0.08), 0.2)


def feint(rng):
    out = np.zeros(count(0.45))
    for i, f in enumerate((2093, 2637, 3136, 4186)):
        place(out, struck([f, f * 2.01], [1, 0.3], [0.09, 0.04], 0.3, 0.003), i * 0.032)
    return out


def read(rng):
    s = 0.26
    u = ramp(s)
    scrape = unit(sweep(noise_like(rng, s), glide(900, 520, u), 2.5)) * (0.6 + 0.4 * np.sin(2 * np.pi * 47 * u * s))
    return scrape * np.sin(np.pi * u ** 0.6)


def deflect(rng):
    s = 0.28
    stone = struck([412, 655, 987, 1493], [1, 0.8, 0.6, 0.35], [0.045, 0.036, 0.028, 0.018], s, 0.0008, rng)
    return unit(stone) + 0.6 * unit(band(noise_like(rng, s), 500, 2200)) * decay(s, 0.014, 0.0005)


def charge_rise(rng):
    s = 0.5
    u = ramp(s)
    return tone(glide(98, 196, u), s, [1, 0.6, 0.45, 0.25]) * (0.15 + 0.85 * u ** 1.5)


def charge_ready(rng):
    """One second of a held note; every frequency is whole, so the loop closes on itself."""
    s = 1.0
    t = np.arange(count(s)) / SR
    return tone(196, s, [1, 0.6, 0.45, 0.25]) * (0.88 + 0.12 * np.cos(2 * np.pi * 6 * t))


# ── Openings and the enemy ────────────────────────────────────────────────────

def opening(rng):
    s = 0.34
    u = ramp(s)
    return tone(glide(494, 740, np.minimum(1, u * 2.2)), s, [1, 0.3, 0.12]) * decay(s, 0.12, 0.02)


def opening_ending(rng):
    s = 0.32
    return tone(glide(622, 415, ramp(s)), s, [1, 0.15]) * decay(s, 0.13, 0.03)


def enemy_stagger(rng):
    s = 0.6
    out = np.zeros(count(s))
    for at, level, pitch in ((0, 1, 1), (0.085, 0.6, 0.86), (0.21, 0.4, 0.72)):
        stone = struck([530 * pitch, 842 * pitch, 1310 * pitch], [1, 0.7, 0.5], [0.05, 0.04, 0.03], 0.3, 0.0008, rng)
        crack = unit(band(noise_like(rng, 0.3), 700, 5000)) * decay(0.3, 0.012, 0.0004)
        place(out, level * (unit(stone) + crack), at)
    return out


def enemy_death(rng):
    s = 1.8
    crack = unit(band(noise_like(rng, s), 300, 5000)) * decay(s, 0.05, 0.0006) + thump(140, 45, s, 0.18, 3)
    dying = pops(rng, s, 70, density=lambda u: (1 - u) ** 2)
    ash = unit(band(noise_like(rng, s), 300, 1500)) * decay(s, 0.45, 0.05)
    return crack + 0.7 * unit(dying) + 0.18 * ash


def armour_break(rng):
    s = 1.0
    out = 0.8 * thump(160, 60, s, 0.1, 3)
    for i in range(9):
        at = 0 if i == 0 else rng.uniform(0.02, 0.45)
        f = rng.uniform(380, 1700)
        chip = struck([f, f * 1.59, f * 2.33], [1, 0.7, 0.4], [0.05, 0.035, 0.02], 0.3, 0.0006, rng)
        burst = unit(band(noise_like(rng, 0.3), 900, 6000)) * decay(0.3, 0.01, 0.0004)
        place(out, (1 - at) ** 2 * (unit(chip) + 0.7 * burst), at)
    return out


def phase_change(rng):
    s = 1.9
    u = ramp(s)
    swell = np.minimum(u / 0.12, 1) * (1 - u) ** 1.3
    growl = drive(tone(glide(92, 58, u), s, [1, 0.8, 0.7, 0.5, 0.4, 0.3]) * (0.6 + 0.4 * np.sin(2 * np.pi * 27 * u * s)), 1.6)
    flare = unit(sweep(noise_like(rng, s), 350 + 1500 * np.sin(np.pi * u ** 0.4), 0.8))
    return (0.8 * unit(growl) + 0.8 * flare) * swell


def player_death(rng):
    """The blow, then only a low ringing that thins out to nothing."""
    s = 2.8
    blow = thump(120, 40, s, 0.14, 4) + 0.5 * unit(band(noise_like(rng, s), 80, 700)) * decay(s, 0.05)
    ring = tone(311, s, [1, 0.25]) + tone(313.2, s) + 0.4 * tone(466, s)
    return unit(blow) + 0.4 * unit(ring) * decay(s, 0.75, 0.08)


# ── Spells ────────────────────────────────────────────────────────────────────

def fire(rng, s, low):
    u = ramp(s)
    turbulence = 0.65 + 0.35 * unit(band(noise_like(rng, s), 3, 14))
    roar = unit(sweep(noise_like(rng, s), low * (280 + 1500 * np.sin(np.pi * u ** 0.45)), 0.7))
    body = roar * turbulence * np.minimum(u / 0.08, 1) * (1 - u) ** 1.4
    return body + 0.4 * unit(pops(rng, s, 60, density=lambda v: 1 - v))


def water(rng, s, low):
    u = ramp(s)
    rush = unit(sweep(noise_like(rng, s), low * (320 + 1500 * np.sin(np.pi * u ** 0.8) ** 2), 1.1))
    out = rush * np.sin(np.pi * u ** 0.55) ** 1.3
    for _ in range(int(16 * s)):
        f, length = low * rng.uniform(420, 1300), rng.uniform(0.03, 0.08)
        bubble = tone(glide(f, f * 1.7, ramp(length)), length) * np.sin(np.pi * ramp(length))
        place(out, 0.22 * rng.random() * bubble, rng.uniform(0.05, 0.75) * s)
    return out


def earth(rng, s, low):
    u = ramp(s)
    crack = unit(band(noise_like(rng, s), 200 * low, 4200 * low)) * decay(s, 0.03, 0.0005) + thump(170 * low, 50, s, 0.12, 3)
    grit = unit(pops(rng, s, 230, 180 * low, 1700 * low, 0.012, density=lambda v: (1 - v) ** 1.2))
    grind = unit(band(noise_like(rng, s), 90 * low, 520 * low)) * (0.6 + 0.4 * np.sin(2 * np.pi * 21 * u * s)) * (1 - u) ** 1.5
    return crack + 0.9 * grit + 0.6 * grind


def air(rng, s, low):
    u = ramp(s)
    shape = np.sin(np.pi * u ** 0.42) ** 2
    gust = unit(sweep(noise_like(rng, s), low * (900 + 3600 * shape), 1.5))
    whistle = unit(sweep(noise_like(rng, s), low * (1500 + 1700 * shape), 18))
    return (gust + 0.35 * whistle) * shape


def spell(element, seconds):
    return lambda rng: element(rng, seconds, 1.0)


def ultimate(element, seconds):
    """The same element, lower and longer, opening on a deep blow."""
    return lambda rng: unit(element(rng, seconds, 0.6)) + 0.9 * thump(105, 36, seconds, 0.28, 4)


def spell_denied(rng):
    return struck([310, 523], [1, 0.6], [0.014, 0.01], 0.09, 0.0008) + 0.2 * unit(band(noise_like(rng, 0.09), 400, 1800)) * decay(0.09, 0.006)


def ultimate_ready(rng):
    return bell(294, 1.5, 0.42) + 0.6 * bell(441, 1.5, 0.36)


# ── Between fights ────────────────────────────────────────────────────────────

def notes(rng, freqs, gap, seconds, tau):
    out = np.zeros(count(seconds))
    for i, f in enumerate(freqs):
        place(out, bell(f, seconds, tau), i * gap)
    return out


def level_up(rng):
    return room(notes(rng, (440, 587.3, 880), 0.14, 1.7, 0.3), rng, 0.9, 0.2)


def ui_tap(rng):
    return struck([640, 1010], [1, 0.4], [0.012, 0.008], 0.07, 0.001)


def ui_confirm(rng):
    return bell(220, 0.5, 0.11, 0.5) + 0.5 * bell(330, 0.5, 0.09, 0.4)


def chord(freqs, seconds, shape):
    """Slightly detuned pairs, so a held chord moves instead of standing still."""
    out = sum(tone(f, seconds, [1, 0.35, 0.18]) + tone(f * 1.003, seconds, [1, 0.3]) for f in freqs)
    return unit(out) * shape


def waystone(rng):
    s = 4.6
    u = ramp(s)
    warm = chord((146.8, 220, 293.7, 370), s, np.sin(np.pi * u ** 0.75) ** 1.5)
    embers = unit(pops(rng, s, 14, 1500, 6000)) * np.sin(np.pi * u)
    return room(warm + 0.12 * embers, rng, 1.6, 0.3)


def awakening(rng):
    """3.2 s of swell under the growing light, then the name."""
    s, rise = 7.0, 3.2
    u = np.minimum(np.arange(count(s)) / count(rise), 1)
    after = np.maximum(0, np.arange(count(s)) / SR - rise)
    shape = u ** 2.2 * np.exp(-after / 1.1)
    breath = unit(sweep(noise_like(rng, s), glide(200, 1500, u), 1.2)) * shape
    out = 0.55 * breath + 0.7 * chord((110, 164.8, 220), s, shape)
    for f, level in ((220, 1), (329.6, 0.7), (440, 0.6), (659.3, 0.35)):
        place(out, 0.6 * level * bell(f, s - rise, 1.0), rise)
    return room(out, rng, 2.2, 0.3)


def shrine_resist(rng):
    s = 3.1
    u = ramp(s)
    tremble = 1 - 0.5 * u * (0.5 + 0.5 * np.sin(2 * np.pi * np.cumsum(5 + 10 * u) / SR))
    strain = drive(chord((82.4, 123.5, 130.8), s, 1.0) * 1.5, 1.8)
    pressure = unit(sweep(noise_like(rng, s), glide(180, 1700, u), 1.4))
    return (0.7 * strain + 0.7 * pressure) * tremble * (0.08 + 0.92 * u ** 2)


def shrine_break(rng):
    s = 6.0
    blow = thump(130, 38, s, 0.35, 4) + 0.8 * unit(band(noise_like(rng, s), 150, 5000)) * decay(s, 0.22, 0.001)
    light = sum(level * bell(f, s, tau) for f, level, tau in
                ((220, 1, 1.5), (330, 0.8, 1.3), (554.4, 0.6, 1.1), (880, 0.35, 0.8)))
    return room(blow + 0.55 * unit(light), rng, 2.4, 0.35)


def shrine_silent(rng):
    s = 3.0
    u = ramp(s)
    hollow = tone(glide(131, 116.5, u), s, [1, 0, 0.35, 0, 0.15]) * np.sin(np.pi * u ** 0.6) ** 1.5
    draught = unit(sweep(noise_like(rng, s), np.full(count(s), 480.0), 3)) * np.sin(np.pi * u) ** 2
    return room(unit(hollow) + 0.25 * draught, rng, 1.6, 0.35)


def shrine_answered(rng):
    s = 1.9
    pulse = chord((196, 294), s, decay(s, 0.45, 0.3))
    return room(pulse + 0.4 * bell(392, s, 0.5), rng, 1.0, 0.25)


# ── Loops: built on a circle, so there is no seam to hide ─────────────────────

def looped_noise(rng, s, low, high):
    return unit(band(noise_like(rng, s), low, high, wrap=True))


def guard_crackle(rng):
    s = 6.0
    bed = looped_noise(rng, s, 180, 900) * (0.8 + 0.2 * looped_noise(rng, s, 0.3, 2))
    return 0.25 * bed + unit(pops(rng, s, 16, wrap=True))


def ambience_forest(rng):
    s = 20.0
    t = np.arange(count(s)) / SR
    gusts = 0.55 + 0.3 * np.sin(2 * np.pi * 2 * t / s) + 0.15 * np.sin(2 * np.pi * 5 * t / s + 1.3)
    wind = looped_noise(rng, s, 140, 650) * gusts
    leaves = looped_noise(rng, s, 1800, 5200) * gusts ** 2
    hum = sum(tone(round(f * s) / s, s) * (0.6 + 0.4 * np.sin(2 * np.pi * k * t / s + k))
              for f, k in ((73.4, 1), (110, 3), (146.8, 2)))
    return wind + 0.16 * leaves + 0.10 * hum + 0.35 * unit(pops(rng, s, 1.6, 900, 4500, wrap=True))


def ambience_boss(rng):
    s = 16.0
    t = np.arange(count(s)) / SR
    drone = sum(level * tone(round(f * s) / s, s, [1, 0.6, 0.45, 0.3])
                for f, level in ((55, 1), (55.4, 0.8), (82.4, 0.6), (87.3, 0.35)))
    heat = looped_noise(rng, s, 120, 1100) * (0.7 + 0.3 * np.sin(2 * np.pi * 3 * t / s))
    out = 0.8 * unit(drone) * (0.8 + 0.2 * np.cos(2 * np.pi * 4 * t / s)) + 0.6 * heat
    for beat in range(8):          # a slow double beat every two seconds
        place(out, 0.7 * thump(85, 42, 0.5, 0.10, 3), beat * 2.0, wrap=True)
        place(out, 0.4 * thump(80, 40, 0.5, 0.10, 3), beat * 2.0 + 0.32, wrap=True)
    return out + 0.4 * unit(pops(rng, s, 7, wrap=True))


# ── The mix ───────────────────────────────────────────────────────────────────

LOOP = True
ONCE = False

# name: (maker, loudness in A-weighted dBFS, loops, fade in, fade out)
CUES = {
    "windup_side":        (windup_side,        -21, ONCE, 0.02, 0.012),
    "windup_overhead":    (windup_overhead,    -21, ONCE, 0.02, 0.012),
    "windup_projectile":  (windup_projectile,  -21, ONCE, 0.02, 0.012),
    "windup_unblockable": (windup_unblockable, -18, ONCE, 0.02, 0.012),
    "windup_held":        (windup_held,        -21, ONCE, 0.008, 0.012),
    "parry":              (parry,              -15, ONCE, 0.0005, 0.1),
    "perfect_block":      (perfect_block,      -17, ONCE, 0.001, 0.1),
    "block":              (block,              -20, ONCE, 0.001, 0.05),
    "reflect":            (reflect,            -19, ONCE, 0.002, 0.05),
    "dodge":              (dodge,              -25, ONCE, 0.005, 0.03),
    "strike_miss":        (strike_miss,        -23, ONCE, 0.005, 0.03),
    "hit_taken":          (hit_taken,          -15, ONCE, 0.001, 0.1),
    "deflect":            (deflect,            -22, ONCE, 0.0005, 0.04),
    "jab":                (jab,                -23, ONCE, 0.002, 0.03),
    "slash":              (slash,              -20, ONCE, 0.003, 0.05),
    "counter":            (counter,            -17, ONCE, 0.003, 0.05),
    "heavy":              (heavy,              -15, ONCE, 0.0005, 0.08),
    "rend":               (rend,               -16, ONCE, 0.002, 0.08),
    "cleave":             (cleave,             -19, ONCE, 0.005, 0.1),
    "feint":              (feint,              -24, ONCE, 0.002, 0.05),
    "read":               (read,               -25, ONCE, 0.004, 0.03),
    "charge_rise":        (charge_rise,        -28, ONCE, 0.02, 0.01),
    "charge_ready":       (charge_ready,       -28, LOOP, 0, 0),
    "opening":            (opening,            -22, ONCE, 0.004, 0.06),
    "opening_ending":     (opening_ending,     -28, ONCE, 0.008, 0.06),
    "enemy_stagger":      (enemy_stagger,      -19, ONCE, 0.0005, 0.06),
    "enemy_death":        (enemy_death,        -17, ONCE, 0.0005, 0.2),
    "armour_break":       (armour_break,       -17, ONCE, 0.0005, 0.1),
    "phase_change":       (phase_change,       -17, ONCE, 0.01, 0.2),
    "player_death":       (player_death,       -16, ONCE, 0.001, 0.5),
    "spell_fire":         (spell(fire, 1.0),   -17, ONCE, 0.004, 0.1),
    "spell_water":        (spell(water, 1.0),  -17, ONCE, 0.004, 0.1),
    "spell_earth":        (spell(earth, 1.0),  -17, ONCE, 0.0008, 0.1),
    "spell_air":          (spell(air, 0.7),    -17, ONCE, 0.004, 0.08),
    "ultimate_fire":      (ultimate(fire, 2.2),  -14, ONCE, 0.001, 0.25),
    "ultimate_water":     (ultimate(water, 2.2), -14, ONCE, 0.001, 0.25),
    "ultimate_earth":     (ultimate(earth, 2.2), -14, ONCE, 0.001, 0.25),
    "ultimate_air":       (ultimate(air, 1.8),   -14, ONCE, 0.001, 0.25),
    "spell_denied":       (spell_denied,       -28, ONCE, 0.0005, 0.02),
    "ultimate_ready":     (ultimate_ready,     -22, ONCE, 0.002, 0.2),
    "level_up":           (level_up,           -20, ONCE, 0.002, 0.2),
    "ui_tap":             (ui_tap,             -30, ONCE, 0.001, 0.02),
    "ui_confirm":         (ui_confirm,         -26, ONCE, 0.002, 0.06),
    "waystone":           (waystone,           -22, ONCE, 0.05, 0.6),
    "awakening":          (awakening,          -19, ONCE, 0.05, 1.0),
    "shrine_resist":      (shrine_resist,      -19, ONCE, 0.05, 0.03),
    "shrine_break":       (shrine_break,       -15, ONCE, 0.001, 1.0),
    "shrine_silent":      (shrine_silent,      -25, ONCE, 0.05, 0.5),
    "shrine_answered":    (shrine_answered,    -23, ONCE, 0.02, 0.3),
    "guard_crackle":      (guard_crackle,      -36, LOOP, 0, 0),
    "ambience_forest":    (ambience_forest,    -36, LOOP, 0, 0),
    "ambience_boss":      (ambience_boss,      -33, LOOP, 0, 0),
}
