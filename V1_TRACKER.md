# V1 tracker

What stands between the repository and a build the owner can play. Updated at each milestone.
Four words are used strictly: **implemented** (written), **compiled** (offline compiler),
**tested** (automated tests pass), **playable** (run in Unity by a person or an automated player).

**Nothing is playable yet.** Priority now: everything that does not need the Unity Editor, so the
first licensed run goes straight to a playthrough and a build.

## External blockers

| Blocker | Needed from the owner | Checked |
| --- | --- | --- |
| Unity Editor has no licence ("No valid Unity Editor license found") | Sign in to Unity Hub and activate a Personal licence | 2026-12-25 |
| iOS Build Support is not installed for 6000.4.9f1 | Add the module in Unity Hub, Installs | 2026-12-25 |
| No signing team is set | Choose an Apple team in Xcode when the iOS project first builds | 2026-12-25 |

## Features

| Feature | State | Left to do |
| --- | --- | --- |
| Title, awakening, path, encounter, codex, journal, summary screens | Compiled | First run |
| Onboarding | Hint line only | Teach the controls in the first fight |
| 12-stage run, forks, waystones, save and resume | Tested (rules) | Decisions 8, 9 and 14 |
| Defend-then-punish combat, patterns, spells, boss | Tested (rules) | Decision 12; feel, once played |
| Ten hidden traits, dampening | Tested | Decision 3 |
| Twelve forms, reachable in normal play | Bedrock and Plasma are not reached in simulation | Decision 4 |
| Forms change combat | Not started | Decision 10 |
| Sound | Not started | Generated sounds and the player for them |
| Haptics | Not started | iOS plugin and mapping |
| Creature art | Compiled | Blender wolf and stag into the game; memory use |
| Automated playthrough and one-command build | Not started | Ready to run when licensed |

## Known defects

| Defect | Severity |
| --- | --- |
| Creature images are uncompressed and never unloaded: about 0.5 GB by the boss | High on older phones |
| A save that cannot be read is overwritten at the next save | Medium |
| The save's version is never checked | Low until the format changes |

## Checks

| Check | Result | Date |
| --- | --- | --- |
| Offline compile | Passes, three assemblies | 2026-12-25 |
| Offline tests | 311 passed, 0 failed | 2026-12-25 |
| Unity Test Runner | Never run (licence) | |
| Playthrough | Never done (licence) | |
| Build | None | |

## Provisional decisions

Listed at the top of `DECISIONS.md`, each built as recommended and open to change after playing.
