"""Model and pose helpers shared by the Blender creatures: metaballs, armature, skinning, fur
blades, ember seams and world-axis poses.

Runs inside Blender. Metres; a creature faces -Y (towards the camera), +X is its left side, which
is the viewer's right. Bone tables name the left side only; the right is mirrored at build time.
"""
import math
import random

import bmesh
import bpy
from mathutils import Euler, Matrix, Vector

V = Vector
SURF = 0.575  # metaball surface radius / element radius at stiffness 2, threshold 0.6


def mirror_name(n):
    return n[:-2] + ".R" if n.endswith(".L") else n[:-2] + ".L" if n.endswith(".R") else n


def all_bones(table):
    """name -> (head, tail, parent) with the right side added."""
    out = {}
    for n, (h, t, p) in table.items():
        out[n] = (V(h), V(t), p)
        if n.endswith(".L"):
            out[mirror_name(n)] = (V((-h[0], h[1], h[2])), V((-t[0], t[1], t[2])),
                                   mirror_name(p) if p and p.endswith(".L") else p)
    return out


# ------------------------------------------------------------------------------- metaballs

def _sides(c, both):
    if both and abs(c[0]) > 1e-6:
        return [V(c), V((-c[0], c[1], c[2]))]
    return [V(c)]


class Meta:
    """Metaball sculpt; every element off the centre line is mirrored unless both=False."""

    def __init__(self, name, res=0.006):
        self.mb = bpy.data.metaballs.new(name)
        self.mb.resolution = res
        self.mb.render_resolution = res
        self.mb.threshold = 0.6
        self.ob = bpy.data.objects.new(name, self.mb)
        bpy.context.scene.collection.objects.link(self.ob)

    def ball(self, c, r, both=True):
        for cc in _sides(c, both):
            e = self.mb.elements.new(type="BALL")
            e.co = cc
            e.radius = r / SURF

    def ell(self, c, semi, rot=(0, 0, 0), both=True):
        """Ellipsoid with surface semi-axes `semi`, rotated by Euler degrees `rot`."""
        m = max(semi)
        for i, cc in enumerate(_sides(c, both)):
            e = self.mb.elements.new(type="ELLIPSOID")
            e.co = cc
            e.radius = m / SURF
            e.size_x, e.size_y, e.size_z = (s / m for s in semi)
            rx, ry, rz = rot if i == 0 else (rot[0], -rot[1], -rot[2])
            e.rotation = Euler((math.radians(rx), math.radians(ry), math.radians(rz))).to_quaternion()

    def cap(self, a, b, r, both=True):
        """Capsule from a to b with surface radius r."""
        pairs = [(V(a), V(b))]
        if both and abs(a[0]) > 1e-6:
            pairs.append((V((-a[0], a[1], a[2])), V((-b[0], b[1], b[2]))))
        for p, q in pairs:
            e = self.mb.elements.new(type="CAPSULE")
            e.co = (p + q) / 2
            e.radius = r / SURF
            e.size_x = (q - p).length / 2
            e.rotation = V((1, 0, 0)).rotation_difference((q - p).normalized())

    def to_mesh(self):
        dg = bpy.context.evaluated_depsgraph_get()
        me = bpy.data.meshes.new_from_object(self.ob.evaluated_get(dg))
        bpy.data.objects.remove(self.ob)
        return me


# ------------------------------------------------------------------------------ explicit parts

def cone(bm, base, direction, length, r0, r1=0.0, sides=5, bend=None, up=None):
    """Two-segment tapered spike from base along direction; `bend` curves the tip."""
    d = direction.normalized()
    up = up or (V((0, 0, 1)) if abs(d.z) < 0.9 else V((1, 0, 0)))
    a = d.cross(up).normalized()
    b = d.cross(a).normalized()
    mid = base + d * length * 0.5
    tipd = (d + (bend or V())).normalized()
    tip = mid + tipd * length * 0.5
    rings = []
    for centre, r in ((base, r0), (mid, (r0 + r1) * 0.55)):
        ring = []
        for k in range(sides):
            t = 2 * math.pi * k / sides
            ring.append(bm.verts.new(centre + (a * math.cos(t) + b * math.sin(t)) * r))
        rings.append(ring)
    tv = bm.verts.new(tip)
    for k in range(sides):
        k2 = (k + 1) % sides
        bm.faces.new((rings[0][k], rings[0][k2], rings[1][k2], rings[1][k]))
        bm.faces.new((rings[1][k], rings[1][k2], tv))
    bm.faces.new(list(reversed(rings[0])))
    return rings[0] + rings[1] + [tv]


def tube(bm, pts, radii, sides=8):
    """Closed tapered tube through `pts`, one radius per point; the last radius may be 0 (a point)."""
    pts = [V(p) for p in pts]
    up = V((0, 0, 1))
    rings = []
    for i, (p, r) in enumerate(zip(pts, radii)):
        d = (pts[min(i + 1, len(pts) - 1)] - pts[max(i - 1, 0)]).normalized()
        ref = up if abs(d.dot(up)) < 0.9 else V((1, 0, 0))
        a = d.cross(ref).normalized()
        b = d.cross(a).normalized()
        if r <= 0:
            rings.append([bm.verts.new(p)])
            continue
        rings.append([bm.verts.new(p + (a * math.cos(t) + b * math.sin(t)) * r)
                      for t in (2 * math.pi * k / sides for k in range(sides))])
    for r0, r1 in zip(rings, rings[1:]):
        for k in range(sides):
            k2 = (k + 1) % sides
            if len(r1) == 1:
                bm.faces.new((r0[k], r0[k2], r1[0]))
            else:
                bm.faces.new((r0[k], r0[k2], r1[k2], r1[k]))
    bm.faces.new(list(reversed(rings[0])))
    if len(rings[-1]) > 1:
        bm.faces.new(rings[-1])


def ellipsoid(bm, centre, semi, rot=(0, 0, 0), segments=(20, 10)):
    """UV-sphere scaled to `semi` and rotated by Euler degrees, added to bm."""
    tmp = bmesh.new()
    bmesh.ops.create_uvsphere(tmp, u_segments=segments[0], v_segments=segments[1], radius=1.0)
    m = (Matrix.Translation(centre) @ Euler([math.radians(a) for a in rot], "XYZ").to_matrix().to_4x4()
         @ Matrix.Diagonal((*semi, 1)))
    bmesh.ops.transform(tmp, matrix=m, verts=tmp.verts)
    me = bpy.data.meshes.new("tmp")
    tmp.to_mesh(me)
    tmp.free()
    bm.from_mesh(me)
    bpy.data.meshes.remove(me)


# --------------------------------------------------------------------------------------- fur

def blade(bm, root, d, wv, length, width, bend, sides=6):
    """Flat, curved leaf of fur: wide at the root, pointed at the tip."""
    tv = d.cross(wv).normalized()
    verts, rings = [], []
    for t, k in ((0.0, 1.0), (0.35, 0.85), (0.7, 0.5)):
        c = root + d * length * t + bend * length * t * t
        ring = [bm.verts.new(c + (wv * math.cos(a) * width * 0.5 + tv * math.sin(a) * width * 0.16) * k)
                for a in (2 * math.pi * q / sides for q in range(sides))]
        rings.append(ring)
        verts += ring
    tip = bm.verts.new(root + d * length + bend * length)
    verts.append(tip)
    for r0, r1 in zip(rings, rings[1:]):
        for q in range(sides):
            bm.faces.new((r0[q], r0[(q + 1) % sides], r1[(q + 1) % sides], r1[q]))
    for q in range(sides):
        bm.faces.new((rings[-1][q], rings[-1][(q + 1) % sides], tip))
    bm.faces.new(list(reversed(rings[0])))
    return verts


def add_fur(bm_src, bm_dst, specs, seed):
    """Grow each clump (point near the surface, flow, length, width, trim) as a main blade with two
    shorter flanking points. Returns, per vertex created, the root point whose skin weights it
    should take and the clump's trim factor."""
    from mathutils.bvhtree import BVHTree
    bvh = BVHTree.FromBMesh(bm_src)
    rnd = random.Random(seed)
    roots, trims = [], []
    for guess, flow, length, width, trim in specs:
        p, n, *_ = bvh.find_nearest(V(guess))
        flow = V(flow).normalized()
        d = (n * 0.3 + flow).normalized()  # mostly along the coat, lifted a little off it
        wv = n.cross(d)
        wv = wv.normalized() if wv.length > 1e-4 else d.orthogonal().normalized()
        root = p - n * 0.008
        for k, (ang, f) in enumerate(((0, 1.0), (24, 0.68), (-22, 0.6))):
            r = Matrix.Rotation(math.radians(ang + rnd.uniform(-5, 5)), 3, d.cross(wv))
            dk = (r @ d).normalized()
            off = wv * width * 0.28 * (0 if k == 0 else (1 if ang > 0 else -1))
            verts = blade(bm_dst, root + off, dk, wv, length * f, width * (0.9 if k == 0 else 0.6),
                          flow * 0.35)
            roots += [p.copy()] * len(verts)
            trims += [trim] * len(verts)
    return roots, trims


# ------------------------------------------------------------------------------------- embers

def _walk(bvh, start, direction, length, step, rnd, bend=0.35):
    """Trace a wandering path over the surface: (points, normals)."""
    p, n, *_ = bvh.find_nearest(V(start))
    d = V(direction).normalized()
    pts, nrm = [p], [n]
    for _ in range(max(2, int(length / step))):
        d = (d - n * d.dot(n)).normalized()
        d = (Matrix.Rotation(rnd.uniform(-bend, bend), 3, n) @ d).normalized()
        q, n2, *_ = bvh.find_nearest(p + d * step)
        if q is None:
            break
        p, n = q, n2
        pts.append(p)
        nrm.append(n)
    return pts, nrm


def _ribbon(bm, pts, nrm, w0, roots):
    """Tapered strip lying on the surface, raised a hair so it shows over the holdout body."""
    m = len(pts)
    prev = None
    for i, (p, n) in enumerate(zip(pts, nrm)):
        d = (pts[min(i + 1, m - 1)] - pts[max(i - 1, 0)]).normalized()
        side = n.cross(d).normalized()
        w = w0 * (0.35 + 0.65 * math.sin(math.pi * (i + 0.5) / m) ** 0.5)
        c = p + n * 0.004
        pair = (bm.verts.new(c - side * w * 0.5), bm.verts.new(c + side * w * 0.5))
        roots += [p.copy(), p.copy()]
        if prev:
            bm.faces.new((prev[0], prev[1], pair[1], pair[0]))
        prev = pair


def add_cracks(bm_src, bm_dst, cracks, seed, width=0.036, branch_width=0.028, step=0.014):
    """Bold branching ember seams, each (start, direction, length, branches) on the left side and
    mirrored. Returns the skin root of every vertex created."""
    from mathutils.bvhtree import BVHTree
    bvh = BVHTree.FromBMesh(bm_src)
    rnd = random.Random(seed)
    roots = []
    for s in (1, -1):
        for start, direction, length, branches in cracks:
            st = (start[0] * s, start[1], start[2])
            dr = (direction[0] * s, direction[1], direction[2])
            pts, nrm = _walk(bvh, st, dr, length, step, rnd)
            _ribbon(bm_dst, pts, nrm, width, roots)
            for _ in range(branches):
                k = rnd.randint(len(pts) // 4, max(len(pts) // 4, len(pts) * 3 // 4))
                t = (pts[min(k + 1, len(pts) - 1)] - pts[k - 1]).normalized()
                bd = Matrix.Rotation(rnd.choice((-1, 1)) * rnd.uniform(0.6, 1.0), 3, nrm[k]) @ t
                bp, bn = _walk(bvh, pts[k], bd, length * rnd.uniform(0.35, 0.5), step, rnd)
                _ribbon(bm_dst, bp, bn, branch_width, roots)
    return roots


# ------------------------------------------------------------------------------- skin weights

def _seg_dist(p, a, b):
    ab = b - a
    t = max(0.0, min(1.0, (p - a).dot(ab) / ab.length_squared))
    return (a + ab * t - p).length


def body_weights(p, bones, body_bones, side_gap=0.02):
    """Smooth inverse-distance weights to the nearest body bones (top three)."""
    ws = []
    for n, (h, t, _) in bones.items():
        if n.split(".")[0] not in body_bones:
            continue
        # Legs only take vertices on their own side.
        if n.endswith(".L") and p.x < side_gap or n.endswith(".R") and p.x > -side_gap:
            continue
        d = _seg_dist(p, h, t)
        ws.append((1.0 / (d * d + 0.0009) ** 3, n))
    ws.sort(reverse=True)
    ws = ws[:3]
    s = sum(w for w, _ in ws)
    return [(n, w / s) for w, n in ws]


# --------------------------------------------------------------------------------- assembly

def build_armature(name, bones, ik):
    """Armature from all_bones() output; `ik` maps chain bone -> target bone (left names without
    the side), each a two-bone chain."""
    arm = bpy.data.armatures.new(name)
    ob = bpy.data.objects.new(name, arm)
    bpy.context.scene.collection.objects.link(ob)
    bpy.context.view_layer.objects.active = ob
    bpy.ops.object.mode_set(mode="EDIT")
    eb = {}
    for n, (h, t, _) in bones.items():
        b = arm.edit_bones.new(n)
        b.head, b.tail = h, t
        d = (t - h).normalized()
        b.align_roll(V((1, 0, 0)).cross(d))  # local X follows world X: +X rotation pitches
        eb[n] = b
    for n, (_, _, p) in bones.items():
        if p:
            eb[n].parent = eb[p]
            eb[n].use_connect = False
    bpy.ops.object.mode_set(mode="OBJECT")
    for side in ("L", "R"):
        for chain, target in ik.items():
            pb = ob.pose.bones[f"{chain}.{side}"]
            c = pb.constraints.new("IK")
            c.target = ob
            c.subtarget = f"{target}.{side}"
            c.chain_count = 2
            c.use_tail = True
    for pb in ob.pose.bones:
        pb.rotation_mode = "XYZ"
    return ob


def _mesh_object(name, bm, rig):
    me = bpy.data.meshes.new(name)
    bm.to_mesh(me)
    bm.free()
    ob = bpy.data.objects.new(name, me)
    bpy.context.scene.collection.objects.link(ob)
    for p in me.polygons:
        p.use_smooth = True
    me.materials.append(None)  # a slot, filled per pass
    mod = ob.modifiers.new("rig", "ARMATURE")
    mod.object = rig
    return ob


def part(name, bm, rig, body_pass, glow_pass, bone=None):
    """Mesh object deformed by the rig; `pass_*` name the material it wears in each render
    (None hides it in that pass). With `bone`, the whole part rides that bone rigidly."""
    ob = _mesh_object(name, bm, rig)
    ob["pass_body"], ob["pass_glow"] = body_pass, glow_pass
    if bone:
        g = ob.vertex_groups.new(name=bone)
        g.add(list(range(len(ob.data.vertices))), 1.0, "REPLACE")
    return ob


def skin(ob, bones, body_bones, roots=None, side_gap=0.02):
    groups = {}
    for i, v in enumerate(ob.data.vertices):
        p = roots[i] if roots and i < len(roots) else v.co
        for n, w in body_weights(p, bones, body_bones, side_gap):
            if n not in groups:
                groups[n] = ob.vertex_groups.new(name=n)
            groups[n].add([i], w, "ADD")


def trim_key(fur, roots, trims):
    """"trim" shape key: each clump drawn back towards its root by its trim factor, so a coat can be
    cut back in the frames that need the outline clear without a second coat."""
    fur.shape_key_add(name="Basis")
    key = fur.shape_key_add(name="trim")
    for i, v in enumerate(fur.data.vertices):
        if i < len(roots):
            key.data[i].co = roots[i] + (v.co - roots[i]) * (1 - trims[i])


def ray(ob, origin, direction):
    dg = bpy.context.evaluated_depsgraph_get()
    return ob.evaluated_get(dg).ray_cast(origin, direction)


# ------------------------------------------------------------------------------------- poses
#
# A pose is {"root": {"loc", "rot"}, "bones": {name: rot}, "ik": {target: offset}} plus optional
# "glow", "hot" (bloom on the green glow channel) and "trim". Rotations are Euler degrees about
# world axes, applied at the bone's head on top of its parent: +x tips a forward-pointing part
# down, +y leans the top towards the viewer's right, +z turns a forward-pointing part towards the
# viewer's right. `root` moves the root bone and everything on it; `ik` moves the foot targets, so
# feet stay planted unless a pose lifts them.

def with_(base, **over):
    """Copy of `base` with some bones, IK targets or root values replaced."""
    out = dict(base)
    out.update({"root": dict(base["root"]), "bones": dict(base["bones"]), "ik": dict(base["ik"])})
    for k, v in over.items():
        if k in ("bones", "ik"):
            out[k].update(v)
        elif k == "root":
            out["root"].update(v)
        else:
            out[k] = v
    return out


def symmetric(p):
    """Fill in a missing side from the named one (most poses only name the left)."""
    out = dict(p)
    out.update({"bones": dict(p["bones"]), "ik": dict(p["ik"])})
    for key, mirror_vec in (("bones", lambda v: (v[0], -v[1], -v[2])), ("ik", lambda v: (-v[0], v[1], v[2]))):
        for n, v in list(p[key].items()):
            if n[-2:] in (".L", ".R"):
                other = n[:-2] + (".R" if n.endswith(".L") else ".L")
                if other not in p[key]:
                    out[key][other] = mirror_vec(v)
    return out


def mirror(p):
    """The same pose seen in a mirror: left-side frames become right-side ones."""
    p = symmetric(p)

    def m3(v):
        return (v[0], -v[1], -v[2])

    def mloc(v):
        return (-v[0], v[1], v[2])

    out = dict(p)
    out.update({"root": {"loc": mloc(p["root"]["loc"]), "rot": m3(p["root"]["rot"])},
                "bones": {mirror_name(k): m3(v) for k, v in p["bones"].items()},
                "ik": {mirror_name(k): mloc(v) for k, v in p["ik"].items()}})
    return out


def apply(rig, pose, root="chest"):
    """Reset the rig and set one pose. World-axis values are converted into each bone's space."""
    pose = symmetric(pose)
    for pb in rig.pose.bones:
        pb.location = (0, 0, 0)
        pb.rotation_euler = (0, 0, 0)
    for name, rot in list(pose["bones"].items()) + [(root, pose["root"]["rot"])]:
        pb = rig.pose.bones[name]
        b = pb.bone.matrix_local.to_3x3()
        rw = Euler([math.radians(a) for a in rot], "XYZ").to_matrix()
        pb.rotation_euler = (b.inverted() @ rw @ b).to_euler("XYZ")
    for name, d in list(pose["ik"].items()) + [(root, pose["root"]["loc"])]:
        pb = rig.pose.bones[name]
        pb.location = pb.bone.matrix_local.to_3x3().inverted() @ Vector(d)
