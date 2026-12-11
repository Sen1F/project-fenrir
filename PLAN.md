# Plan

Ticket-level plan for the first-person run-based slice (`SLICE_DESIGN.md`; combat in
`COMBAT_MODEL.md`). The earlier 3D ticket list was removed when the scope changed on
2026-12-11. Phase overview: `ROADMAP.md`.

## Done

- S-01 Slice design document.
- S-02 Duel simulation (`Fenrir.Duel`), without UnityEngine.
- S-03 Run model (`Fenrir.Run`): path, controller, forms, codex.
- S-04 Twelve draft evolution signatures in `EvolutionSignatures.json`.
- S-05 `ConfigLoader` for dictionary configs.
- S-06 Trait persistence in the save; save version `0.2.0`.
- S-07 Offline compile, test and simulation tools (`tools/`).
- S-08 Generated art images (`tools/art`, `Resources/Art`).
- S-09 Fixes: element derivation from all 16 seed bytes; dictionary configs loading empty;
  trait values missing from the save; evolution candidates sorted best first.
- S-10 EditMode tests for duel, run and config, run offline (294 passing at the time of writing).
- S-11 Presentation layer (`Scripts/Presentation`): UI kit, forest backdrop and app shell.
- S-12 Screens: title, codex, journal, awakening, path, encounter, duel, shrine, death, summary.
- S-13 Touch gestures and Editor key mapping for the duel.
- S-14 Trait signals routed through one sink to the accumulator; save after every stage.
- S-15 `Bootstrap` loads configs with `ConfigLoader` and starts the slice.
- S-21 Fixes from the rules review (timing independent of frame rate, save recovery, element
  balance, kill counting, enemy file validation).
- S-22 Art revision: creatures face the viewer, with a frame for each wind-up, strike,
  recovery and stagger.
- S-24 Combat rules rebuilt as defend then punish: guard and openings, slashes, parry, patterns,
  spells, run levels, the 1-10 difficulty rating and build matchup.
- S-25 Difficulty calibrated with the simulator against a player who misses one reaction in five.

## To do

- S-26 Rebuild the duel screen for the new input: slash directions, guard button, spell and
  ultimate buttons, openings. It still has the earlier controls.
- S-27 Load `Spells.json` in the app and pass it to the run; until then duels in the game have
  no spells.
- S-23 Use the combat frames in the duel screen.
- S-16 Tune thresholds and duel timings from playtests. Open decisions are in `DECISIONS.md`.

## Blocked on a Unity licence

The Unity account is suspended, so the Editor has no licence. Nothing has been run or seen in the
Editor and the game has not been played.

- S-17 Open the project in the Editor; fix compile and import problems.
- S-18 Run the Unity Test Runner EditMode suite, including `SaveManagerTests`
  (which cannot run offline).
- S-19 First playtest of a full run.
- S-20 iOS device build and Keychain check.

## Open decisions for the owner

- Approve or change the twelve signature thresholds.
- Should a player who meets no signature at the final shrine receive the closest form?
- Delete the superseded 3D scripts (`Entities`, `World`, `Input`, parts of `UI`) and the
  `EmberForest` scene, or keep them?
- Currency has no designed source and is left out of the slice.
- Combat questions: `COMBAT_MODEL.md`, "Open questions for the owner".
