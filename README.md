# Project Fenrir

A 2D, first-person, run-based action game for iOS, built in Unity 6 LTS (URP).

*Fate determines your beginning. Choice determines your evolution. Mastery determines your destiny.*

> **Status: early prototype, not yet playable.** This is a solo project, built in the
> open. The game rules are written and tested outside Unity; the screens are written but have never been run;
> nothing has yet been run in the Unity Editor or played. See [Status](#status).

---

## The idea

Most RPGs ask you to pick a class from a menu. Fenrir never asks.

At awakening, the player is assigned an elemental affinity they did not choose.
From then on, **ten hidden traits** silently track *how* they play — whether they
dodge or trade hits, spare creatures or hunt them, read every lore fragment or
walk past them. The player is never shown a number or a skill tree.

When a trait profile crosses a threshold that matches an evolution's signature,
the character permanently transforms into a form that reflects how they actually
played. The build is a consequence of behaviour, not a selection.

In the current design a run takes 20–30 minutes: a 12-stage path through the Ember
Forest (with the awakening before it and a summary after) with forks, waystones, two shrines and a boss, fought as face-off duels in which
the enemy fills the screen. Combat is defend, then punish: dodge, block or parry the
enemy's strikes to earn an opening, then cut into it. Traits reset each run, and each of the four Common elements
has three possible forms, so the next run can end differently. The art is silhouette and
glow, generated in code. The design is in [SLICE_DESIGN.md](SLICE_DESIGN.md), and
combat in detail in [COMBAT_MODEL.md](COMBAT_MODEL.md) (a draft).

Tier 1 evolution is **irreversible by design** — the interesting decision is the
one you can't take back.

---

## Why the design is the hard part

Three constraints drive most of the engineering:

**Traits must stay invisible.** No numbers, no progress bars. Feedback is
delivered only through deliberately vague journal entries
(*"The heat no longer frightens you. It feels like a memory."*). This means the
system has to be legible enough to feel fair without ever being shown.

**Grinding must not work.** A player who spams dodge to farm Patience should not
out-earn one who plays naturally. Repeated identical signals decay: the first 5
per session land at full strength, then each additional block of 5 halves the
delta. Behaviour is measured by *pattern*, not volume.

**The seed must be tamper-resistant.** Elemental affinity derives from a seed in
the **iOS Keychain** — never in the save JSON, never synced to iCloud. Deleting
and recreating a character returns the same element. One reroll per slot, ever,
and the flag survives deletion. You cannot reroll your way to a rare element.

---

## Architecture

```mermaid
flowchart TD
    Duel[DuelEngine<br/>engine-free] -->|trait signals| Sink{{emit sink}}
    Run[RunController<br/>engine-free] -->|trait signals| Sink
    Run --> Duel

    Sink --> Acc[TraitAccumulator<br/>frequency dampening]
    Acc --> Profile[(TraitProfile<br/>10 hidden traits)]

    Profile --> Checker[EvolutionChecker<br/>threshold + element gate]
    Checker -->|highest FitScore| Run

    Run --> Save[(SaveManager<br/>JSON, versioned)]
    Keychain[[iOS Keychain<br/>element seed]] --> Awaken[ElementSeedService]
    Awaken --> Save

    Screens[Presentation<br/>screens built in code] --> Run
```

`Fenrir.Duel` and `Fenrir.Run` do not reference `UnityEngine`, so their rules are
unit-tested directly and run outside the Editor. The Unity layer is `Fenrir.Presentation`.

### Rules the codebase actually enforces

| Rule | Why |
| --- | --- |
| **Service Locator, no singletons** | `ServiceLocator.TryGet<T>` everywhere. One static singleton survived early development and was removed during audit — it had already been made redundant by its own callers. |
| **No `FindObjectOfType` in hot paths** | Scene lookups are cached in `Awake`/`Start`, never queried per-frame. Zero legacy `FindObjectOfType` calls remain. |
| **Typed event bus, concrete keys** | `BehaviorEventBus` keys on concrete type — base-type subscriptions deliberately don't propagate, so a new signal can't silently inherit weights. |
| **No magic numbers** | Every tunable constant lives in `GameConfig`. Trait weights and evolution signatures load from JSON in `StreamingAssets` so balance changes need no recompile. |
| **Deterministic subscription lifecycle** | The bus is cleared *before* scene activation, not after — clearing after activation wiped subscriptions that new-scene objects had just made in `Awake`. Found by audit; see [CHANGELOG](CHANGELOG.md). |

### Death is classified, not just counted

Dying emits one of five distinct events, resolved in priority order, because
*how* a player died says more than *that* they died:

| Type | Condition | Trait effect |
| --- | --- | --- |
| **Ambush** | Died within 5s of combat starting | None — not the player's fault |
| **Pattern failure** | 3rd+ death to the same enemy | Wisdom ↓↓ |
| **Sacrifice** | Attacking below 25% HP, outnumbered or barely scratching the target | Sacrifice ↑ |
| **Reckless** | 3+ unblocked hits, never dodged | Recklessness ↑ |
| **Overwhelmed** | Fallback | Recklessness ↓, Wisdom ↓ |

The ambush case earning *zero* trait shift is the point: a system that punishes
players for unfair deaths teaches them to distrust it.

---

## Tech stack

| Layer | Choice |
| --- | --- |
| Engine | Unity 6 LTS (6000.4.9f1) + URP |
| Language | C# (.NET Standard 2.1) |
| Input | Unity Input System (Enhanced Touch) |
| Persistence | `JsonUtility` → `persistentDataPath`, versioned schema |
| Native | Swift Keychain plugin via `DllImport` |
| Tests | NUnit EditMode; also run offline with `tools/offline-test.sh` |
| Target | iOS 16+, ARM64, IL2CPP |

---

## Status

| Area | State |
| --- | --- |
| Duel simulation, run model, config loading, trait persistence | Written; covered by tests run outside Unity (294 passing at the time of writing) |
| Combat difficulty | Calibrated with a simulator; not yet tried by a person |
| Presentation (screens built in code) | Written, never run. The duel screen has not been rebuilt for the current combat input |
| Unity Editor | Not run. The Unity account is suspended, so the Editor has no licence |
| Unity Test Runner suite | Not run. `SaveManagerTests` cannot run offline |
| Playtest, iOS device build | Not started |
| Evolution thresholds | First drafts, awaiting design approval |

The earlier 3D gameplay scripts (movement, world, input, parts of the UI) and the
`EmberForest` scene remain in the repo, superseded and not deleted.

Tests target the parts where a silent bug is unrecoverable: dampening curves, evolution
eligibility, config loading and save/load fidelity. `SaveManager` takes a path override so
tests never touch real user data.

---

## Repo layout

```text
src/ProjectFenrir/          ← the Unity project (open this in Unity Hub)
  Assets/
    _Project/Scripts/       ← all C# source, namespaced Fenrir.*
      Duel/ Run/            ← engine-free combat and run rules
      Presentation/         ← Unity screens built in code (never run)
      Traits/               ← BehaviorEventBus, TraitAccumulator, TraitProfile
      Evolution/            ← EvolutionChecker, EvolutionSignatureConfig
      Awakening/            ← ElementSeedService, ElementDistribution
      Config/ Save/ Core/   ← config loading, save, bootstrap
    _Project/Resources/Art/ ← generated silhouette and glow images
    StreamingAssets/Config/ ← traits, evolutions, enemies and spells (JSON)
    Tests/EditMode/         ← NUnit suites
tools/                      ← offline compile, test and simulation; art generator
```

Design docs live at the repo root. [SLICE_DESIGN](SLICE_DESIGN.md) is the current
source of truth, with [COMBAT_MODEL](COMBAT_MODEL.md) for combat; the rest are
background or reference where they differ:
[GDD](GDD.md) ·
[Architecture](ARCHITECTURE.md) · [Hidden Traits](HIDDEN_TRAIT_SYSTEM.md) ·
[Evolution](EVOLUTION_SYSTEM.md) · [Combat (superseded duel rules)](COMBAT_SYSTEM.md) ·
[World](WORLD_DESIGN.md) · [Awakening](AWAKENING_SYSTEM.md) · [Lore](LORE.md) ·
[Design gap review](DESIGN_GAPS.md)

Engineering process: [PLAN.md](PLAN.md) is ticket-level source of truth,
[ROADMAP.md](ROADMAP.md) is the phase overview,
[DEVELOPMENT_DIARY.md](DEVELOPMENT_DIARY.md) logs decisions and dead ends.

---

## Running it

There is nothing to play yet. To check the rules without the Editor, on a Mac with a
Unity 6 install (6000.4.9f1):

- `tools/offline-compile.sh` compiles every assembly, as the Editor and as an iPhone build see them.
- `tools/offline-test.sh` runs the EditMode tests on stand-ins for UnityEngine and NUnit.
- `tools/offline-sim.sh` plays whole runs with scripted play styles;
  `tools/offline-sim.sh calibrate` measures each difficulty rating.

With a licensed Editor, `tools/unity-verify.sh` does the rest in batch mode: it imports the
project, runs the EditMode tests, plays the game from awakening to a second summary through its
own interface, and builds the Mac app, the Xcode project and the simulator app. Close the project
in the Editor first.

- Name steps to run only those: `import`, `editmode`, `playthrough`, `macos`, `ios`, `simulator`.
- `--windowed playthrough` lets you watch the playthrough.
- Logs, results and screenshots go to `build/verify`, builds to `build`; git ignores both.
- `FENRIR_APPLE_TEAM_ID` sets the signing team for the Xcode project. It is not stored.

The Unity Test Runner (Window → General → Test Runner → EditMode) is the authoritative
suite; it needs a licensed Editor. CI runs documentation linting only, because Unity
Personal licences cannot activate headless.

---

## Roadmap

See [ROADMAP.md](ROADMAP.md) and [PLAN.md](PLAN.md). In short: rules and tests (done,
unverified in Unity), presentation (written, never run), in-Editor verification and first
playtest and iOS device build (blocked on a Unity licence), then tuning.

## A note on scope

This is one person building a game in the open, and the interesting problems are
not the ones a tutorial covers: making a hidden system feel fair, making
irreversible choices feel earned rather than punitive, and keeping an
architecture honest enough that a bug in trait maths is caught by a test instead
of a player.

Everything here is subject to change. That is the point of building in public.

---

## Licence

Source-available, not open-source. © 2026 Sen1F — all rights reserved.
You're welcome to read the code and build it locally to evaluate it; reuse,
redistribution, and derivative works require written permission. See
[LICENSE](LICENSE).
