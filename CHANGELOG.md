# Changelog

All notable changes to Project Fenrir will be documented here.
Format: [Keep a Changelog](https://keepachangelog.com/en/1.0.0/)

## [Unreleased]

### Added (first-person slice, branch `feature/first-person-slice`)

- `SLICE_DESIGN.md`: design for a 2D, first-person, run-based slice
- `Fenrir.Duel`: engine-free face-off duel simulation, defend then punish (telegraphed
  chains, dodge, block, perfect block, parry, openings, jabs and slashes, hidden patterns,
  energy, packs, boss phases, Ash Armour)
- `COMBAT_MODEL.md` (draft): the combat rules and their numbers. Spells in `Spells.json`
  (three per element and an ultimate), run levels and XP, a 1-10 difficulty rating with
  build matchup, calibrated with the simulator
- `DESIGN_GAPS.md`: review of the design documents
- `Fenrir.Run`: 12-stage run path with forks, waystones and two shrines, run controller,
  twelve draft evolution forms (three per Common element), codex
- `ConfigLoader` and `JsonLite` for dictionary-based JSON configs
- `tools/`: offline compile, test and run-simulation scripts using the compiler bundled
  with Unity; generated silhouette-and-glow images in `Resources/Art`, with combat frames
  for every creature
- `Fenrir.Presentation`: every screen built in code (written, not yet run in the Editor)
- EditMode tests for duel, run, spells, difficulty and config loading; 294 passing offline at
  the time of writing

### Changed (slice)

- Scope changed from a semi-open-world 3D action RPG to the slice. Traits reset each run.
  `SaveData.CurrentVersion` is now `0.2.0` and the save holds the active run and the codex
- `PLAN.md`, `ROADMAP.md`, `README.md` and `CLAUDE.md` rewritten for the slice
- Every stage gives the same XP; the first shrine moved to after the Ashwood waystone and none
  follows the boss; a lost fight is retried at the health it was entered with. Save version
  `0.3.0`: a run in progress from an older save is dropped
- Dodging and the attack mix are judged once per won fight, path choices feed the traits, and
  the twelve form thresholds are re-sized from simulated runs
- Balance: a parry pays with a longer opening (2 s) and not with its counter hit, which is now
  0.2 × slash; blocks stop 70% (Earth 80%, Galeform 60%); the Ember Fields pack fights at level 1
- Evolution candidates are returned best fit first
- The single elemental ability is replaced by spells, and the counter by a directional parry.
  `COMBAT_SYSTEM.md` is superseded for duel rules
- The 3D gameplay scripts and the `EmberForest` scene are superseded but not yet deleted

### Fixed (slice)

- Element derivation gave every seed the same element; it now uses all 16 seed bytes
- Trait weights and evolution signatures loaded empty through `JsonUtility`, so no
  evolution could trigger
- Trait values and session counts were never written to the save file

### Known gaps

- Nothing has been run in the Unity Editor and the game has not been played: the Unity
  account is suspended. The Unity Test Runner suite and `SaveManagerTests` have not run
- The duel screen has not been rebuilt for the new combat input, does not use the combat
  frames, and the app does not yet load spells
- The twelve evolution thresholds are first drafts awaiting approval

### Added (earlier)

- Phase 2 architecture (PR #3/#4): AppStateMachine, SceneRouter, GameLoop,
  CombatContext, death classification (5 types), DeathMessageProvider,
  EventLogger verbose trait logging, `Fenrir → Setup Project` one-command
  editor setup, Ash Wolf first enemy, NavMesh bake, URP auto-repair
- Engineering plan (`PLAN.md`) with ticketed phases P2–P5

### Changed

- Unity 6 LTS (6000.4.9f1) upgrade; Input System Enhanced Touch
- All timestamps Unix seconds (`long`) — JsonUtility cannot serialize DateTime
- BehaviorEventBus cleared by SceneRouter before scene activation (was
  GameLoop after completion — wiped new-scene subscriptions)
- AudioManager static singleton replaced with ServiceLocator registration

### Removed

- Legacy duplicate source trees `src/Assets/`, `src/Tests/` (P2-01)
- Unity CI build job — Personal license cannot activate headless

### Fixed

- EventLogger handlers lost after scene transitions
- Enemy spawn inside detection range; NavMeshAgent pushing player
  (trigger collider)

## [0.1.0] — Phase 0/1

- Game Design Document v0.1
- World Lore v0.1 (The Fenrir Principle)
- Awakening System Design v0.1
