#!/usr/bin/env python3
"""Render the Ember Stag's fight frames from a 3D model, in the game's silhouette-and-glow format.

    python3 tools/art/blender/make_stag.py              # all frames, checks, comparison sheets
    python3 tools/art/blender/make_stag.py _stagger     # one state (no sheets)

Run with plain python3 it relaunches itself inside Blender (headless). Blender defaults to
/Applications/Blender.app; set BLENDER to the executable to use another. Output goes to
tools/art/preview/blender_stag/ only. To put the frames into the game, run
    python3 tools/art/build.py ember_stag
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
import stag_model  # noqa: E402
import stag_poses  # noqa: E402

STAG = kit.Creature(
    id="ember_stag",
    out=os.path.join(kit.ART, "preview", "blender_stag"),
    build=stag_model.build,
    poses=stag_poses.POSES,
    apply=rigkit.apply,
    # Near eye height and further back than the wolf's, so the whole rack fits above the head.
    camera=((0, -3.7, 0.75), (0, 0, 0.58), 80),
    ground=(0.11, -0.18, 0.0),
    shade=(3.0, 4.4),
    turn=((0, 0.1, 0), (0, 0.1, 0.6)),
)

if __name__ == "__main__":
    sys.exit(kit.run(STAG, sys.argv[sys.argv.index("--") + 1:] if "--" in sys.argv else []))
