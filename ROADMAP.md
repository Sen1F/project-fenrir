# Roadmap

Scope is the first-person run-based slice described in `SLICE_DESIGN.md`. Phases 0 to 2
(design, foundation, architecture) are complete and merged. The earlier plan for a
semi-open-world 3D game was dropped on 2026-12-11. No dates are given: the schedule depends on
when a Unity licence is available.

## Phase 3 — Slice rules and tests (done, unverified in Unity)

- [x] Duel simulation without UnityEngine: defend then punish (dodge, block, parry, openings,
  patterns, spells, packs, boss)
- [x] Run levels and a 1-10 difficulty rating, calibrated with the simulator
- [x] Run model: 12-stage path, forks, waystones, two shrines, codex
- [x] Twelve draft evolution forms
- [x] Config loader for dictionary-based JSON; trait persistence in the save
- [x] Offline compile, test and run simulation tools
- [x] Generated silhouette-and-glow images, with combat frames for every creature
- [x] Tests passing offline (294 at the time of writing)

## Phase 4 — Presentation (written, not yet run)

- [ ] Screens built in code: awakening, path, duel, shrine, run summary, codex
- [ ] Rebuild the duel screen for the new input (slashes, guard, spells) and the combat frames
- [ ] Load spells in the app
- [ ] Wire the run model's trait sink to the accumulator and the save

## Phase 5 — In-Editor verification and first playtest (blocked on a Unity licence)

- [ ] Open the project in the Editor and fix compile or import problems
- [ ] Run the Unity Test Runner EditMode suite, including `SaveManagerTests`
- [ ] First playtest of a full run

## Phase 6 — Device build (blocked on a Unity licence)

- [ ] iOS device build and Keychain check on device
- [ ] Touch gesture feel on device

## Phase 7 — Tuning

- [ ] Owner approval of the twelve evolution thresholds
- [ ] Duel timing and difficulty
- [ ] Decide on a closest-form fallback at the final shrine

## Not planned for the slice

Currency, free movement, and the day/night clock.
