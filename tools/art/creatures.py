"""Creature silhouettes and glow masks (1024x1024, facing the viewer)."""
import numpy as np

import artlib as A
from common import Layer, N, GROUND, cut, eye, crack

S = A.spline


def _antler(sign, base, beam, tines, w0=30, seed=0):
    """One antler: a tapered main beam with tapered tines. Points given for the left side
    (sign=1); sign=-1 mirrors about x=512. Returns (polys, tip points)."""
    X = lambda p: (512 + sign * (p[0] - 512), p[1])
    beam_pts = [X(base)] + [X(p) for p in beam]
    polys = A.stroke(beam_pts, w0, 9, n=14, cap=False)
    polys.append(A.ellipse(*X(base), w0 * 0.62, w0 * 0.5, n=30))
    tips = [beam_pts[-1]]
    # tine i starts at a fraction along the beam polyline
    bc = A.resample(A.spline(beam_pts, closed=False, n=14), 1.5, closed=False)
    for frac, pts, w in tines:
        st = bc[int(frac * (len(bc) - 1))]
        tp = [tuple(st)] + [X(p) for p in pts]
        local_w = w0 + (9 - w0) * frac
        polys += A.stroke(tp, local_w * w, 5, n=12, cap=False)
        tips.append(tp[-1])
    return polys, tips


def ember_stag():
    near = Layer(); far = Layer(); ant = Layer()
    clamp = lambda v: float(np.clip(v, 0, 1))

    # Antlers: wide, many-tined, the right one a little different from the left.
    tipsets = []
    for sign, j in ((1, 0), (-1, 1)):
        d = 6 if j else 0
        polys, tips = _antler(
            sign, (484, 300),
            [(452, 250), (398, 206 + d), (340, 176), (292, 134 + d), (270, 86)],
            [(0.07, [(442, 252), (424, 212 - d)], 0.75),
             (0.30, [(392, 176), (402, 120 + d)], 0.7),
             (0.52, [(330, 140), (336, 84 - d)], 0.7),
             (0.66, [(282, 172), (220, 150 + d), (184, 118)], 0.72),
             (0.82, [(258, 112), (230, 74 + d)], 0.7)] if not j else
            [(0.07, [(440, 254), (426, 206)], 0.75),
             (0.30, [(390, 180), (396, 116)], 0.7),
             (0.50, [(328, 138), (340, 92)], 0.7),
             (0.68, [(276, 176), (214, 158), (178, 130)], 0.72),
             (0.86, [(250, 104), (238, 70)], 0.7)],
            w0=50, seed=j)
        ant.add(polys)
        tipsets += tips

    # Head: long narrow face, wide at the eyes, soft muzzle.
    head = S([(468, 300), (512, 290), (556, 300), (580, 338), (574, 388), (556, 446),
              (546, 500), (532, 536), (512, 544), (492, 536), (478, 500), (468, 446),
              (450, 388), (444, 338)])
    near.add(head)
    # Big leaf-shaped ears held out sideways.
    for sign in (1, -1):
        X = lambda x, s=sign: 512 + s * (x - 512)
        near.add(S([(X(452), 332), (X(400), 308), (X(340), 298, "c"), (X(390), 340), (X(448), 364)], n=16))

    # Neck with a shaggy throat mane, deep chest.
    neck = S([(470, 440), (512, 430), (554, 440), (576, 520), (610, 600), (624, 660),
              (590, 716), (512, 732), (434, 716), (400, 660), (414, 600), (448, 520)])
    mane = lambda x, y: clamp((y - 540) / 40) * clamp((690 - y) / 40)
    near.add(A.fur(neck, 20, 24, seed=31, lean=0.25, weight=mane, jitter=0.5, flow=(0, 1)))

    # Barrel behind the chest, seen past the shoulders.
    far.add(S([(404, 650), (512, 632), (620, 650), (640, 706), (618, 766), (512, 780),
               (406, 766), (384, 706)]))

    def leg(x0, top, hoof_y, wtop, lean, kneey):
        def prof(t):
            base = wtop + (15 - wtop) * min(t / 0.45, 1) ** 0.7
            knee = 7 * np.exp(-((t - 0.5) / 0.05) ** 2)
            fet = 5 * np.exp(-((t - 0.9) / 0.04) ** 2)
            return base + knee + fet
        xe = x0 + lean
        polys = A.stroke([(x0, top), (x0 + lean * 0.5, kneey), (xe, hoof_y - 24)], 1, n=10,
                         cap=False, profile=prof)
        polys.append(S([(xe - 9, hoof_y - 28), (xe + 9, hoof_y - 28), (xe + 14, hoof_y, "c"),
                        (xe + 1, hoof_y - 2), (xe, hoof_y - 8, "c"), (xe - 1, hoof_y - 2),
                        (xe - 14, hoof_y, "c")], n=8))
        polys.append(A.ellipse(xe + 7, hoof_y - 40, 4, 5, n=16))  # dewclaw
        return polys

    near.add(leg(456, 700, GROUND, 52, -8, 830))
    near.add(leg(570, 700, GROUND - 8, 52, 6, 826))
    far.add(leg(412, 740, 934, 40, -6, 846))
    far.add(leg(614, 740, 930, 40, 6, 842))
    m_near = near.mask(); m_ant = ant.mask(); m_far = far.mask()
    body = A.union(m_near, m_ant, m_far)
    shade = 1.0 - 0.22 * m_far * (1 - m_near) * (1 - m_ant)

    # --- glow: calm soft eyes, a blaze on the brow, burning antler tips.
    g_eyes = Layer().add(A.ellipse(476, 376, 10, 7, rot=0.15), A.ellipse(548, 376, 10, 7, rot=-0.15)).mask()
    blaze = Layer().add(A.stroke([(512, 312), (509, 340), (512, 372)], 1, n=8, cap=False,
                                 profile=lambda t: A.taper(t, w=10))).mask()
    tips = Layer()
    for tx, ty in tipsets:
        tips.add(A.ellipse(tx, ty, 6, 6, n=24))
    glow = np.maximum.reduce([
        A.glowify(g_eyes, halo_sigma=9, halo=0.55),
        A.glowify(blaze, halo_sigma=10, halo=0.5) * 0.9,
        A.glowify(tips.mask(), halo_sigma=12, halo=0.8)])
    return {"ember_stag": (body, shade, glow)}


def ash_revenant():
    near = Layer(); far = Layer()
    clamp = lambda v: float(np.clip(v, 0, 1))

    # Long robe: narrow, heavy, falling straight to a torn hem.
    robe = S([(372, 330), (512, 316), (652, 330), (694, 380), (680, 520), (696, 680),
              (732, 820), (760, 884), (640, 896), (512, 900), (384, 896), (264, 884),
              (292, 820), (328, 680), (344, 520), (330, 380)])
    robe = A.fur(robe, 62, 36, seed=41, lean=0.3, weight=lambda x, y: clamp((y - 850) / 30),
                 flow=(0, 1), jitter=0.7, sharp=1.2)
    robe = A.fur(robe, 9, 46, seed=42, lean=0.3, flow=(0, 1),
                 weight=lambda x, y: clamp((y - 420) / 60) * clamp((840 - y) / 40))
    near.add(robe)

    # Hood: narrower than the shoulders, tall, peak drooping to one side.
    hood = S([(432, 334), (436, 262), (452, 198), (488, 152), (530, 124), (568, 106),
              (600, 90, "c"), (584, 138), (594, 196), (600, 262), (596, 334), (512, 350)])
    near.add(A.wobble(hood, 2.5, 3, seed=43))

    # Shoulder mantles of cracked ash plate, each with two shards.
    for sign, seed in ((1, 44), (-1, 45)):
        X = lambda x, s=sign: 512 + s * (x - 512)
        m = S([(X(440), 318), (X(380), 296), (X(320), 306), (X(276), 344), (X(262), 404),
               (X(296), 436), (X(360), 424), (X(430), 400)])
        near.add(A.chips(m, 12, 9, seed=seed, width=(14, 30)))
        for bx, by, h, a in ((316, 308, 74, -0.55), (368, 296, 46, -0.2)):
            ang = a if sign > 0 else -a
            tx = X(bx) + np.sin(ang) * h; ty = by - np.cos(ang) * h
            near.add(S([(X(bx) - 15, by + 10), (tx, ty, "c"), (X(bx) + 15, by + 6)], n=10))

    # Left arm hanging away from the robe: torn sleeve, big clawed hand.
    la = A.stroke([(296, 380), (266, 520), (244, 640), (236, 700)], 1, n=12, cap=False,
                  profile=lambda t: 84 - 34 * t)
    near.add(A.fur(la[0], 14, 24, seed=46, lean=0.3, flow=(0, 1),
                   weight=lambda x, y: clamp((560 - y) / 60)))
    sleeve = S([(300, 400), (258, 470), (222, 560), (212, 600), (246, 584), (268, 560), (292, 520)])
    near.add(A.fur(sleeve, 26, 16, seed=49, lean=0.25, flow=(0, 1),
                   weight=lambda x, y: clamp((y - 520) / 30)))
    near.add(S([(206, 690), (268, 690), (276, 730), (262, 766), (222, 772), (198, 744)]))
    for cx, ln, ang in ((206, 80, 2.0), (224, 94, 1.8), (246, 92, 1.58), (266, 76, 1.38)):
        near.add(A.stroke([(cx, 740), (cx + np.cos(ang) * ln * 0.5, 740 + np.sin(ang) * ln * 0.55),
                           (cx + np.cos(ang + 0.3) * ln, 740 + np.sin(ang + 0.3) * ln)], 1, n=8,
                          cap=False, profile=lambda t: 16 * (1 - t) ** 0.8 + 1))

    # Right arm reaching out to rest on a planted greatsword.
    near.add(A.stroke([(712, 380), (774, 470), (826, 520)], 1, n=10, cap=False,
                      profile=lambda t: 84 - 26 * t))
    sx = 852
    near.add(A.ellipse(sx - 6, 532, 40, 34))                                 # gauntlet
    near.add(A.stroke([(sx, 506), (sx, 616)], 1, n=4, cap=False, profile=lambda t: 22))
    near.add(A.ellipse(sx, 500, 18, 18))                                     # pommel
    near.add(S([(sx - 70, 612, "c"), (sx + 70, 606, "c"), (sx + 62, 632, "c"), (sx - 64, 636, "c")], n=4))
    blade = S([(sx - 26, 634, "c"), (sx + 26, 634, "c"), (sx + 28, 780), (sx + 22, 900), (sx + 2, GROUND, "c"),
               (sx - 20, 900), (sx - 28, 780)], n=10)
    near.add(A.chips(blade, 12, 8, seed=48, width=(10, 24)))

    for x in (450, 574):
        far.add(S([(x - 30, GROUND - 76), (x + 30, GROUND - 76), (x + 40, GROUND - 20), (x + 46, GROUND),
                   (x - 46, GROUND), (x - 40, GROUND - 20)], n=10))

    m_near = near.mask(); m_far = far.mask()
    body = A.union(m_near, m_far)
    shade = 1.0 - 0.18 * m_far * (1 - m_near)

    rng = np.random.RandomState(9)
    eyes = Layer().add(eye(494, 262, 30, 10, 0.28), eye(552, 258, 30, 10, -0.28)).mask()
    g = Layer()
    for st, ang, ln in (((330, 340), 0.7, 110), ((690, 340), 2.4, 110), ((512, 400), 1.57, 300),
                        ((250, 470), 1.7, 140)):
        g.add(crack(rng, st, ang, ln, 7, branches=2, bend=0.35))
    runes = Layer()
    for y in range(668, 880, 46):
        runes.add(A.stroke([(sx - 8, y), (sx + 8, y + 14)], 5, 5), A.stroke([(sx + 8, y), (sx - 6, y + 22)], 5, 5))
    runes.add(A.stroke([(sx, 646), (sx + 1, 900)], 4, 1, smooth=False))
    glow = np.maximum.reduce([A.glowify(eyes, halo_sigma=14, halo=0.75),
                              A.glowify(g.mask() * body, halo_sigma=10, halo=0.4),
                              A.glowify(runes.mask() * body, halo_sigma=10, halo=0.5)])
    return {"ash_revenant": (body, shade, glow)}


def _tongue(x, y, h, w, bend, seed):
    """A flame tongue rising from (x, y): S-curved, wide base, needle tip."""
    rng = np.random.RandomState(seed)
    pts = [(x, y)]
    for i in range(1, 5):
        t = i / 4
        pts.append((x + bend * np.sin(t * 2.6 + rng.uniform(-0.3, 0.3)) * t, y - h * t))
    return A.stroke(pts, 1, n=10, cap=False, profile=lambda t: w * (1 - t) ** 1.1 + 0.5), pts


def inferno_wisp():
    core = Layer(); trail = Layer(); flame = Layer(); inner = Layer()
    cx, cy = 528, 400

    # Small dark skull-core; flame streams trail down-left as it darts.
    core.add(S([(cx - 54, cy - 10), (cx - 38, cy - 58), (cx, cy - 74), (cx + 42, cy - 60),
                (cx + 58, cy - 12), (cx + 44, cy + 38), (cx + 18, cy + 64), (cx - 20, cy + 64),
                (cx - 44, cy + 38)]))
    rng = np.random.RandomState(21)
    for i in range(8):
        a0 = 2.0 + (i - 3.5) * 0.15 + rng.uniform(-0.05, 0.05)
        ln = rng.uniform(300, 500)
        ph = rng.uniform(0, 6)
        pts = [(cx + np.cos(a0) * 36, cy + np.sin(a0) * 36)]
        for k in range(1, 6):
            t = k / 5
            pts.append((cx + np.cos(a0) * (36 + ln * t) + 46 * np.sin(t * 5 + ph) * t,
                        cy + np.sin(a0) * (36 + ln * t) + 20 * np.cos(t * 4 + ph) * t))
        wb = rng.uniform(30, 50)
        flame.add(A.stroke(pts, 1, n=10, cap=False, profile=lambda t, wb=wb: wb * 2.2 * (1 - t) ** 1.0 + 0.5))
        inner.add(A.stroke(pts, 1, n=10, cap=False, profile=lambda t, wb=wb: wb * 0.8 * (1 - t) ** 1.4 + 0.3))
        trail.add(A.stroke(pts[:4], 1, n=10, cap=False, profile=lambda t, wb=wb: wb * 0.9 * (1 - t) ** 1.3 + 0.5))
    # Corona of flame licking up and back from the core.
    for i in range(9):
        a = -np.pi / 2 + (i - 4) * 0.34 - 0.15
        base = (cx + np.cos(a) * 44, cy + np.sin(a) * 44)
        h = rng.uniform(90, 180) * (1.0 - 0.25 * abs(i - 4) / 4)
        polys, pts = _tongue(base[0], base[1], h, 64, rng.uniform(-30, 30), 200 + i)
        rot = lambda P: A.transform(P, rot=a + np.pi / 2 - 0.2, ox=base[0], oy=base[1])
        flame.add([rot(p) for p in polys])
        ipolys, _ = _tongue(base[0], base[1], h * 0.7, 26, 0, 300 + i)
        inner.add([rot(p) for p in ipolys])

    m_core = core.mask(); m_trail = trail.mask(); m_fl = flame.mask(); m_in = inner.mask()
    body = A.union(m_core, m_trail)

    yy, xx = np.mgrid[0:N, 0:N]
    dist = np.hypot(xx - cx, yy - cy)
    fade = np.clip(1.15 - dist / 520, 0.15, 1)
    outer = np.clip(A.blur(m_fl, 5) * 1.2, 0, 1) * 0.62
    hot = A.glowify(m_in, halo_sigma=10, halo=0.3, inner_sigma=3)
    rim = np.clip(A.blur(m_core, 5) * 2 - m_core * 2, 0, 1)
    halo = A.blur(A.union(m_fl, m_core), 46)
    halo = halo / halo.max()
    fire = np.maximum.reduce([outer, hot]) * fade
    eyes = Layer().add(eye(cx - 22, cy - 6, 36, 20, 0.45), eye(cx + 22, cy - 6, 36, 20, -0.45)).mask()
    glow = np.maximum.reduce([fire * (1 - m_core), halo * 0.45 * (1 - m_core), rim,
                              A.glowify(eyes, halo_sigma=10, halo=0.8)])
    return {"inferno_wisp": (body, None, glow)}
