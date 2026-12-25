#!/usr/bin/env python3
"""Render the Ash Wolf's fight frames from a 3D model, in the game's silhouette-and-glow format.

    python3 tools/art/blender/make_wolf.py              # all frames, checks, comparison sheets
    python3 tools/art/blender/make_wolf.py _stagger     # one state (no sheets)

Run with plain python3 it relaunches itself inside Blender (headless). Blender defaults to
/Applications/Blender.app; set BLENDER to the executable to use another. Output goes to
tools/art/preview/blender_wolf/ only. To put the frames into the game, run
    python3 tools/art/build.py ash_wolf
"""
import os
import subprocess
import sys

HERE = os.path.dirname(os.path.abspath(__file__))
try:
    import bpy  # noqa: F401
except ImportError:
    exe = os.environ.get("BLENDER", "/Applications/Blender.app/Contents/MacOS/Blender")
    cmd = [exe, "-b", "--factory-startup", "--python-exit-code", "1", "--python", __file__, "--"]
    sys.exit(subprocess.call(cmd + sys.argv[1:]))

sys.path[:0] = [HERE, os.path.dirname(HERE)]
sys.dont_write_bytecode = True
import kit  # noqa: E402
import rigkit  # noqa: E402
import wolf_model  # noqa: E402
import wolf_poses  # noqa: E402

WOLF = kit.Creature(
    id="ash_wolf",
    out=os.path.join(kit.ART, "preview", "blender_wolf"),
    build=wolf_model.build,
    poses=wolf_poses.POSES,
    apply=rigkit.apply,
    # A little above the wolf's head, so the hunched shoulders and back show behind it.
    camera=((0, -3.1, 0.74), (0, 0, 0.40), 85),
    ground=(0.2, -0.24, 0.0),
    shade=(2.2, 3.6),
    turn=((0, 0.1, 0), (0, 0.1, 0.40)),
)

if __name__ == "__main__":
    sys.exit(kit.run(WOLF, sys.argv[sys.argv.index("--") + 1:] if "--" in sys.argv else []))
