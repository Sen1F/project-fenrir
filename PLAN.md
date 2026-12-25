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
- S-10 EditMode tests for duel, run and config, run offline (450 passing at the time of writing).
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
- S-23 Combat frames used by the duel screen.
- S-25 Difficulty calibrated with the simulator against a player who misses one reaction in five.
- S-26 Duel screen rebuilt for the new input: slashes, guard, spell and ultimate buttons, openings.
- S-27 `Spells.json` loaded by the app and passed to the run.
- S-28 Rendered Ash Wolf and Ember Stag; creature images held per fight.
- S-29 Run rules: one trait judgement per fight, equal XP, earlier shrines, retry rule,
  re-sized thresholds, save version `0.3.0`.
- S-30 First-fight lesson, pause, settings, skips, safer saves.
- S-31 Generated sound and iOS haptics.
- S-32 A passive and a changed spell for each form.

Presentation work is compiled but has not been run.

## Left to V1

- S-17 Finish the first Editor import (under way); fix compile and import problems; commit the
  `.meta` files.
- S-18 Run the Unity Test Runner EditMode suite, including `SaveManagerTests`.
- S-19 First playtest of a full run.
- S-33 Automated playthrough and a one-command build.
- S-20 Choose the signing team; iOS device build; check Keychain, haptics, sound and memory.
- S-34 Level-up flare and new-spell light after a fight (`COMBAT_MODEL.md` section 10).
- S-16 Tune thresholds, difficulty and duel timings from playtests.
- S-35 Delete the superseded 3D code once the slice has been played (`DECISIONS.md`, item 7).

## Open decisions for the owner

Listed in `DECISIONS.md`. They are built as recommended, provisionally, and judged by playing.

- Currency has no designed source and is left out of the slice.
- Combat questions: `COMBAT_MODEL.md`, "Open questions for the owner".
