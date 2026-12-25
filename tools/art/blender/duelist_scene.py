"""Blender side of a duelist: armature, skin, baked clips, FBX in the game's axes, preview renders."""
import contextlib
import math
import os

import bpy
import numpy as np
from mathutils import Matrix, Quaternion, Vector

import duelist_rig as R
from duelist_motion import FPS

# Blender (x, y, z up, facing -Y) to the file's Y-up axes, so that the game sees the figure standing
# upright with no turn on any node, facing -Z towards a player who looks along +Z.
TO_GAME = Matrix(((-1, 0, 0, 0), (0, 0, 1, 0), (0, 1, 0, 0), (0, 0, 0, 1)))
MOVES = {"root", "hips", "sword"}  # the only bones whose position is animated


def armature(name, bones):
    arm = bpy.data.armatures.new(name)
    ob = bpy.data.objects.new(name, arm)
    bpy.context.scene.collection.objects.link(ob)
    bpy.context.view_layer.objects.active = ob
    bpy.ops.object.mode_set(mode="EDIT")
    for n, (h, t, p) in bones.items():
        b = arm.edit_bones.new(n)
        b.head, b.tail = Vector(h), Vector(t)
        d = (b.tail - b.head).normalized()
        b.align_roll(Vector((1, 0, 0)).cross(d) if abs(d.x) < 0.95 else Vector((0, 0, 1)))
        if p:
            b.parent = arm.edit_bones[p]
    bpy.ops.object.mode_set(mode="OBJECT")
    for pb in ob.pose.bones:
        pb.rotation_mode = "QUATERNION"
    return ob


def skin(ob, weights, rig):
    groups = {}
    for i, w in enumerate(weights):
        top = sorted(w.items(), key=lambda kv: -kv[1])[:4]
        total = sum(v for _, v in top)
        for n, v in top:
            if n not in groups:
                groups[n] = ob.vertex_groups.new(name=n)
            groups[n].add([i], v / total, "REPLACE")
    ob.parent = rig
    ob.modifiers.new("rig", "ARMATURE").object = rig


def hang(ob, rig, bone, world):
    ob.parent = rig
    ob.parent_type = "BONE"
    ob.parent_bone = bone
    bpy.context.view_layer.update()
    ob.matrix_world = world


def bake(rig, clips, frames):
    """World turns and positions per bone -> one action per clip, a key on every frame."""
    names = [b.name for b in rig.data.bones]
    order = sorted(names, key=lambda n: len(rig.data.bones[n].parent_recursive))
    rest = {n: np.array(rig.data.bones[n].matrix_local) for n in names}
    parent = {n: rig.data.bones[n].parent.name if rig.data.bones[n].parent else None for n in names}
    rel = {n: np.linalg.inv(rest[n]) @ rest[parent[n]] if parent[n] else np.linalg.inv(rest[n]) for n in names}
    rig.animation_data_create()
    drift = (0.0, "", "")
    actions = {}
    for clip in clips:
        fr = frames[clip.name]
        n = len(fr)
        loc = {b: np.zeros((n, 3)) for b in names}
        rot = {b: np.zeros((n, 4)) for b in names}
        for f, pose in enumerate(fr):
            world = {}
            for b in order:
                m = np.eye(4)
                d, p = pose[b]
                m[:3, :3] = d @ rest[b][:3, :3]
                m[:3, 3] = p
                world[b] = m
                up = np.linalg.inv(world[parent[b]]) if parent[b] else np.eye(4)
                basis = rel[b] @ up @ m
                q = Matrix(basis[:3, :3].tolist()).to_quaternion()
                if f and Quaternion(rot[b][f - 1]).dot(q) < 0:
                    q.negate()
                rot[b][f] = q
                loc[b][f] = basis[:3, 3]
        act = bpy.data.actions.new(clip.name)
        act.use_fake_user = True
        rig.animation_data.action = act
        slot = act.slots.new(id_type="OBJECT", name=rig.name)
        rig.animation_data.action_slot = slot
        times = np.arange(n, dtype=float)
        for b in names:
            chans = [("rotation_quaternion", 4, rot[b])]
            if b in MOVES:
                chans.append(("location", 3, loc[b]))
            else:
                drift = max(drift, (float(np.abs(loc[b]).max()), b, clip.name))
            for prop, k, data in chans:
                for i in range(k):
                    fc = act.fcurves.new(f'pose.bones["{b}"].{prop}', index=i, action_group=b)
                    fc.keyframe_points.add(n)
                    fc.keyframe_points.foreach_set("co", np.stack((times, data[:, i]), 1).ravel())
                    fc.keyframe_points.foreach_set("interpolation", [1] * n)
                    fc.update()
        act.frame_range  # noqa: B018  (forces the range to be known before export)
        actions[clip.name] = act
    return actions, drift


def use(rig, action):
    rig.animation_data.action = action
    if action:
        rig.animation_data.action_slot = action.slots[0]
    else:
        for pb in rig.pose.bones:
            pb.matrix_basis = Matrix.Identity(4)


def needed(values, slack):
    """Which samples of a curve must be kept for straight lines between them to stay within slack."""
    keep = np.zeros(len(values), bool)
    keep[[0, -1]] = True
    spans = [(0, len(values) - 1)]
    while spans:
        a, b = spans.pop()
        if b - a < 2:
            continue
        off = np.abs(values[a:b + 1] - np.linspace(values[a], values[b], b - a + 1))
        k = int(off.argmax())
        if off[k] > slack:
            keep[a + k] = True
            spans += [(a, a + k), (a + k, b)]
    return keep


@contextlib.contextmanager
def lean_curves():
    """The exporter keys every channel of every bone. Bones here only turn, so their fixed offsets and
    scales are left out; hips and root keep theirs in every clip. Turns keep only the keys that a
    straight line between their neighbours would miss: by 0.1 degree for the body, 0.5 for cloth."""
    from io_scene_fbx import fbx_utils

    node = fbx_utils.AnimationCurveNodeWrapper
    full = node.simplify

    def simplify(self, fac, step, force_keep=False):
        name = self.elem_keys[0]
        if self.fbx_group[0] == "Lcl Rotation" and self._frame_values_array is not None:
            slack = 0.5 if any(n in name for n in ("robe", "cape", "hood")) else 0.1
            self._frame_write_mask_array[:] = [needed(v, slack) for v in self._frame_values_array]
            return
        full(self, fac, step, force_keep)
        if any(n in name for n in ("hips", "root")):
            return
        rest = np.array(self.default_values)[:, None]
        if np.abs(self._frame_values_array - rest).max() < 1e-4:
            self._frame_write_mask_array[:] = False
    node.simplify = simplify
    try:
        yield
    finally:
        node.simplify = full


def export(path, rig, body, sword, sword_rest, clips, actions):
    """Turn the data itself into the game's axes and write it, so no node carries a turn or scale."""
    from io_scene_fbx import export_fbx_bin

    use(rig, None)
    bpy.context.view_layer.update()
    rig.data.transform(TO_GAME)
    body.data.transform(TO_GAME)
    bpy.context.view_layer.update()
    b = rig.data.bones[sword.parent_bone]
    sword.matrix_parent_inverse = Matrix.Identity(4)
    sword.matrix_basis = (b.matrix_local @ Matrix.Translation((0, b.length, 0))).inverted() @ TO_GAME @ sword_rest
    rig.update_tag()
    bpy.context.view_layer.update()
    for clip in clips:
        track = rig.animation_data.nla_tracks.new()
        track.name = clip.name
        strip = track.strips.new(clip.name, 0, actions[clip.name])
        strip.name = clip.name
        if not strip.action_slot:
            strip.action_slot = actions[clip.name].slots[0]
    sc = bpy.context.scene
    sc.render.fps = FPS
    sc.frame_start, sc.frame_end = 0, max(c.length for c in clips)

    class Quiet:
        @staticmethod
        def report(kind, text):
            print("fbx:", kind, text)
    os.makedirs(os.path.dirname(path), exist_ok=True)
    dg = bpy.context.evaluated_depsgraph_get()
    with lean_curves():
        export_fbx_bin.save_single(
            Quiet, sc, dg, path, global_matrix=Matrix.Identity(4), apply_unit_scale=True, global_scale=1.0,
            apply_scale_options="FBX_SCALE_ALL", axis_up="Y", axis_forward="-Z", context_objects=[rig, body, sword],
            object_types={"ARMATURE", "MESH"}, use_mesh_modifiers=False, mesh_smooth_type="OFF", use_tspace=False,
            bake_anim=True, bake_anim_use_all_bones=True, bake_anim_use_nla_strips=True, bake_anim_use_all_actions=False,
            bake_anim_step=1.0, bake_anim_simplify_factor=0.05, bake_anim_force_startend_keying=True, add_leaf_bones=False,
            use_metadata=False, path_mode="STRIP", use_mesh_edges=False, colors_type="LINEAR")


# ---------------------------------------------------------------------------------- previews

def stage(size):
    """The duel as the player sees it: eyes 1.7 m up, 3 m away, a burning horizon behind."""
    sc = bpy.context.scene
    sc.render.engine = "BLENDER_EEVEE_NEXT"
    sc.eevee.taa_render_samples = 8
    sc.render.resolution_x, sc.render.resolution_y = size
    sc.render.fps = FPS
    sc.view_settings.view_transform = "Standard"
    sc.render.image_settings.file_format = "PNG"
    w = sc.world or bpy.data.worlds.new("World")
    sc.world = w
    w.use_nodes = True
    nt = w.node_tree
    nt.nodes.clear()
    tc = nt.nodes.new("ShaderNodeTexCoord")
    sep = nt.nodes.new("ShaderNodeSeparateXYZ")
    ramp = nt.nodes.new("ShaderNodeValToRGB")
    ramp.color_ramp.elements[0].position, ramp.color_ramp.elements[0].color = 0.47, (0.012, 0.006, 0.005, 1)
    ramp.color_ramp.elements[1].position, ramp.color_ramp.elements[1].color = 0.95, (0.030, 0.012, 0.010, 1)
    for pos, col in ((0.50, (0.42, 0.115, 0.022, 1)), (0.58, (0.20, 0.048, 0.014, 1)), (0.70, (0.075, 0.022, 0.012, 1))):
        ramp.color_ramp.elements.new(pos).color = col
    mr = nt.nodes.new("ShaderNodeMapRange")
    mr.inputs["From Min"].default_value, mr.inputs["From Max"].default_value = -1, 1
    lp = nt.nodes.new("ShaderNodeLightPath")
    bg, dim, mix = nt.nodes.new("ShaderNodeBackground"), nt.nodes.new("ShaderNodeBackground"), nt.nodes.new("ShaderNodeMixShader")
    dim.inputs["Color"].default_value = (0.05, 0.03, 0.03, 1)
    out = nt.nodes.new("ShaderNodeOutputWorld")
    ln = nt.links.new
    ln(tc.outputs["Generated"], sep.inputs[0])
    ln(sep.outputs["Z"], mr.inputs["Value"])
    ln(mr.outputs[0], ramp.inputs[0])
    ln(ramp.outputs[0], bg.inputs["Color"])
    ln(lp.outputs["Is Camera Ray"], mix.inputs[0])
    ln(dim.outputs[0], mix.inputs[1])
    ln(bg.outputs[0], mix.inputs[2])
    ln(mix.outputs[0], out.inputs[0])

    def light(kind, loc, energy, col, size=1.0, target=(0, 0, 1.2)):
        d = bpy.data.lights.new("l", kind)
        d.energy, d.color = energy, col
        if kind == "AREA":
            d.size = size
        o = bpy.data.objects.new("l", d)
        sc.collection.objects.link(o)
        o.location = loc
        o.rotation_euler = (Vector(target) - o.location).to_track_quat("-Z", "Y").to_euler()
        return o
    extra = [light("AREA", (-2.6, 2.4, 2.6), 420, (1.0, 0.42, 0.14), 1.2), light("AREA", (2.8, 2.2, 2.2), 420, (1.0, 0.36, 0.10), 1.2),
             light("AREA", (0, 1.6, 4.2), 160, (1.0, 0.55, 0.3), 1.5), light("AREA", (-1.8, -3.4, 3.4), 70, (0.55, 0.62, 0.85), 2.5)]
    me = bpy.data.meshes.new("ground")
    me.from_pydata([(-30, -30, 0), (30, -30, 0), (30, 30, 0), (-30, 30, 0)], [], [(0, 1, 2, 3)])
    g = bpy.data.objects.new("ground", me)
    sc.collection.objects.link(g)
    m = bpy.data.materials.new("ground")
    m.use_nodes = True
    m.node_tree.nodes["Principled BSDF"].inputs["Base Color"].default_value = (0.020, 0.013, 0.011, 1)
    m.node_tree.nodes["Principled BSDF"].inputs["Roughness"].default_value = 0.9
    me.materials.append(m)
    cd = bpy.data.cameras.new("eye")
    cd.sensor_fit = "VERTICAL"
    cd.angle_y = math.radians(58)
    cd.clip_start = 0.02
    cam = bpy.data.objects.new("eye", cd)
    sc.collection.objects.link(cam)
    sc.camera = cam
    look(cam, (0, -3.0, 1.70), (0, 0, 1.22))
    return cam, [g, *extra]


def look(cam, loc, target):
    cam.location = loc
    cam.rotation_euler = (Vector(target) - cam.location).to_track_quat("-Z", "Y").to_euler()


def label(cam):
    c = bpy.data.curves.new("label", "FONT")
    c.size = 0.055
    o = bpy.data.objects.new("label", c)
    bpy.context.scene.collection.objects.link(o)
    m = bpy.data.materials.new("label")
    m.use_nodes = True
    nt = m.node_tree
    nt.nodes.clear()
    e, u = nt.nodes.new("ShaderNodeEmission"), nt.nodes.new("ShaderNodeOutputMaterial")
    e.inputs["Color"].default_value = (0.75, 0.75, 0.75, 1)
    nt.links.new(e.outputs[0], u.inputs[0])
    c.materials.append(m)
    o.parent = cam
    sc = bpy.context.scene
    h = math.tan(cam.data.angle_y / 2)
    o.location = (-h * sc.render.resolution_x / sc.render.resolution_y * 0.97, h * 0.90, -1.0)
    return o


def shoot(path):
    sc = bpy.context.scene
    sc.render.filepath = path
    bpy.ops.render.render(write_still=True)
    img = bpy.data.images.load(path)
    w, h = img.size
    px = np.empty(w * h * 4, np.float32)
    img.pixels.foreach_get(px)
    bpy.data.images.remove(img)
    return px.reshape(h, w, 4)[::-1]


def save_sheet(rows, path):
    """Rows of equal cells -> one image; short rows are padded."""
    n = max(len(r) for r in rows)
    blank = np.zeros_like(rows[0][0])
    blank[..., 3] = 1
    im = np.concatenate([np.concatenate(list(r) + [blank] * (n - len(r)), 1) for r in rows], 0)
    h, w, _ = im.shape
    img = bpy.data.images.new("sheet", w, h)
    img.pixels.foreach_set(im[::-1].astype(np.float32).ravel())
    img.filepath_raw = path
    if path.endswith(".jpg"):
        img.file_format = "JPEG"
        bpy.context.scene.render.image_settings.quality = 85
    else:
        img.file_format = "PNG"
    img.save()
    bpy.data.images.remove(img)
