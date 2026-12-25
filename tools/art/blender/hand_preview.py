"""Pictures of the caster's hand in a few poses, lit like the place, to judge its shape without the game."""
import math
import os

import bpy
import numpy as np
from mathutils import Matrix, Quaternion, Vector

import hand_shape as H

FLEX = {"thumb": (28, 42, 55), "finger": (82, 100, 72)}
# name: curl of thumb, index, middle, ring, pinky at the knuckle and beyond it; spread in degrees
POSES = {
    "flat":  ((0, 0, 0, 0, 0), (0, 0, 0, 0, 0), 0),
    "rest":  ((0.25, 0.14, 0.20, 0.27, 0.34), (0.25, 0.28, 0.34, 0.38, 0.42), 2),
    "claw":  ((0.05, 0.02, 0.05, 0.08, 0.10), (0.65, 0.58, 0.60, 0.62, 0.66), 9),
    "push":  ((-0.2, -0.16, -0.13, -0.10, -0.08), (0.05, 0.10, 0.08, 0.08, 0.10), 11),
    "fist":  ((0.9, 0.98, 1.0, 1.0, 1.0), (0.9, 0.98, 1.0, 1.0, 1.0), -2),
}
VIEWS = {"back": (0, 0), "palm": (180, 0), "thumb side": (-75, 0), "front three quarter": (140, -20)}


SHOWN = -0.10        # the sleeve would cover the row below


def pose_matrices(pose):
    """Matrices in game axes; a turn there is the same turn mirrored, so the maths is done by hand."""
    base, tips, spread = POSES[pose]
    rest, posed = [], []
    for i, (name, parent, origin, along, back) in enumerate(H.bones()):
        z = -back
        x = np.cross(along, z)
        m = np.eye(4)
        m[:3, 0], m[:3, 1], m[:3, 2], m[:3, 3] = x, along, z, origin
        rest.append(m)
        turn = np.eye(4)
        if i >= 2:
            f, k = divmod(i - 2, 3)
            most = FLEX["thumb" if f == 0 else "finger"][k]
            a = math.radians(most * (base[f] if k == 0 else tips[f]))
            c, s = math.cos(a), math.sin(a)
            turn[1:3, 1:3] = [[c, -s], [s, c]]      # y towards +z, the palm
            if k == 0 and f:
                b = math.radians(spread * (f - 2.2) * -0.8)
                c, s = math.cos(b), math.sin(b)
                fan = np.eye(4)
                fan[:2, :2] = [[c, -s], [s, c]]
                turn = fan @ turn
        local = m if parent < 0 else np.linalg.inv(rest[parent]) @ m
        posed.append((np.eye(4) if parent < 0 else posed[parent]) @ local @ turn)
    return [p @ np.linalg.inv(r) for p, r in zip(posed, rest)]


def skin(hand, pose):
    moves = pose_matrices(pose)
    p, n = hand["points"], hand["normals"]
    out, turned = np.zeros_like(p), np.zeros_like(n)
    for b, m in enumerate(moves):
        w = hand["weights"][:, b:b + 1]
        out += w * (p @ m[:3, :3].T + m[:3, 3])
        turned += w * (n @ m[:3, :3].T)
    return out, turned / np.maximum(np.linalg.norm(turned, axis=1, keepdims=True), 1e-9)


def swap(v):
    return np.stack([v[:, 0], v[:, 2], v[:, 1]], 1)


def material(hand):
    h = hand["maps"].shape[0]
    image = bpy.data.images.new("map", h, h, alpha=True, float_buffer=True, is_data=True)
    image.pixels.foreach_set(hand["maps"].astype(np.float32).ravel())
    m = bpy.data.materials.new("skin")
    m.use_nodes = True
    nt = m.node_tree
    nodes, link = nt.nodes, nt.links.new
    bsdf = nodes["Principled BSDF"]
    tex = nodes.new("ShaderNodeTexImage")
    tex.image = image
    split = nodes.new("ShaderNodeSeparateColor")
    link(tex.outputs["Color"], split.inputs[0])
    join = nodes.new("ShaderNodeCombineColor")
    join.inputs[2].default_value = 1.0
    link(split.outputs[0], join.inputs[0])
    link(split.outputs[1], join.inputs[1])
    bump = nodes.new("ShaderNodeNormalMap")
    bump.inputs["Strength"].default_value = 1.0
    link(join.outputs[0], bump.inputs["Color"])
    link(bump.outputs[0], bsdf.inputs["Normal"])
    ramp = nodes.new("ShaderNodeMix")
    ramp.data_type = "RGBA"
    ramp.inputs[6].default_value = (0.02, 0.016, 0.015, 1)
    ramp.inputs[7].default_value = (0.20, 0.15, 0.13, 1)
    link(split.outputs[2], ramp.inputs[0])
    link(ramp.outputs[2], bsdf.inputs["Base Color"])
    bsdf.inputs["Roughness"].default_value = 0.52
    bsdf.inputs["Emission Color"].default_value = (1, 0.25, 0.04, 1)
    glow = nodes.new("ShaderNodeMath")
    glow.operation = "MULTIPLY"
    glow.inputs[1].default_value = 2.5
    link(tex.outputs["Alpha"], glow.inputs[0])
    link(glow.outputs[0], bsdf.inputs["Emission Strength"])
    cloth = bpy.data.materials.new("cloth")
    cloth.use_nodes = True
    cloth.node_tree.nodes["Principled BSDF"].inputs["Base Color"].default_value = (0.045, 0.036, 0.034, 1)
    cloth.node_tree.nodes["Principled BSDF"].inputs["Roughness"].default_value = 0.9
    return m, cloth


def place(hand, pose, materials, turn, tilt, at):
    p, n = skin(hand, pose)
    mesh = bpy.data.meshes.new(pose)
    # Swapping two axes turns the winding over, which is what Blender wants.
    tris = hand["tris"][hand["points"][hand["tris"][:, 0], 1] > SHOWN][:, [0, 2, 1]]
    mesh.from_pydata([tuple(v) for v in swap(p)], [], [tuple(int(i) for i in t) for t in tris])
    layer = mesh.uv_layers.new()
    flat = tris.ravel()
    layer.data.foreach_set("uv", hand["uvs"][flat].astype(np.float32).ravel())
    mesh.polygons.foreach_set("use_smooth", np.ones(len(tris), bool))
    for m in materials:
        mesh.materials.append(m)
    mesh.polygons.foreach_set("material_index", (tris[:, 0] >= hand["skin"]).astype(np.int32))
    mesh.normals_split_custom_set_from_vertices([tuple(v) for v in swap(n)])
    obj = bpy.data.objects.new(pose, mesh)
    obj.matrix_world = Matrix.Translation(at) @ Matrix.Rotation(math.radians(tilt), 4, "X") @ Matrix.Rotation(math.radians(turn), 4, "Z")
    bpy.context.collection.objects.link(obj)


def light(kind, way, colour, energy, size=0.3):
    data = bpy.data.lights.new(kind, "SUN")
    data.energy, data.color, data.angle = energy, colour, size
    obj = bpy.data.objects.new(kind, data)
    obj.rotation_euler = Vector(way).to_track_quat("-Z", "Y").to_euler()
    bpy.context.collection.objects.link(obj)


def run(hand, folder):
    os.makedirs(folder, exist_ok=True)
    for thing in list(bpy.data.objects):
        bpy.data.objects.remove(thing)
    materials = material(hand)
    for row, (view, (turn, tilt)) in enumerate(VIEWS.items()):
        for column, pose in enumerate(POSES):
            place(hand, pose, materials, turn, tilt, ((column - 2) * 0.21, 0, (1.5 - row) * 0.33 - 0.03))
    light("key", (0.5, 1, -0.7), (0.75, 0.82, 1), 2.2)
    light("fire", (-0.2, -1, 0.35), (1, 0.45, 0.15), 6)
    light("side", (-1, 0.15, -0.1), (1, 0.5, 0.2), 1.6)
    scene = bpy.context.scene
    world = scene.world or bpy.data.worlds.new("w")
    scene.world = world
    world.use_nodes = True
    world.node_tree.nodes["Background"].inputs[0].default_value = (0.10, 0.07, 0.06, 1)
    world.node_tree.nodes["Background"].inputs[1].default_value = 0.6
    data = bpy.data.cameras.new("eye")
    data.type = "ORTHO"
    data.ortho_scale = 1.30
    eye = bpy.data.objects.new("eye", data)
    eye.location = (0, -2, 0)
    eye.rotation_euler = (math.pi / 2, 0, 0)
    bpy.context.collection.objects.link(eye)
    scene.camera = eye
    scene.render.engine = "CYCLES"
    scene.cycles.samples = 10
    scene.cycles.use_denoising = False
    scene.render.resolution_x, scene.render.resolution_y = 1500, 1875
    scene.view_settings.view_transform = "Standard"
    scene.render.filepath = os.path.join(folder, "hands.png")
    bpy.ops.render.render(write_still=True)
