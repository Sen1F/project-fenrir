"""The Emberlord, posed by two arms: cleaver arm (right) and claw arm (left)."""
import math

import numpy as np

import artlib as A
from common import Layer, GROUND, eye, crack

S = A.spline
clamp = lambda v: float(np.clip(v, 0, 1))

# Cleaver outline in the fist's frame: u along the blade, v across it (edge at +v).
CLEAVER = [(-42, 54, "c"), (54, 50, "c"), (112, 114), (138, 204), (140, 296, "c"), (64, 280), (8, 224),
           (-20, 134)]
EDGE = [(110, 100), (132, 200), (136, 284)]


def _frame(fist, theta, flip, pts):
    c, s = math.cos(theta), math.sin(theta)
    ux, uy = c, s
    vx, vy = (s, -c) if not flip else (-s, c)
    out = []
    for p in pts:
        v, u = p[0], p[1]
        out.append((fist[0] + ux * u + vx * v, fist[1] + uy * u + vy * v) + tuple(p[2:]))
    return out


IDLE_R = dict(arm=[(810, 440), (836, 560), (844, 640)], fist=(846, 676), theta=math.pi / 2, flip=False)
IDLE_L = dict(arm=[(214, 440), (176, 560), (156, 660), (150, 730)], hand=(150, 760, 56),
              claws=(2.2, 1.95, 1.7, 1.45), ln=96)
UP_R = dict(arm=[(812, 440), (900, 520), (944, 470), (930, 380)], fist=(926, 356), theta=-math.pi / 2 + 0.12,
            flip=False)
UP_L = dict(arm=[(214, 440), (150, 400), (124, 320)], hand=(124, 270, 60), claws=(-2.5, -2.1, -1.7, -1.3, -0.9),
            ln=108)


def _emberlord(R=IDLE_R, L=IDLE_L, roar=False, core=1.0, veins=1.0, eyes_k=1.0, claw_hot=False,
               aura=0.0, impact=False, edge_hot=False):
    near = Layer(); far = Layer()

    for sign in (1, -1):
        X = lambda x, s=sign: 512 + s * (x - 512)
        near.add(S([(X(344), 650), (X(488), 676), (X(472), 780), (X(448), 860), (X(442), 916),
                    (X(462), GROUND), (X(292), GROUND), (X(318), 916), (X(334), 860), (X(322), 760)]))
        near.add(A.ellipse(X(394), 800, 60, 48))
        near.add(S([(X(350), 784, "c"), (X(372), 722, "c"), (X(400), 780, "c")], n=4))
    cloth = S([(446, 680), (578, 680), (590, 800), (580, 880), (512, 890), (444, 880), (434, 800)])
    far.add(A.fur(cloth, 30, 20, seed=58, lean=0.3, flow=(0, 1), weight=lambda x, y: clamp((y - 820) / 30)))
    near.add(S([(330, 330), (512, 300), (694, 330), (726, 420), (690, 520), (640, 600),
                (650, 660), (620, 704), (512, 716), (404, 704), (374, 660), (384, 600),
                (334, 520), (298, 420)]))
    for sign, seed in ((1, 52), (-1, 53)):
        X = lambda x, s=sign: 512 + s * (x - 512)
        near.add(A.chips(S([(X(410), 300), (X(310), 270), (X(206), 290), (X(132), 350), (X(112), 430),
                            (X(170), 474), (X(270), 456), (X(390), 424)]), 14, 8, seed=seed))
        for bx, by, h, ang0, w in ((160, 334, 126, -0.95, 38), (222, 294, 112, -0.55, 36),
                                   (290, 278, 80, -0.22, 28), (122, 414, 92, -1.4, 32)):
            ang = ang0 if sign > 0 else -ang0
            tx = X(bx) + np.sin(ang) * h; ty = by - np.cos(ang) * h
            near.add(S([(X(bx) - w / 2, by + 10), (tx, ty, "c"), (X(bx) + w / 2, by + 6)], n=10))

    arms = Layer()
    # Claw arm.
    arms.add(A.stroke(L["arm"], 1, n=12, cap=False, profile=lambda t: 128 - 40 * t))
    hx, hy, hr = L["hand"]
    arms.add(A.ellipse(hx, hy, hr, hr * 0.86))
    claw_tips = []
    for ang in L["claws"]:
        p0 = (hx + math.cos(ang) * hr * 0.8, hy + math.sin(ang) * hr * 0.8)
        ln = L["ln"]
        tip = (p0[0] + math.cos(ang + 0.3) * ln, p0[1] + math.sin(ang + 0.3) * ln)
        arms.add(A.stroke([p0, (p0[0] + math.cos(ang) * ln * 0.55, p0[1] + math.sin(ang) * ln * 0.55), tip],
                          1, n=8, cap=False, profile=lambda t: 26 * (1 - t) ** 0.8 + 1))
        claw_tips.append((p0, tip))
    # Cleaver arm.
    arms.add(A.stroke(R["arm"], 1, n=12, cap=False, profile=lambda t: 128 - 36 * t))
    fist = R["fist"]
    arms.add(A.ellipse(fist[0], fist[1], 54, 48))
    grip = _frame(fist, R["theta"], R["flip"], [(0, 14), (0, 54)])
    arms.add(A.stroke(grip, 1, n=4, cap=False, profile=lambda t: 30))
    cleaver = S(_frame(fist, R["theta"], R["flip"], CLEAVER), n=12)
    arms.add(A.chips(cleaver, 16, 9, seed=54, width=(10, 30)))
    edge_pts = _frame(fist, R["theta"], R["flip"], EDGE)

    # Head, tusks, horns, ash crown.
    near.add(S([(452, 156), (512, 146), (572, 156), (602, 204), (598, 244), (580, 256), (566, 304),
                (540, 336), (512, 344), (484, 336), (458, 304), (444, 256), (426, 244), (422, 204)]))
    for sign in (1, -1):
        X = lambda x, s=sign: 512 + s * (x - 512)
        near.add(A.stroke([(X(470), 322), (X(446), 300), (X(436), 262)], 1, n=8, cap=False,
                          profile=lambda t: 18 * (1 - t) + 1))
        near.add(A.stroke([(X(442), 206), (X(362), 172), (X(272), 168), (X(204), 128), (X(180), 58),
                           (X(198), 14)], 1, n=14, cap=False, profile=lambda t: 62 * (1 - t) ** 0.9 + 2))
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

    m_near = near.mask(); m_far = far.mask(); m_arms = arms.mask()
    body = A.union(m_near, m_far, m_arms)
    body = body * A.separation(m_arms, m_near, 3.0, 0.5)
    shade = 1.0 - 0.2 * m_far * (1 - m_near) * (1 - m_arms)

    # --- glow
    rng = np.random.RandomState(13)
    eyes = Layer().add(eye(480, 236, 40, 13, 0.4), eye(544, 236, 40, 13, -0.4)).mask()
    if not roar:
        maw = Layer().add(A.stroke([(470, 306), (512, 296), (554, 306)], 1, n=10, cap=False,
                                   profile=lambda t: A.taper(t, w=10, pa=0.5, pb=0.5)))
        for fx, d in ((488, 1), (536, -1)):
            maw.add(S([(fx - 5, 300), (fx + d * 2, 318, "c"), (fx + 5, 300)], n=6))
        maw = maw.mask()
    else:
        maw = Layer().add(S([(474, 290), (512, 282), (550, 290), (546, 316), (512, 334), (478, 316)], n=10)).mask()
        fangs = Layer()
        for fx, d in ((486, 1), (538, -1)):
            fangs.add(S([(fx - 6, 284), (fx + d * 2, 310, "c"), (fx + 6, 284)], n=6),
                      S([(fx - 5, 334), (fx + d * 2, 314, "c"), (fx + 5, 334)], n=6))
        maw = maw * (1 - fangs.mask())
    star = []
    for k in range(10):
        r = (46 if k % 2 == 0 else 14) * core
        a = k * np.pi / 5 + 0.2
        star.append((512 + np.cos(a) * r * 0.8, 450 + np.sin(a) * r, "c"))
    m_core = Layer().add(S(star, n=4)).mask()
    vein = Layer()
    for st, ang, ln in (((512, 450), -0.5, 180), ((512, 450), 3.64, 180), ((512, 460), 0.8, 150),
                        ((512, 460), 2.34, 150), ((512, 480), 1.57, 190), ((400, 720), 1.62, 190),
                        ((620, 720), 1.52, 190)):
        vein.add(crack(rng, st, ang, ln * min(veins, 1.4), 7 * min(veins, 1.3), branches=1, bend=0.4))
    if veins > 1.1:
        for st, ang, ln in (((512, 450), -1.2, 160), ((512, 450), 4.34, 160), ((512, 450), 0.15, 200),
                            ((512, 450), 3.0, 200), ((330, 380), 1.2, 160), ((694, 380), 1.9, 160)):
            vein.add(crack(rng, st, ang, ln, 8, branches=2, bend=0.4))
    arm_vein = Layer()
    a0, a1 = L["arm"][0], L["arm"][-1]
    arm_vein.add(crack(rng, a0, math.atan2(a1[1] - a0[1], a1[0] - a0[0]), 170, 7, branches=1, bend=0.3))
    a0, a1 = R["arm"][0], R["arm"][-1]
    arm_vein.add(crack(rng, a0, math.atan2(a1[1] - a0[1], a1[0] - a0[0]), 150, 7, branches=1, bend=0.3))
    embers = Layer()
    for i, (tx, ty) in enumerate(tips):
        if i in (2, 4, 6):
            embers.add(A.ellipse(tx, ty + 8, 4, 6, n=20))
    rng2 = np.random.RandomState(56)
    for st, ang in (((470, 170), -1.9), ((512, 166), -1.57), ((556, 170), -1.2)):
        embers.add(crack(rng2, st, ang, 60, 4, branches=1, bend=0.3))
    embers.add(A.stroke([(446, 168), (512, 160), (578, 168)], 3, 3))
    edge = Layer().add(A.stroke(edge_pts, 20 if edge_hot else 6, 8 if edge_hot else 3)).mask()
    parts = [A.glowify(eyes, halo_sigma=16, halo=min(0.85 * eyes_k, 1)) * min(eyes_k, 1),
             A.glowify(maw, halo_sigma=10 if roar else 8, halo=0.6),
             A.glowify(m_core, halo_sigma=30 * max(core, 1), halo=min(0.85 * core, 1)) * min(core, 1),
             A.glowify(vein.mask() * body, halo_sigma=10, halo=0.4) * min(veins, 1),
             A.glowify(arm_vein.mask() * m_arms, halo_sigma=10, halo=0.4) * min(veins, 1),
             A.glowify(embers.mask() * body, halo_sigma=10, halo=0.55),
             A.glowify(edge * body, halo_sigma=16 if edge_hot else 10, halo=0.8 if edge_hot else 0.5)]
    if claw_hot:
        hot = Layer()
        for p0, tip in claw_tips:
            hot.add(A.stroke([p0, tip], 8, 2, smooth=False))
        parts.append(A.glowify(hot.mask() * m_arms, halo_sigma=12, halo=0.7))
    glow = np.maximum.reduce(parts)
    if aura > 0:  # Meteor Plunge: the whole silhouette smoulders
        halo = A.blur(body, 26)
        yy, xx = np.mgrid[0:body.shape[0], 0:body.shape[1]]
        fade = np.clip(np.minimum.reduce([yy, xx, body.shape[1] - 1 - xx]) / 40.0, 0, 1)  # keep off the canvas edges
        glow = np.maximum(glow, np.clip(halo * (1 - body) * 1.6 * aura, 0, 0.75) * fade)
        glow = np.maximum(glow, vein.mask() * body)
    if impact:
        imp = Layer().add(A.ellipse(512, GROUND - 6, 330, 34)).mask()
        glow = np.maximum(glow, np.clip(A.blur(imp, 18) * 1.3, 0, 1) * 0.95)
    return body, shade, glow


def frames():
    f = {}
    f["emberlord"] = _emberlord()
    # Burning Swipe: cleaver from the right, claw from the left.
    f["emberlord_windup_right"] = _emberlord(R=UP_R, core=1.25, veins=1.2, eyes_k=1.2)
    f["emberlord_strike_right"] = _emberlord(
        R=dict(arm=[(812, 440), (700, 560), (560, 610), (440, 612)], fist=(420, 606), theta=math.pi * 0.78,
               flip=True), core=1.3, veins=1.2, roar=True, edge_hot=True)
    f["emberlord_windup_left"] = _emberlord(L=UP_L, core=1.25, veins=1.2, eyes_k=1.2, claw_hot=True)
    f["emberlord_strike_left"] = _emberlord(
        L=dict(arm=[(214, 440), (330, 560), (480, 610), (600, 606)], hand=(630, 600, 64),
               claws=(-0.5, -0.15, 0.2, 0.55, 0.9), ln=120), core=1.3, veins=1.2, roar=True, claw_hot=True)
    # Heavy Slam: both arms up, then down into the ground.
    f["emberlord_windup_center"] = _emberlord(R=UP_R, L=UP_L, core=1.4, veins=1.3, eyes_k=1.2, roar=True)
    slam_r = dict(arm=[(812, 440), (800, 540), (740, 618)], fist=(724, 640), theta=math.pi / 2 - 0.1, flip=False)
    slam_l = dict(arm=[(214, 440), (250, 580), (320, 700)], hand=(336, 742, 62), claws=(1.2, 1.5, 1.8, 2.1, 2.4),
                  ln=104)
    f["emberlord_strike_center"] = _emberlord(R=slam_r, L=slam_l, core=1.5, veins=1.4, roar=True, edge_hot=True)
    # Meteor Plunge (unblockable): the long burn-up, then the crash.
    f["emberlord_windup_plunge"] = _emberlord(R=UP_R, L=UP_L, core=1.8, veins=1.5, eyes_k=1.4, roar=True,
                                              claw_hot=True, aura=1.0)
    f["emberlord_strike_plunge"] = _emberlord(R=slam_r, L=slam_l, core=1.8, veins=1.5, roar=True, claw_hot=True,
                                              aura=0.7, impact=True, edge_hot=True)
    rec = _emberlord(core=0.6, veins=0.7, eyes_k=0.7)
    f["emberlord_recover"] = A.warp_pose(rec, sy=0.97, sx=1.01)
    st = A.warp_pose(_emberlord(core=0.7, veins=0.8, eyes_k=0.5), rot=-3.5, dx=-16, sx=0.96, sy=0.96)
    f["emberlord_stagger"] = st
    f["emberlord_attack"] = f["emberlord_strike_center"]
    return f
