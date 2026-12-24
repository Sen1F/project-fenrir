# CLAUDE.md — Project Fenrir

Context file for Claude Code. Read this before touching any file in the repo.

---

## What this project is

**Project Fenrir** is a 2D, first-person, run-based action game for iOS, built in Unity 6 LTS (URP).
A run takes 20–30 minutes: the player awakens with an element fixed by their slot seed, walks one
12-stage path through the Ember Forest (forks, waystones, two shrines, a boss; the awakening comes
before it and the run summary after), and fights face-off
duels in which the enemy fills the screen. There is no free movement.

The core mechanic is a **hidden trait system**: the player's behaviour shapes 10 invisible traits
which, when thresholds are met at a shrine, trigger an **evolution**, a permanent transformation.
In the slice, traits reset at the start of each run and each Common element has three Tier 1 forms
(twelve in total), so a later run can end as a different form.

On 2026-12-11 the semi-open-world 3D action RPG plan was dropped as infeasible for one person. The
core idea is unchanged; the scope is not. The art is "silhouette and glow", generated in code.

Status: early prototype, not yet playable. See "Current phase".

---

## Design documents

`SLICE_DESIGN.md` is the **source of truth** for what is being built. Read it first. For combat,
`COMBAT_MODEL.md` is the full model and wins where the two differ (it also wins over
`COMBAT_SYSTEM.md`); it is a draft whose numbers are starting values.

| Document | Status |
| --- | --- |
| `SLICE_DESIGN.md` | Source of truth: run structure, duel rules (short version), forms, persistence, art, code layout |
| `COMBAT_MODEL.md` | Draft, source of truth for combat: defending, attacking, patterns, spells, levels, the difficulty rating |
| `DECISIONS.md` | Open questions waiting on the owner, each with a recommendation |
| `DESIGN_GAPS.md` | A review of the design documents: gaps, contradictions, what to decide first |
| `HIDDEN_TRAIT_SYSTEM.md` | Still applies: trait definitions, signal map, frequency dampening |
| `EVOLUTION_SYSTEM.md` | Still applies for rules and form names; thresholds are in `EvolutionSignatures.json` |
| `COMBAT_SYSTEM.md` | Superseded for duel rules; still the reference for element passives and XP weights |
| `AWAKENING_SYSTEM.md` | Still applies: character creation, seed architecture, reroll rules |
| `LORE.md` | Background: world history, Fenrir Principle, locked canon |
| `GDD.md` | Background: original vision; its open-world scope is superseded |
| `WORLD_DESIGN.md` | Reference for zone names, shrines and lore; free-movement parts are superseded |
| `ARCHITECTURE.md` | Reference for module contracts; 3D-specific parts are superseded |
| `PLAN.md`, `ROADMAP.md` | Rewritten for the slice |

Read the relevant doc before changing anything in its domain.

---

## Tech stack

| Layer | Choice |
| --- | --- |
| Engine | Unity 6 LTS + URP |
| Language | C# (.NET Standard 2.1) |
| Rendering | URP; the slice UI is built in code (uGUI) |
| Input | Unity Input System (Enhanced Touch) |
| Save | JSON → `Application.persistentDataPath` |
| Keychain | Native Swift plugin via DllImport |
| Tests | NUnit EditMode; also run offline (see "Running tests") |

---

## Project structure

```text
src/
  ProjectFenrir/        ← the Unity project (open this in Unity Hub)
    Assets/
      _Project/
        Resources/Art/  ← generated white-on-transparent masks, loaded by name
        Scripts/        ← all C# source, namespaced Fenrir.*
          Duel/         ← engine-free combat simulation: DuelEngine, AttackLibrary,
                           DuelTypes, EnemyDefinition, DifficultyScale, Spells
                           (no UnityEngine)
          Run/          ← engine-free run model: RunPath, RunController, FormLibrary
                           (no UnityEngine)
          Presentation/ ← Unity layer, all built in code: SliceApp (shell and flow), Backdrop,
                           Ui, Fx, Art, LayeredArt, SliceScreen and one class per screen
          Config/       ← Element, ElementPalette, GameConfig, ConfigLoader, JsonLite,
                           TraitWeightsConfig
          Traits/       ← BehaviorEvent, BehaviorEventBus, ITraitAccumulator,
                           TraitAccumulator, TraitKey, TraitProfile
          Evolution/    ← EvolutionCandidate, EvolutionChecker, IEvolutionChecker,
                           EvolutionSequencer, EvolutionSignatureConfig, ShrineController
          Combat/       ← AttackData, AttackResolver, CombatSystem, DeathClassifier, ...
          Awakening/    ← AwakeningSequencer, ElementDistribution, ElementSeedService
          Save/         ← ISaveManager, SaveManager, SaveData, KeychainBridge
          Core/         ← Bootstrap, ServiceLocator, SceneRouter, GameLoop
          Analytics/, Audio/, StateMachine/
          Entities/, World/, Input/, UI/  ← SUPERSEDED 3D gameplay, not deleted
        Editor/         ← FenrirSetup (builds the old 3D scenes), FenrirEditorUtils
      Plugins/iOS/      ← KeychainPlugin.swift, iCloudPlugin.swift
      StreamingAssets/
        Config/         ← TraitWeights.json, EvolutionSignatures.json, EnemyDefinitions.json,
                           Spells.json
      Tests/            ← inside Assets so the Unity Test Runner compiles it
        EditMode/       ← TraitAccumulatorTests, TraitProfileTests, ElementDistributionTests,
                           EvolutionCheckerTests, SaveManagerTests, ConfigLoaderTests,
                           DuelEngineTests, RunControllerTests, DeathClassifierTests,
                           DifficultyScaleTests, MatchupTests, SpellBookTests, EnemyRosterTests,
                           ElementSeedServiceTests
tools/
  offline-compile.sh    ← compiles all three assemblies with Unity's bundled compiler
  offline-test.sh       ← runs the EditMode tests outside Unity
  offline-sim.sh        ← plays whole runs, or one enemy at a chosen rating, with scripted bots
  offline/              ← UnityEngine and NUnit stand-ins, test runner, simulator
  art/                  ← build.py and its modules (artlib, creatures, wolf, poses, emberlord,
                           backgrounds, props, fx) generate the images in Resources/Art
```

Each fight creature has an idle image (`<id>_body`, `<id>_glow`) and combat frames named
`<id>_windup_left|center|right`, `<id>_strike_left|center|right`, `<id>_recover` and
`<id>_stagger`, each as a body and glow pair. The Emberlord also has `windup_plunge` and
`strike_plunge`.

The folders marked superseded (`Entities`, `World`, `Input`, parts of `UI`) and the `EmberForest`
scene belong to the dropped 3D game. They still compile and are still in the repo. Do not extend
them. Whether to delete them is an open decision for the owner.

---

## Architecture rules

### Service Locator (not singletons)

All cross-system dependencies go through `ServiceLocator`:

```csharp
ServiceLocator.Register<ISaveManager>(new SaveManager());
ISaveManager save = ServiceLocator.Get<ISaveManager>();
ServiceLocator.TryGet<ITraitAccumulator>(out var acc); // safe, returns bool
```

Never use `FindObjectOfType` for services. Never use static singletons for game logic.

### Engine-free rules code

`Fenrir.Duel` and `Fenrir.Run` do not reference `UnityEngine`, so they are unit-tested directly and
run offline. Keep it that way: anything that needs the engine goes in `Fenrir.Presentation`.

### Trait signals

`DuelEngine` and `RunController` do not touch the bus. Each takes an emit callback
(`Action<BehaviorEvent>`) at construction, and every trait signal leaves through that one sink. The
caller decides where it goes, normally to the `TraitAccumulator`. `RunController` rebinds the
accumulator to the run's fresh `TraitProfile` at the start of each run.

In the game, that sink is `SliceApp.Emit`: it passes each signal to the `TraitAccumulator` and then
onto `BehaviorEventBus` for listeners such as `EventLogger`. The accumulator is deliberately not a
bus subscriber, so a signal is never counted twice. `Bootstrap` always creates the accumulator,
including for a player with no save yet.

The combat rebuild did not change the trait event types. A parry sends `CounterLandedEvent`, a
jab or slash that lands sends `LightAttackLandedEvent`, a spell sends the full-energy or
low-energy ability event, and an attack deflected by a guard sends nothing.

`BehaviorEventBus` is keyed by **concrete type**; base-type subscriptions do not propagate. Adding
a new event requires: (1) a class in `BehaviorEvent.cs`, (2) a weight entry in
`TraitWeightsConfig.cs` and `TraitWeights.json`, (3) an emit site that goes through the sink.

### Config loading

`JsonUtility` skips dictionaries. `TraitWeights.json` and `EvolutionSignatures.json` are read by
`ConfigLoader` (on `JsonLite`), which throws on bad content rather than loading a partial rule set.
Do not load them with `JsonUtility`.

### Namespaces

Everything is `Fenrir.*`. Match the folder:

- `Fenrir.Config`, `Fenrir.Traits`, `Fenrir.Evolution`, `Fenrir.Save`
- `Fenrir.Awakening`, `Fenrir.Core`, `Fenrir.Combat`, `Fenrir.Input`
- `Fenrir.Duel`, `Fenrir.Run`, `Fenrir.Presentation`
- `Fenrir.Entities.Player`, `Fenrir.Entities.Enemies`
- `Fenrir.World`, `Fenrir.UI`, `Fenrir.Audio`, `Fenrir.Analytics`
- `Fenrir.StateMachine`

### No magic numbers

All constants live in `GameConfig.cs`. Never hardcode floats or strings inline.

---

## Key design decisions (non-obvious, don't reverse without reading the doc)

### Traits

- 10 traits, all start at **50.0** (neutral), range 0–100.
- **Hidden**: never shown as numbers to the player. Vague journal entries only.
- Traits and session event counts **reset to neutral at the start of each run**.
- Frequency dampening: first 5 identical events per session at full strength, then the delta halves
  per additional block of 5 (events 6–10 ×0.5, 11–15 ×0.25, …): `steps = (count−5)/5`, factor
  `0.5^(steps+1)`.
- On evolution: **30% carryover toward neutral** (`TraitProfile.ApplyEvolutionCarryover()`). Session
  event counts reset.
- Trait decay is defined but **disabled** (`TraitDecayRatePerDay = 0.02f`).
- Trait and session-count dictionaries are mirrored into serialised lists around save and load,
  because `JsonUtility` does not write dictionaries.

### Evolution

- A form is permanent for the run it is reached in. The codex records every form reached across runs.
- Checked via `IEvolutionChecker.Check(TraitProfile, Element) → EvolutionCandidate[]`, best fit first.
- Multiple candidates → highest `FitScore` wins.
- Element must match exactly: a Fire player can only reach Fire forms.
- Twelve forms, three per Common element (list in `SLICE_DESIGN.md`). The two shrines are the
  Ravine Shrine and the Sanctum Shrine (rows 10 and 13 of the "Run structure" table, where the
  awakening is row 1). A player who meets no signature finishes the run unevolved.
- The twelve thresholds in `EvolutionSignatures.json` are **first drafts awaiting the owner's
  approval**. Do not treat them as tuned.

### Awakening / Keychain

- Seeds live in iOS Keychain, **never iCloud**, never in save JSON.
- **One reroll per slot ever**: the `RerollUsed` flag persists even if the character is deleted.
- Delete + recreate = same original seed element (pre-reroll).
- Element is derived from all 16 seed bytes.
- `MvpCommonOnly = true` in `ElementDistribution`: non-Common elements fall back to Common.

### Death

Five death types emit different trait events (`DeathClassifier`), unchanged in the slice:

1. **Ambush** (died within 5s of combat start) → `DeathAmbushEvent` → no trait shift
2. **Pattern Failure** (3rd+ death vs same enemy) → `DeathPatternFailEvent`
3. **Reckless** (3+ unblocked hits, no dodge) → `DeathRecklessEvent`
4. **Sacrifice** (attacking at low HP) → `DeathSacrificeEvent`
5. **Overwhelmed** (fallback) → `DeathOverwhelmedEvent`

In the slice death does not end the run: the player wakes at the last waystone (or the run start)
with full health and the fight reset. There is no currency in the slice, so currency loss on death
does not apply.

### Superseded 3D rules

The day/night cycle (`DayNightCycle`, `WorldManager`) and currency loss on death belong to the
dropped 3D game and are not part of the slice. The slice's night fork is a run node, not a clock.

Elemental modifiers still apply: `DuelEngine` uses `ElementExtensions.AreOpposites` with
`GameConfig.ElementalWeaknessMod`. Opposites: Fire↔Water, Earth↔Air, Lightning↔Metal, Ice↔Nature,
Light↔Darkness, Space↔Time, Life↔Death, Shadow→Light.

### Save

- JSON via `JsonUtility` (not Newtonsoft) to `Application.persistentDataPath/save.json`.
- `SaveManager(overridePath)` constructor for test isolation: use this in EditMode tests.
- `MarkDirty()` + `SaveAsync()` pattern: never auto-save on every frame.
- `SaveData.CurrentVersion = "0.2.0"`. Bump on breaking schema changes. The save holds the active
  run and the codex.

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
```

---

## Running tests

Offline, no Editor needed (uses the compiler and .NET runtime bundled with the Unity install, with
small stand-ins for UnityEngine and NUnit):

- `tools/offline-compile.sh`: compiles all three assemblies.
- `tools/offline-test.sh`: runs the EditMode tests. 311 passing at the time of writing.
- `tools/offline-sim.sh`: plays whole runs with scripted bots, and fights one enemy at a chosen
  rating many times to calibrate the difficulty scale.

`SaveManagerTests` cannot run offline.

Unity Test Runner (Window → General → Test Runner → EditMode) is the authoritative suite. It has
**not been run**: the Unity account is suspended, so the Editor has no licence. Run it before
merging once a licence is available. CI does not run Unity tests.

Key test files:

- `DuelEngineTests`: guard and openings, dodge, block, parry, patterns, spells, energy, packs,
  boss phases, death, timing independent of step size
- `DifficultyScaleTests`, `MatchupTests`: rating arithmetic, enemy numbers per rating, build matchup
- `SpellBookTests`: `Spells.json` parsing and validation, unlocks by level
- `EnemyRosterTests`: `EnemyDefinitions.json` validation
- `DeathClassifierTests`: each death type and their order
- `RunControllerTests`: path, node resolution, traits per run, XP and level, shrines, codex
- `ConfigLoaderTests`: dictionary configs load, bad content throws
- `TraitAccumulatorTests`, `TraitProfileTests`: dampening, clamping, carryover, persistence
- `EvolutionCheckerTests`: eligibility, element gate, fit score, ordering
- `ElementDistributionTests`: determinism, diversity, no `Element.None`
- `SaveManagerTests`: round-trip, version, overridePath isolation

---

## Current phase

**Slice written end to end, never run.** Branch `feature/first-person-slice`.

- Done: run model, twelve draft forms, config loader, trait persistence, offline
  compile/test/sim tools, design docs.
- Done: combat rebuilt as defend then punish (guard and openings, directional slashes, parry,
  hidden patterns, data-driven spells, run levels and XP, a 1-10 difficulty rating with build
  matchup) and calibrated with the simulator. `COMBAT_MODEL.md` describes it.
- Done: fixes from the rules review; art revision (every creature faces the viewer and has
  wind-up, strike, recover and stagger frames).
- Written and compiling offline, but never run: `Scripts/Presentation` (every screen, built in
  code) and the `Bootstrap` wiring that starts it, including the duel screen rebuilt for the new
  input (gesture pad, dodge, guard and spell buttons) and the new creature frames. `Bootstrap`
  loads `Spells.json` into a `SpellBook`. Expect import and layout problems on first run.
- Not done: nothing has been run or seen in the Unity Editor and the game has not been played.
  Unity Test Runner run, first playtest and iOS device build wait on a licence.
- Open decisions for the owner are listed in `DECISIONS.md` (Ash Armour, trait signal timing,
  thresholds, unevolved runs, orientation, deleting the 3D code, shrine placement, XP on a quiet
  path, what forms do in combat, sound and haptics, the boss against a weak form, run length).
- Bugs fixed on this branch: element derivation gave every seed the same element; dictionary
  configs loaded empty so no evolution could trigger; trait values were never written to the save.

`PLAN.md` is the ticket-level source of truth; `ROADMAP.md` has the phase overview.
