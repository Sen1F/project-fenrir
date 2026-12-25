"""Revenant (idle and attack) and the attack poses for the stag, sprite and wisp."""
import math

import numpy as np

import artlib as A
from common import Layer, N, GROUND, eye, crack, scale_pose
from creatures import _antler, _tongue

S = A.spline
clamp = lambda v: float(np.clip(v, 0, 1))


# ----------------------------------------------------------------- revenant

def _greatsword(hand, ang, length, seed):
    """Notched greatsword gripped at `hand`, blade pointing along `ang` (radians, y down).
    Returns (polys, rune_polys, edge_line_points)."""
    c, s = math.cos(ang), math.sin(ang)

    def T(pts):
        out = []
        for p in pts:
            x, y = p[0], p[1]
            q = (hand[0] + c * x - s * y, hand[1] + s * x + c * y)
            out.append(q + tuple(p[2:]))
        return out

    L = length
    polys = [A.ellipse(*T([(-74, 0)])[0], 18, 18),
             S(T([(-64, -11, "c"), (30, -11, "c"), (30, 11, "c"), (-64, 11, "c")]), n=4),
             S(T([(30, -70, "c"), (54, -64, "c"), (54, 64, "c"), (30, 70, "c")]), n=4)]
    blade = S(T([(54, -27, "c"), (L - 130, -28), (L - 44, -22), (L, 0, "c"), (L - 44, 20), (L - 130, 27),
                 (54, 26, "c")]), n=10)
    polys.append(A.chips(blade, 12, 8, seed=seed, width=(10, 24)))
    runes = []
    for x in np.arange(96, L - 70, 46):
        runes += A.stroke(T([(x, -8), (x + 14, 8)]), 5, 5) + A.stroke(T([(x, 8), (x + 20, -6)]), 5, 5)
    runes += A.stroke(T([(70, 0), (L - 60, 0)]), 4, 1, smooth=False)
    return polys, runes


def _claw_hand(cx, cy, r, angles, ln, w=16):
    polys = [A.ellipse(cx, cy, r, r * 0.9)]
    for a in angles:
        p0 = (cx + math.cos(a) * r * 0.8, cy + math.sin(a) * r * 0.8)
        polys += A.stroke([p0, (p0[0] + math.cos(a) * ln * 0.55, p0[1] + math.sin(a) * ln * 0.55),
                           (p0[0] + math.cos(a + 0.3) * ln, p0[1] + math.sin(a + 0.3) * ln)], 1, n=8,
                          cap=False, profile=lambda t: w * (1 - t) ** 0.8 + 1)
    return polys


def _revenant(hands, ang, length, left_hand=None, hood_dy=14, glow=1.0, blade_hot=False, two_hand=True):
    """Revenant posed by its sword: `hands` grip point, blade angle and length.
    left_hand=(x, y, claw_angles) frees the left hand as a raised claw instead of gripping."""
    near = Layer(); far = Layer(); runes = Layer()

    robe = S([(372, 330), (512, 316), (652, 330), (694, 380), (680, 520), (696, 680),
              (732, 820), (760, 884), (640, 896), (512, 900), (384, 896), (264, 884),
              (292, 820), (328, 680), (344, 520), (330, 380)])
    robe = A.fur(robe, 62, 36, seed=41, lean=0.3, weight=lambda x, y: clamp((y - 850) / 30),
                 flow=(0, 1), jitter=0.7, sharp=1.2)
    near.add(robe, A.tufts(robe, 48, 20, 12, seed=42, flow=(0, 1), flow_k=1.4,
                           weight=lambda x, y: clamp((y - 440) / 60) * clamp((830 - y) / 40) * 0.7))
    hood = S([(432, 334), (436, 262), (452, 198), (488, 152), (530, 124), (568, 106),
              (600, 90, "c"), (584, 138), (594, 196), (600, 262), (596, 334), (512, 350)])
    near.add(A.transform(A.wobble(hood, 2.5, 3, seed=43), dy=hood_dy, sx=1.06, ox=512, oy=330))
    for sign, seed in ((1, 44), (-1, 45)):
        X = lambda x, s=sign: 512 + s * (x - 512)
        m = S([(X(440), 318), (X(380), 296), (X(320), 306), (X(276), 344), (X(262), 404),
               (X(296), 436), (X(360), 424), (X(430), 400)])
        near.add(A.chips(m, 12, 9, seed=seed, width=(14, 30)))
        for bx, by, h, a in ((316, 308, 74, -0.55), (368, 296, 46, -0.2)):
            an = a if sign > 0 else -a
            tx = X(bx) + np.sin(an) * h; ty = by - np.cos(an) * h
            near.add(S([(X(bx) - 15, by + 10), (tx, ty, "c"), (X(bx) + 15, by + 6)], n=10))

    def arm(shoulder, hand, bend, seed, w0=84, w1=54):
        mx, my = (shoulder[0] + hand[0]) / 2, (shoulder[1] + hand[1]) / 2
        dx, dy = hand[0] - shoulder[0], hand[1] - shoulder[1]
        L = math.hypot(dx, dy) + 1e-6
        elbow = (mx - dy / L * bend, my + dx / L * bend)
        a_ = A.stroke([shoulder, elbow, hand], 1, n=12, cap=False, profile=lambda t: w0 + (w1 - w0) * t)
        return [a_[0]] + A.tufts(a_[0], 22, 26, 12, seed=seed, flow=(0, 1), flow_k=1.6, weight=lambda x, y: 0.7)

    ls, rs = (300, 390), (714, 382)
    if left_hand is None:
        near.add(arm(ls, hands, -60 if hands[0] > 512 else 60, 46))
    else:
        lx, ly, claws = left_hand
        near.add(arm(ls, (lx, ly), 50, 46))
        near.add(_claw_hand(lx, ly + 8, 36, claws, 84))
    if two_hand or left_hand is not None:
        near.add(arm(rs, hands, 60 if hands[0] < 512 else -60, 47))
    near.add(A.ellipse(hands[0], hands[1], 46, 38))
    sw, rn = _greatsword(hands, ang, length, 48)
    near.add(sw)
    runes.add(rn)
    for x in (450, 574):
        far.add(S([(x - 30, GROUND - 76), (x + 30, GROUND - 76), (x + 40, GROUND - 20), (x + 46, GROUND),
                   (x - 46, GROUND), (x - 40, GROUND - 20)], n=10))

    m_near = near.mask(); m_far = far.mask()
    body = A.union(m_near, m_far)
    shade = 1.0 - 0.18 * m_far * (1 - m_near)

    rng = np.random.RandomState(9)
    ey = 248 + hood_dy
    eyes = Layer().add(eye(494, ey, 32, 11, 0.3), eye(552, ey - 4, 32, 11, -0.3)).mask()
    g = Layer()
    for st, a_, ln in (((330, 340), 0.7, 110), ((690, 340), 2.4, 110), ((512, 420), 1.57, 300)):
        g.add(crack(rng, st, a_, ln, 7, branches=2, bend=0.35))
    blade_glow = runes.mask() * body
    if blade_hot:  # the whole edge burns mid-swing
        c, s_ = math.cos(ang), math.sin(ang)
        edge = A.stroke([(hands[0] + c * 60, hands[1] + s_ * 60),
                         (hands[0] + c * (length - 10), hands[1] + s_ * (length - 10))], 30, 6, smooth=False)
        blade_glow = np.maximum(blade_glow, Layer().add(edge).mask() * body * 0.85)
    out = np.maximum.reduce([A.glowify(eyes, halo_sigma=14, halo=min(0.8 * glow, 1)),
                             A.glowify(g.mask() * body, halo_sigma=10, halo=0.4) * min(glow, 1.2),
                             A.glowify(blade_glow, halo_sigma=12, halo=min(0.5 * glow, 0.9))])
    return body, shade, np.clip(out * min(glow, 1.0) if glow < 1 else out, 0, 1)


def ash_revenant():
    """All combat frames. Strike side is where the blow comes from, as the player sees it."""
    up_r, up_l = math.atan2(-200, 220), math.atan2(-200, -220)
    claws_up = (-2.6, -2.1, -1.65, -1.2)
    f = {}
    f["ash_revenant"] = _revenant((800, 590), math.atan2(360, 110), 370, left_hand=(232, 582, claws_up),
                                  two_hand=False)
    f["ash_revenant_windup_right"] = _revenant((724, 258), up_r, 330, glow=1.25)
    f["ash_revenant_windup_left"] = _revenant((300, 258), up_l, 330, glow=1.25)
    f["ash_revenant_windup_center"] = _revenant((660, 128), math.atan2(-24, -400), 440, hood_dy=40, glow=1.25)
    f["ash_revenant_strike_right"] = _revenant((610, 500), math.pi + 0.18, 420, glow=1.4, blade_hot=True)
    f["ash_revenant_strike_left"] = _revenant((414, 500), -0.18, 420, glow=1.4, blade_hot=True)
    f["ash_revenant_strike_center"] = _revenant((512, 430), math.pi / 2, 470, hood_dy=34, glow=1.4,
                                                blade_hot=True)
    f["ash_revenant_recover"] = _revenant((850, 506), math.pi / 2, 450, left_hand=(236, 690, (1.2, 1.5, 1.8, 2.1)),
                                          hood_dy=44, glow=0.6, two_hand=False)
    f["ash_revenant_stagger"] = A.warp_pose(f["ash_revenant"], rot=-4.0, dx=-18, sx=0.95, sy=0.95)
    f["ash_revenant_stagger"] = (f["ash_revenant_stagger"][0], f["ash_revenant_stagger"][1],
                                 A.glow_k(f["ash_revenant_stagger"][2], 0.5))
    f["ash_revenant_attack"] = f["ash_revenant_strike_center"]
    return f


# ---------------------------------------------------------------- stag charge

def _stag_charge(k, eyes_k=1.0, hot=1.0):
    near = Layer(); far = Layer(); ant = Layer()
    hy = 236  # how far the head has dropped from its idle height

    # Antlers lowered: the idle rack, dropped with the head and swung out to spread wide.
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
             (0.82, [(258, 112), (230, 74 + d)], 0.7)], w0=50, seed=j)
        bx = 512 + sign * (484 - 512)
        rot = -sign * 0.26
        sq = 0.8  # tipped toward the viewer: the rack foreshortens vertically

        def place(P, bx=bx, rot=rot):
            P = A.transform(P, rot=rot, ox=bx, oy=300)
            P[:, 1] = 300 + (P[:, 1] - 300) * sq + hy
            return P
        ant.add([place(p) for p in polys])
        tipsets += [tuple(place(np.array([t]))[0]) for t in tips]

    # Narrow withers just showing above the lowered head.
    withers = S([(452, 480), (512, 452), (572, 480), (592, 540), (574, 600), (450, 600), (432, 540)])
    near.add(withers, A.tufts(withers, 10, 22, 9, seed=71, flow=(0, -1), flow_k=0.3,
                              weight=lambda x, y: clamp((500 - y) / 30)))
    # Deep narrow chest at standing height; the lowered face hangs in front of it.
    near.add(S([(436, 570), (512, 556), (588, 570), (610, 640), (590, 700), (512, 718), (434, 700), (414, 640)]))
    head = S([(468, 530), (512, 520), (556, 530), (578, 566), (570, 616), (552, 670), (540, 724),
              (526, 756), (512, 762), (498, 756), (484, 724), (472, 670), (454, 616), (446, 566)])
    near.add(head)
    for sign in (1, -1):
        X = lambda x, s=sign: 512 + s * (x - 512)
        near.add(S([(X(456), 560), (X(404), 548), (X(350), 556, "c"), (X(398), 584), (X(452), 592)], n=16))

    def leg(pts, wtop):
        def prof(t):
            return wtop + (15 - wtop) * min(t / 0.45, 1) ** 0.7 + 7 * np.exp(-((t - 0.5) / 0.05) ** 2)
        return A.stroke(pts, 1, n=10, cap=False, profile=prof)

    def hoof(x, y):
        return S([(x - 10, y - 30), (x + 10, y - 30), (x + 15, y, "c"), (x + 1, y - 2), (x, y - 8, "c"),
                  (x - 1, y - 2), (x - 15, y, "c")], n=8)

    # One foreleg driving, the other folded up mid-stride; hind legs far back.
    near.add(leg([(458, 690), (446, 790), (470, 846), (448, 890)], 52), hoof(448, 914))
    near.add(leg([(566, 690), (578, 820), (582, GROUND - 26)], 52), hoof(582, GROUND))
    far.add(leg([(430, 720), (422, 830), (426, 912)], 38), hoof(426, 936))
    far.add(leg([(596, 720), (604, 830), (602, 910)], 38), hoof(602, 934))

    m_near = near.mask(); m_ant = ant.mask(); m_far = far.mask()
    body = A.union(m_near, m_ant, m_far)
    body = body * A.separation(Layer().add(head).mask(), m_near, 2.5, 0.4)
    shade = 1.0 - 0.22 * m_far * (1 - m_near) * (1 - m_ant)

    g_eyes = Layer().add(A.ellipse(476, 598, 12, 6, rot=0.3), A.ellipse(548, 598, 12, 6, rot=-0.3)).mask()
    blaze = Layer().add(A.stroke([(512, 540), (510, 562), (512, 586)], 1, n=8, cap=False,
                                 profile=lambda t: A.taper(t, w=10))).mask()
    tips = Layer()
    for tx, ty in tipsets:
        tips.add(A.ellipse(tx, ty, 8, 8, n=24))
    glow = np.maximum.reduce([
        A.glowify(g_eyes, halo_sigma=10, halo=0.7) * min(eyes_k, 1),
        A.glowify(blaze, halo_sigma=10, halo=0.55),
        A.glowify(tips.mask(), halo_sigma=14, halo=0.9)])
    return scale_pose(body, shade, A.glow_k(glow, hot, 10 if hot > 1 else 0), k)


def ember_stag_frames(idle):
    """Charge frames. The stag only charges head-on; the side frames lean the charge."""
    f = {"ember_stag": idle}
    wind = _stag_charge(1.0, hot=1.15)
    hit = _stag_charge(1.05, hot=1.3)
    f["ember_stag_windup_center"] = wind
    f["ember_stag_windup_left"] = A.warp_pose(wind, rot=-4, dx=-30)
    f["ember_stag_windup_right"] = A.warp_pose(wind, rot=4, dx=30)
    f["ember_stag_strike_center"] = hit
    f["ember_stag_strike_left"] = A.warp_pose(hit, rot=-3, dx=-24)
    f["ember_stag_strike_right"] = A.warp_pose(hit, rot=3, dx=24)
    b, sh, g = A.warp_pose(idle, sy=0.98)
    f["ember_stag_recover"] = (b, sh, A.glow_k(g, 0.6))
    b, sh, g = A.warp_pose(idle, rot=-4, dx=-16, sx=0.95, sy=0.95)
    f["ember_stag_stagger"] = (b, sh, A.glow_k(g, 0.45))
    f["ember_stag_attack"] = hit
    return f


# -------------------------------------------------------------- sprite throw

RAISED_L = ([(430, 460), (370, 420), (340, 350), (346, 310)], (346, 312), (-2.3, -1.9, -1.5))
RAISED_R = ([(594, 460), (654, 420), (684, 350), (678, 310)], (678, 312), (-1.64, -1.24, -0.84))
LOW_R = ([(594, 470), (650, 512), (668, 560), (650, 586)], (650, 586), (1.9, 2.4, 2.9))
LOW_L = ([(430, 470), (374, 512), (356, 560), (374, 586)], (374, 586), (1.24, 0.74, 0.24))
FLUNG_R = ([(594, 450), (660, 400), (702, 330), (716, 296)], (716, 298), (-1.9, -1.4, -0.9))
FLUNG_L = ([(430, 450), (364, 400), (322, 330), (308, 296)], (308, 298), (-2.24, -1.74, -1.24))
THROW_L = ([(440, 500), (410, 560), (400, 590)], None, ())
THROW_R = ([(584, 500), (614, 560), (624, 590)], None, ())
THROW_C = ([(470, 520), (500, 580)], None, ())


def _sprite(arms, orb=None, hair=1.0, lean=0.0, mouth="grin", glow=1.0, thrown=False):
    """Flame sprite posed by its arms and the fireball (x, y, r); `lean` bends the hair."""
    near = Layer(); fl = Layer()
    near.add(A.ellipse(512, 470, 104 + 4 * thrown, 112))
    near.add(A.stroke([(512, 520), (528 + 12 * thrown, 620), (566 + 14 * thrown, 690), (556, 750),
                       (520, 772), (498, 752)], 1, n=12, cap=False, profile=lambda t: 150 * (1 - t) ** 1.2 + 3))
    inner = []
    for i, (x, h, w, b) in enumerate(((430, 130, 60, -40), (466, 200, 70, -30), (506, 250, 76, 20),
                                      (548, 190, 70, 40), (588, 130, 60, 46), (408, 80, 40, -50),
                                      (612, 86, 40, 50))):
        polys, pts = _tongue(x, 420, h * hair, w, b + lean, 60 + i)
        fl.add(polys)
        inner.append((pts, w))
    for pts, hand, claws in arms:
        near.add(A.stroke(pts, 1, n=10, cap=False, profile=lambda t: 40 - 22 * t if len(pts) > 3 else 44 - 10 * t))
        if hand is not None:
            for a_ in claws:
                near.add(A.stroke([hand, (hand[0] + np.cos(a_) * 28, hand[1] + np.sin(a_) * 28)], 1, n=4,
                                  cap=False, profile=lambda t: 12 * (1 - t) + 1))
    body = A.union(near.mask(), fl.mask())

    big = mouth == "open"
    eyes = Layer().add(eye(478, 466 if big else 470, 44 if big else 42, 28 if big else 26, 0.38),
                       eye(546, 466 if big else 470, 44 if big else 42, 28 if big else 26, -0.38)).mask()
    if big:
        m = Layer().add(S([(468, 516, "c"), (512, 528), (556, 512, "c"), (544, 556), (512, 572), (480, 558)], n=10)).mask()
        teeth = Layer()
        for tx, up in ((484, 0), (498, 1), (512, 0), (526, 1), (540, 0)):
            y0 = 520 if not up else 566
            teeth.add(S([(tx - 5, y0), (tx, y0 + (16 if not up else -16), "c"), (tx + 5, y0)], n=4))
    else:
        m = Layer().add(S([(470, 522, "c"), (512, 536), (554, 518, "c"), (536, 544), (512, 552), (488, 546)], n=10)).mask()
        teeth = Layer()
        for tx, up in ((486, 0), (500, 1), (514, 0), (528, 1), (542, 0)):
            y0 = 524 if not up else 556
            teeth.add(S([(tx - 5, y0), (tx, y0 + (18 if not up else -18), "c"), (tx + 5, y0)], n=4))
    mouth_m = m * (1 - teeth.mask())
    cores = Layer()
    for pts, w in inner:
        cores.add(A.stroke(pts[:4], 1, n=10, cap=False, profile=lambda t, w=w: w * 0.38 * np.sin(np.pi * t) ** 0.7))
    parts = [A.glowify(eyes, halo_sigma=12, halo=0.75),
             A.glowify(mouth_m, halo_sigma=8 + 2 * big, halo=0.5 + 0.1 * big),
             A.glowify(cores.mask() * body, halo_sigma=12, halo=0.5) * min(glow, 1)]
    if orb is not None:
        ox, oy, r = orb
        o = Layer().add(A.ellipse(ox, oy, r, r))
        rng = np.random.RandomState(81)
        if thrown:  # flames streaming back behind the ball as it flies
            for i in range(9):
                a_ = -2.4 + i * 0.28
                base = (ox + np.cos(a_) * r * 0.76, oy + np.sin(a_) * r * 0.76)
                polys, _ = _tongue(base[0], base[1], rng.uniform(0.65, 1.3) * r, r * 0.5, rng.uniform(-20, 20), 90 + i)
                o.add([A.transform(q, rot=a_ + np.pi / 2, ox=base[0], oy=base[1]) for q in polys])
            core = Layer().add(A.ellipse(ox, oy, r * 0.56, r * 0.56)).mask()
            parts += [np.clip(A.blur(o.mask(), 3) * 0.85, 0, 1), A.glowify(A.blur(core, 14), halo_sigma=40, halo=0.9)]
        else:
            for i, (dx, h, b_) in enumerate(((-0.55, 1.75, -20), (0, 2.5, 12), (0.55, 1.6, 22))):
                polys, _ = _tongue(ox + dx * r, oy - r * 0.25, h * r, r * 0.75, b_, 80 + i)
                o.add(polys)
            parts.append(A.glowify(o.mask(), halo_sigma=24 * r / 40, halo=0.9))
    g = np.maximum.reduce(parts)
    return body, None, np.clip(g * glow, 0, 1) if glow < 1 else g


def flame_sprite_frames():
    f = {}
    f["flame_sprite"] = _sprite([RAISED_L, LOW_R], orb=(340, 260, 40))
    f["flame_sprite_windup_left"] = _sprite([RAISED_L, LOW_R], orb=(340, 254, 54), hair=1.15, lean=-20, mouth="open")
    f["flame_sprite_windup_right"] = _sprite([LOW_L, RAISED_R], orb=(684, 254, 54), hair=1.15, lean=20, mouth="open")
    f["flame_sprite_windup_center"] = _sprite([RAISED_L, RAISED_R], orb=(512, 216, 54), hair=1.1, mouth="open")
    f["flame_sprite_strike_left"] = scale_pose(*_sprite([THROW_L, FLUNG_R], orb=(392, 612, 92), hair=1.2, lean=40,
                                                        mouth="open", thrown=True), 1.12, ay=772)
    f["flame_sprite_strike_right"] = scale_pose(*_sprite([THROW_R, FLUNG_L], orb=(632, 612, 92), hair=1.2, lean=-40,
                                                         mouth="open", thrown=True), 1.12, ay=772)
    f["flame_sprite_strike_center"] = scale_pose(*_sprite([THROW_C, FLUNG_L, FLUNG_R], orb=(512, 640, 104), hair=1.2,
                                                          mouth="open", thrown=True), 1.12, ay=772)
    f["flame_sprite_recover"] = _sprite([LOW_L, LOW_R], hair=0.7, glow=0.55)
    b, sh, g = A.warp_pose(_sprite([LOW_L, FLUNG_R], hair=0.85, glow=0.5), rot=-6, dx=-20, sx=0.94, sy=0.94)
    f["flame_sprite_stagger"] = (b, sh, g)
    f["flame_sprite_attack"] = f["flame_sprite_strike_center"]
    return f


# ---------------------------------------------------------------- wisp surge

def inferno_wisp_attack():
    core = Layer(); flame = Layer(); inner = Layer()
    cx, cy = 528, 420
    k = 1.35
    pts = [(cx - 54, cy - 10), (cx - 38, cy - 58), (cx, cy - 74), (cx + 42, cy - 60), (cx + 58, cy - 12),
           (cx + 44, cy + 38), (cx + 18, cy + 64), (cx - 20, cy + 64), (cx - 44, cy + 38)]
    core.add(A.transform(S(pts), sx=k, ox=cx, oy=cy))
    rng = np.random.RandomState(22)
    # Flared corona all the way round: it is coming straight at the viewer.
    for i in range(16):
        a = -np.pi / 2 + i * 2 * np.pi / 16 + rng.uniform(-0.08, 0.08)
        r0 = 56 * k
        base = (cx + np.cos(a) * r0, cy + np.sin(a) * r0)
        up = 1.0 - 0.35 * (1 + math.sin(a)) / 2  # longer above, shorter below
        h = rng.uniform(150, 260) * up
        rot = lambda P, a=a, base=base: A.transform(P, rot=a + np.pi / 2, ox=base[0], oy=base[1])
        polys, _ = _tongue(base[0], base[1], h, 84, rng.uniform(-40, 40), 400 + i)
        flame.add([rot(p) for p in polys])
        ipolys, _ = _tongue(base[0], base[1], h * 0.65, 30, 0, 500 + i)
        inner.add([rot(p) for p in ipolys])
    m_core = core.mask(); m_fl = flame.mask(); m_in = inner.mask()
    body = m_core

    yy, xx = np.mgrid[0:N, 0:N]
    dist = np.hypot(xx - cx, yy - cy)
    fade = np.clip(1.2 - dist / 420, 0.2, 1)
    outer = np.clip(A.blur(m_fl, 5) * 1.25, 0, 1) * 0.7
    hot = A.glowify(m_in, halo_sigma=10, halo=0.35, inner_sigma=3)
    rim = np.clip(A.blur(m_core, 6) * 2 - m_core * 2, 0, 1)
    halo = A.blur(A.union(m_fl, m_core), 50)
    halo = halo / halo.max()
    fire = np.maximum.reduce([outer, hot]) * fade
    eyes = Layer().add(eye(cx - 30, cy - 8, 50, 28, 0.45), eye(cx + 30, cy - 8, 50, 28, -0.45)).mask()
    mouth = Layer().add(S([(cx - 30, cy + 40, "c"), (cx, cy + 34), (cx + 30, cy + 40, "c"), (cx, cy + 66)], n=10)).mask()
    glow = np.maximum.reduce([fire * (1 - m_core), halo * 0.55 * (1 - m_core), rim,
                              A.glowify(eyes, halo_sigma=12, halo=0.9), A.glowify(mouth, halo_sigma=8, halo=0.6)])
    return {"inferno_wisp_attack": (body, None, glow)}


def inferno_wisp_frames(idle):
    """Wisp frames: it darts to the side it strikes from, flares, then gutters."""
    burst = inferno_wisp_attack()["inferno_wisp_attack"]
    f = {"inferno_wisp": idle}
    wind = lambda pose, **kw: (lambda b, sh, g: (b, sh, A.glow_k(g, 1.25, 12)))(*A.warp_pose(pose, **kw))
    f["inferno_wisp_windup_left"] = wind(idle, rot=-9, dx=-70)
    f["inferno_wisp_windup_right"] = wind(idle, rot=9, dx=70)
    f["inferno_wisp_windup_center"] = wind(burst, sx=0.8, sy=0.8, ay=420)
    f["inferno_wisp_strike_center"] = burst
    f["inferno_wisp_strike_left"] = A.warp_pose(burst, rot=-6, dx=-110)
    f["inferno_wisp_strike_right"] = A.warp_pose(burst, rot=6, dx=110)
    b, sh, g = A.warp_pose(idle, sx=0.9, sy=0.9, ay=420)
    f["inferno_wisp_recover"] = (b, sh, A.glow_k(g, 0.5))
    b, sh, g = A.warp_pose(idle, rot=-8, dx=-20, sx=0.9, sy=0.9)
    f["inferno_wisp_stagger"] = (b, sh, A.glow_k(g, 0.4))
    f["inferno_wisp_attack"] = burst
    return f
