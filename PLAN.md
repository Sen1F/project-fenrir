# Plan

Ticket-level plan for the slice (`SLICE_DESIGN.md`; combat in `COMBAT_MODEL.md` and
`SPELLCASTING.md`). State of each feature: `V1_TRACKER.md`. Phase overview: `ROADMAP.md`.

## Done

- S-01 to S-16, the rules: duel simulation and run model without `UnityEngine`, run path, traits,
  evolution, forms in combat, saves, config loading, offline tools.
- The 2D screens, first-fight lesson, pause, settings, sound and haptics, checked in Unity by the
  EditMode tests and an automated playthrough.
- Strings of blows, a guard that wears and breaks, and the two input schemes.
- Caster rules for Fire: two hands, marks, pouring, drawing, heat, a weapon with a limit, the rush
  at a player who draws, keyboard and mouse.

## Now: the Fire duel in the ravine

The goal is one place and one duel that the owner plays on a Mac.

- D-01 Join the branches: `feature/stage-3d`, `feature/revenant-3d`, `feature/caster-look`,
  `feature/duel-sound`, `feature/stage-player` and the caster rules.
- D-02 Put the duel on stage under the caster rules; no sword in the player's hands.
- D-03 Take the element choice out of the way into the ravine: the awakening's element is used, and
  the first duel is Fire.
- D-04 The Revenant's movement, strings, rush and throw seen on the model, with readable tells.
- D-05 The caster's hands, spells and conjured weapon.
- D-06 Duel sound.
- D-07 Teach evading, flicking, pouring and drawing in the first fight.
- D-08 A scripted player to a win and a loss, frame times, then the Mac build.
- D-09 The owner plays and gives a verdict.

## After the verdict

- Changes the verdict asks for.
- Strings and models for the other enemies and the Emberlord.
- Water, Earth and Air: casting data, temper, movement, weapon.
- The other places of the run, and the run walked in 3D.
- The skill path (`PROGRESSION.md`).
- Forms fitted to casting; the full spell list (`DECISIONS.md`, items 10 and 19).
- iPhone: touch layout, signing team, device build, Keychain, haptics, memory.

## Open decisions for the owner

`DECISIONS.md`.
