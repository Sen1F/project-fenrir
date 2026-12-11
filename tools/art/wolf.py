"""Ash Wolf, head-on: idle fighting stance and lunge."""
import numpy as np

import artlib as A
from common import Layer, GROUND, eye, crack

S = A.spline
clamp = lambda v: float(np.clip(v, 0, 1))
CX = 512.0


def X(x, s):
    return CX + s * (x - CX)


def _paw(cx, cy, w, sign, spread=1.0, claw=14):
    """Front-facing paw: pad mass, four toes, claws pointing down."""
    polys = [S([(cx - w * 0.5, cy - w * 0.55), (cx + w * 0.5, cy - w * 0.55), (cx + w * 0.55, cy),
                (cx + w * 0.3, cy + w * 0.2), (cx - w * 0.3, cy + w * 0.2), (cx - w * 0.55, cy)])]
    for k, f in enumerate((-0.39, -0.13, 0.13, 0.39)):
        tx = cx + f * w * 1.05 * spread
        ty = cy + w * 0.12 + (0 if k in (1, 2) else -w * 0.06)
        polys.append(A.ellipse(tx, ty, w * 0.15, w * 0.17, n=30))
        polys.append(S([(tx - w * 0.07, ty + w * 0.08), (tx + f * w * 0.25, ty + w * 0.17 + claw, "c"),
                        (tx + w * 0.07, ty + w * 0.08)], n=8))
    return polys


def _teeth(top_y, bot_y, xl, xr, fang, small=4):
    """Fangs and incisors as polygons (dark against the glowing maw)."""
    polys = []
    for x, d in ((xl, 1), (xr, -1)):  # upper fangs
        polys.append(S([(x - fang * 0.3, top_y - 4), (x + d * fang * 0.12, top_y + fang, "c"),
                        (x + fang * 0.3, top_y - 4)], n=8))
    for x, d in ((xl + fang * 0.15, 1), (xr - fang * 0.15, -1)):  # lower fangs
        polys.append(S([(x - fang * 0.26, bot_y + 4), (x + d * fang * 0.1, bot_y - fang * 0.8, "c"),
                        (x + fang * 0.26, bot_y + 4)], n=8))
    xs = np.linspace(xl + fang * 0.45, xr - fang * 0.45, small)
    step = (xs[1] - xs[0]) if small > 1 else 8
    for x in xs:
        polys.append(S([(x - step * 0.45, top_y - 3), (x, top_y + step * 0.75, "c"), (x + step * 0.45, top_y - 3)], n=6))
        polys.append(S([(x - step * 0.45, bot_y + 3), (x, bot_y - step * 0.6, "c"), (x + step * 0.45, bot_y + 3)], n=6))
    return polys


def ash_wolf():
    torso = Layer(); head = Layer(); legs = Layer(); far = Layer(); ears = Layer()

    # Shoulders hunched high either side of a low head; hackles bristling.
    t = S([(326, 572), (304, 474), (316, 396), (354, 358), (404, 370), (450, 404), (512, 420),
           (574, 404), (620, 370), (670, 358), (708, 396), (720, 474), (698, 572), (650, 646),
           (596, 704), (512, 726), (428, 704), (374, 646)])
    hack = lambda x, y: clamp((430 - y) / 60) * (0.5 + 0.5 * clamp((abs(x - CX) - 60) / 100))
    torso.add(t, A.tufts(t, 8, 30, 11, seed=11, flow=(0, -1), flow_k=0.25, weight=hack, curl=0.45))
    sides = lambda x, y: clamp((y - 430) / 40) * clamp((660 - y) / 40) * clamp((abs(x - CX) - 200) / 30) * 0.6
    torso.add(A.tufts(t, 16, 26, 12, seed=12, flow=(0, 1), flow_k=0.8, weight=sides))

    # Chest ruff hanging below the jaw.
    ruff = S([(420, 640), (512, 664), (604, 640), (612, 720), (572, 790), (512, 812), (452, 790), (412, 720)])
    torso.add(ruff, A.tufts(ruff, 11, 40, 14, seed=13, flow=(0, 1), flow_k=1.2,
                            weight=lambda x, y: clamp((y - 700) / 40)))

    # Head: narrow wedge, cheek ruff, muzzle foreshortened down toward the viewer.
    h = S([(458, 432), (512, 422), (566, 432), (602, 468), (622, 518), (604, 566), (574, 598),
           (560, 642), (548, 700), (530, 742), (512, 750), (494, 742), (476, 700), (464, 642),
           (450, 598), (420, 566), (402, 518), (422, 468)])
    cheek = lambda x, y: clamp((abs(x - CX) - 70) / 30) * clamp((y - 470) / 30) * clamp((610 - y) / 30)
    head.add(h, A.tufts(h, 9, 34, 11, seed=14, flow=(0, 0.6), flow_k=0.9, weight=cheek, curl=0.3))
    # Ears laid back and flared: tall, pointed, clear of the shoulders.
    for s, tip in ((1, (382, 306)), (-1, (386, 302))):
        e = S([(X(448, s), 470), (X(428, s), 424), (X(402, s), 366), tuple([X(tip[0], s), tip[1], "c"]),
               (X(424, s), 346), (X(460, s), 396), (X(482, s), 442)], n=16)
        ears.add(e)
    # Muzzle wedge in front of the face, nose at its tip just above the maw.
    muzzle = Layer().add(S([(488, 520), (512, 512), (536, 520), (552, 576), (550, 616), (530, 632),
                            (512, 636), (494, 632), (474, 616), (472, 576)], n=14),
                         A.ellipse(512, 622, 26, 16, n=40))

    # Forelegs planted wide: long, lean, elbows feathered.
    for s, seed in ((1, 17), (-1, 18)):
        l = S([(X(314, s), 520), (X(296, s), 640), (X(294, s), 760), (X(298, s), 862), (X(294, s), 900),
               (X(346, s), 900), (X(342, s), 862), (X(344, s), 790), (X(356, s), 700), (X(380, s), 620),
               (X(374, s), 540)])
        legs.add(l, A.tufts(l, 10, 24, 9, seed=seed, flow=(0, 1), flow_k=1.0,
                            weight=lambda x, y, s=s: clamp((s * (CX - x) - 230) / 20) * clamp((y - 600) / 30)
                            * clamp((740 - y) / 40)))
        legs.add(_paw(X(318, s), 928, 80, s))

    # Hind legs, far back between the forelegs; tail held out stiff to one side.
    for s in (1, -1):
        far.add(A.stroke([(X(452, s), 760), (X(446, s), 850), (X(450, s), 912)], 1, n=8, cap=False,
                         profile=lambda t: 44 - 14 * t))
        far.add(_paw(X(450, s), 930, 52, s, claw=6))
    tail = A.stroke([(690, 590), (752, 640), (796, 712), (816, 790), (818, 860)], 1, n=12, cap=False,
                    profile=lambda t: 30 + 46 * np.sin(np.pi * min(0.15 + t, 1)) ** 0.7 * (1 - 0.7 * t))
    far.add(tail[0], A.tufts(tail[0], 7, 18, 10, seed=23, flow=(0.3, 1), flow_k=0.7, curl=0.4))

    m_torso, m_head, m_legs, m_far, m_ears = (L.mask() for L in (torso, head, legs, far, ears))
    m_muz = muzzle.mask()
    near = A.union(m_torso, m_head, m_legs, m_ears)
    body = A.union(near, m_far)
    # Keep overlapping parts readable: thin gaps round the head, muzzle and forelegs.
    body = body * A.separation(m_head, m_torso, 3.0, 0.5) * A.separation(m_legs, m_torso, 3.0, 0.45) \
        * A.separation(m_muz, m_head, 2.5, 0.45)
    shade = 1.0 - 0.2 * m_far * (1 - near)

    # --- glow: eyes locked on the viewer, glowing maw behind dark teeth, ember seams.
    eyes = Layer().add(eye(466, 502, 44, 16, 0.38), eye(558, 502, 44, 16, -0.38)).mask()
    maw = Layer().add(S([(470, 634), (512, 644), (554, 634), (548, 690), (512, 714), (476, 690)], n=12)).mask()
    teeth = Layer().add(_teeth(636, 708, 482, 542, 30, small=4)).mask()
    maw = maw * (1 - teeth)
    rng = np.random.RandomState(7)
    g = Layer()
    for st, ang, ln in (((356, 376), 1.35, 140), ((668, 376), 1.8, 140), ((318, 640), 1.6, 160),
                        ((706, 640), 1.54, 160), ((512, 440), -1.57, 1)):
        if ln > 1:
            g.add(crack(rng, st, ang, ln, 6, branches=1, bend=0.35))
    cracks = g.mask() * body * (1 - m_head)
    glow = np.maximum.reduce([A.glowify(eyes, halo_sigma=14, halo=0.8),
                              A.glowify(maw, halo_sigma=10, halo=0.5),
                              A.glowify(cracks, halo_sigma=8, halo=0.35) * 0.85])
    # Teeth stay dark in front of the maw light.
    glow = glow * (1 - teeth * 0.95)
    return {"ash_wolf": (body, shade, glow)}


def ash_wolf_attack():
    torso = Layer(); head = Layer(); legs = Layer(); far = Layer(); ears = Layer()

    # Lunging: shoulders bunched behind a raised head, forepaws coming at the viewer.
    t = S([(344, 520), (330, 420), (354, 340), (404, 312), (456, 336), (512, 346), (568, 336),
           (620, 312), (670, 340), (694, 420), (680, 520), (636, 620), (590, 716), (552, 790),
           (512, 806), (472, 790), (434, 716), (388, 620)])
    hack = lambda x, y: clamp((380 - y) / 50) * clamp((abs(x - CX) - 70) / 60)
    torso.add(t, A.tufts(t, 8, 32, 11, seed=31, flow=(0, -1), flow_k=0.25, weight=hack, curl=0.45))
    ruff = S([(440, 700), (512, 718), (584, 700), (592, 770), (556, 840), (512, 862), (468, 840), (432, 770)])
    torso.add(ruff, A.tufts(ruff, 9, 38, 13, seed=32, flow=(0, 1), flow_k=1.2,
                            weight=lambda x, y: clamp((y - 770) / 40)))

    # Wedge head, jaws thrown wide: upper jaw and nose on top, lower jaw hanging below.
    h = S([(452, 342), (512, 330), (572, 342), (616, 380), (648, 436), (626, 490), (600, 524),
           (592, 560), (574, 620), (552, 690), (530, 734), (512, 742), (494, 734), (472, 690),
           (450, 620), (432, 560), (424, 524), (398, 490), (376, 436), (408, 380)])
    cheek = lambda x, y: clamp((abs(x - CX) - 90) / 30) * clamp((y - 400) / 30) * clamp((540 - y) / 30)
    head.add(h, A.tufts(h, 8, 34, 11, seed=33, flow=(0, 0.5), flow_k=0.9, weight=cheek, curl=0.3))
    # Ears pinned flat back, sweeping out past the skull.
    for s, tip in ((1, (310, 300)), (-1, (306, 294))):
        e = S([(X(446, s), 404), (X(402, s), 372), tuple([X(tip[0], s), tip[1], "c"]), (X(380, s), 312),
               (X(430, s), 322), (X(476, s), 350)], n=16)
        ears.add(e)

    muzzle = Layer().add(S([(488, 440), (512, 432), (536, 440), (556, 488), (554, 520), (532, 534),
                            (512, 538), (492, 534), (470, 520), (468, 488)], n=14),
                         A.ellipse(512, 522, 30, 17, n=40))

    # Forepaws reaching forward at the lower sides of the head, claws spread.
    for s, py in ((1, 672), (-1, 660)):
        legs.add(A.stroke([(X(404, s), 470), (X(362, s), 560), (X(330, s), py - 40)], 1, n=10, cap=False,
                          profile=lambda t: 92 - 6 * t))
        legs.add(_paw(X(318, s), py, 106, s, spread=1.15, claw=22))

    # Hind legs driving off the ground (the tail is hidden behind the body head-on).
    for s in (1, -1):
        far.add(A.stroke([(X(472, s), 820), (X(458, s), 890), (X(450, s), 944)], 1, n=8, cap=False,
                         profile=lambda t: 46 - 14 * t))
        far.add(_paw(X(450, s), GROUND - 16, 58, s, claw=6))

    m_torso, m_head, m_legs, m_far, m_ears = (L.mask() for L in (torso, head, legs, far, ears))
    m_muz = muzzle.mask()
    near = A.union(m_torso, m_head, m_legs, m_ears)
    body = A.union(near, m_far)
    body = body * A.separation(m_head, A.union(m_torso, m_ears), 3.0, 0.5) \
        * A.separation(m_legs, A.union(m_torso, m_head), 3.0, 0.55) * A.separation(m_muz, m_head, 2.5, 0.45)
    shade = 1.0 - 0.2 * m_far * (1 - near)

    eyes = Layer().add(eye(462, 420, 50, 18, 0.42), eye(562, 420, 50, 18, -0.42)).mask()
    maw = Layer().add(S([(444, 548), (482, 530), (512, 526), (542, 530), (580, 548), (568, 620),
                         (548, 682), (512, 698), (476, 682), (456, 620)], n=12)).mask()
    teeth = Layer().add(_teeth(532, 692, 474, 550, 60, small=4)).mask()
    maw = maw * (1 - teeth)
    rng = np.random.RandomState(8)
    g = Layer()
    for st, ang, ln in (((404, 330), 1.2, 140), ((620, 330), 1.95, 140), ((380, 520), 2.0, 100),
                        ((644, 520), 1.14, 100)):
        g.add(crack(rng, st, ang, ln, 7, branches=1, bend=0.35))
    cracks = g.mask() * body * (1 - m_head) * (1 - m_legs)
    glow = np.maximum.reduce([A.glowify(eyes, halo_sigma=16, halo=0.9),
                              A.glowify(maw, halo_sigma=16, halo=0.6),
                              A.glowify(cracks, halo_sigma=8, halo=0.4) * 0.9])
    glow = glow * (1 - teeth * 0.95)
    # Closer than idle: scale up about the ground point on the centre line.
    return {"ash_wolf_attack": _scale_pose(body, shade, glow, 1.14)}


def _scale_pose(body, shade, glow, k):
    """Scale an image about (CX, GROUND) so the feet and centre line stay put."""
    n = body.shape[0]
    out = []
    for img in (body, shade, glow):
        if img is None:
            out.append(None)
            continue
        size = int(round(n * k))
        big = A.resize(img, size, size)
        ox = int(round(CX * k - CX)); oy = int(round(GROUND * k - GROUND))
        out.append(big[oy:oy + n, ox:ox + n].copy())
    if out[1] is not None:
        out[1] = np.where(out[0] > 0.002, out[1], 1.0)
    return tuple(out)


def frames():
    """Lunge frames. The wind-up coils low; a side wind-up leans and steps to that side."""
    idle = ash_wolf()["ash_wolf"]
    lunge = ash_wolf_attack()["ash_wolf_attack"]
    f = {"ash_wolf": idle}

    def hot(pose, k=1.3):
        b, sh, g = pose
        return b, sh, A.glow_k(g, k, 10)

    f["ash_wolf_windup_center"] = hot(A.warp_pose(idle, sx=1.05, sy=0.9))
    f["ash_wolf_windup_left"] = hot(A.warp_pose(idle, rot=-6, dx=-44, sx=1.03, sy=0.92))
    f["ash_wolf_windup_right"] = hot(A.warp_pose(idle, rot=6, dx=44, sx=1.03, sy=0.92))
    f["ash_wolf_strike_center"] = lunge
    f["ash_wolf_strike_left"] = A.warp_pose(lunge, rot=-7, dx=-64)
    f["ash_wolf_strike_right"] = A.warp_pose(lunge, rot=7, dx=64)
    b, sh, g = A.warp_pose(idle, sy=0.96)
    f["ash_wolf_recover"] = (b, sh, A.glow_k(g, 0.55))
    b, sh, g = A.warp_pose(idle, rot=-4, dx=-16, sx=0.93, sy=0.93)
    f["ash_wolf_stagger"] = (b, sh, A.glow_k(g, 0.45))
    f["ash_wolf_attack"] = lunge
    return f
