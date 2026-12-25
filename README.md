# Project Fenrir

A first-person, run-based action game in real 3D places, built in Unity 6 LTS (URP) for iOS.

*Fate determines your beginning. Choice determines your evolution. Mastery determines your destiny.*

> **Status: early prototype.** The rules and a 2D version of the run work in Unity. The 3D duel is
> being built. Nobody but the scripts has played it yet.

## The idea

You never pick a class. At awakening you are given an element you did not choose, and it is yours
for good. Ten hidden traits then track how you play, and when they match a form your element
evolves into it. You never see a number.

You fight as a caster: two bare hands holding the element, any spell in either. Energy does not
come back on its own, so you stand still and draw it in while the enemy tries to stop you. Weapons
are conjured, wear out, and can be shattered. A skill path, designed and not yet built, shows only
the next three choices and takes none of them back.

Duels are very hard and fair: every blow has a tell and an answer, and a few mistakes kill.

A run takes 20–30 minutes through the Ember Forest, with forks, waystones, two shrines and a boss.
The first goal is one place, a burning ravine, and one duel, Fire against the Ash Revenant.

## Design documents

- [SLICE_DESIGN.md](SLICE_DESIGN.md): what is being built
- [COMBAT_MODEL.md](COMBAT_MODEL.md) and [SPELLCASTING.md](SPELLCASTING.md): the duel rules
- [DECISIONS.md](DECISIONS.md): what is decided and what is open
- [PLAN.md](PLAN.md), [ROADMAP.md](ROADMAP.md), [V1_TRACKER.md](V1_TRACKER.md): the work and its state
- Background and reference: [GDD](GDD.md) · [Architecture](ARCHITECTURE.md) ·
  [Hidden traits](HIDDEN_TRAIT_SYSTEM.md) · [Evolution](EVOLUTION_SYSTEM.md) ·
  [World](WORLD_DESIGN.md) · [Awakening](AWAKENING_SYSTEM.md) · [Lore](LORE.md)

## Code

```text
src/ProjectFenrir/            the Unity project (open this in Unity Hub)
  Assets/_Project/Scripts/    C#, namespaced Fenrir.*
    Duel/ Casting/ Run/       engine-free rules
    Presentation/             screens built in code
  Assets/StreamingAssets/     traits, forms, enemies, spells and casting (JSON)
  Assets/Tests/               NUnit suites
tools/                        compile, test, simulation, verification, art and sound generators
```

The rules do not reference `UnityEngine`, so they are tested and simulated outside the Editor.
Services are looked up through `ServiceLocator`; constants are in `GameConfig`.

## Running it

On a Mac with Unity 6000.4.9f1:

- `tools/offline-compile.sh` compiles every assembly.
- `tools/offline-test.sh` runs the EditMode tests without the Editor.
- `tools/offline-sim.sh` plays runs and fights with scripted players.
- `tools/unity-verify.sh` imports, tests, plays through and builds in batch mode, with a licensed
  Editor. Name steps to run only those; output goes to `build/`.

CI lints documents only, because Unity Personal licences cannot activate headless.

## Licence

Source-available, not open-source. © 2026 Sen1F — all rights reserved. You may read the code and
build it locally to evaluate it; reuse, redistribution and derivative works require written
permission. See [LICENSE](LICENSE).
