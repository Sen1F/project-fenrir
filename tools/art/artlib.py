"""Small, dependency-free (numpy only) vector rasteriser for the Fenrir mask art.

Every image is a white-on-transparent mask: shapes are closed polygons in pixel
coordinates (y down), rasterised with exact horizontal coverage and vertical
supersampling, so edges are anti-aliased without any external renderer.
"""
import math
import struct
import zlib

import numpy as np

SS = 6  # vertical sub-scanlines per pixel; horizontal coverage is analytic


# --------------------------------------------------------------------------- PNG

def write_png(path, rgba):
    """rgba: float array (H, W, 4) in 0..1, straight alpha."""
    h, w, _ = rgba.shape
    data = np.clip(np.round(rgba * 255.0), 0, 255).astype(np.uint8)
    raw = np.zeros((h, w * 4 + 1), np.uint8)
    raw[:, 1:] = data.reshape(h, w * 4)

    def chunk(tag, payload):
        c = struct.pack(">I", len(payload)) + tag + payload
        return c + struct.pack(">I", zlib.crc32(tag + payload) & 0xFFFFFFFF)

    ihdr = struct.pack(">IIBBBBB", w, h, 8, 6, 0, 0, 0)
    png = b"\x89PNG\r\n\x1a\n" + chunk(b"IHDR", ihdr)
    png += chunk(b"IDAT", zlib.compress(raw.tobytes(), 9)) + chunk(b"IEND", b"")
    with open(path, "wb") as f:
        f.write(png)


def mask_png(path, alpha, shade=None):
    """Write a white mask. shade (0..1 grey, same shape) optionally darkens RGB.

    Fully transparent pixels stay white so bilinear filtering never pulls a dark
    fringe into the tinted edge.
    """
    h, w = alpha.shape
    rgba = np.ones((h, w, 4))
    if shade is not None:
        rgba[..., :3] = np.clip(shade, 0.0, 1.0)[..., None]
    rgba[..., 3] = np.clip(alpha, 0.0, 1.0)
    write_png(path, rgba)


def read_png(path):
    """Minimal reader for the 8-bit RGBA PNGs this module writes (any filter)."""
    with open(path, "rb") as f:
        b = f.read()
    pos, idat, w, h = 8, b"", 0, 0
    while pos < len(b):
        n = struct.unpack(">I", b[pos:pos + 4])[0]
        tag = b[pos + 4:pos + 8]
        body = b[pos + 8:pos + 8 + n]
        if tag == b"IHDR":
            w, h = struct.unpack(">II", body[:8])
        elif tag == b"IDAT":
            idat += body
        pos += 12 + n
    raw = np.frombuffer(zlib.decompress(idat), np.uint8).reshape(h, w * 4 + 1)
    assert not raw[:, 0].any(), "only filter 0 supported"
    return raw[:, 1:].reshape(h, w, 4).astype(np.float64) / 255.0


# ----------------------------------------------------------------------- raster

def _orient(poly):
    p = np.asarray(poly, np.float64)
    x, y = p[:, 0], p[:, 1]
    area = 0.5 * np.sum(x * np.roll(y, -1) - np.roll(x, -1) * y)
    return p if area >= 0 else p[::-1]


def raster(polys, w, h, ss=SS):
    """Union of closed polygons -> coverage (h, w) in 0..1 (nonzero rule)."""
    if isinstance(polys, np.ndarray) and polys.ndim == 2:
        polys = [polys]
    x0s, y0s, x1s, y1s = [], [], [], []
    for poly in polys:
        p = _orient(poly)
        if len(p) < 3:
            continue
        q = np.roll(p, -1, axis=0)
        x0s.append(p[:, 0]); y0s.append(p[:, 1]); x1s.append(q[:, 0]); y1s.append(q[:, 1])
    acc = np.zeros((h * ss, w + 2))
    if not x0s:
        return np.zeros((h, w))
    x0 = np.concatenate(x0s); y0 = np.concatenate(y0s)
    x1 = np.concatenate(x1s); y1 = np.concatenate(y1s)
    d = np.where(y1 > y0, 1.0, -1.0)
    ya = np.minimum(y0, y1) * ss - 0.5
    yb = np.maximum(y0, y1) * ss - 0.5
    ja = np.clip(np.ceil(ya), 0, h * ss).astype(np.int64)
    jb = np.clip(np.ceil(yb), 0, h * ss).astype(np.int64)  # exclusive
    cnt = np.maximum(jb - ja, 0)
    keep = cnt > 0
    if not keep.any():
        return np.zeros((h, w))
    x0, y0, x1, y1, d, ja, cnt = x0[keep], y0[keep], x1[keep], y1[keep], d[keep], ja[keep], cnt[keep]
    eid = np.repeat(np.arange(len(cnt)), cnt)
    start = np.repeat(np.cumsum(cnt) - cnt, cnt)
    rows = ja[eid] + (np.arange(eid.size) - start)
    yc = (rows + 0.5) / ss
    t = (yc - y0[eid]) / (y1[eid] - y0[eid])
    xc = x0[eid] + t * (x1[eid] - x0[eid])
    xc = np.clip(xc, 0.0, w + 0.0)
    fl = np.floor(xc)
    f = xc - fl
    fi = fl.astype(np.int64)
    dd = d[eid]
    W2 = w + 2
    idx_a = rows * W2 + fi
    idx_b = rows * W2 + np.minimum(fi + 1, w + 1)
    flat = np.bincount(idx_a, weights=dd * (1 - f), minlength=acc.size)
    flat += np.bincount(idx_b, weights=dd * f, minlength=acc.size)
    acc = flat.reshape(h * ss, W2)
    cov = np.clip(np.abs(np.cumsum(acc, axis=1)[:, :w]), 0, 1)
    return cov.reshape(h, ss, w).mean(axis=1)


# ---------------------------------------------------------------------- curves

def spline(pts, closed=True, n=24, tension=0.5):
    """Catmull-Rom style Hermite spline through points.

    A point given as (x, y, 'c') is a sharp corner (zero tangent); (x, y, k)
    with a float k scales that point's tangent.
    """
    P = np.array([[p[0], p[1]] for p in pts], np.float64)
    kind = [p[2] if len(p) > 2 else 1.0 for p in pts]
    m = len(P)
    T = np.zeros_like(P)
    for i in range(m):
        if closed:
            a, b = P[(i - 1) % m], P[(i + 1) % m]
        else:
            a, b = P[max(i - 1, 0)], P[min(i + 1, m - 1)]
        k = kind[i]
        s = 0.0 if k == "c" else float(k)
        T[i] = (b - a) * tension * s
    segs = m if closed else m - 1
    t = np.linspace(0, 1, n, endpoint=False)[:, None]
    h00 = 2 * t**3 - 3 * t**2 + 1
    h10 = t**3 - 2 * t**2 + t
    h01 = -2 * t**3 + 3 * t**2
    h11 = t**3 - t**2
    out = []
    for i in range(segs):
        j = (i + 1) % m
        out.append(h00 * P[i] + h10 * T[i] + h01 * P[j] + h11 * T[j])
    if not closed:
        out.append(P[-1:])
    return np.vstack(out)


def resample(poly, step=2.0, closed=True):
    p = np.asarray(poly, np.float64)
    if closed:
        p = np.vstack([p, p[:1]])
    seg = np.linalg.norm(np.diff(p, axis=0), axis=1)
    s = np.concatenate([[0], np.cumsum(seg)])
    total = s[-1]
    n = max(int(total / step), 8)
    si = np.linspace(0, total, n, endpoint=not closed)
    x = np.interp(si, s, p[:, 0]); y = np.interp(si, s, p[:, 1])
    return np.stack([x, y], 1)


def normals(p, closed=True):
    """Outward normals for a CCW (positive signed area, y-down) polygon."""
    if closed:
        tan = np.roll(p, -1, 0) - np.roll(p, 1, 0)
    else:
        tan = np.gradient(p, axis=0)
    tan /= np.linalg.norm(tan, axis=1, keepdims=True) + 1e-9
    # positive area in y-down coords means clockwise on screen; outward is (ty, -tx)
    return np.stack([tan[:, 1], -tan[:, 0]], 1)


def ellipse(cx, cy, rx, ry, rot=0.0, n=160):
    a = np.linspace(0, 2 * np.pi, n, endpoint=False)
    x, y = rx * np.cos(a), ry * np.sin(a)
    c, s = math.cos(rot), math.sin(rot)
    return np.stack([cx + c * x - s * y, cy + s * x + c * y], 1)


def mirror(pts, cx=512.0):
    """Mirror a list of control points across x=cx and reverse (for symmetric outlines)."""
    out = []
    for p in reversed(pts):
        q = list(p)
        q[0] = 2 * cx - q[0]
        out.append(tuple(q))
    return out


def transform(poly, dx=0.0, dy=0.0, sx=1.0, sy=None, rot=0.0, ox=0.0, oy=0.0):
    p = np.asarray(poly, np.float64).copy()
    sy = sx if sy is None else sy
    p[:, 0] = (p[:, 0] - ox) * sx
    p[:, 1] = (p[:, 1] - oy) * sy
    c, s = math.cos(rot), math.sin(rot)
    x = c * p[:, 0] - s * p[:, 1]
    y = s * p[:, 0] + c * p[:, 1]
    return np.stack([x + ox + dx, y + oy + dy], 1)


# ----------------------------------------------------------------------- strokes

def stroke(pts, w0, w1=None, n=16, smooth=True, cap=True, profile=None):
    """Tapered stroke along a polyline/spline -> closed polygon.

    w0, w1: full width at start and end. profile(t) may override width (0..1 -> px).
    """
    if smooth and len(pts) > 2:
        c = spline(pts, closed=False, n=n)
    else:
        c = np.array([[p[0], p[1]] for p in pts], np.float64)
    c = resample(c, 1.5, closed=False)
    t = np.linspace(0, 1, len(c))
    if profile is not None:
        wid = np.array([profile(v) for v in t])
    else:
        w1 = w0 if w1 is None else w1
        wid = w0 + (w1 - w0) * t
    nrm = normals(c, closed=False)
    L = c + nrm * (wid[:, None] / 2)
    R = c - nrm * (wid[:, None] / 2)
    poly = [L, R[::-1]]
    out = np.vstack(poly)
    polys = [out]
    if cap:
        if wid[0] > 1.5:
            polys.append(ellipse(c[0, 0], c[0, 1], wid[0] / 2, wid[0] / 2, n=24))
        if wid[-1] > 1.5:
            polys.append(ellipse(c[-1, 0], c[-1, 1], wid[-1] / 2, wid[-1] / 2, n=24))
    return polys


def taper(t, a=0.0, b=1.0, w=10.0, pa=0.6, pb=0.6):
    """Width profile for strokes pointed at both ends (lens)."""
    if t <= 0 or t >= 1:
        return 0.0
    return w * (math.sin(math.pi * t) ** pa if t < 0.5 else math.sin(math.pi * t) ** pb)


# --------------------------------------------------------------------- breakup

def fur(poly, amp, spacing, seed, lean=0.35, weight=None, sharp=1.6, jitter=0.5, step=1.5, flow=None):
    """Break an outline into leaning tufts (fur, ragged cloth, flame tongues).

    amp: tuft height in px. spacing: mean tuft width along the outline.
    lean: 0..0.5 fraction of tuft width used by the sharp falling edge (smaller = more hooked).
    weight(x, y) -> 0..1 scales amp locally (None = everywhere).
    flow: optional (dx, dy); each tuft's hooked tip is turned to point along it
    (e.g. (0, 1) for hair that hangs down). None follows the outline direction.
    """
    rng = np.random.RandomState(seed)
    p = resample(_orient(poly), step)
    nrm = normals(p)
    seg = np.linalg.norm(np.diff(np.vstack([p, p[:1]]), axis=0), axis=1)
    s = np.concatenate([[0], np.cumsum(seg)[:-1]])
    total = s[-1] + seg[-1]
    disp = np.zeros(len(p))
    pos = rng.uniform(0, spacing)
    while pos < total:
        wdt = spacing * rng.uniform(1 - jitter, 1 + jitter)
        hgt = amp * rng.uniform(0.45, 1.0)
        k = lean * rng.uniform(0.7, 1.3)
        u = ((s - pos) % total) / wdt
        m = u < 1
        uu = u[m]
        if flow is not None:
            ci = int(np.searchsorted(s, (pos + wdt / 2) % total)) % len(p)
            tg = p[(ci + 1) % len(p)] - p[ci - 1]
            if tg[0] * flow[0] + tg[1] * flow[1] < 0:
                uu = 1 - uu
        rise = (uu / (1 - k)) ** sharp
        fall = np.clip((1 - uu) / k, 0, 1) ** 0.8
        prof = np.where(uu < 1 - k, rise, fall)
        disp[m] = np.maximum(disp[m], hgt * prof)
        pos += wdt * rng.uniform(0.6, 1.0)
    if weight is not None:
        disp *= np.array([weight(x, y) for x, y in p])
    return p + nrm * disp[:, None]


def wobble(poly, amp, freq, seed, step=2.0):
    """Low-frequency irregularity (stone, bark)."""
    rng = np.random.RandomState(seed)
    p = resample(_orient(poly), step)
    nrm = normals(p)
    n = len(p)
    u = np.linspace(0, 2 * np.pi, n, endpoint=False)
    d = np.zeros(n)
    for k in range(1, 6):
        f = freq * k
        d += amp / k * np.sin(f * u + rng.uniform(0, 2 * np.pi))
    return p + nrm * d[:, None]


def chips(poly, depth, count, seed, width=(10, 30)):
    """Notches cut into an outline (stone chips)."""
    rng = np.random.RandomState(seed)
    p = resample(_orient(poly), 1.5)
    nrm = normals(p)
    seg = np.linalg.norm(np.diff(np.vstack([p, p[:1]]), axis=0), axis=1)
    s = np.concatenate([[0], np.cumsum(seg)[:-1]])
    total = s[-1] + seg[-1]
    disp = np.zeros(len(p))
    for _ in range(count):
        c = rng.uniform(0, total); wdt = rng.uniform(*width); dp = depth * rng.uniform(0.4, 1)
        u = np.abs(((s - c + total / 2) % total) - total / 2) / (wdt / 2)
        prof = np.clip(1 - u, 0, 1) ** rng.uniform(0.6, 1.4)
        disp = np.minimum(disp, -dp * prof)
    return p + nrm * disp[:, None]


# ------------------------------------------------------------------------ ops

def blur(a, sigma):
    if sigma <= 0:
        return a.copy()
    h, w = a.shape
    pad = int(3 * sigma) + 2
    b = np.pad(a, pad, mode="constant")
    H, W = b.shape
    fy = np.fft.fftfreq(H)[:, None]
    fx = np.fft.fftfreq(W)[None, :]
    g = np.exp(-2 * (np.pi * sigma) ** 2 * (fx**2 + fy**2))
    r = np.real(np.fft.ifft2(np.fft.fft2(b) * g))
    return np.clip(r[pad:pad + h, pad:pad + w], 0, None)


def union(*a):
    out = np.zeros_like(a[0])
    for x in a:
        out = 1 - (1 - out) * (1 - x)
    return out


def glowify(core, halo_sigma=10, halo=0.55, inner_sigma=2.5, inner=0.9):
    """Soft-edged glow from a hard core mask: bright core plus soft bloom."""
    c = blur(core, 0.8)
    b1 = blur(core, inner_sigma)
    b2 = blur(core, halo_sigma)
    b2 = b2 / max(b2.max(), 1e-6)
    return np.clip(np.maximum.reduce([c, b1 * inner * 1.4, b2 * halo]), 0, 1)


def smoothstep(e0, e1, x):
    t = np.clip((x - e0) / (e1 - e0), 0, 1)
    return t * t * (3 - 2 * t)


def downsample(img, f):
    h, w = img.shape[:2]
    return img.reshape(h // f, f, w // f, f, *img.shape[2:]).mean(axis=(1, 3))


def tufts(poly, spacing, length, width, seed, flow=(0.0, 0.0), flow_k=0.7, weight=None,
          jitter=0.45, curl=0.25, inset=0.45):
    """Fur as brush strokes: curved, tapered clumps growing out of an outline.

    Returns a list of polygons to union with the base shape. Unlike fur(), the clumps
    overlap and vary, so the edge reads as hair rather than a saw blade.
    flow: direction the hair is combed (added to the outward normal, scaled by flow_k).
    """
    rng = np.random.RandomState(seed)
    p = resample(_orient(poly), 2.0)
    nrm = normals(p)
    seg = np.linalg.norm(np.diff(np.vstack([p, p[:1]]), axis=0), axis=1)
    s = np.concatenate([[0], np.cumsum(seg)[:-1]])
    total = s[-1] + seg[-1]
    fx, fy = flow
    out = []
    pos = rng.uniform(0, spacing)
    while pos < total:
        i = int(np.searchsorted(s, pos)) % len(p)
        x, y = p[i]
        w = 1.0 if weight is None else float(weight(x, y))
        if w > 0.05:
            d = nrm[i] + np.array([fx, fy]) * flow_k
            d /= np.linalg.norm(d) + 1e-9
            a = rng.uniform(-0.25, 0.25)
            c, sn = math.cos(a), math.sin(a)
            d = np.array([c * d[0] - sn * d[1], sn * d[0] + c * d[1]])
            perp = np.array([-d[1], d[0]])
            L = length * w * rng.uniform(1 - jitter, 1 + jitter * 0.5)
            wd = width * rng.uniform(0.7, 1.2) * (0.5 + 0.5 * w)
            bend = curl * L * rng.choice([-1, 1]) * rng.uniform(0.3, 1.0)
            base = p[i] - nrm[i] * wd * inset
            mid = base + d * L * 0.55 + perp * bend * 0.5
            tip = base + d * L + perp * bend
            out += stroke([tuple(base), tuple(mid), tuple(tip)], 1, n=8, cap=False,
                          profile=lambda t, wd=wd: wd * (1 - t) ** 0.85 + 0.3)
        pos += spacing * rng.uniform(1 - jitter, 1 + jitter)
    return out


def separation(front, back, width=4.0, strength=0.55):
    """A thin, partly transparent gap just outside `front` where it overlaps `back`,
    so overlapping parts of one silhouette (head over chest) stay readable."""
    ring = np.clip(blur(front, width) * 2.2, 0, 1) * (1 - front)
    return 1 - strength * ring * back


def resize(img, h, w):
    """Bilinear resize of an (H, W[, C]) array."""
    H, W = img.shape[:2]
    ys = (np.arange(h) + 0.5) * H / h - 0.5
    xs = (np.arange(w) + 0.5) * W / w - 0.5
    y0 = np.clip(np.floor(ys).astype(int), 0, H - 1); y1 = np.clip(y0 + 1, 0, H - 1)
    x0 = np.clip(np.floor(xs).astype(int), 0, W - 1); x1 = np.clip(x0 + 1, 0, W - 1)
    fy = np.clip(ys - y0, 0, 1); fx = np.clip(xs - x0, 0, 1)
    if img.ndim == 3:
        fy = fy[:, None, None]; fx = fx[None, :, None]
    else:
        fy = fy[:, None]; fx = fx[None, :]
    a = img[y0][:, x0]; b = img[y0][:, x1]; c = img[y1][:, x0]; d = img[y1][:, x1]
    return (a * (1 - fx) + b * fx) * (1 - fy) + (c * (1 - fx) + d * fx) * fy


def warp(img, rot=0.0, dx=0.0, dy=0.0, sx=1.0, sy=1.0, ax=512.0, ay=964.0):
    """Lean / coil / shift a finished image about the anchor (feet on the centre line).
    rot in degrees, positive leans the top to the right. Bilinear, transparent outside."""
    h, w = img.shape[:2]
    yy, xx = np.mgrid[0:h, 0:w].astype(np.float64)
    # inverse map: output pixel -> source pixel
    x = xx - ax - dx
    y = yy - ay - dy
    a = -math.radians(rot)
    c, s = math.cos(a), math.sin(a)
    xr = c * x - s * y
    yr = s * x + c * y
    srcx = xr / sx + ax
    srcy = yr / sy + ay
    x0 = np.floor(srcx).astype(int); y0 = np.floor(srcy).astype(int)
    fx = srcx - x0; fy = srcy - y0

    def tap(yi, xi):
        ok = (xi >= 0) & (xi < w) & (yi >= 0) & (yi < h)
        v = img[np.clip(yi, 0, h - 1), np.clip(xi, 0, w - 1)]
        if img.ndim == 3:
            return np.where(ok[..., None], v, 0.0)
        return np.where(ok, v, 0.0)

    if img.ndim == 3:
        fx = fx[..., None]; fy = fy[..., None]
    return ((tap(y0, x0) * (1 - fx) + tap(y0, x0 + 1) * fx) * (1 - fy)
            + (tap(y0 + 1, x0) * (1 - fx) + tap(y0 + 1, x0 + 1) * fx) * fy)


def warp_pose(pose, **kw):
    """warp() applied to a (body, shade, glow) triple; shade stays white off the body."""
    body, shade, glow = pose
    b = warp(body, **kw)
    sh = None if shade is None else np.where(b > 0.002, warp(shade, **kw) + (1 - warp(np.ones_like(shade), **kw)), 1.0)
    g = None if glow is None else warp(glow, **kw)
    return b, sh, g


def glow_k(glow, k, spread=0.0):
    """Brighten (k > 1, optionally with a wider bloom) or dim (k < 1) a glow mask."""
    g = np.clip(glow * k, 0, 1)
    if spread > 0:
        halo = blur(glow, spread)
        g = np.maximum(g, np.clip(halo * k * 0.8, 0, 1))
    return g
