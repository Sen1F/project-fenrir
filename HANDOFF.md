# Project Fenrir — current state

Updated 2026-12-25. Read `CLAUDE.md` first; this file says only where things stand and what comes
next. `PLAN.md` has the tickets, `V1_TRACKER.md` the feature states and checks.

## Direction

3D places with fixed cameras and tap to move; first-person duels; the player a two-handed caster
of one locked element. First goal: the Fire duel against the Ash Revenant in the burning ravine,
played by the owner on a Mac. His verdict comes before more enemies, elements and places.

## Branches

| Branch | Holds |
| --- | --- |
| `feature/first-person-slice` | The 2D slice, run in Unity. A pull request into `main` is open |
| `feature/combat-flow` | Strings and guard, the caster rules, keyboard and mouse |
| `feature/stage-3d` | The ravine and the duel on stage, still under the sword rules |
| `feature/revenant-3d` | The Ash Revenant model; newest changes not yet in the stage |
| `feature/caster-look` | Hands, spells and conjured weapon, uncommitted |
| `feature/duel-sound` | Duel sounds, uncommitted |
| `feature/stage-player` | A scripted player on stage, uncommitted |

These move fast: check `git log` and each worktree's `git status`.

## Next

The tickets under "Now" in `PLAN.md`: join the branches, put the caster rules on stage, remove the
element choice and the sword, then build for the Mac and give it to the owner.

## Known issues

- The simulated caster has not been checked against a person. The estimated win rates are design
  estimates.
- The first-fight lesson and the form passives are written for the sword rules.
- The boss's per-phase speed bonus shortens only the gap between chains (`DECISIONS.md`, item 18).
- A simulated run took 7 to 9 minutes of fight time against the 20 to 30 aimed for (item 13).
- The unused iCloud plugin still has an old string-return pattern.
- `EVOLUTION_SYSTEM.md`'s evolution sequence still needs a first-person rewrite.

## How work is done here

- Delivery-led: open decisions are built as recommended, provisionally, and the owner judges them
  by playing. Keep values configurable.
- Small pull requests into `feature/first-person-slice`. Never push to `main`.
- Verify, then commit in small logical commits, `type(scope): subject`, with no tool or assistant
  attribution.
- One Unity and one heavy local job (test script, simulator) at a time.
- Rules code in `Scripts/Duel`, `Scripts/Casting` and `Scripts/Run` stays free of `UnityEngine`;
  the new Input System only.
- Keep the project outside iCloud Drive: iCloud offloads Unity's `Library` files and the Editor
  hangs on them.
