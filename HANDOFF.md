# Project Fenrir — current state

Updated 2026-12-25. Read `CLAUDE.md` first; this file says only where things stand and what comes
next. `PLAN.md` has the tickets, `V1_TRACKER.md` the feature states and checks.

## What is merged

All on `feature/first-person-slice`. A pull request from it into `main` is open.

- Creature art: the rendered Ash Wolf and Ember Stag, and creature images held per fight.
- Run rules: one trait judgement per fight, equal XP, earlier shrines, the retry rule, re-sized
  form thresholds, save version 0.3.0.
- Onboarding and shell: first-fight lesson, pause, settings, skips, safer saves.
- Sound and haptics: generated sounds, the player for them, the iOS haptics plugin.
- Forms in combat: a passive and a changed spell for each of the twelve forms.

## Implemented but unproven in Unity

Everything. Offline, all three assemblies compile and 450 tests pass. A Unity licence is active
since 2026-12-25 and the first import is under way. The Unity Test Runner has not been run, and
nothing has been played. `SaveManagerTests` run only in Unity.

Check first once it runs:

- Guard held with one thumb while the other swipes; quick jabs against the tap time limit.
- Controls over the creature on a phone; whether guarding and open look different enough.
- The name-entry field (an old uGUI `InputField` with only the new Input System).
- Layout and text size on the smallest phone; focus loss and pause.
- Sound levels and haptic strength.
- Memory and image quality with the ASTC override, on an older iPhone.

When Unity first imports, commit the `.meta` files it makes.

## Known issues

- Parries alone win almost every fight at an even rating, evolved or not. It comes from the base
  counter hit (`COMBAT_MODEL.md` section 9).
- A simulated run took 7 to 9 minutes of fight time against the 20 to 30 aimed for (item 13).
- The boss's per-phase speed bonus shortens only the gap between chains, not the wind-ups.
  Changing it means recalibrating the boss. Owner's call.
- The level-up flare in the feedback sheet is not built.
- The unused iCloud plugin still has an old string-return pattern.
- `EVOLUTION_SYSTEM.md`'s evolution sequence still needs a first-person rewrite.

## How work is done here

- Delivery-led since 2026-12-25: open decisions are built as recommended, provisionally, and the
  owner judges them by playing. Keep values configurable.
- Small pull requests into `feature/first-person-slice`. Never push to `main`.
- Verify, then commit in small logical commits, `type(scope): subject`, with no tool or assistant
  attribution.
- Heavy local jobs (the test script, the simulator) run one at a time.
- Rules code in `Scripts/Duel` and `Scripts/Run` stays free of `UnityEngine`; every screen is built
  in code in `Scripts/Presentation`; the new Input System only.
- Keep the project outside iCloud Drive. iCloud offloads Unity's `Library` files and the Editor
  hangs on them.
