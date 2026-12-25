#!/usr/bin/env python3
"""Sample a few cuts from free animation packs into revenant_takes.json, as channels of duelist_rig.

    FENRIR_ANIMATION_PACKS=<folder of the unpacked packs> python3 tools/art/blender/take_from_packs.py

Only needed to choose other cuts: the build reads the json and never the packs. What is kept is how
the hips, chest, feet and hands move; no model, skeleton or clip of a pack is copied. See CREDITS.md.
"""
import json
import math
import os
import subprocess
import sys

HERE = os.path.dirname(os.path.abspath(__file__))
OUT = os.path.join(HERE, "revenant_takes.json")
SWORDS = os.path.join("ual2", "UAL2_Standard_RM.glb")
# name -> (file, clip, first and last frame at 30 fps)
CUTS = {
    "across_right": (SWORDS, "Sword_Heavy_Combo", 4, 27),
    "across_left": (SWORDS, "Sword_Regular_Combo", 11, 33),
    "low_left": (SWORDS, "Sword_Heavy_Combo", 23, 42),
    "down": (SWORDS, "Sword_Heavy_Combo", 64, 96),
}
BONES = dict(hips="pelvis", chest="spine_03", ul="upperarm_l", ur="upperarm_r", ll="lowerarm_l", hl="hand_l", hr="hand_r",
             tl="thigh_l", kl="calf_l", fl="foot_l", fr="foot_r", bl="ball_l", br="ball_r", index="index_01_r", little="pinky_01_r")

try:
    import bpy
except ImportError:
    exe = os.environ.get("BLENDER", "/Applications/Blender.app/Contents/MacOS/Blender")
    sys.exit(subprocess.call([exe, "-b", "--factory-startup", "--disable-autoexec", "--python-exit-code", "1",
                              "--python", os.path.abspath(__file__)]))

sys.path.insert(0, HERE)
sys.dont_write_bytecode = True
import numpy as np  # noqa: E402

import duelist_rig as R  # noqa: E402


def angles(m):
    """Inverse of duelist_rig.lean_turn."""
    return [math.degrees(a) for a in (math.asin(max(-1, min(1, -m[1, 2]))), math.atan2(m[0, 2], m[2, 2]),
                                      math.atan2(m[1, 0], m[1, 1]))]


def smooth_angles(a):
    return np.degrees(np.unwrap(np.radians(np.array(a)), axis=0))


def sample(rig, first, last):
    fps = bpy.context.scene.render.fps
    world = {k: [] for k in BONES}
    for f in range(first, last + 1):
        t = f * fps / 30 + rig.animation_data.action.frame_range[0]
        bpy.context.scene.frame_set(int(t), subframe=t - int(t))
        for k, b in BONES.items():
            world[k].append(np.array(rig.matrix_world @ rig.pose.bones[b].matrix))
    world = {k: np.array(v) for k, v in world.items()}
    rest = {k: np.array(rig.matrix_world @ rig.data.bones[b].matrix_local) for k, b in BONES.items()}

    def at(k):
        return world[k][:, :3, 3]

    def turned(k):
        a, b = world[k][:, :3, :3], rest[k][:3, :3]
        a, b = a / np.linalg.norm(a, axis=1, keepdims=True), b / np.linalg.norm(b, axis=0)
        return smooth_angles([angles(m @ b.T) for m in a])

    def span(*ks):
        return sum(np.linalg.norm(rest[a][:3, 3] - rest[b][:3, 3]) for a, b in zip(ks, ks[1:]))
    leg = (R.THIGH + R.SHIN) / span("tl", "kl", "fl")
    arm = (R.UPPER + R.FORE) / span("ul", "ll", "hl")
    out = {"h": (at("hips") - rest["hips"][:3, 3]) * leg, "hr": turned("hips"), "c": turned("chest")}
    for side, ball, foot, sg in (("L", "bl", "fl", 1), ("R", "br", "fr", -1)):
        p = (at(ball) - rest[ball][:3, 3]) * leg
        r = turned(foot)
        out[side] = np.column_stack((p[:, 0] + sg * 0.14, p[:, 1] - 0.13, np.maximum(0, p[:, 2] - 0.01), r[:, 2], r[:, 0]))
    mid = (at("ul") + at("ur")) / 2
    out["g"], out["l"] = (at("hr") - mid) * arm, (at("hl") - mid) * arm
    d = at("index") - at("little")  # a fist holds the blade along its thumb side
    d /= np.linalg.norm(d, axis=1)[:, None]
    out["b"] = np.column_stack((smooth_angles(np.degrees(np.arctan2(d[:, 0], -d[:, 1]))), np.degrees(np.arcsin(d[:, 2]))))
    return out


def main():
    packs = os.environ.get("FENRIR_ANIMATION_PACKS")
    if not packs:
        raise SystemExit("set FENRIR_ANIMATION_PACKS to the folder that holds the unpacked packs")
    takes, loaded = {}, None
    for name, (path, clip, first, last) in CUTS.items():
        if path != loaded:
            bpy.ops.wm.read_factory_settings(use_empty=True)
            bpy.ops.import_scene.gltf(filepath=os.path.join(packs, path))
            rig = next(o for o in bpy.data.objects if o.type == "ARMATURE")
            for t in rig.animation_data.nla_tracks:
                t.mute = True
            loaded = path
        act = bpy.data.actions[clip]
        rig.animation_data.action = act
        rig.animation_data.action_slot = act.slots[0]
        takes[name] = {k: np.round(v, 3).tolist() for k, v in sample(rig, first, last).items()}
        print(name, clip, last - first + 1, "frames")
    with open(OUT, "w") as f:
        f.write("{\n" + ",\n".join(f'"{n}": {{\n' + ",\n".join(f'  "{c}": {json.dumps(v)}' for c, v in t.items()) + "}"
                                    for n, t in takes.items()) + "\n}\n")
    print("wrote", os.path.basename(OUT), os.path.getsize(OUT))


main()
