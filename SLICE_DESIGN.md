# Project Fenrir — Slice Design

The design of the slice. It supersedes the semi-open-world 3D plan and the free-movement parts of
`WORLD_DESIGN.md` and `ARCHITECTURE.md`. The trait system (`HIDDEN_TRAIT_SYSTEM.md`), evolution
rules (`EVOLUTION_SYSTEM.md`), awakening (`AWAKENING_SYSTEM.md`) and lore are unchanged. Combat is
defined in `COMBAT_MODEL.md` (the enemy and the defences) and `SPELLCASTING.md` (the player as a
caster). What is built is in `V1_TRACKER.md`.

---

## What the slice is

A first-person action game in real 3D places, built for iOS; the owner plays it on a Mac first.
Places are seen by fixed cameras and the player taps to move and to choose a way. Duels are in
first person. One run takes 20–30 minutes: you awaken with your element, walk one path through
Ember Forest, fight what stands in your way, and the shrine answers with the form your behaviour
earned. The next run you can become something else.

| Question | Decision |
| --- | --- |
| World | Real 3D places, fixed cameras, tap to move. No free camera. |
| Duels | First person. The enemy moves between range and close. |
| Player | A caster with two hands. No steel sword. |
| Element | One, locked by the awakening. It evolves. No choice and no second element. |
| Difficulty | Very hard but fair. It challenges ability and mastery of the mechanics. |
| Power | A skill path: only the next three choices are seen, and none can be undone. |

The first goal is one place, the burning Char Ravine, and one duel, Fire against the Ash
Revenant, for the owner to play on a Mac.

---

## Run structure

A run is a fixed sequence of stages. A fork offers two ways; the player takes one. In 3D each
stage is a place, walked by tapping; only the Char Ravine is built so far, and the whole run is
still played through the 2D screens. In the
table, row 1 is the awakening, rows 2 to 13 are the 12-stage path and row 14 closes the run. The
first shrine comes early enough that a committed style fights about half the run as its form.

| # | Zone | Stage |
| --- | --- | --- |
| 1 | The Threshold | Awakening: element reveal and lock |
| 2 | The Threshold | Fight: Ash Wolf |
| 3 | The Threshold | Fork: read the scratch-marked tree, or fight the Ash Wolf pack (2) |
| 4 | The Ashwood | Fight: Flame Sprite |
| 5 | The Ashwood | Fork: meet the Ember Stag, or read the abandoned camp |
| 6 | The Ashwood | Waystone |
| 7 | The Ashwood | Ashwood Shrine: the first chance to evolve |
| 8 | The Ember Fields | Fork: press on through the night (Inferno Wisp), or wait for dawn |
| 9 | The Ember Fields | Fight: Ash Revenant |
| 10 | The Ember Fields | Fork: take the hidden path (Doctrine Shrine), or the direct path (Ash Wolf pack of 3) |
| 11 | Char Ravine | Ravine Shrine: the last chance to evolve |
| 12 | Char Ravine | Waystone |
| 13 | The Sanctum | Boss: The Emberlord |
| 14 | — | Run summary; form recorded in the codex |

### Node types and their trait signals

| Node | Choices | Signal |
| --- | --- | --- |
| Fight | — | All combat signals, sent when the fight ends |
| Any fork with a way around a fight (rows 3, 8, 10) | Fight / go around | `FightSoughtEvent` on the fight; `FightAvoidedEvent` on the way around |
| Lore object | Read / walk on | `LoreObjectReadEvent` on read; `CampReadEvent` as well at the camp; `PathLeftEvent` on approaching the tree |
| Creature (Ember Stag) | Watch and leave / hunt | `CreatureSparedEvent` on leave; hunting starts a fight, with `CreatureHuntedEvent` once it is won |
| Waystone | Rest | Full heal, checkpoint; `ExtendedSafeZoneEvent` |
| Night fork | Press on / wait | `NightExplorationEvent` + `ExtendedDangerZoneEvent` on press on; `ExtendedSafeZoneEvent` on wait |
| Hidden path | Take it / direct path | `SecretAreaDiscoveredEvent` + `LoreObjectReadEvent` on hidden path |
| Shrine | Touch | Evolution if a signature is met; otherwise a one-line journal hint |
| Any repeat kill | — | `CreatureHuntedRepeatEvent` on the 3rd kill of one enemy type in a run |

No currency in the slice; it has no designed source yet. XP and levels last for one run (see
"Level and difficulty").

---

## Duel rules

The full rules are in `COMBAT_MODEL.md` (the enemy's strings, the guard, the defences,
difficulty) and `SPELLCASTING.md` (hands, casts, energy, marks, the weapon). This is the summary.

- **The enemy** stalks at range, closes in with strings of blows (left, right, overhead, low,
  thrust, some heavy, some fakes) and draws off again. It answers what the player repeats.
- **Defence:** sidestep, duck, step back, guard, or parry by flicking a cast against the blow.
- **The guard** is the centre: good answers and casts wear it; when it breaks the enemy is open.
- **Two hands**, any spell in either. A tap or flick is a free light cast, a hold is the paid
  spell in that hand, and the same spell held in both is the great cast.
- **Marks** laid by parries and by flicks during a string are spent by paid casts.
- **Energy** does not come back in combat, except by standing still and drawing it in. A dodge, an
  attack or a block ends drawing, and so does a clean hit. The enemy rushes a player who draws.
- **A conjured weapon** of the element costs energy and has a limit: shatter it for damage, or it
  dissipates when it runs out.
- **A few mistakes kill.** Every blow has a clear tell and can be answered.

### The elements

Each element has its own advantage, felt in the fight, and moves like an elemental martial art:
the body moves first, the hands follow, and the element follows the hands. Only Fire has casting
data; its temper, heat, is in the rules. The other three are a draft.

| Element | Temper | Movement |
| --- | --- | --- |
| Fire | Heat: cold, flame, white; parries and flicks in a string raise it, waiting cools it | Straight, explosive strikes driven by breath |
| Water | Tide: a slow swing between ebb and flood | Circles, push and pull, never stopping |
| Earth | Root: grows while the feet stay | Low stances, short heavy strikes |
| Air | Current: grows with evasions that differ | Turning steps and open palms |

---

## Power progression

The character grows along a path. After each choice the player sees the next three and nothing
beyond them. The choice is final: the two not taken are gone, with no redo and no reset. The
skills are strange and particular to this game, not percentages.

- The path belongs to the character and stays across runs.
- From the seventh choice on, at most one door in three may take a move away for good, clearly
  marked.
- Only first victories and proven feats open a door, never repetition.

The design is `PROGRESSION.md`, on `chore/progression` until it is merged; nothing of it is built.
Levels and XP last for one run, and forms come from the hidden traits.

### Level and difficulty

Every stage gives the same XP however it is resolved, so level follows progress along the path and
no choice is punished; every path meets the Emberlord at level 6. A run starts at level 1 and
level resets with it. Each enemy gets a rating from 1 to 10 from the level difference, its rank and
how the player's element and form match it. The player is never told it.

### Death

Death is classified exactly as before (ambush, pattern failure, sacrifice, reckless,
overwhelmed) and emits the matching trait event. The screen fades to black with a quiet
two-line message; the player then retries the same fight at the health they entered it with.
Waystones are the only full heal. Death does not end the run.

A retry never starts below 35% of maximum health, and that floor rises by 15% with each further
death in the same fight (`RetryMinHealthShare`, `RetryMinHealthPerDeath`). Without it, a player who
limps into a fight can be held there for good.

A fight closed midway is fought again from the start at the same health, and the trait signals of
the unfinished attempt are dropped.

### The Emberlord

Three phases at the health thresholds in `EnemyDefinitions.json`. Each phase adds 20%
damage and 15% speed. **Ash Armour** (phase 1): 40% damage reduction until the player
lands 3 attacks in openings without taking a clean hit in between. **Meteor Plunge**
(phase 3): unblockable, with the longest wind-up of any strike. Ember Storm, the enrage
window and Burn are not in the slice. The speed bonus shortens only the gaps between chains
(`DECISIONS.md`, item 18).

---

### Onboarding

A player's first fight teaches by having the player do each thing, one short line at a time. For a
caster the first fight teaches evading, flicking, pouring and drawing; the weapon, Kindle and the
great cast wait for the second. Patterns, ratings and traits are never mentioned. The lesson can
be skipped, and once finished or skipped it never returns. `DuelLesson` has the caster's four
steps; no screen starts it that way yet.

---

## Shell

- Title: continue, new run (asks first while a run is in progress), forms, journal, settings
  (sound and haptics).
- A duel can be paused, and pauses itself when the app loses focus. Quitting to the title keeps
  the run at that fight, which starts from its beginning, at the health it was entered with.
- From the third time on, the death and shrine sequences can be tapped through.
- If the game's data or save cannot be read at start, a message says so.

---

## Evolutions

Twelve Tier 1 forms, three per Common element, using the names already reserved in
`EVOLUTION_SYSTEM.md`. A form is permanent for the run. Thresholds live in
`EvolutionSignatures.json`, sized from simulated runs (`tools/offline-sim.sh forms`).
**The numbers are provisional until the owner has played them.** The Force forms also need low
Mercy, so a player who fights hard but spares and goes around does not fall into one by default.

| Element | Form | Trait family |
| --- | --- | --- |
| Fire | Inferno | Aggression / Dominance / Recklessness |
| Fire | Phoenix Flame | Sacrifice / Mercy / Exploration |
| Fire | Plasma | Curiosity / Wisdom / Aggression |
| Water | Abyssal Current | Patience / Wisdom / Curiosity |
| Water | Tidal Wrath | Aggression / Dominance / Recklessness |
| Water | Mirror Surface | Mercy / Loyalty / Sacrifice |
| Earth | Bedrock | Sacrifice / Loyalty / Dominance |
| Earth | Verdant Growth | Mercy / Curiosity / Exploration |
| Earth | Seismic | Aggression / Recklessness / Dominance |
| Air | Galeform | Exploration / Curiosity / Recklessness |
| Air | Tempest | Aggression / Dominance / Sacrifice |
| Air | Whisper | Patience / Wisdom / Mercy |

A player who meets no signature at either shrine finishes the run unevolved, and the codex counts
it. The codex records every form reached across runs.

The passive and the changed spell of each form were written for the earlier sword rules; fitting
them to casting is open (`DECISIONS.md`, item 10).

How the play styles come out in simulation (12 scripted styles, 40 runs each, a bot that misses 20%
of its reactions). *Early* means the Ashwood Shrine answers it.

| Style | Fire | Water | Earth | Air |
| --- | --- | --- | --- | --- |
| Berserker: breaks guards, seldom defends, every fight | Inferno, early | Tidal Wrath, early | Seismic, early | Tempest, early |
| Brawler: breaks guards, parries, every fight | Inferno, early | Tidal Wrath, early | Seismic, early | Tempest, mostly early |
| Hunter: dodges and slashes, every fight | Inferno | Tidal Wrath | Seismic | Tempest |
| Firebrand: parries, reads, camp, night, hidden path | Plasma, early | Abyssal Current | none | Galeform |
| Scholar: parries, reads, camp, dawn, hidden path | Plasma, early | Abyssal Current | Verdant Growth | Whisper |
| Patient: perfect blocks, spares, rests | Plasma | Abyssal Current, early | Verdant Growth, early | Whisper, early |
| Guardian: blocks, packs, spares, rests | none | Mirror Surface | Bedrock | none |
| Keeper: blocks, reads tree and camp, rests | Phoenix Flame, early | Mirror Surface, early | Bedrock | none |
| Martyr: blocks, spares, night, hidden path | Phoenix Flame, early | none | Verdant Growth, early | Whisper or Galeform |
| Explorer: dodges, reads, camp, night, hidden path | Phoenix Flame or none | Abyssal Current | none | Galeform |
| Pilgrim: dodges, avoids every fight it can | none or Phoenix Flame | none | Verdant Growth, early | Galeform or none |
| Drifter: mixed defence, a coin toss at each fork | any, or none | any, or none | any, or none | any, or none |

---

## Persistence

- Traits reset to neutral and session event counts reset at the start of each run.
- The element seed, the one-reroll rule and the Keychain rules are unchanged.
- The save holds the active run (stage, health, level, XP, choices, deaths and kills per
  enemy) and the codex. `SaveData.CurrentVersion` is `0.3.0`.
- A save from another version drops the run in progress, because its stage numbers belong to the
  old path, and keeps the character, journal and codex. A save that cannot be parsed is moved
  aside (`save.json.corrupt`), and the player is told.
- What the player has been shown (lesson steps, sequences seen) and the sound and haptics switches
  are kept on the device, outside the save.

---

## Art direction

The duel is meant to look hyperrealistic. What is built is short of that.

- Bare human forearms and hands, lit by the element they hold, entering from the lower corners.
- The element is a material with weight. A construct forms from the hand, acts and falls apart.
- Grey daylight or dusk and wet dark rock; orange only where something burns.
- The body leads: hip, shoulder, fist, and the element a moment later.
- Blocking raises a shield of the element, shown only while the guard is held. Fire's is a round
  construct of flame before the forearm, clear enough to read the enemy through.
- The enemy's weapon and the direction of a blow must always be clear.

Each element has many named moves in four tiers: basics, core, advanced (learned on the path) and
ultimate (late and rare). The first duel uses only Fire's basics, its pour, its parry and its
shield. Playable combat and convincing movement come before more moves.

Enemies are animated 3D models made by scripts in Blender (`tools/art/blender`); the Ash Revenant
is the first.

The 2D run screens use white-on-transparent masks from `Resources/Art`, tinted in code
(`tools/art/build.py`).

---

## Code layout

| Namespace | Folder | Content |
| --- | --- | --- |
| `Fenrir.Duel` | `Scripts/Duel/` | Engine-free combat simulation |
| `Fenrir.Casting` | `Scripts/Casting/` | Engine-free hands, casts, marks and tempers |
| `Fenrir.Run` | `Scripts/Run/` | Engine-free run model: stages, node resolution, run state, codex |
| `Fenrir.Presentation` | `Scripts/Presentation/` | Unity layer: screens, input, feedback |
| `Fenrir.Stage` | `Scripts/Stage/` | The 3D places and the duel in them (on `feature/stage-3d`) |

`Fenrir.Duel`, `Fenrir.Casting` and `Fenrir.Run` do not reference `UnityEngine`.

---

## Open questions

`DECISIONS.md` has them, each with a recommendation.
