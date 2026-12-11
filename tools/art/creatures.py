"""Creature silhouettes and glow masks (1024x1024, facing the viewer)."""
import numpy as np

import artlib as A
from common import Layer, N, GROUND, cut, eye, crack

S = A.spline


def ash_wolf():
    near = Layer(); mid = Layer(); far = Layer()
    clamp = lambda v: float(np.clip(v, 0, 1))

    # Three-quarter stalk: head low and forward-left, shoulders hunched high behind it,
    # lean tucked waist, hindquarters receding to the right, tail low.
    torso = S([(456, 486), (512, 404), (578, 322), (640, 290), (702, 316), (770, 370),
               (836, 404), (874, 436), (890, 496), (868, 540), (818, 572), (748, 600),
               (664, 646), (590, 712), (510, 742), (440, 724), (408, 664), (430, 590)])
    hackles = lambda x, y: clamp((420 - y) / 80) * clamp((790 - x) / 70)
    torso = A.fur(torso, 30, 30, seed=11, lean=0.18, weight=hackles, jitter=0.6)
    chest = lambda x, y: clamp((y - 640) / 40) * clamp((620 - x) / 40)
    belly = lambda x, y: clamp((y - 540) / 30) * clamp((x - 620) / 40) * clamp((820 - x) / 40) * 0.6
    torso = A.fur(torso, 22, 18, seed=12, lean=0.2, weight=lambda x, y: max(chest(x, y), belly(x, y)))
    near.add(torso)

    # Head turned to the viewer; long muzzle to the lower left; snarl open.
    head = S([(290, 604), (298, 582), (336, 562), (376, 536), (398, 494), (444, 466),
              (504, 458), (546, 486), (572, 536), (578, 598), (552, 642), (484, 656),
              (404, 646), (352, 634), (316, 626)])
    ruff = lambda x, y: clamp((x - 520) / 30) * clamp((y - 500) / 30) + clamp((y - 636) / 14) * clamp((x - 440) / 40)
    head = A.fur(head, 22, 17, seed=14, lean=0.2, weight=ruff)
    near.add(head)
    ear_n = S([(382, 506), (378, 430), (392, 372, "c"), (420, 410), (446, 470)])
    ear_f = S([(472, 466), (488, 404), (514, 358, "c"), (532, 420), (540, 484)])
    near.add(ear_n, ear_f)

    # Near foreleg raised mid-step, wrist folded, paw hanging.
    fl = A.stroke([(478, 640), (476, 720), (462, 790), (424, 826), (392, 842)], 1, n=12, cap=False,
                  profile=lambda t: 84 - 46 * t if t < 0.75 else 49.5 - 20 * (t - 0.75) / 0.25)
    near.add(A.fur(fl[0], 10, 14, seed=17, lean=0.3, weight=lambda x, y: clamp((740 - y) / 60)))
    near.add(S([(400, 820), (372, 838), (356, 868), (354, 900), (372, 912), (390, 892),
                (404, 860), (418, 838)]))
    for i, (tx, ty) in enumerate(((352, 902), (366, 910), (381, 904))):
        near.add(A.ellipse(tx, ty, 9, 11, n=24))

    # Far foreleg planted.
    ff = S([(554, 650), (612, 652), (614, 770), (602, 880), (610, 926), (636, 950), (634, 962),
            (570, 962), (566, 940), (572, 904), (568, 800), (552, 720)])
    mid.add(A.fur(ff, 9, 14, seed=18, lean=0.3, weight=lambda x, y: clamp((760 - y) / 60)))
    for tx in (580, 600, 620):
        mid.add(A.ellipse(tx, 954, 11, 10, n=24))

    # Near hind leg: big thigh, stifle forward, hock angled back.
    hl = S([(780, 446), (752, 540), (756, 640), (788, 718), (812, 790), (806, 896), (790, 926),
            (796, 944), (852, 944), (856, 916), (852, 880), (872, 800), (890, 728),
            (906, 640), (906, 530), (880, 446)])
    hl = A.fur(hl, 12, 16, seed=19, lean=0.3, weight=lambda x, y: clamp((760 - y) / 80) * 0.8)
    mid.add(hl)
    for tx in (800, 818, 836):
        mid.add(A.ellipse(tx, 938, 10, 9, n=24))
    far.add(A.transform(hl, dx=-86, dy=-14, sx=0.94, ox=850, oy=940))

    # Tail, low and bushy.
    tail = A.stroke([(850, 470), (916, 500), (968, 588), (986, 690), (972, 790)], 1, n=12, cap=False,
                    profile=lambda t: 40 + 36 * t / 0.45 if t < 0.45 else 76 * ((1 - t) / 0.55) ** 0.7 + 4)
    far.add(A.fur(tail[0], 22, 30, seed=23, lean=0.3, jitter=0.6, flow=(0.2, 1)))

    m_near, m_mid, m_far = near.mask(), mid.mask(), far.mask()
    # snarl: open the mouth between muzzle and jaw
    mouth = Layer().add(S([(282, 612, "c"), (330, 606), (374, 600, "c"), (330, 616)], n=12)).mask()
    m_near = cut(m_near, mouth)
    fangs = Layer().add(S([(300, 606), (306, 624, "c"), (312, 606)], n=6),
                        S([(318, 618), (322, 602, "c"), (328, 616)], n=6)).mask()
    m_near = A.union(m_near, fangs)
    body = A.union(m_near, m_mid, m_far)
    shade = 1.0 - 0.12 * m_mid * (1 - m_near) - 0.24 * m_far * (1 - m_near) * (1 - m_mid)
    body, shade = np.roll(body, -34, 1), np.roll(shade, -34, 1)

    # --- glow
    rng = np.random.RandomState(7)
    eyes = Layer().add(eye(414, 524, 40, 17, 0.38), eye(486, 518, 36, 16, -0.22)).mask()
    g = Layer()
    for st, ang, ln in (((610, 320), 1.75, 170), ((700, 330), 2.2, 130), ((800, 470), 1.6, 150),
                        ((470, 680), 1.5, 120), ((560, 560), 2.6, 90)):
        g.add(crack(rng, st, ang, ln, 6, branches=2))
    cracks = g.mask() * body
    maw = Layer().add(S([(290, 612, "c"), (334, 608), (366, 604, "c"), (332, 614)], n=12)).mask()
    glow = np.maximum.reduce([A.glowify(cracks, halo_sigma=8, halo=0.35),
                              A.glowify(eyes, halo_sigma=14, halo=0.75),
                              A.glowify(maw, halo_sigma=8, halo=0.4) * 0.8])
    glow = np.roll(glow, -34, 1)
    return {"ash_wolf": (body, shade, glow)}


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


def emberlord():
    near = Layer(); far = Layer()
    clamp = lambda v: float(np.clip(v, 0, 1))

    # Legs: wide armoured stance, heavy sabatons, a clear gap between them.
    for sign in (1, -1):
        X = lambda x, s=sign: 512 + s * (x - 512)
        near.add(S([(X(344), 650), (X(488), 676), (X(472), 780), (X(448), 860), (X(442), 916),
                    (X(462), GROUND), (X(292), GROUND), (X(318), 916), (X(334), 860), (X(322), 760)]))
        near.add(A.ellipse(X(394), 800, 60, 48))
        near.add(S([(X(350), 784, "c"), (X(372), 722, "c"), (X(400), 780, "c")], n=4))
    # Torn loincloth hanging between the legs.
    cloth = S([(446, 680), (578, 680), (590, 800), (580, 880), (512, 890), (444, 880), (434, 800)])
    far.add(A.fur(cloth, 30, 20, seed=58, lean=0.3, flow=(0, 1), weight=lambda x, y: clamp((y - 820) / 30)))

    # V-shaped torso: broad chest down to a narrow armoured waist.
    near.add(S([(330, 330), (512, 300), (694, 330), (726, 420), (690, 520), (640, 600),
                (650, 660), (620, 704), (512, 716), (404, 704), (374, 660), (384, 600),
                (334, 520), (298, 420)]))

    # Pauldrons with outward spikes.
    for sign, seed in ((1, 52), (-1, 53)):
        X = lambda x, s=sign: 512 + s * (x - 512)
        near.add(A.chips(S([(X(410), 300), (X(310), 270), (X(206), 290), (X(132), 350), (X(112), 430),
                            (X(170), 474), (X(270), 456), (X(390), 424)]), 14, 8, seed=seed))
        for bx, by, h, ang0, w in ((160, 334, 126, -0.95, 38), (222, 294, 112, -0.55, 36),
                                   (290, 278, 80, -0.22, 28), (122, 414, 92, -1.4, 32)):
            ang = ang0 if sign > 0 else -ang0
            tx = X(bx) + np.sin(ang) * h; ty = by - np.cos(ang) * h
            near.add(S([(X(bx) - w / 2, by + 10), (tx, ty, "c"), (X(bx) + w / 2, by + 6)], n=10))

    # Arms hanging well clear of the waist; clawed left hand, cleaver in the right.
    near.add(A.stroke([(214, 440), (176, 560), (156, 660), (150, 730)], 1, n=12, cap=False,
                      profile=lambda t: 128 - 40 * t))
    near.add(A.ellipse(150, 760, 56, 48))
    for cx, ang in ((106, 2.0), (132, 1.8), (160, 1.6), (188, 1.42)):
        near.add(A.stroke([(cx, 780), (cx + np.cos(ang) * 46, 780 + np.sin(ang) * 58),
                           (cx + np.cos(ang + 0.35) * 92, 780 + np.sin(ang + 0.35) * 98)], 1, n=8,
                          cap=False, profile=lambda t: 24 * (1 - t) ** 0.8 + 1))
    near.add(A.stroke([(810, 440), (846, 560), (862, 640)], 1, n=12, cap=False, profile=lambda t: 128 - 36 * t))
    near.add(A.ellipse(866, 676, 54, 48))
    near.add(A.stroke([(866, 690), (872, 730)], 1, n=4, cap=False, profile=lambda t: 30))
    cleaver = S([(824, 730, "c"), (920, 726, "c"), (978, 790), (1004, 880), (1006, 972, "c"),
                 (930, 956), (874, 900), (846, 810)], n=12)
    near.add(A.chips(cleaver, 16, 9, seed=54, width=(10, 30)))

    # Head: angular, heavy-browed, tusked, sunk between the pauldrons.
    near.add(S([(452, 156), (512, 146), (572, 156), (602, 204), (598, 244), (580, 256), (566, 304),
                (540, 336), (512, 344), (484, 336), (458, 304), (444, 256), (426, 244), (422, 204)]))
    for sign in (1, -1):
        X = lambda x, s=sign: 512 + s * (x - 512)
        near.add(A.stroke([(X(470), 322), (X(446), 300), (X(436), 262)], 1, n=8, cap=False,
                          profile=lambda t: 18 * (1 - t) + 1))
        near.add(A.stroke([(X(442), 206), (X(362), 172), (X(272), 168), (X(204), 128), (X(180), 58),
                           (X(198), 14)], 1, n=14, cap=False, profile=lambda t: 62 * (1 - t) ** 0.9 + 2))
    # Ash crown: broken spikes radiating from the brow band, uneven, some snapped.
    rng = np.random.RandomState(55)
    tips = []
    near.add(S([(436, 186), (446, 150), (512, 140), (578, 150), (588, 186), (512, 176)]))
    for i, ang in enumerate(np.linspace(-0.75, 0.75, 9)):
        h = rng.uniform(70, 140) * (1.15 if i == 4 else 1)
        bx = 512 + np.sin(ang) * 76; by = 196 - np.cos(ang) * 50
        snapped = i in (2, 6)
        h = h * (0.55 if snapped else 1)
        tx = bx + np.sin(ang * 1.2) * h; ty = by - np.cos(ang * 1.2) * h
        w = 26 if i % 2 == 0 else 20
        nx, ny = np.cos(ang), np.sin(ang)
        if snapped:
            pts = [(bx - nx * w / 2, by - ny * w / 2), (tx - nx * 6, ty - 4, "c"), (tx + nx * 5, ty + 8, "c"),
                   (bx + nx * w / 2, by + ny * w / 2)]
        else:
            pts = [(bx - nx * w / 2, by - ny * w / 2), (tx, ty, "c"), (bx + nx * w / 2, by + ny * w / 2)]
        near.add(S(pts, n=10))
        tips.append((tx, ty))

    m_near = near.mask(); m_far = far.mask()
    body = A.union(m_near, m_far)
    shade = 1.0 - 0.2 * m_far * (1 - m_near)

    rng = np.random.RandomState(13)
    eyes = Layer().add(eye(480, 236, 40, 13, 0.4), eye(544, 236, 40, 13, -0.4)).mask()
    maw = Layer().add(A.stroke([(470, 306), (512, 296), (554, 306)], 1, n=10, cap=False,
                               profile=lambda t: A.taper(t, w=10, pa=0.5, pb=0.5)))
    for fx, d in ((488, 1), (536, -1)):
        maw.add(S([(fx - 5, 300), (fx + d * 2, 318, "c"), (fx + 5, 300)], n=6))
    maw = maw.mask()
    star = []
    for k in range(10):
        r = 46 if k % 2 == 0 else 14
        a = k * np.pi / 5 + 0.2
        star.append((512 + np.cos(a) * r * 0.8, 450 + np.sin(a) * r, "c"))
    core = Layer().add(S(star, n=4)).mask()
    vein = Layer()
    for st, ang, ln in (((512, 450), -0.5, 180), ((512, 450), 3.64, 180), ((512, 460), 0.8, 150),
                        ((512, 460), 2.34, 150), ((512, 480), 1.57, 190), ((164, 480), 1.62, 200),
                        ((852, 480), 1.5, 150), ((400, 720), 1.62, 190), ((620, 720), 1.52, 190)):
        vein.add(crack(rng, st, ang, ln, 7, branches=1, bend=0.4))
    embers = Layer()
    for i, (tx, ty) in enumerate(tips):
        if i in (2, 4, 6):
            embers.add(A.ellipse(tx, ty + 8, 4, 6, n=20))
    rng2 = np.random.RandomState(56)
    for st, ang in (((470, 170), -1.9), ((512, 166), -1.57), ((556, 170), -1.2)):
        embers.add(crack(rng2, st, ang, 60, 4, branches=1, bend=0.3))
    embers.add(A.stroke([(446, 168), (512, 160), (578, 168)], 3, 3))
    edge = Layer().add(A.stroke([(950, 776), (982, 876), (988, 960)], 6, 3))
    glow = np.maximum.reduce([
        A.glowify(eyes, halo_sigma=16, halo=0.85),
        A.glowify(maw, halo_sigma=8, halo=0.55),
        A.glowify(core, halo_sigma=30, halo=0.85),
        A.glowify(vein.mask() * body, halo_sigma=10, halo=0.4),
        A.glowify(embers.mask() * body, halo_sigma=10, halo=0.55),
        A.glowify(edge.mask() * body, halo_sigma=10, halo=0.5)])
    return {"emberlord": (body, shade, glow)}


def _tongue(x, y, h, w, bend, seed):
    """A flame tongue rising from (x, y): S-curved, wide base, needle tip."""
    rng = np.random.RandomState(seed)
    pts = [(x, y)]
    for i in range(1, 5):
        t = i / 4
        pts.append((x + bend * np.sin(t * 2.6 + rng.uniform(-0.3, 0.3)) * t, y - h * t))
    return A.stroke(pts, 1, n=10, cap=False, profile=lambda t: w * (1 - t) ** 1.1 + 0.5), pts


def flame_sprite():
    near = Layer(); fl = Layer()

    # Round coal body tapering into a curling wisp tail.
    near.add(A.ellipse(512, 470, 104, 112))
    near.add(A.stroke([(512, 520), (528, 620), (566, 690), (556, 750), (520, 772), (498, 752)], 1, n=12,
                      cap=False, profile=lambda t: 150 * (1 - t) ** 1.2 + 3))
    # Dark flame hair.
    inner = []
    for i, (x, h, w, b) in enumerate(((430, 130, 60, -40), (466, 200, 70, -30), (506, 250, 76, 20),
                                      (548, 190, 70, 40), (588, 130, 60, 46), (408, 80, 40, -50),
                                      (612, 86, 40, 50))):
        polys, pts = _tongue(x, 420, h, w, b, 60 + i)
        fl.add(polys)
        inner.append((pts, w))
    # Arms: left raised to throw, right low and curled.
    near.add(A.stroke([(430, 460), (370, 420), (340, 350), (346, 310)], 1, n=10, cap=False,
                      profile=lambda t: 40 - 22 * t))
    for a in (-2.3, -1.9, -1.5):
        near.add(A.stroke([(346, 312), (346 + np.cos(a) * 30, 312 + np.sin(a) * 30)], 1, n=4,
                          cap=False, profile=lambda t: 12 * (1 - t) + 1))
    near.add(A.stroke([(594, 470), (650, 512), (668, 560), (650, 586)], 1, n=10, cap=False,
                      profile=lambda t: 40 - 22 * t))
    for a in (1.9, 2.4, 2.9):
        near.add(A.stroke([(650, 586), (650 + np.cos(a) * 24, 586 + np.sin(a) * 24)], 1, n=4,
                          cap=False, profile=lambda t: 11 * (1 - t) + 1))
    body = A.union(near.mask(), fl.mask())

    eyes = Layer().add(eye(478, 470, 42, 26, 0.35), eye(546, 470, 42, 26, -0.35)).mask()
    mouth = Layer().add(S([(470, 522, "c"), (512, 536), (554, 518, "c"), (536, 544), (512, 552), (488, 546)], n=10)).mask()
    teeth = Layer()
    for tx, up in ((486, 0), (500, 1), (514, 0), (528, 1), (542, 0)):
        y0 = 524 if not up else 556
        teeth.add(S([(tx - 5, y0), (tx, y0 + (18 if not up else -18), "c"), (tx + 5, y0)], n=4))
    mouth = mouth * (1 - teeth.mask())
    cores = Layer()
    for pts, w in inner:
        sub = pts[:4]
        cores.add(A.stroke(sub, 1, n=10, cap=False, profile=lambda t, w=w: w * 0.38 * np.sin(np.pi * t) ** 0.7))
    orb = Layer().add(A.ellipse(340, 260, 40, 40)).mask()
    orb_tongues = Layer()
    for i, (dx, h, b) in enumerate(((-22, 70, -20), (0, 100, 12), (22, 64, 22))):
        polys, _ = _tongue(340 + dx, 250, h, 30, b, 80 + i)
        orb_tongues.add(polys)
    cracks = Layer()
    rng = np.random.RandomState(3)
    for st, ang in (((452, 420), 2.2), ((574, 426), 0.9)):
        cracks.add(crack(rng, st, ang, 70, 5, branches=1))
    glow = np.maximum.reduce([
        A.glowify(eyes, halo_sigma=12, halo=0.7),
        A.glowify(mouth, halo_sigma=8, halo=0.5),
        A.glowify(cores.mask() * body, halo_sigma=12, halo=0.5),
        A.glowify(np.maximum(orb, orb_tongues.mask()), halo_sigma=24, halo=0.9),
        A.glowify(cracks.mask() * body, halo_sigma=8, halo=0.35)])
    return {"flame_sprite": (body, None, glow)}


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
