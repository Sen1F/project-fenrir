"""Building blocks for the generated sounds: noise, filters, struck and swept tones, levels."""
import zlib

import numpy as np

SR = 44100
PEAK_CEILING = 10 ** (-1.5 / 20)   # leaves headroom for several cues at once


def rng_for(name):
    """One fixed random stream per cue, so changing one sound never changes another."""
    return np.random.default_rng(zlib.crc32(name.encode()))


def count(seconds):
    return int(round(seconds * SR))


def noise_like(rng, seconds):
    return rng.standard_normal(count(seconds))


def ramp(seconds):
    """0 to 1 across the clip."""
    return np.linspace(0.0, 1.0, count(seconds), endpoint=False)


def decay(seconds, tau, attack=0.002):
    t = np.arange(count(seconds)) / SR
    return np.minimum(t / attack, 1.0) * np.exp(-t / tau)


def glide(start, end, u):
    """Frequencies moving evenly in pitch, not in hertz."""
    return start * (end / start) ** u


def tone(freq, seconds, harmonics=(1.0,), phase=0.0):
    f = np.broadcast_to(np.asarray(freq, float), (count(seconds),))
    angle = 2 * np.pi * np.cumsum(f) / SR + phase
    return sum(a * np.sin(angle * (i + 1)) for i, a in enumerate(harmonics))


def struck(freqs, amps, taus, seconds, attack=0.001, rng=None):
    """A struck body: a few unrelated tones, each fading at its own rate."""
    out = np.zeros(count(seconds))
    for f, a, tau in zip(freqs, amps, taus):
        phase = rng.uniform(0, 2 * np.pi) if rng is not None else 0.0
        out += a * tone(f, seconds, phase=phase) * decay(seconds, tau, attack)
    return out


def band(x, low=None, high=None, order=3, wrap=False):
    """Zero-phase band filter. With wrap the input is treated as a loop, so its seam survives."""
    n = len(x)
    size = n if wrap else n + count(0.25)
    spectrum = np.fft.rfft(x, size)
    f = np.fft.rfftfreq(size, 1 / SR)
    gain = np.ones_like(f)
    if low:
        gain *= 1 / np.sqrt(1 + (low / np.maximum(f, 1e-6)) ** (2 * order))
    if high:
        gain *= 1 / np.sqrt(1 + (f / high) ** (2 * order))
    return np.fft.irfft(spectrum * gain, size)[:n]


def sweep(x, centre, q):
    """Band-pass whose centre moves sample by sample (state-variable filter)."""
    fc = np.clip(np.broadcast_to(centre, x.shape), 20, SR * 0.45)
    g = np.tan(np.pi * fc / SR)
    k = 1.0 / q
    a1 = 1 / (1 + g * (g + k))
    a2 = g * a1
    out = np.empty_like(x)
    s1 = s2 = 0.0
    for i, (v0, c1, c2, gi) in enumerate(zip(x.tolist(), a1.tolist(), a2.tolist(), g.tolist())):
        v3 = v0 - s2
        v1 = c1 * s1 + c2 * v3
        v2 = s2 + c2 * s1 + gi * c2 * v3
        s1 = 2 * v1 - s1
        s2 = 2 * v2 - s2
        out[i] = v1
    return out * k


def drive(x, amount):
    """Soft clipping. Adds the overtones a phone speaker needs to suggest a low note."""
    return np.tanh(x * amount) / np.tanh(amount)


def unit(x):
    return x / (np.max(np.abs(x)) + 1e-12)


def place(out, x, at, wrap=False):
    """Adds x into out at a time in seconds; wrap carries the tail round to the start."""
    start = count(at)
    if wrap:
        np.add.at(out, np.arange(start, start + len(x)) % len(out), x)
    else:
        end = min(len(out), start + len(x))
        if end > start:
            out[start:end] += x[:end - start]
    return out


def pops(rng, seconds, rate, low=1200, high=7000, longest=0.006, density=None, wrap=False):
    """Ember crackle: sparse, very short bursts, many faint and a few loud."""
    out = np.zeros(count(seconds))
    for at in np.sort(rng.uniform(0, seconds, rng.poisson(rate * seconds))):
        if density is not None and rng.random() > density(at / seconds):
            continue
        length = rng.uniform(0.001, longest)
        burst = rng.standard_normal(count(length * 5)) * decay(length * 5, length, 0.0003)
        place(out, burst * rng.random() ** 3, at, wrap)
    return band(out, low, high, wrap=wrap)


def room(x, rng, seconds, mix, high=4000):
    """A short diffuse tail, for sounds that belong to a place and not to the hand."""
    tail = rng.standard_normal(count(seconds)) * decay(seconds, seconds / 5, 0.01)
    tail = band(tail, 150, high)
    tail /= np.sqrt(np.sum(tail ** 2))
    size = len(x) + len(tail)
    wet = np.fft.irfft(np.fft.rfft(x, size) * np.fft.rfft(tail, size), size)[:len(x)]
    return x * (1 - mix) + wet * mix


# ── Levels ────────────────────────────────────────────────────────────────────

def loudness(x, wrap=False):
    """Loudest 125 ms of the clip in dBFS, A-weighted, since phones and ears both lose the lows."""
    pad = 0 if wrap else count(0.125)
    padded = np.concatenate([x, np.zeros(pad)])
    f = np.fft.rfftfreq(len(padded), 1 / SR)
    f2 = np.maximum(f, 1e-3) ** 2
    weight = (12194 ** 2 * f2 ** 2) / ((f2 + 20.6 ** 2) * np.sqrt((f2 + 107.7 ** 2) * (f2 + 737.9 ** 2))
                                       * (f2 + 12194 ** 2)) * 10 ** (2.0 / 20)
    heard = np.fft.irfft(np.fft.rfft(padded) * weight, len(padded))
    window = min(count(0.125), len(heard))
    total = np.concatenate([[0.0], np.cumsum(heard ** 2)])
    return 10 * np.log10(np.max(total[window:] - total[:-window]) / window + 1e-20)


def edges(x, fade_in, fade_out):
    x = x.copy()
    a, b = max(2, count(fade_in)), max(2, count(fade_out))
    x[:a] *= 0.5 - 0.5 * np.cos(np.pi * np.arange(a) / a)
    x[-b:] *= 0.5 + 0.5 * np.cos(np.pi * (np.arange(b) + 1) / b)
    return x


def limit(x):
    """Rounds off only what rises above half the ceiling."""
    knee = PEAK_CEILING * 0.5
    room_left = PEAK_CEILING - knee
    over = np.abs(x) > knee
    y = x.copy()
    y[over] = np.sign(x[over]) * (knee + room_left * np.tanh((np.abs(x[over]) - knee) / room_left))
    return y


def master(x, target, fade_in=0.001, fade_out=0.02, loop=False):
    """Removes DC, fades the ends of a one-shot and brings the clip to its place in the mix."""
    for _ in range(6):     # limiting and filtering each undo a little of the other, so approach the target
        x = limit(x * 10 ** ((target - loudness(x, loop)) / 20))
        x = band(x, low=35, order=2, wrap=loop)
        if not loop:
            x = edges(x, fade_in, fade_out)
    return x * 10 ** ((target - loudness(x, loop)) / 20)
