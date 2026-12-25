# Changelog

All notable changes to Project Fenrir will be documented here.
Format: [Keep a Changelog](https://keepachangelog.com/en/1.0.0/)

## [Unreleased]

### Added (slice)

- A first-person, run-based slice: 12-stage path with forks, waystones and two shrines, ten hidden
  traits, twelve forms with their combat effects, codex, journal and versioned saves
- Engine-free duel rules: strings of blows with their own answers, a guard that wears and breaks,
  a 1-10 difficulty rating and a simulator
- Fire as a two-handed caster: marks, pouring, drawing energy, heat, a conjured weapon with a
  limit, and keyboard and mouse controls
- An enemy that learns: strings with two endings, a change at half health, and answers to a punish
  it has seen twice; the rules of a caster's first-fight lesson
- On `feature/stage-3d`, not yet merged: the Char Ravine in 3D, the Ash Revenant model, the Fire
  duel on stage with bare hands and its sounds, and a scripted player
- Screens built in code, first-fight lesson, pause, settings, generated art and sound, iOS haptics
- Offline compile and test scripts, and one command that verifies the project in Unity

### Changed (slice)

- Scope: from a semi-open-world 3D action RPG to the slice
- Direction: real 3D places with fixed cameras and tap to move; the player casts instead of
  swinging a sword; the duel is meant to look hyperrealistic
- Save version `0.3.0`; a run in progress from an older save is dropped
- The 3D gameplay scripts of the dropped game and the `EmberForest` scene are superseded and not
  deleted

### Fixed (slice)

- Element derivation gave every seed the same element
- Trait weights and evolution signatures loaded empty
- Trait values and session counts were never saved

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
