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
| `feature/combat-flow` | Strings and guard, the caster rules, the caster's lesson, keyboard and mouse |
| `feature/stage-3d` | The ravine and the duel on stage under the caster rules, with model and sounds |
| `feature/revenant-3d` | The Ash Revenant model; uncommitted changes not yet in the stage |
| `feature/caster-look` | Cast moves, flame shield, conjured weapon; only partly in the stage |
| `feature/duel-sound` | Duel sounds, merged into the stage |
| `feature/stage-player` | A scripted player on stage |
| `chore/progression` | The skill path design, `PROGRESSION.md`; a pull request is open |

These move fast, and some commits are only local: check `git log` and each worktree's `git status`.

## Next

The tickets under "Now" in `PLAN.md`: join the rest of the branches, make the scripted players pass,
review the recordings, then give the Mac build to the owner.

## Known issues

- The duel on stage fails the scripted players' limits (`V1_TRACKER.md`, "Known defects").
- The simulated caster has not been checked against a person. The estimated win rates are design
  estimates.
- No screen starts the caster's first-fight lesson. The form passives are written for the sword
  rules.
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
