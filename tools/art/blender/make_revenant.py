#!/usr/bin/env python3
"""Build the Ash Revenant: model, skeleton, clips, FBX and the timing file beside it.

    python3 tools/art/blender/make_revenant.py                    # build, export, check
    python3 tools/art/blender/make_revenant.py --sheets           # and redraw the preview sheets
    python3 tools/art/blender/make_revenant.py --video            # and the preview films
    python3 tools/art/blender/make_revenant.py --look DIR clip..  # quick sheets only, no export; --eye x,y,z,tx,ty,tz

Run with plain python3 it relaunches itself inside Blender (headless, scripts in files disabled).
Set BLENDER to the executable to use another than /Applications/Blender.app.
"""
import json
import math
import os
import subprocess
import sys
import tempfile

HERE = os.path.dirname(os.path.abspath(__file__))
ROOT = os.path.abspath(os.path.join(HERE, "..", "..", ".."))
OUT = os.path.join(ROOT, "src", "ProjectFenrir", "Assets", "_Project", "Resources", "Creatures")
FBX = os.path.join(OUT, "ash_revenant.fbx")
TIMES = os.path.join(OUT, "ash_revenant.json")
PREVIEW = os.path.join(os.path.dirname(HERE), "preview", "revenant3d")

try:
    import bpy
except ImportError:
    exe = os.environ.get("BLENDER", "/Applications/Blender.app/Contents/MacOS/Blender")

    def blender(*args):
        return subprocess.call([exe, "-b", "--factory-startup", "--disable-autoexec", "--python-exit-code", "1",
                                "--python", os.path.abspath(__file__), "--", *args])
    code = blender(*sys.argv[1:])
    if code == 0 and "--look" not in sys.argv:
        code = blender("--check")  # a fresh Blender reads the file back
    sys.exit(code)

sys.path.insert(0, HERE)
sys.dont_write_bytecode = True
import addon_utils  # noqa: E402
import numpy as np  # noqa: E402
from mathutils import Matrix, Vector  # noqa: E402

import duelist_motion as M  # noqa: E402
import duelist_rig as R  # noqa: E402
import duelist_scene as D  # noqa: E402
import revenant_model as model  # noqa: E402
import revenant_motion as motion  # noqa: E402
import revenant_surface as surface  # noqa: E402

FPS = M.FPS
JUMP = 46.0  # degrees in one frame; the wrist in the middle of a cut comes close to it


def build(only=None, final=False):
    bpy.ops.wm.read_factory_settings(use_empty=True)
    groups = model.cloth_groups()
    bones = R.skeleton(model.chains(groups))
    clips = motion.clips()
    if only:  # a quick look needs just these, the loops, and the blows that links lean on
        lean = {n for c in clips if c.name in only for n in (c.info.get("follows"), c.start.replace("met_", "blow_"))}
        clips = [c for c in clips if c.loop or c.name in only or c.name in lean]
    solver = R.Solver(bones)
    frames, report = M.animate(clips, solver, M.Cloth(groups, bones))
    body_bones = {n: b for n, b in bones.items() if not n.startswith(("robe", "cape", "hood"))}
    quick = sorted(((*M.quickest(f, body_bones), n) for n, f in frames.items()), reverse=True)
    print("quickest joints:", ", ".join(f"{n} {bone} {turn:.0f} deg at {f}" for turn, bone, f, n in quick[:6]))
    if quick[0][0] > JUMP:
        raise SystemExit(f"a joint jumps: {quick[0]}")
    for c in clips:  # stop here rather than after the export
        if c.contact and "ranged" not in c.info:
            f = frames[c.name]
            up = {s: [min(p[f"{b}.{s}"][1][2] - bones[f"{b}.{s}"][0][2] for b in ("foot", "toe")) for p in f] for s in "LR"}
            wrong, _ = M.strikes_well({n: [p[n][1] for p in f] for n in ("hips", "chest", "hand.R", "sword_tip")},
                                      {n: [p[n][0] for p in f] for n in ("hips", "chest")}, up, c.contact)
            if wrong:
                raise SystemExit(f"{c.name}: {'; '.join(wrong)}")
    rig = D.armature("ash_revenant", bones)
    body_list, sword_list = model.build_lists()
    os.makedirs(OUT, exist_ok=True)
    if final:
        mats = model.materials(*surface.write(OUT))
    else:  # a look changes nothing in the game's folder
        with tempfile.TemporaryDirectory() as tmp:
            mats = model.materials(*surface.write(tmp))
    body = model.to_mesh("revenant_body", body_list, mats)
    D.skin(body, body_list.w, rig)
    sword = model.to_mesh("greatsword", sword_list, mats)
    grip = bones["sword"][0]
    rest = np.eye(4)
    rest[:3, 0], rest[:3, 1] = R.REST_HAND["R"][1], R.REST_HAND["R"][0]
    rest[:3, 2] = np.cross(rest[:3, 0], rest[:3, 1])
    rest[:3, 3] = grip
    rest = Matrix(rest.tolist())
    D.hang(sword, rig, "sword", rest)
    actions, drift = D.bake(rig, clips, frames)
    tris = {o.name: len(o.data.polygons) for o in (body, sword)}
    print("triangles", tris, sum(tris.values()), "bones", len(bones), "joint drift", drift)
    for name, notes in report.items():
        bad = {k: (round(v, 3), f"frame {f}") for k, (v, f) in notes.items() if v > 0.012}
        if bad:
            print("  out of reach:", name, bad)
    for c in clips:
        if c.contact and "follows" not in c.info:
            tips = [frames[c.name][f]["sword_tip"][1] for f in range(c.contact - 2, c.contact + 3)]
            print("  tip", c.name, " ".join("(%.2f %.2f %.2f)" % tuple(t) for t in tips))
    return dict(rig=rig, body=body, sword=sword, rest=rest, clips=clips, actions=actions, frames=frames)


def picks(clip, n):
    """Frames worth looking at: for a blow, dense through the swing."""
    if clip.contact:
        c = clip.contact
        t = c - 6 if clip.name != "blow_heavy" else c - 8
        base = [0, t // 3, 2 * t // 3, t, c - 3, c - 1, c, c + 1, c + 3, c + 7, c + 14, c + 20, clip.length]
        return sorted(set(min(clip.length, f) for f in base))
    if clip.snap and clip.length < 40:
        return [0, 1, 2, 3, 5, 8, 11, 15, 20, clip.length]
    return sorted(set(round(clip.length * k / (n - 1)) for k in range(n)))


def sheet(s, names, path, wrap=99, n=10, pick=None):
    cam, _ = s["stage"]
    text = s["text"]
    by = {c.name: c for c in s["clips"]}
    rows = []
    with tempfile.TemporaryDirectory() as tmp:
        for name in names:
            clip = by[name]
            D.use(s["rig"], s["actions"][name])
            row = []
            for f in pick or picks(clip, n):
                if f > clip.length:
                    continue
                bpy.context.scene.frame_set(f)
                text.data.body = f"{name} {f / FPS:.2f}s" + ("  CONTACT" if f == clip.contact else "")
                row.append(D.shoot(os.path.join(tmp, "c.png")))
            rows += [row[i:i + wrap] for i in range(0, len(row), wrap)]
    D.save_sheet(rows, path)
    print("sheet", path)


def dress(s, cell):
    s["stage"] = D.stage(cell)
    s["text"] = D.label(s["stage"][0])


def numbers(s):
    out = {}
    for c in s["clips"]:
        e = {"length": round(c.length / FPS, 4), "loop": c.loop, "from": c.start, "to": c.end}
        if c.contact:
            e["contact"] = round(c.contact / FPS, 4)
        if c.chain:
            e["chain"] = round(c.chain / FPS, 4)
        if "follows" in c.info:
            e["follows"], e["becomes"] = c.info["follows"], c.info["becomes"]
        if "travel" in c.info:
            e["travel"] = c.info["travel"]
        if "moves" in c.info:
            e["moves"] = [round(f / FPS, 4) for f in c.info["moves"]]
        if "speed" in c.info:
            e["speed"] = c.info["speed"]
        if "take_of" in c.info:
            e["take_of"] = c.info["take_of"]
        if "side" in c.info:
            e["side"] = c.info["side"]
        if "ranged" in c.info:
            e["ranged"] = True
        out[c.name] = e
    return {"model": "ash_revenant", "fps": FPS, "clips": out}


def check():
    """Read the FBX back into an empty scene and hold it to the contract."""
    bpy.ops.wm.read_factory_settings(use_empty=True)
    addon_utils.enable("io_scene_fbx")
    bpy.context.scene.render.fps = FPS
    # Raw axes: exactly the numbers in the file, Y up.
    bpy.ops.import_scene.fbx(filepath=FBX, use_manual_orientation=True, axis_forward="Y", axis_up="Z",
                             automatic_bone_orientation=False, ignore_leaf_bones=False)
    want = json.load(open(TIMES))["clips"]
    arm = [o for o in bpy.data.objects if o.type == "ARMATURE"]
    meshes = {o.name: o for o in bpy.data.objects if o.type == "MESH"}
    fail = []

    def need(ok, text):
        print(("ok    " if ok else "FAIL  ") + text)
        if not ok:
            fail.append(text)
    need(len(arm) == 1, f"one armature: {[o.name for o in arm]}")
    rig = arm[0]
    # The importer joins each bone to its parent where they touch, which would pin the hips.
    bpy.context.view_layer.objects.active = rig
    bpy.ops.object.mode_set(mode="EDIT")
    for b in rig.data.edit_bones:
        b.use_connect = False
    bpy.ops.object.mode_set(mode="OBJECT")
    need(set(meshes) == {"revenant_body", "greatsword"}, f"meshes: {sorted(meshes)}")
    tris = sum(sum(len(p.vertices) - 2 for p in o.data.polygons) for o in meshes.values())
    need(tris <= 25000, f"triangles: {tris}")
    mats = {m.name for o in meshes.values() for m in o.data.materials}
    need(mats == set(model.MATS), f"materials: {sorted(mats)}")
    for o in meshes.values():  # shade, cracks, blade edge, hang: the stage reads them
        c = np.array([d.color[:] for d in o.data.color_attributes[0].data]) if o.data.color_attributes else np.zeros((1, 4))
        need(c[:, 1].min() < 0.05 and c[:, 1].max() > 0.6 and len(o.data.uv_layers) == 1,
             f"{o.name}: one set of UVs, vertex colours from {np.round(c.min(0), 2)} to {np.round(c.max(0), 2)}")
        glows = [c[li, 1] for p in o.data.polygons if o.data.materials[p.material_index].name == "ember" for li in p.loop_indices]
        need(min(glows) > 0.95, f"{o.name}: its ember parts glow fully, at least {min(glows):.2f}")
    print("      transforms:", {o.name: (tuple(round(x, 3) for x in o.rotation_euler), tuple(round(x, 3) for x in o.scale))
                                for o in (rig, meshes["revenant_body"])})
    names = {a.name.split("|")[1] if "|" in a.name else a.name: a for a in bpy.data.actions}
    need(set(names) == set(want), f"clips: {len(names)}, missing {sorted(set(want) - set(names))}, extra {sorted(set(names) - set(want))}")
    for n, a in names.items():
        ln = (a.frame_range[1] - a.frame_range[0]) / FPS
        if abs(ln - want[n]["length"]) > 0.02:
            need(False, f"length of {n}: {ln:.3f} against {want[n]['length']:.3f}")

    def points(name):
        dg = bpy.context.evaluated_depsgraph_get()
        ob = meshes[name].evaluated_get(dg)
        me = ob.to_mesh()
        co = np.empty(len(me.vertices) * 3)
        me.vertices.foreach_get("co", co)
        m = np.array(ob.matrix_world)
        co = co.reshape(-1, 3) @ m[:3, :3].T + m[:3, 3]
        ob.to_mesh_clear()
        return co

    def pose(name, f):
        a = names[name]
        rig.animation_data_create()
        for t in rig.animation_data.nla_tracks:
            t.mute = True
        rig.animation_data.action = a
        if a.slots:
            rig.animation_data.action_slot = a.slots[0]
        bpy.context.scene.frame_set(int(round(a.frame_range[0])) + f)
        bpy.context.view_layer.update()

    rest = meshes["revenant_body"]
    raw = np.array([rest.matrix_world @ v.co for v in rest.data.vertices])
    need(2.2 <= raw[:, 1].max() <= 2.45 and abs(raw[:, 1].min()) < 0.03,
         f"stands {raw[:, 1].min():.3f} to {raw[:, 1].max():.3f} m on the file's Y axis")
    edges = np.array([e.vertices[:] for e in rest.data.edges])
    rest_len = np.linalg.norm(raw[edges[:, 0]] - raw[edges[:, 1]], axis=1)
    pose("idle", 0)
    eyes = rig.matrix_world @ rig.pose.bones["head"].head
    toe = rig.matrix_world @ rig.pose.bones["toe.L"].tail
    need(toe.z < -0.2, f"left toe ahead towards -Z: {toe.z:.2f}")
    left = rig.matrix_world @ rig.pose.bones["hand.L"].head
    need(left.x < 0, f"its left hand on the file's -X (the player's right once Unity mirrors X): {left.x:.2f}")
    print(f"      head joint in the ready pose {eyes.y:.2f} m up")
    worst = {}
    seams = {}
    links = []
    ready = None
    for n in want:
        end = round(want[n]["length"] * FPS)
        for f in sorted(set(list(range(0, end + 1, 6)) + [end])):
            pose(n, f)
            p = points("revenant_body")
            ln = np.linalg.norm(p[edges[:, 0]] - p[edges[:, 1]], axis=1)
            big = rest_len > 0.004
            k = ln[big] / rest_len[big]
            w = worst.setdefault(n, [9, 0, 9])
            w[0], w[1], w[2] = min(w[0], np.percentile(k, 0.5)), max(w[1], np.percentile(k, 99.5)), min(w[2], p[:, 1].min())
            if f in (0, end) and not (f == 0 and "travel" in want[n]):
                seams.setdefault(want[n]["from"] if f == 0 else want[n]["to"], []).append((n, f, p.copy()))
        if "follows" in want[n]:  # a link takes over exactly where the blow before it lets go
            pose(want[n]["follows"], round(want[want[n]["follows"]]["chain"] * FPS))
            links.append((np.abs(points("revenant_body") - seams[want[n]["from"]][0][2]).max(), n))
            seams[want[n]["from"]].clear()
        if n == "idle":
            ready = 1
    for n, (lo, hi, low) in worst.items():
        if lo < 0.55 or hi > 1.6 or low < -0.06:
            print(f"      skin {n}: edges x{lo:.2f} to x{hi:.2f}, lowest point {low:.3f}")
    for name, group in seams.items():
        if name in ("ready", "guard", "open") and ready:
            gap = max(np.abs(p - group[0][2]).max() for _, _, p in group)
            need(gap < 0.01, f"pose '{name}' identical at {len(group)} clip ends: worst {gap * 1000:.1f} mm")
    need(max(links)[0] < 0.01, f"{len(links)} links begin where the blow before them lets go: worst {max(links)[0] * 1000:.1f} mm ({max(links)[1]})")
    # The blade in the hand, and pointing at the player at each contact.
    for n, c in want.items():
        if "contact" in c and "ranged" not in c and "follows" not in c:
            pose(n, round(c["contact"] * FPS))
            tip = rig.matrix_world @ rig.pose.bones["sword_tip"].head
            s = points("greatsword")
            off = np.linalg.norm(s - np.array(tip), axis=1).min()
            print(f"      {n}: contact {c['contact']:.2f}s, tip {-tip.z:.2f} m ahead, {tip.y:.2f} m up, blade on its bone within {off * 1000:.0f} mm")
            if off > 0.02:
                fail.append("sword off its bone")
    # Every blow and every link: both feet bear by contact, and hips, chest, hand and blade peak in that order.
    stand = {b.name: (rig.matrix_world @ b.head_local).y for b in rig.data.bones}
    struck = [n for n, c in want.items() if "contact" in c and "ranged" not in c]
    for n in struck:
        contact = round(want[n]["contact"] * FPS)
        at, turn, up = {}, {}, {"L": [], "R": []}
        for f in range(min(contact + 8, round(want[n]["length"] * FPS)) + 1):
            pose(n, f)
            m = {b: rig.matrix_world @ rig.pose.bones[b].matrix for b in ("hips", "chest", "hand.R", "sword_tip", "foot.L", "foot.R", "toe.L", "toe.R")}
            for b in ("hips", "chest", "hand.R", "sword_tip"):
                at.setdefault(b, []).append(np.array(m[b].translation))
                turn.setdefault(b, []).append(np.array(m[b].to_3x3().normalized()))
            for s in "LR":
                up[s].append(min(m[f"{b}.{s}"].translation.y - stand[f"{b}.{s}"] for b in ("foot", "toe")))
        wrong, line = M.strikes_well(at, turn, up, contact)
        print(f"      {n}: {line}")
        if wrong:
            need(False, f"{n}: {'; '.join(wrong)}")
    need(True, f"{len(struck)} blows and links looked at for feet and order")
    print("file sizes", os.path.getsize(FBX), os.path.getsize(TIMES))
    if fail:
        raise SystemExit("contract check failed: " + "; ".join(fail))


SHEETS = {
    "blows_1.jpg": ["blow_left", "blow_right", "blow_overhead"],
    "blows_2.jpg": ["blow_low", "blow_thrust", "blow_heavy"],
    "parried.jpg": ["aside_left", "aside_left_b", "aside_right", "aside_right_b", "aside_up", "aside_up_b"],
    "guarded.jpg": ["guard_hit", "guard_hit_left", "guard_hit_right", "guard_break", "guard_break_left", "guard_break_right"],
    "hurt.jpg": ["reel_left", "reel_left_b", "reel_right", "reel_right_b", "reel_up", "reel_up_b", "reel_down", "reel_down_b",
                 "finisher_hit", "recover"],
    "moves.jpg": ["blow_thrown", "rush", "stalk_left", "stalk_right", "stalk_forward", "stalk_back"],
    "held.jpg": ["idle", "guard", "open", "approach", "taunt", "death"],
}


def main(args):
    if "--check" in args:
        return check()
    s = build(None if "--look" not in args else set(args) | (set(STRING) if {"string", "film"} & set(args) else set())
              | ({n for n, _ in COWL} if "cowl" in args else set()) | (set(STEPS) if "steps" in args else set()), "--look" not in args)
    if "--look" in args:
        k = args.index("--look")
        where, names = args[k + 1], [a for a in args[k + 2:] if not a.startswith("--")]
        dress(s, (300, 300))
        if "--eye" in args:  # another viewpoint: x,y,z,towards x,y,z
            e = [float(v) for v in args[args.index("--eye") + 1].split(",")]
            names.remove(args[args.index("--eye") + 1])
            D.look(s["stage"][0], e[:3], e[3:])
        if "string" in names:
            names.remove("string")
            strip(s, string_frames(s, STRING, 0), os.path.join(where, "string.png"), 14)
        if "film" in names:
            names.remove("film")
            film(s, os.path.join(where, "string.mp4"), string_frames(s, STRING))
        if "model" in names:
            turntable(s, os.path.join(where, "model.png"))
        if "steps" in names:
            steps(s, os.path.join(where, "steps.png"))
        if "cowl" in names:
            fire_behind(s)
            cowl(s, os.path.join(where, "cowl.png"))
        for n in names:
            if n not in ("model", "cowl", "steps"):
                sheet(s, [n], os.path.join(where, n + ".png"), 7, 14)
        return None
    if "--sheets" in args or "--video" in args:
        os.makedirs(PREVIEW, exist_ok=True)
        dress(s, (200, 200))
        if "--sheets" in args:
            for f, names in SHEETS.items():
                sheet(s, names, os.path.join(PREVIEW, f))
            strip(s, string_frames(s, STRING, 0), os.path.join(PREVIEW, "string.jpg"), 14, 2)
            telegraphs(s, os.path.join(PREVIEW, "first_third.jpg"))
            turntable(s, os.path.join(PREVIEW, "model.jpg"))
            steps(s, os.path.join(PREVIEW, "steps.jpg"))
            fire_behind(s)
            cowl(s, os.path.join(PREVIEW, "cowl.jpg"))
        if "--video" in args:
            film(s, os.path.join(PREVIEW, "string.mp4"), string_frames(s, STRING))
            film(s, os.path.join(PREVIEW, "blows.mp4"),
                 [(c.name, f) for c in s["clips"] if c.name.startswith("blow_") and "ranged" not in c.info for f in range(c.length)])
            film(s, os.path.join(PREVIEW, "reactions.mp4"), reaction_frames(s))
        for o in [s["stage"][0], *s["stage"][1], s["text"]]:
            bpy.data.objects.remove(o)
    addon_utils.enable("io_scene_fbx")
    D.export(FBX, s["rig"], s["body"], s["sword"], s["rest"], s["clips"], s["actions"])
    with open(TIMES, "w") as f:
        json.dump(numbers(s), f, indent=2)
        f.write("\n")
    return None


def telegraphs(s, path):
    """All six blows side by side a third of the way into the wind-up, small, as on a phone."""
    cam = s["stage"][0]
    rows = []
    with tempfile.TemporaryDirectory() as tmp:
        for part in (1 / 6, 1 / 3, 2 / 3):
            row = []
            for c in s["clips"]:
                if c.contact and "follows" not in c.info:
                    D.use(s["rig"], s["actions"][c.name])
                    bpy.context.scene.frame_set(round(c.contact * part))
                    s["text"].data.body = f"{c.name} {part:.2f}"
                    row.append(D.shoot(os.path.join(tmp, "t.png")))
            rows.append(row)
    D.save_sheet(rows, path)
    print("sheet", path, cam.name)


def turntable(s, path):
    cam = s["stage"][0]
    sc = bpy.context.scene
    old = (sc.render.resolution_x, sc.render.resolution_y)
    sc.render.resolution_x, sc.render.resolution_y = 480, 600
    D.use(s["rig"], s["actions"]["idle"])
    sc.frame_set(0)
    s["text"].hide_render = True
    row = []
    with tempfile.TemporaryDirectory() as tmp:
        for a, dist, h, t in ((0, 3.0, 1.7, 1.15), (45, 3.0, 1.7, 1.15), (180, 3.2, 1.7, 1.15), (-60, 3.0, 1.7, 1.15), (0, 1.25, 1.75, 1.72)):
            r = math.radians(a)
            D.look(cam, (math.sin(r) * dist, -math.cos(r) * dist, h), (0, 0, t))
            row.append(D.shoot(os.path.join(tmp, "m.png")))
    D.look(cam, (0, -3.0, 1.70), (0, 0, 1.22))
    s["text"].hide_render = False
    sc.render.resolution_x, sc.render.resolution_y = old
    D.save_sheet([row], path)
    print("sheet", path)


COWL = [("reel_left", 3), ("reel_left", 8), ("reel_right", 3), ("reel_right", 8), ("reel_down", 5), ("reel_down", 8), ("blow_overhead", 14), ("blow_overhead", 28)]


STEPS = ["blow_left", "thrust_to_left", "overhead_to_left"]


def steps(s, path):
    """The left blow from the side of the foot that steps, with the ground: is it down when the steel arrives?"""
    cam = s["stage"][0]
    by, rows = {c.name: c for c in s["clips"]}, []
    s["text"].hide_render = False
    D.look(cam, (-3.3, -0.5, 0.75), (0, -0.35, 0.95))
    with tempfile.TemporaryDirectory() as tmp:
        for n in STEPS:
            row = []
            for f in (-7, -5, -3, -2, -1, 0, 1, 4):
                D.use(s["rig"], s["actions"][n])
                bpy.context.scene.frame_set(by[n].contact + f)
                s["text"].data.body = f"{n} " + (f"{f / FPS:+.2f}s" if f else "CONTACT")
                row.append(D.shoot(os.path.join(tmp, "s.png")))
            rows.append(row)
    D.look(cam, (0, -3.0, 1.70), (0, 0, 1.22))
    D.save_sheet(rows, path)
    print("sheet", path)


def fire_behind(s):
    """Lights every edge as the stage's shader does (rim: the cube of how far a surface turns from the
    eye), so that what the fire in the fight will draw can be judged here."""
    for m in {m.name: m for o in (s["body"], s["sword"]) for m in o.data.materials}.values():
        nt = m.node_tree
        out = next(n for n in nt.nodes if n.type == "OUTPUT_MATERIAL")
        was = out.inputs["Surface"].links[0].from_socket
        facing, cube, glow, both = (nt.nodes.new(f"ShaderNode{k}") for k in ("LayerWeight", "Math", "Emission", "AddShader"))
        facing.inputs["Blend"].default_value = 0.5
        cube.operation = "POWER"
        cube.inputs[1].default_value = 3.0
        nt.links.new(facing.outputs["Facing"], cube.inputs[0])
        nt.links.new(cube.outputs[0], glow.inputs["Strength"])
        glow.inputs["Color"].default_value = (0.95, 0.42, 0.13, 1)
        nt.links.new(was, both.inputs[0])
        nt.links.new(glow.outputs[0], both.inputs[1])
        nt.links.new(both.outputs[0], out.inputs["Surface"])


def cowl(s, path):
    """The hood in the fire's light, near and small: at rest from all round, then from the player's place in motion. The
    near pictures are the player's own view through a longer lens."""
    cam, sc = s["stage"][0], bpy.context.scene
    lens, eye = cam.data.lens, (0, -3.0, 1.70)
    rows = []

    def shot(place, towards, zoom, name, tmp):
        cam.data.lens = lens * zoom
        D.look(cam, place, towards)
        s["text"].data.body = name
        s["text"].hide_render = zoom > 1  # the caption is placed for the plain lens
        return D.shoot(os.path.join(tmp, "c.png"))

    def head():
        return tuple(s["rig"].matrix_world @ s["rig"].pose.bones["head"].head)

    with tempfile.TemporaryDirectory() as tmp:
        D.use(s["rig"], s["actions"]["idle"])
        sc.frame_set(0)
        x, y, z = head()
        for zoom in (3.2, 1):
            row = []
            for a in (0, 35, 90, 135, 180, 225, 270, 325):
                r = math.radians(a)
                at = (x, y, z + 0.06) if zoom > 1 else (0, 0, 1.22)
                row.append(shot((at[0] + math.sin(r) * 3, at[1] - math.cos(r) * 3, 1.70), at, zoom, f"idle {a}", tmp))
            rows.append(row)
        for zoom in (3.2, 1):
            row = []
            for n, f in COWL:
                D.use(s["rig"], s["actions"][n])
                sc.frame_set(f)
                x, y, z = head()
                row.append(shot(eye, (x, y, z + 0.06) if zoom > 1 else (0, 0, 1.22), zoom, f"{n} {f / 30:.2f}s", tmp))
            rows.append(row)
    cam.data.lens = lens
    s["text"].hide_render = False
    D.look(cam, eye, (0, 0, 1.22))
    D.save_sheet(rows, path)
    print("sheet", path)


STRING = ["blow_left", "left_to_right", "right_to_overhead", "overhead_to_low", "low_to_thrust"]


def string_frames(s, names, lead_in=24):
    """(clip, frame) for every film frame: idle, then each blow cut at the point where the next takes over."""
    by = {c.name: c for c in s["clips"]}
    out = [("idle", by["idle"].length - lead_in + f) for f in range(lead_in)]
    for i, n in enumerate(names):
        out += [(n, f) for f in range(by[n].chain if i < len(names) - 1 else by[n].length)]
    return out + [("idle", f) for f in range(20)]


def reaction_frames(s):
    """Every reaction out of the moment it answers, and the death last."""
    out = []
    for c in s["clips"]:
        if c.info.get("knocks"):
            b = next(b for b in s["clips"] if b.name == "blow_" + c.start.replace("met_", ""))
            out += [(b.name, f) for f in range(b.contact - 10, b.contact)]
        elif c.name.startswith(("guard_", "reel_")) or c.name == "death":
            out += [(c.start, f) for f in range(8)]
        else:
            continue
        out += [(c.name, f) for f in range(c.length + 1)]
    return out + [("death", next(c.length for c in s["clips"] if c.name == "death"))] * 15


def film(s, path, order):
    """Plays clip frames back to back, exactly as the game would, at full speed."""
    sc = bpy.context.scene
    sc.render.resolution_x, sc.render.resolution_y = 640, 360
    s["text"].location.x = -math.tan(s["stage"][0].data.angle_y / 2) * 640 / 360 * 0.97
    rig = s["rig"]
    D.use(rig, None)
    rig.animation_data.action = None
    use, i = [], 0
    while i < len(order):  # each unbroken run of a clip's frames becomes a strip
        n, f0 = order[i]
        k = i
        while k + 1 < len(order) and order[k + 1] == (n, order[k][1] + 1):
            k += 1
        tr = rig.animation_data.nla_tracks.new()
        st = tr.strips.new(n, i, s["actions"][n])
        st.action_frame_start, st.action_frame_end = f0, order[k][1] + 0.999
        st.frame_start = i
        st.extrapolation = "NOTHING"  # held, the last strip would cover every frame before it
        if not st.action_slot:
            st.action_slot = s["actions"][n].slots[0]
        use.append(tr)
        i = k + 1
    sc.frame_start, sc.frame_end = 0, len(order) - 1

    def caption(scene, *_):
        s["text"].data.body = order[min(scene.frame_current, len(order) - 1)][0]
    bpy.app.handlers.frame_change_pre.append(caption)
    im = sc.render.image_settings
    im.file_format = "FFMPEG"
    sc.render.ffmpeg.format, sc.render.ffmpeg.codec = "MPEG4", "H264"
    sc.render.ffmpeg.constant_rate_factor = "MEDIUM"
    sc.render.filepath = path
    bpy.ops.render.render(animation=True)
    im.file_format = "PNG"
    bpy.app.handlers.frame_change_pre.remove(caption)
    for tr in use:
        rig.animation_data.nla_tracks.remove(tr)
    print("film", path)


def strip(s, order, path, wrap=12, step=1):
    """The same frames laid out side by side."""
    rows, row = [], []
    with tempfile.TemporaryDirectory() as tmp:
        now = None
        by = {c.name: c for c in s["clips"]}
        for n, f in order[::step]:
            if n != now:
                D.use(s["rig"], s["actions"][n])
                now = n
            bpy.context.scene.frame_set(f)
            s["text"].data.body = f"{n} {f}" + ("  CONTACT" if f == by[n].contact else "")
            row.append(D.shoot(os.path.join(tmp, "s.png")))
    rows = [row[i:i + wrap] for i in range(0, len(row), wrap)]
    D.save_sheet(rows, path)
    print("sheet", path)


main(sys.argv[sys.argv.index("--") + 1:] if "--" in sys.argv else [])
