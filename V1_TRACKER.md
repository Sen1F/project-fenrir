# V1 tracker

What stands between the repository and a build the owner can play. Updated at each milestone.
Five states are kept apart: **written**, **compiled** (offline compiler), **tested** (automated
tests pass), **run in Unity** (by a person or an automated player) and **played by the owner**.

**The owner has played one build:** the 2D slice with the sword, on a Mac, on 2026-12-25. He rejected
its combat as too easy, static and limited, which led to the present direction. He has not played
anything of the 3D caster game.

## The Fire duel

As of 2026-12-25, 17:40. The branches are being worked on: check them before relying on a row.

| Piece | Where | Written | Compiled | Tested | Run in Unity | Owner |
| --- | --- | --- | --- | --- | --- | --- |
| Strings, guard, five defences | `feature/combat-flow` | Yes | Yes | Offline | In the stage duel | No |
| Caster rules, heat, rush, enemy that learns | `feature/combat-flow` | Yes | Yes | Offline | In the stage duel, as of an earlier commit | No |
| Caster's first-fight lesson | `feature/combat-flow` | Rules and lines; no screen starts it | Yes | Offline | No | No |
| Char Ravine, fixed cameras, tap to move | `feature/stage-3d` | Yes | Yes | PlayMode | Yes | No |
| Duel on stage, caster rules, locked to Fire | `feature/stage-3d` | Yes | Yes | PlayMode | Yes, by scripted players | No |
| Ash Revenant model and clips | `feature/revenant-3d`, merged into the stage | Yes; newer changes uncommitted | — | Not against the review | Yes | No |
| Bare hands and bolts | `feature/stage-3d` | Yes | Yes | PlayMode | Yes | No |
| Cast moves, flame shield, heat in the hands | `feature/caster-look`, partly in the stage | Yes | Not checked | Not checked | Not checked | No |
| Conjured weapon seen in the hand | `feature/caster-look` | In progress | | | | No |
| Duel sounds | `feature/duel-sound`, merged into the stage | Yes | Yes | Offline | Yes; nobody has listened | No |
| Title into the ravine | `feature/stage-3d` | Yes | Yes | Offline | Yes, by scripted players | No |
| Scripted player on stage | `feature/stage-player` | Yes | Yes | See below | Yes | — |

No build is ready for the owner. The scripted players failed their own limits on the stage build of
17:30, for a good and for a poor player.

## The rest of the slice

| Feature | State | Left to do |
| --- | --- | --- |
| 2D run screens, 12-stage run, retry, save and resume | Run in Unity by the automated playthrough | Played once by the owner, who rejected the combat |
| Ten hidden traits, twelve forms | Tested; all forms reached in simulation | Play |
| Forms in combat | Tested with the sword rules | Fit to casting |
| Sound and haptics | Cue rules tested | Hear it; feel it on a device |
| Water, Earth and Air as casters | Not written | After the verdict |
| Skill path | Designed (`PROGRESSION.md`, on `chore/progression`) | Build, after the verdict |
| Other enemies and places in 3D | Not written | After the verdict |
| Level-up flare | Not written | Build it |
| iOS device build | Not done | Signing team, device check |

## The first 3D code

Left from the dropped open-world game. It still compiles. Only the `Bootstrap` scene is in the
build. Checked on `feature/stage-3d` by which files name which types.

Nothing names these:

- `Scripts/UI/CharacterCreationUI`, `UI/ElementRevealUI`, `World/RegionLoader`
- `Evolution/ShrineController`
- `Scripts/Stage/PlayerHands`, the sword arm of the stage (not from the first game)

Named only by each other, by the files above, by `Editor/FenrirSetup` (the menu command that builds
the old scenes) or by those scenes:

- `Scripts/Input`
- `UI/EnergyBar`, `UI/HUD`, `UI/JournalController`, `UI/TraitDebugHUD`
- `World/WorldManager`
- `Entities/Player` but `PlayerDeathType`; `Entities/Enemies/EnemyAI`, `EnemyCombat`,
  `EnemyTraitEmitter`
- `Combat/CombatSystem`, `Combat/HitStateManager`, `Core/SceneValidator`
- `Evolution/EvolutionSequencer`
- `Awakening/AwakeningSequencer` and `Core/TaskExtensions`
- the `EmberForest` and `Awakening` scenes

Looks old, but live code holds it:

- The death screen uses `UI/DeathMessageProvider`, which reads `Combat/CombatContext`. That keeps
  `EnemyBase`, `EnemyHealth`, `AttackData`, `AttackResolver`, all of `Scripts/Audio`,
  `World/DayNightCycle`, `World/DayPhase`, `Core/SceneRouter` and `Scripts/StateMachine`.
- The duel rules use `Combat/DeathClassifier` and `PlayerDeathType`.
- `tools/offline-test.sh` lists `AttackData` and `AttackResolver` by name.
- `Bootstrap` creates `StateMachine/AppStateMachine`, `Core/GameLoop` and `Analytics/EventLogger`.

Deleting is open (`DECISIONS.md`, item 7).

## Known defects

On the stage build of 17:30, from the scripted players' reports:

| Defect | Severity |
| --- | --- |
| The picture's contact is off the rules' by up to 0.38 s (limit 0.05 s) | High |
| Fight frames average 24 to 33 ms (limit 17.2) | High |
| Inputs are lost, and in one run answered late | Medium |

## External blockers

| Blocker | Needed from the owner |
| --- | --- |
| No signing team is set | Choose an Apple team in Xcode, for the iPhone build only |

## Checks

| Check | Branch | Result | Date |
| --- | --- | --- | --- |
| Offline tests | `feature/combat-flow` | 606 passed, 0 failed | 2026-12-25 |
| Unity Test Runner, EditMode | `feature/first-person-slice` | 462 passed, 0 failed | 2026-12-25 |
| Automated playthrough, 2D | `feature/first-person-slice` | Passed | 2026-12-25 |
| Mac build, 2D | `feature/first-person-slice` | Built | 2026-12-25 |
| PlayMode, ravine and duel | `feature/stage-3d` | 5 passed | 2026-12-25 |
| Mac build, ravine and duel | `feature/stage-3d` | Built | 2026-12-25 |
| Scripted players on that build | `feature/stage-3d` | Failed, good and poor | 2026-12-25 |

No Unity EditMode result exists for the guard or caster rules.
