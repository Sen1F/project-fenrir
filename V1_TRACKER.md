# V1 tracker

What stands between the repository and a build the owner can play. Updated at each milestone.
Five states are kept apart: **written**, **compiled** (offline compiler), **tested** (automated
tests pass), **run in Unity** (by a person or an automated player) and **played by the owner**.

**The owner has played one build:** the 2D slice with the sword, on a Mac, on 2026-12-25. He rejected
its combat as too easy, static and limited, which led to the present direction. He has not played
anything of the 3D caster game.

## The Fire duel

| Piece | Where | Written | Compiled | Tested | Run in Unity | Owner |
| --- | --- | --- | --- | --- | --- | --- |
| Strings, guard, five defences | `feature/combat-flow` | Yes | Yes | Offline | In the ravine duel | No |
| Caster rules, heat, rush | `feature/combat-flow` | Yes | Yes | Offline | No | No |
| Char Ravine, fixed cameras, tap to move | `feature/stage-3d` | Yes | Yes | PlayMode | Yes | No |
| Duel on stage, sword rules | `feature/stage-3d` | Yes | Yes | PlayMode | Yes | No |
| Duel on stage, caster rules | | No | | | | No |
| Ash Revenant model and clips | `feature/revenant-3d` | Yes | — | Not checked | An earlier export, in the ravine | No |
| Fire in bare hands, bolts | `feature/stage-3d` | Yes, not joined to the duel | | | | No |
| Caster hands, spells, conjured weapon | `feature/caster-look` | Uncommitted | | PlayMode | Yes, on their own | No |
| Duel sound | `feature/duel-sound` | Uncommitted | | | | No |
| Title into the ravine | `feature/stage-3d` | Yes | Yes | Offline | Not checked | No |
| Scripted player on stage | `feature/stage-player` | Uncommitted | | | | No |

The last Mac build of the ravine (`feature/stage-3d`) has the sword. It is not one to hand to the
owner.

## The rest of the slice

| Feature | State | Left to do |
| --- | --- | --- |
| 2D run screens, 12-stage run, retry, save and resume | Run in Unity by the automated playthrough | Played once by the owner, who rejected the combat |
| Ten hidden traits, twelve forms | Tested; all forms reached in simulation | Play |
| Forms in combat | Tested with the sword rules | Fit to casting |
| Sound and haptics | Cue rules tested | Hear it; feel it on a device |
| Water, Earth and Air as casters | Not written | After the verdict |
| Skill path | Not written | Design, then build |
| Other enemies and places in 3D | Not written | After the verdict |
| First-fight lesson for a caster | Not written; the lesson teaches the sword | Write it |
| Level-up flare | Not written | Build it |
| iOS device build | Not done | Signing team, device check |

## The first 3D code

Left from the dropped open-world game. It still compiles. Nothing in the duel, run, presentation
or stage code refers to it:

- `Scripts/Entities`, `Scripts/World`, `Scripts/Input`, `Scripts/UI`, `Scripts/Audio`
- `Scripts/Combat`, except `DeathClassifier` and its types, which the duel uses
- the `EmberForest` scene, `Editor/FenrirSetup` which builds it, and `Core/SceneValidator`

`Scripts/StateMachine`, `Core/GameLoop` and `Scripts/Analytics` are still created by `Bootstrap`.
Whether to delete the unused code is open (`DECISIONS.md`, item 7).

## Known defects

| Defect | Severity |
| --- | --- |
| The way into the ravine offers a choice of element; the element is locked by the awakening | High |
| The duel on stage puts a sword in the player's hands | High |

## External blockers

| Blocker | Needed from the owner |
| --- | --- |
| No signing team is set | Choose an Apple team in Xcode, for the iPhone build only |

## Checks

| Check | Branch | Result | Date |
| --- | --- | --- | --- |
| Offline compile | `feature/combat-flow` | All assemblies compile | 2026-12-25 |
| Offline tests | `feature/combat-flow` | 550 passed, 0 failed | 2026-12-25 |
| Unity Test Runner, EditMode | `feature/first-person-slice` | 462 passed, 0 failed | 2026-12-25 |
| Automated playthrough, 2D | `feature/first-person-slice` | Passed | 2026-12-25 |
| Mac build, 2D | `feature/first-person-slice` | Built | 2026-12-25 |
| PlayMode, ravine and duel | `feature/stage-3d` | 5 passed | 2026-12-25 |
| Mac build, ravine | `feature/stage-3d` | Built | 2026-12-25 |
| PlayMode, caster hands | `feature/caster-look`, uncommitted | 3 passed | 2026-12-25 |

The Unity Test Runner has not been run on the guard or caster rules.
