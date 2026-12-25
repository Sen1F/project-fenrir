# Plan

Ticket-level plan for the slice (`SLICE_DESIGN.md`; combat in `COMBAT_MODEL.md` and
`SPELLCASTING.md`). State of each feature: `V1_TRACKER.md`. Phase overview: `ROADMAP.md`.

## Done

- The rules: duel simulation and run model without `UnityEngine`, run path, traits, evolution,
  forms in combat, saves, config loading, offline tools.
- The 2D screens, first-fight lesson, pause, settings, sound and haptics, checked in Unity by the
  EditMode tests and an automated playthrough; a one-command verification and build.
- Strings of blows, a guard that wears and breaks, and the two input schemes.
- Caster rules for Fire: two hands, marks, pouring, drawing, heat, a weapon with a limit, an enemy
  that learns, keyboard and mouse.

## Now: the Fire duel in the ravine

The goal is one place and one duel that the owner plays on a Mac. `feature/stage-3d` has the
ravine, the Revenant model, the duel under the caster rules (locked to Fire, bare hands), its
sounds and the way in from the title.

- D-01 Join the rest: the newest of `feature/combat-flow`, `feature/caster-look` and
  `feature/stage-player` into the stage.
- D-02 The Revenant's movement, strings, rush and throw seen on the model, with readable tells.
- D-03 The casting look: moves for each cast, the flame shield, the conjured weapon.
- D-04 Teach evading, flicking, pouring and drawing in the first fight.
- D-05 Make the picture agree with the rules, lose no input and keep the frame time.
- D-06 Scripted players pass on the build, for a good and a poor player.
- D-07 A review of that build's recordings passes it; then the central session watches it.
- D-08 The owner plays and gives a verdict.

## After the verdict

- Changes the verdict asks for.
- Strings and models for the other enemies and the Emberlord.
- Water, Earth and Air: casting data, temper, movement, weapon.
- The other places of the run, and the run walked in 3D.
- The skill path: the first six Fire skills, then the rest (`PROGRESSION.md`, on
  `chore/progression`).
- Forms fitted to casting; the full spell list (`DECISIONS.md`, items 10 and 19).
- Advanced moves and ultimates.
- Level-up flare and new-spell light after a fight.
- iPhone: touch layout, signing team, device build, Keychain, haptics, memory.

## Open decisions for the owner

`DECISIONS.md`.
