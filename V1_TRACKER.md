# V1 tracker

What stands between the repository and a build the owner can play. Updated at each milestone.
Four words are used strictly: **implemented** (written), **compiled** (offline compiler),
**tested** (automated tests pass), **playable** (run in Unity by a person or an automated player).

**Nothing is playable yet.** A Unity licence is active since 2026-12-25 and the first import is
under way.

## External blockers

| Blocker | Needed from the owner | Checked |
| --- | --- | --- |
| No signing team is set | Choose an Apple team in Xcode when the iOS project first builds | 2026-12-25 |

## Features

| Feature | State | Left to do |
| --- | --- | --- |
| Title, awakening, path, encounter, codex, journal, summary screens | Compiled | First run |
| Onboarding, pause, settings, skips | Lesson rules tested; screens compiled | First run |
| 12-stage run, forks, waystones, retry, save and resume | Tested (rules); `SaveManagerTests` need Unity | First run |
| Defend-then-punish combat, patterns, spells, boss | Tested (rules) | Feel, once played; parry strength |
| Ten hidden traits, dampening | Tested | Play |
| Twelve forms, reachable in normal play | Tested; all reached in simulation | Play |
| Forms change combat | Tested | Feel, once played |
| Sound | Cue rules tested; player compiled; files checked by script | Hear it |
| Haptics | Cue rules tested; plugin type-checked | Feel it on a device |
| Level-up flare | Not started | Build it |
| Creature art | Compiled | See it; check the iOS compression and memory |
| Automated playthrough and one-command build | Not started | Write them |

## Known defects

| Defect | Severity |
| --- | --- |
| Parries alone win almost every fight at an even rating | Medium |

## Checks

| Check | Result | Date |
| --- | --- | --- |
| Offline compile | Passes, three assemblies | 2026-12-25 |
| Offline tests | 450 passed, 0 failed | 2026-12-25 |
| Unity import | Under way | 2026-12-25 |
| Unity Test Runner | Never run | |
| Playthrough | Never done | |
| Build | None | |

## Provisional decisions

Listed at the top of `DECISIONS.md`, each built as recommended and open to change after playing.
