# Brief for ChatGPT

Paste everything below the line into ChatGPT and attach the images in `to-chatgpt/`.

---

I'm making an original dark-fantasy mobile game. I need a 3D creature model built in Blender
that my own scripts will pose and render. Please build the **Ash Wolf**: a gaunt wolf made of
cooled ash and charcoal, with molten ember cracks under its hide, glowing eyes and a glowing maw.
It is an original creature: do not base it on any existing game, film or franchise.

How it is seen in the game:

- The player faces it head-on in a duel, in first person, on a phone in landscape. It fills most
  of the screen. It must read instantly as a dangerous opponent in a fighting stance.
- It is rendered as a near-black silhouette with only the glow showing (eyes, maw, ember
  cracks), so the **outline** carries the design: bold shapes, a few large fur clumps rather
  than many fine hairs, clearly separated legs, ears and jaw. Fine detail under about 1% of its
  height will not be seen.
- The glow must be the brightest part, with cracks big enough to read on a small screen.

What I need back:

1. A `.blend` file (Blender 4.5) with the wolf as one mesh, about 20k to 60k triangles, with
   separate objects or material slots for: body, eyes, maw interior, teeth, ember cracks. Two
   materials are enough: "body" (dark) and "glow" (emissive). No textures needed.
2. An armature rigged to the mesh with clean weights: spine (at least 4 bones), neck, head, jaw
   (opens), both ears, tail (at least 3 bones), and four legs with IK on the feet. Rest pose
   standing, facing the camera along the negative Y axis, feet on the ground plane at Z = 0.
3. Preview renders of these poses, camera head-on at the creature's eye height, as PNGs:
   idle stance (low, hackles up, snarling), wind-up (coiled back, weight on the hind legs, head
   low), strike (a low lunge straight at the viewer, jaws wide, forepaws reaching), and stagger
   (head knocked back and to one side, weight off one foreleg).
4. A short note listing the bone names.

Please also give me three alternative concept silhouettes (front view, pure black on white) of
the same creature so I can pick a direction before you build.
