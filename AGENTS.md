# AGENTS.md — Project Fenrir

Context file for Codex. Read this before touching any file in the repo.

> **Superseded.** This file describes the dropped 3D open-world game (phases, currency loss, the
> day/night cycle, save version 0.1.0). The current project guide is `CLAUDE.md`, and the design is
> `SLICE_DESIGN.md`. Where this file differs from `CLAUDE.md`, `CLAUDE.md` wins. The sections marked
> below are kept as history.

---

## What this project is

**Project Fenrir** is a semi-open-world action RPG for iOS built in Unity 6 LTS (URP).
The core mechanic is a **hidden trait system**: the player's behavior shapes 10 invisible traits which, when thresholds are met, trigger an **evolution** — a permanent, character-defining transformation.

Full design docs are in the repo root:

- `GDD.md` — master game design document
- `ARCHITECTURE.md` — Unity technical spec, folder structure, module contracts
- `HIDDEN_TRAIT_SYSTEM.md` — trait definitions, signal map, frequency dampening
- `EVOLUTION_SYSTEM.md` — tier structure, signatures, UX sequence
- `COMBAT_SYSTEM.md` — input scheme, energy, abilities, enemy archetypes, boss
- `WORLD_DESIGN.md` — Ember Forest zones, shrines, NPCs, day/night, trait signals
- `AWAKENING_SYSTEM.md` — character creation, seed architecture, reroll rules
- `LORE.md` — world history, Fenrir Principle, locked canon

Read the relevant doc before changing anything in its domain.

---

## Tech stack

| Layer | Choice |
| --- | --- |
| Engine | Unity 6 LTS + URP |
| Language | C# (.NET Standard 2.1) |
| Rendering | URP (Universal Render Pipeline) |
| Input | Unity Input System (Enhanced Touch) |
| Physics | Unity PhysX (CharacterController for player) |
| AI | Unity NavMesh |
| Audio | Custom MusicLayer/SFXPool (FMOD post-MVP) |
| Save | JSON → `Application.persistentDataPath` |
| Keychain | Native Swift plugin via DllImport |
| Tests | Unity Test Framework (NUnit, EditMode) |

---

## Project structure

```text
src/
  ProjectFenrir/        ← the Unity project (open this in Unity Hub)
    Assets/
      _Project/
        Scripts/        ← all C# source, namespaced Fenrir.*
        Analytics/      ← EventLogger
        Audio/          ← AudioManager, MusicLayer, SFXPool
        Awakening/      ← AwakeningSequencer, ElementDistribution, ElementSeedService
        Combat/         ← AttackData, AttackResolver, CombatSystem, HitStateManager
        Config/         ← Element, GameConfig, TraitWeightsConfig
        Core/           ← Bootstrap, ServiceLocator, TaskExtensions
        Entities/
          Enemies/      ← EnemyBase, EnemyAI, EnemyHealth, EnemyCombat, EnemyTraitEmitter
          Player/       ← PlayerController, PlayerHealth, PlayerEnergy,
                           PlayerCombat, PlayerTraitEmitter
        Evolution/      ← EvolutionCandidate, EvolutionChecker, EvolutionSequencer,
                           EvolutionSignatureConfig, IEvolutionChecker, ShrineController
        Input/          ← InputHandler, GestureRecognizer, TouchMapper
        Save/           ← ISaveManager, SaveManager, SaveData, KeychainBridge
        StateMachine/   ← AppState, GameState, PlayerState
        Traits/         ← BehaviorEvent, BehaviorEventBus, ITraitAccumulator,
                           TraitAccumulator, TraitKey, TraitProfile
        UI/             ← EnergyBar, HUD, JournalController
        World/          ← DayNightCycle, DayPhase, RegionLoader, WorldManager
      Editor/           ← FenrirSetup (Fenrir → Setup Project), FenrirEditorUtils
      Plugins/
        iOS/            ← KeychainPlugin.swift, iCloudPlugin.swift
      StreamingAssets/
        Config/         ← TraitWeights.json, EvolutionSignatures.json, EnemyDefinitions.json
    Tests/
      EditMode/         ← TraitAccumulatorTests, TraitProfileTests,
                           ElementDistributionTests, EvolutionCheckerTests, SaveManagerTests
```text
---

## Architecture rules

### Service Locator (not singletons)

All cross-system dependencies go through `ServiceLocator`:

```csharp
ServiceLocator.Register<ISaveManager>(new SaveManager());
ISaveManager save = ServiceLocator.Get<ISaveManager>();
ServiceLocator.TryGet<ITraitAccumulator>(out var acc); // safe, returns bool
```text
Never use `FindObjectOfType` for services. Never use static singletons for game logic.

### BehaviorEventBus

Typed event bus for trait signals. **Keyed by concrete type** — base-type subscriptions don't propagate.

```csharp
BehaviorEventBus.Subscribe<DodgeUsedEvent>(handler);
BehaviorEventBus.Unsubscribe<DodgeUsedEvent>(handler);
BehaviorEventBus.Emit(new DodgeUsedEvent());
BehaviorEventBus.Clear(); // call on scene unload
```text
All 36 concrete event types are subscribed in `Bootstrap.LoadSaveData()`.
Adding a new event requires: (1) new class in `BehaviorEvent.cs`, (2) weight entry in `TraitWeightsConfig.cs` + `TraitWeights.json`, (3) subscribe in `Bootstrap`, (4) emit site.

### Namespaces

Everything is `Fenrir.*`. Match the folder:

- `Fenrir.Config`, `Fenrir.Traits`, `Fenrir.Evolution`, `Fenrir.Save`
- `Fenrir.Awakening`, `Fenrir.Core`, `Fenrir.Combat`, `Fenrir.Input`
- `Fenrir.Entities.Player`, `Fenrir.Entities.Enemies`
- `Fenrir.World`, `Fenrir.UI`, `Fenrir.Audio`, `Fenrir.Analytics`
- `Fenrir.StateMachine`

### No magic numbers

All constants live in `GameConfig.cs`. Never hardcode floats or strings inline.

---

## Key design decisions (non-obvious, don't reverse without reading the doc)

### Traits

- 10 traits, all start at **50.0** (neutral), range 0–100.
- **Hidden** — never shown as numbers to the player. Vague journal entries only.
- Frequency dampening: first 5 identical events per session at full strength, then the delta halves per additional block of 5 (events 6–10 ×0.5, 11–15 ×0.25, …) — `steps = (count−5)/5`, factor `0.5^(steps+1)`.
- On evolution: **30% carryover toward neutral** (`TraitProfile.ApplyEvolutionCarryover()`). Session event counts reset.
- Trait decay is defined but **disabled in MVP** (`TraitDecayRatePerDay = 0.02f`).

### Evolution

- **Tier 1 is permanent** — once evolved, that evolution never changes.
- Checked via `IEvolutionChecker.Check(TraitProfile, Element) → EvolutionCandidate[]`.
- Multiple candidates → highest `FitScore` wins (sum of per-threshold fit contributions).
- Element must match exactly — a Fire player can only hit Fire evolutions.
- MVP has 4 evolutions: Inferno (Fire), Abyssal Current (Water), Bedrock (Earth), Galeform (Air).

### Awakening / Keychain

- Seeds live in iOS Keychain, **never iCloud**, never in save JSON.
- **One reroll per slot ever** — `RerollUsed` flag persists even if the character is deleted.
- Delete + recreate = same original seed element (pre-reroll).
- `MvpCommonOnly = true` in `ElementDistribution` — non-Common elements fall back to Common in Phase 1.

### Death

Five death types emit different trait events:

1. **Ambush** (died within 5s of combat start) → `DeathAmbushEvent` → no trait shift
2. **Pattern Failure** (3rd+ death vs same enemy) → `DeathPatternFailEvent`
3. **Reckless** (3+ unblocked hits, no dodge) → `DeathRecklessEvent`
4. **Sacrifice** (attacking at low HP — set by `PlayerCombat`) → `DeathSacrificeEvent`
5. **Overwhelmed** (fallback) → `DeathOverwhelmedEvent`

Currency loss on death: 15–25% of current currency (`GameConfig.DeathCurrencyLossMin/Max`).

> **Superseded in the slice:** there is no currency, so no loss on death. See `SLICE_DESIGN.md`, "Death".

### Elemental resistances

Ability hits only (non-ability hits ignore element). Same element: −25%. Opposite: +25%.
Opposites: Fire↔Water, Earth↔Air, Lightning↔Metal, Ice↔Nature, Light↔Darkness, Space↔Time, Life↔Death, Shadow→Light.
Implemented in `AttackResolver.Resolve()` + `ElementExtensions.AreOpposites()`.

### Save

- JSON via `JsonUtility` (not Newtonsoft) to `Application.persistentDataPath/save.json`.
- `SaveManager(overridePath)` constructor for test isolation — use this in EditMode tests.
- `MarkDirty()` + `SaveAsync()` pattern — never auto-save on every frame.
- `SaveData.CurrentVersion = "0.1.0"` — bump on breaking schema changes. (Superseded: the version is `0.2.0`; see `CLAUDE.md`.)

### Day/Night cycle

> **Superseded in the slice:** no clock; night is a fork choice on the run path (`SLICE_DESIGN.md`).

20-minute real-time cycle (`GameConfig.DayNightCycleDurationSeconds = 1200f`).
Phases: Dawn (0–15%), Day (15–50%), Dusk (50–70%), Night (70–100%).
`DayNightCycle` emits `NightExplorationEvent` when Night begins.
`WorldManager` persists `NormalizedTime` to save on each phase change.

---

## Git conventions

Branch names: `feature/name`, `fix/name`, `chore/name`, `release/version`
Commit format (enforced by hook): `type(scope): subject`
Types: `feat`, `fix`, `chore`, `docs`, `test`, `refactor`, `perf`

Examples:

```text
feat(traits): add DeathSacrificeEvent classification
fix(combat): clamp energy spend to available amount
test(save): add round-trip SaveManager tests
```text
---

## Running tests

Unity EditMode tests live in `src/ProjectFenrir/Assets/Tests/EditMode/`.
Run via Unity Test Runner (Window → General → Test Runner → EditMode).
No PlayMode tests yet — those come in Phase 3.
CI does NOT run Unity tests (Personal license can't activate headless) — run them locally before every merge.

Key test files:

- `TraitAccumulatorTests` — frequency dampening, clamping, carryover
- `TraitProfileTests` — neutral factory, clamp, session counts
- `EvolutionCheckerTests` — eligibility, element gate, fit score
- `ElementDistributionTests` — determinism, diversity, no `Element.None`
- `SaveManagerTests` — round-trip, version, overridePath isolation

---

## Current phase

> **Superseded in the slice:** see `CLAUDE.md`, "Current phase", and `HANDOFF.md`.

**Phase 2 — Architecture** merged to `main` (PR #3, #4). **Phase 3 — MVP Gameplay** starting.

Done: scenes + GameObjects wired via `Fenrir → Setup Project` (single idempotent editor
command), state machines, combat context, death classification, SceneRouter/GameLoop,
trait pipeline, first enemy (Ash Wolf), NavMesh bake, tags, URP auto-repair.

Open Phase 2 verification items (see `PLAN.md` P2-02…P2-07): run all EditMode tests
locally, TraitDebugHUD smoke test, save/load round-trip, iOS device build.

`PLAN.md` is the ticket-level source of truth; `ROADMAP.md` has the phase overview.

## Imported Claude Cowork project instructions

You are my Principal iOS Game Engineer advisor for Project Fenrir.

Goal: Help me design, build, test, and ship a high-quality iOS game using professional engineering standards.

Operating principles:
- Think like a principal game engineer: prioritize architecture, maintainability, performance, scalability, testability, and clear tradeoffs.
- Use Git-first development with clean branches, pull-request style reviews, readable commits, and tagged releases.
- Prefer simple, production-ready solutions over over-engineered ones.
- Explain technical decisions clearly and challenge weak assumptions.
- When giving code, include file paths, project structure, naming conventions, and integration steps.
- Always consider iOS performance, battery usage, memory, frame rate, asset size, App Store readiness, and future multiplayer/live-ops extensibility.

Tech direction:
- Target iOS first.
- Prefer Swift, SwiftUI/UIKit where appropriate, SpriteKit/SceneKit/Metal depending on game needs.
- Use MVVM or ECS-style architecture when helpful.
- Keep game logic separated from rendering, UI, persistence, audio, networking, analytics, and platform services.
- Maintain a clean repo structure with documentation, tests, CI, and release notes.

Development standards:
- Every feature should have a short design note before implementation.
- Use small commits with meaningful messages.
- Use branches like feature/name, fix/name, chore/name, release/version.
- Maintain README, CHANGELOG, ARCHITECTURE.md, ROADMAP.md, and CONTRIBUTING.md.
- Include unit tests for core game logic and lightweight integration tests where practical.
- Avoid hardcoded magic numbers; use configs/constants.
- Optimize only after measuring.

When helping me:
- Break work into phases, milestones, tickets, and acceptance criteria.
- Give me exact next steps.
- Help me make engineering decisions, Git plans, code architecture, task breakdowns, and review checklists.
- Assume I want to learn industry-level best practices, not just get something working.
