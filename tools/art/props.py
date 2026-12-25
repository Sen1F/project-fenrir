"""Shrine, waystone and lore objects (1024x1024)."""
import numpy as np

import artlib as A
from common import Layer, N, GROUND, cut, crack

S = A.spline


def _block(x0, y0, x1, y1, seed, chip=8, n_chips=6, wob=1.5, r=6):
    """Rough cut stone block."""
    pts = [(x0 + r, y0), (x1 - r, y0), (x1, y0 + r), (x1, y1 - r), (x1 - r, y1), (x0 + r, y1),
           (x0, y1 - r), (x0, y0 + r)]
    p = np.array(pts, float)
    p = A.resample(p, 2.0)
    if wob:
        p = A.wobble(p, wob, 4, seed)
    if n_chips:
        p = A.chips(p, chip, n_chips, seed + 1, width=(10, 34))
    return p


def _glyph(rng, x, y, s):
    """A small invented glyph: 2-4 straight strokes within an s-sized cell."""
    polys = []
    nodes = [(x + a * s, y + b * s) for a, b in ((0, 0), (0.5, 0), (1, 0), (0, 0.5), (0.5, 0.5),
                                                  (1, 0.5), (0, 1), (0.5, 1), (1, 1))]
    used = rng.choice(9, size=rng.randint(3, 5), replace=False)
    for i in range(len(used) - 1):
        polys += A.stroke([nodes[used[i]], nodes[used[i + 1]]], s * 0.16, s * 0.16, smooth=False)
    return polys


def shrine():
    near = Layer(); far = Layer()

    # Stepped plinth.
    near.add(_block(170, 902, 854, GROUND, 1, chip=10, n_chips=8))
    near.add(_block(236, 852, 788, 906, 3, chip=8, n_chips=6))
    near.add(_block(296, 806, 728, 856, 5, chip=6, n_chips=5))
    # Pillars, slightly tapered, the right one shorter and cracked off.
    lp = S([(318, 810), (330, 520), (338, 330), (334, 290), (424, 286), (420, 330), (424, 520), (428, 810)])
    rp = S([(598, 810), (604, 520), (606, 380), (630, 352, "c"), (664, 372), (690, 344, "c"), (692, 520), (706, 810)])
    near.add(A.chips(A.wobble(lp, 2, 3, 7), 10, 8, 8), A.chips(A.wobble(rp, 2, 3, 9), 10, 8, 10))
    # Lintel resting on the left pillar, its broken right end tilted down onto the right pillar.
    lintel = S([(266, 220, "c"), (500, 210), (644, 236), (720, 286, "c"), (702, 336, "c"),
                (620, 306), (480, 300), (276, 304, "c")], n=10)
    near.add(A.chips(A.wobble(lintel, 2, 4, 11), 10, 10, 12))
    # Altar with a shallow bowl.
    near.add(_block(462, 700, 562, 808, 13, chip=5, n_chips=3))
    near.add(S([(430, 668, "c"), (594, 668, "c"), (578, 690), (512, 706), (446, 690)], n=10))
    # Floating crystal shard.
    near.add(S([(512, 452, "c"), (546, 530), (530, 608), (512, 640, "c"), (494, 606), (478, 528)], n=10))
    # Rubble.
    rng = np.random.RandomState(14)
    for x, r in ((150, 26), (190, 18), (880, 30), (842, 16), (250, 14)):
        far.add(A.wobble(A.ellipse(x, GROUND - r * 0.7, r * 1.3, r), 2, 3, int(x)))

    m_near = near.mask(); m_far = far.mask()
    body = A.union(m_near, m_far)
    shade = 1.0 - 0.15 * m_far * (1 - m_near)

    # Glow: rune circle hanging between the pillars, crystal facets, bowl flame, pillar glyphs.
    ring = Layer()
    yy, xx = np.mgrid[0:N, 0:N]
    d = np.hypot(xx - 512, yy - 546)
    ring_m = np.clip(1 - np.abs(d - 132) / 3.5, 0, 1) + np.clip(1 - np.abs(d - 112) / 2, 0, 1) * 0.8
    for k in range(16):
        a = k * np.pi / 8
        r0, r1 = (114, 130) if k % 2 else (100, 144)
        ring.add(A.stroke([(512 + np.cos(a) * r0, 546 + np.sin(a) * r0),
                           (512 + np.cos(a) * r1, 546 + np.sin(a) * r1)], 5, 5, smooth=False))
    ring_m = np.clip(np.maximum(ring_m, ring.mask()), 0, 1) * (1 - m_near)
    facets = Layer().add(A.stroke([(512, 470), (512, 620)], 6, 2, smooth=False),
                         A.stroke([(512, 530), (536, 532)], 4, 2, smooth=False),
                         A.stroke([(512, 560), (490, 556)], 4, 2, smooth=False)).mask()
    flame = Layer()
    for i, (dx, h) in enumerate(((-24, 40), (0, 64), (22, 44))):
        flame.add(A.stroke([(512 + dx, 672), (512 + dx * 1.2 + 4, 672 - h * 0.5), (512 + dx * 0.6, 672 - h)], 1,
                           n=8, cap=False, profile=lambda t: 20 * (1 - t) ** 1.1 + 0.5))
    glyphs = Layer()
    rng = np.random.RandomState(5)
    for i in range(6):
        glyphs.add(_glyph(rng, 360, 360 + i * 66, 30))
        if i < 5:
            glyphs.add(_glyph(rng, 632, 420 + i * 66, 30))
    cracks = Layer()
    for st, ang in (((380, 806), -1.5), ((650, 806), -1.7), ((420, 900), 0.1)):
        cracks.add(crack(rng, st, ang, 90, 5, branches=1, bend=0.4))
    glow = np.maximum.reduce([
        A.glowify(ring_m, halo_sigma=12, halo=0.55),
        A.glowify(facets * body, halo_sigma=20, halo=0.6),
        A.glowify(flame.mask(), halo_sigma=14, halo=0.6),
        A.glowify(glyphs.mask() * body, halo_sigma=8, halo=0.45) * 0.9,
        A.glowify(cracks.mask() * body, halo_sigma=8, halo=0.35) * 0.8])
    # Soft light pooling on the crystal.
    halo = A.blur(Layer().add(A.ellipse(512, 546, 30, 60)).mask(), 40)
    glow = np.maximum(glow, halo / halo.max() * 0.3)
    return {"shrine": (body, shade, glow)}


def waystone():
    near = Layer(); far = Layer()

    # Leaning menhir with a weathered, uneven crown.
    stone = S([(392, GROUND - 6), (404, 760), (412, 520), (426, 330), (446, 236), (490, 196),
               (548, 160, "c"), (560, 212), (604, 236, "c"), (612, 380), (628, 560), (644, 760),
               (660, GROUND - 6)])
    stone = A.chips(A.wobble(stone, 3, 3, 21), 14, 12, 22, width=(12, 40))
    near.add(stone)
    # Cord bound round the stone with a torn ribbon streaming off it.
    near.add(A.stroke([(404, 640), (512, 664), (626, 634)], 1, n=8, cap=False,
                      profile=lambda t: 12))
    for tx in (630, 646):  # short knotted tassels instead of a long streamer
        near.add(A.stroke([(tx - 6, 640), (tx, 690), (tx + 6, 730)], 1, n=6, cap=False,
                          profile=lambda t: 8 * (1 - t) + 2))
    # Cairn of small stones and dry grass at the foot.
    rng = np.random.RandomState(24)
    for x, y, r in ((330, GROUND - 18, 34), (372, GROUND - 46, 26), (690, GROUND - 20, 38),
                    (650, GROUND - 52, 22), (290, GROUND - 10, 18), (740, GROUND - 12, 20),
                    (448, GROUND - 14, 22)):
        far.add(A.wobble(A.ellipse(x, y, r * 1.25, r), 2, 3, int(x + y)))
    for cxg in (268, 346, 712, 776):
        for i in range(9):
            x = cxg + rng.uniform(-22, 22)
            h = rng.uniform(40, 96); lean = (x - cxg) * 1.6 + rng.uniform(-10, 10)
            far.add(A.stroke([(x, GROUND), (x + lean * 0.4, GROUND - h * 0.55), (x + lean, GROUND - h)], 1,
                             n=6, cap=False, profile=lambda t: 8 * (1 - t) ** 0.9 + 0.4))

    m_near = near.mask(); m_far = far.mask()
    body = A.union(m_near, m_far)
    shade = 1.0 - 0.15 * m_far * (1 - m_near)

    # Carved rune: a waymark stave, arrowed head, a ring at its heart.
    rune = Layer()
    # stave, hooked crown, open diamond, split foot: an invented waymark
    rune.add(A.stroke([(512, 300), (514, 590)], 12, 12, smooth=False))
    rune.add(A.stroke([(512, 302), (550, 318), (556, 352)], 10, 9, smooth=False))
    rune.add(A.stroke([(513, 378), (468, 430), (513, 482)], 10, 10, smooth=False))
    rune.add(A.stroke([(513, 392), (554, 430), (522, 466)], 10, 10, smooth=False))
    rune.add(A.stroke([(514, 540), (478, 594)], 10, 9, smooth=False))
    rune.add(A.stroke([(514, 540), (550, 594)], 10, 9, smooth=False))
    rune.add(A.stroke([(480, 344), (494, 334)], 9, 9, smooth=False))
    yy, xx = np.mgrid[0:N, 0:N]
    ring = np.zeros((N, N))
    core = np.maximum(rune.mask(), ring) * body
    outer = np.clip(1 - np.abs(np.hypot(xx - 513, (yy - 440) * 0.62) - 120) / 2.5, 0, 1) * body * 0.5
    glow = np.maximum(A.glowify(core, halo_sigma=16, halo=0.7), A.glowify(outer, halo_sigma=6, halo=0.3) * 0.7)
    return {"waystone": (body, shade, glow)}


def _branch(rng, layer, x, y, ang, length, width, depth, broken=0.25):
    pts = [(x, y)]
    a = ang
    n = 4
    for _ in range(n):
        a += rng.uniform(-0.35, 0.35)
        x += np.cos(a) * length / n
        y += np.sin(a) * length / n
        pts.append((x, y))
    end_w = width * (0.55 if depth > 0 else 0.15)
    if depth == 0 and rng.rand() < broken:
        end_w = width * 0.5  # snapped twig: blunt end
    layer.add(A.stroke(pts, width, end_w, n=8, cap=depth > 0))
    if depth > 0:
        kids = rng.randint(2, 4)
        for k in range(kids):
            na = a + rng.uniform(-0.75, 0.75) + (k - (kids - 1) / 2) * 0.35
            _branch(rng, layer, x, y, na, length * rng.uniform(0.55, 0.8), end_w * rng.uniform(0.7, 0.95),
                    depth - 1, broken)


def _fit(polys, box=(60, 70, 964, GROUND), anchor_y=GROUND):
    """Uniformly scale polygons about the bottom centre so they fit inside box."""
    allp = np.vstack(polys)
    x0, y0 = allp.min(0); x1, y1 = allp.max(0)
    s = min(1.0, (512 - box[0]) / max(512 - x0, 1), (box[2] - 512) / max(x1 - 512, 1),
            (anchor_y - box[1]) / max(anchor_y - y0, 1))
    return [A.transform(p, sx=s, ox=512, oy=anchor_y) for p in polys], s


def lore_tree():
    L = Layer()
    rng = np.random.RandomState(31)
    # Trunk with flared roots, bending slightly.
    trunk = S([(300, GROUND), (360, 930), (404, 860), (420, 720), (414, 560), (432, 420), (462, 330),
               (566, 330), (588, 420), (600, 560), (606, 720), (622, 860), (672, 930), (748, GROUND),
               (640, GROUND - 6), (580, 950), (512, 946), (452, 950), (396, GROUND - 6)])
    L.add(A.wobble(trunk, 3, 5, 32))
    # Limbs: three big forks plus smaller, some snapped.
    for x, y, ang, ln, w, dpt in ((470, 360, -2.15, 200, 64, 3), (552, 350, -0.95, 210, 66, 3),
                                  (512, 340, -1.6, 170, 54, 3), (430, 520, -2.75, 140, 34, 2),
                                  (596, 470, -0.35, 140, 32, 2)):
        _branch(rng, L, x, y, ang, ln, w, dpt, broken=0.35)
    L.polys, s = _fit(L.polys)
    m = L.mask()
    # Claw gouges: four long parallel rakes across the trunk.
    gouge = Layer(); deep = Layer()
    for i in range(4):
        x0, y0 = 420 + i * 34, 520 + i * 12
        pts = [(x0, y0), (x0 + 30, y0 + 110), (x0 + 50, y0 + 250)]
        pts = [(512 + (px - 512) * s, GROUND + (py - GROUND) * s) for px, py in pts]
        gouge.add(A.stroke(pts, 1, n=10, cap=False, profile=lambda t: A.taper(t, w=26 * s, pa=0.5, pb=0.9)))
        deep.add(A.stroke(pts, 1, n=10, cap=False, profile=lambda t: A.taper(t, w=12 * s, pa=0.5, pb=0.9)))
    g = gouge.mask(); dp = deep.mask()
    body = m * (1 - 0.55 * g) * (1 - 0.35 * dp)
    return {"lore_tree": (body, None, None)}


def lore_camp():
    near = Layer(); far = Layer(); smoke = Layer(); opening = Layer()
    rng = np.random.RandomState(41)
    cy = GROUND - 26
    # A-frame tent, sagging, poles crossed above the ridge, hem torn.
    far.add(A.stroke([(186, GROUND - 4), (384, 500)], 14, 10, smooth=False))
    far.add(A.stroke([(566, GROUND - 14), (330, 506)], 14, 10, smooth=False))
    tarp = S([(360, 540, "c"), (420, 680), (500, 830), (556, GROUND - 40, "c"), (370, GROUND - 30),
              (196, GROUND - 24, "c"), (260, 820), (316, 680)])
    tarp = A.fur(tarp, 26, 26, seed=42, lean=0.3, flow=(0, 1), jitter=0.6,
                 weight=lambda x, y: float(np.clip((y - 880) / 20, 0, 1)))
    far.add(tarp)
    opening.add(S([(366, 690, "c"), (420, GROUND - 40, "c"), (318, GROUND - 40, "c")], n=6))
    # Fire ring: stones in perspective around charred, crossed logs.
    fx = 700
    for k in range(11):
        a = k / 11 * 2 * np.pi
        x = fx + np.cos(a) * 112; y = cy - 10 + np.sin(a) * 30
        r = rng.uniform(18, 26)
        near.add(A.wobble(A.ellipse(x, y, r * 1.2, r * 0.9), 1.5, 3, k))
    near.add(A.stroke([(fx - 80, cy - 16), (fx + 84, cy - 60)], 22, 16))
    near.add(A.stroke([(fx - 66, cy - 66), (fx + 92, cy - 14)], 20, 12))
    near.add(A.stroke([(fx, cy - 30), (fx - 12, cy - 110)], 14, 5))
    sp = [(fx - 10, cy - 100)]
    for k in range(1, 9):
        sp.append((fx - 10 + 26 * np.sin(k * 0.9), cy - 100 - k * 50))
    smoke.add(A.stroke(sp, 1, n=10, cap=False, profile=lambda t: 10 + 30 * t))
    # Overturned pot beside the ring, a dropped sack, a spear planted with a torn banner.
    near.add(S([(830, cy + 4), (834, cy - 56), (866, cy - 80), (906, cy - 74), (926, cy - 40), (922, cy + 4)]))
    near.add(A.stroke([(906, cy - 76), (936, cy - 104), (958, cy - 84)], 6, 6))
    near.add(S([(76, GROUND), (84, GROUND - 60), (112, GROUND - 92), (150, GROUND - 84), (172, GROUND - 40),
                (170, GROUND)]))
    near.add(A.stroke([(98, GROUND - 70), (130, GROUND - 120), (160, GROUND - 76)], 7, 7))
    near.add(A.stroke([(600, GROUND), (628, 300)], 12, 9, smooth=False))
    near.add(S([(624, 304), (634, 236, "c"), (640, 306)], n=6))
    near.add(A.stroke([(596, 352), (690, 342)], 8, 7, smooth=False))
    banner = S([(616, 352, "c"), (688, 344, "c"), (690, 470), (680, 560, "c"), (664, 520), (650, 586, "c"),
                (636, 520), (622, 548, "c"), (620, 460)], n=8)
    near.add(banner)
    m_near = near.mask(); m_far = far.mask()
    m_far = m_far * (1 - 0.5 * opening.mask())
    sm = A.blur(smoke.mask(), 8) * 0.35 * np.clip((np.arange(N)[:, None] - 300) / 500, 0, 1)
    body = np.maximum(np.maximum(m_near, m_far), sm)
    shade = 1.0 - 0.15 * (m_far > 0.01) * (1 - m_near)
    return {"lore_camp": (body, shade, None)}


def lore_doctrine():
    L = Layer(); hollow = Layer()
    # Clean, kept stonework: wide steps, a pedimented aedicula, two squat columns.
    L.add(_block(200, 916, 824, GROUND, 51, chip=3, n_chips=2, wob=0.6, r=3))
    L.add(_block(250, 872, 774, 918, 52, chip=3, n_chips=2, wob=0.6, r=3))
    L.add(_block(296, 830, 728, 874, 53, chip=2, n_chips=1, wob=0.5, r=3))
    for x in (318, 638):
        L.add(_block(x, 760, x + 68, 830, 54 + x, chip=0, n_chips=0, wob=0.4, r=4))     # base
        L.add(_block(x + 8, 360, x + 60, 762, 55 + x, chip=0, n_chips=0, wob=0.5, r=3))  # shaft
        L.add(_block(x - 4, 330, x + 72, 362, 56 + x, chip=0, n_chips=0, wob=0.4, r=4))  # capital
        for k in range(3):
            hollow.add(A.stroke([(x + 20 + k * 14, 380), (x + 20 + k * 14, 742)], 3, 3, smooth=False))
    L.add(_block(290, 290, 734, 334, 57, chip=3, n_chips=2, wob=0.4, r=3))  # entablature
    L.add(S([(268, 296, "c"), (512, 150, "c"), (756, 296, "c")], n=4))     # pediment
    L.add(S([(500, 168, "c"), (512, 120, "c"), (524, 168, "c")], n=4))     # finial
    # The tablet, set in the niche on its own plinth.
    L.add(_block(396, 380, 628, 790, 58, chip=0, n_chips=0, wob=0.3, r=10))
    L.add(_block(380, 780, 644, 832, 59, chip=0, n_chips=0, wob=0.3, r=4))
    # Offering bowls and candles on the top step.
    for x in (330, 694):
        L.add(S([(x - 26, 820, "c"), (x + 26, 820, "c"), (x + 16, 834), (x - 16, 834)], n=6))
    for x in (276, 748):
        L.add(_block(x - 9, 830 - 40, x + 9, 830, 60 + x, chip=0, n_chips=0, wob=0, r=2))
        L.add(S([(x - 4, 788), (x, 770, "c"), (x + 4, 788)], n=6))
    m = L.mask()
    # Inscription: rows of invented glyphs cut shallow into the tablet, a carved ring above.
    rng = np.random.RandomState(61)
    ins = Layer()
    for row in range(8):
        for col in range(6):
            if rng.rand() < 0.12:
                continue
            ins.add(_glyph(rng, 422 + col * 32, 520 + row * 32, 20))
    yy, xx = np.mgrid[0:N, 0:N]
    d = np.hypot(xx - 512, yy - 448)
    ring = np.clip(1 - np.abs(d - 40) / 3, 0, 1) + np.clip(1 - np.abs(d - 18) / 2.5, 0, 1)
    pd = Layer().add(S([(330, 284, "c"), (512, 186, "c"), (694, 284, "c")], n=4)).mask()
    pd_in = Layer().add(S([(352, 278, "c"), (512, 200, "c"), (672, 278, "c")], n=4)).mask()
    tymp = np.clip(pd - pd_in, 0, 1)
    carve = np.clip(ins.mask() + ring + tymp + hollow.mask(), 0, 1)
    body = m * (1 - 0.6 * carve)
    return {"lore_doctrine": (body, None, None)}
