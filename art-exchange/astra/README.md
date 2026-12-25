# Astra exchange

A hand-off folder between this project and an outside 3D tool used through ChatGPT.

- `PROMPT.md`: the brief to paste into ChatGPT, with the format the game needs.
- `to-chatgpt/`: reference images to upload with the prompt (current creature frames, the duel
  mock, and the Blender trial wolf).
- `from-chatgpt/`: put whatever comes back here (`.blend`, `.glb`, `.fbx`, renders, notes).

Nothing in `to-chatgpt/` or `from-chatgpt/` is committed. Files that come back are checked first:
models are opened in Blender with automatic script execution off, and only original art that
passes the format checks is moved into `tools/art/`.
