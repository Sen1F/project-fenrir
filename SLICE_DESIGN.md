# Project Fenrir — First-Person Slice Design v0.1

Decided 2026-12-11. This document supersedes the 3D semi-open-world scope in `PLAN.md`
and the free-movement parts of `WORLD_DESIGN.md` and `ARCHITECTURE.md`. The trait system
(`HIDDEN_TRAIT_SYSTEM.md`), evolution rules (`EVOLUTION_SYSTEM.md`), awakening
(`AWAKENING_SYSTEM.md`) and lore are unchanged. Combat is defined in `COMBAT_MODEL.md`, which
replaces the duel rules of `COMBAT_SYSTEM.md`.

---

## What the slice is

A 2D, first-person, run-based action game for iOS. One run takes 20–30 minutes: you
awaken with your element, walk one path through Ember Forest, fight what stands in
front of you, and the shrine answers with the form your behaviour earned. The next run
you can become something else.

Decisions made by the owner:

| Question | Decision |
| --- | --- |
| Point of view | First-person face-off. The enemy fills the screen; no free movement. |
| Run variety | Element stays fixed by the slot seed. Three Tier 1 forms per element; behaviour decides. |
| Art | Silhouette and glow, generated in code. Built so illustrated art can replace any image later. |

---

## Run structure

A run is a fixed sequence of stages. A fork offers two nodes; the player takes one. In the
table, row 1 is the awakening, rows 2 to 13 are the 12-stage path and row 14 closes the run. The
first shrine comes early enough that a committed style fights about half the run as its form.

| # | Zone | Stage |
| --- | --- | --- |
| 1 | The Threshold | Awakening: element reveal |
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

`COMBAT_MODEL.md` is the full combat model (spells, levels, the difficulty scale, every
number); this section is the short version. The rules are built, tested and simulated outside
Unity and the duel screen shows them; the rebuilt fight has not yet been played.

Wear its guard down, break it, punish. The enemy's guard, a bar under its health, is the centre
of the fight: every good answer to a blow wears it, so does pressing it, and when it breaks the
enemy is open for a long time. The game is hard on purpose: a few mistakes kill.

| Intent | iPhone | Mac |
| --- | --- | --- |
| Jab | Tap the enemy | Click, or J |
| Slash, and parry | Swipe | Flick the mouse with the button down, or the arrow keys |
| Heavy attack | Press and hold, release | Hold the mouse button or K, release |
| Sidestep left / right, duck, step back | Four buttons under the left thumb | A / D, S, W |
| Guard (hold) | Guard button under the right thumb | Space |
| Spells, ultimate | Buttons up the right edge | 1 2 3, and 4 |

The scheme follows the platform and then the device last used. On Mac there are no buttons, only
a line of key hints that fades once the fight is under way.

### The enemy's turn

- An enemy attacks in **strings** of two to five blows: from the left, from the right, overhead,
  low at the legs, and thrusts. Each blow has one clear tell and never less than 0.35 s of it.
- Each blow is beaten by some answers and not others. A side blow: step to the other side, duck
  or step back. Overhead and thrust: step to either side. A sweep at the legs: step back only.
- **Guard:** 70% less damage (more against projectiles). Raised within 0.2 s of contact it stops
  the blow whole and wears the enemy's guard.
- **Parry:** a swipe against the blow in its last 0.3 s (left against left, right against right,
  up against overhead, down against a sweep, sideways against a thrust) knocks it aside. No
  damage, a light counter hit, the most wear, and the string goes on.
- **Heavy blows**, shown in red, cannot be guarded or parried; move out of them. **Fakes** are
  pulled, and the real blow follows.
- An enemy answers what the player repeats, knows more strings at higher ratings and later in a
  fight, and gets its guard back when left alone or when it lands a blow.
- So far only the Ash Revenant has strings. The other creatures and the Emberlord keep their old
  chains of one to three strikes and still open after a chain.

### The player's turn

- The player may attack at any moment. A cut on a standing guard wears it; the same cut again is
  slipped; a third greedy attack is knocked away and answered at once. A cut early in a wind-up
  trades a little damage for the blow that is coming.
- An enemy is **open** when its guard breaks, when it is stunned or staggered, and briefly after
  a string whose last blow was beaten. Jabs and slashes into an open enemy do full damage and
  count up a combo; a slash or heavy attack at the very end of an opening is the **finisher**,
  which hits harder, throws the enemy back and starts the next exchange.
- **Heavy attack:** hold to charge (0.5 s), release to strike. It wears a standing guard the
  most and staggers. The player cannot guard or parry while charging, a move drops the charge
  and a clean hit interrupts it.
- Input given a moment early is kept and done at the first chance, the latest one winning; a
  move or the guard cuts a recovery short. A spell is a full commitment.
- Energy starts each fight at 0 and is built by acting. It does not carry between fights.
- Element passives (Fire, Water, Earth, Air) are listed in `COMBAT_MODEL.md`, "Level and build".
- Health carries between fights. Waystones restore it.
- In a pack fight every living enemy attacks on its own timer; the player's attacks hit the
  front enemy, and a parry or perfect guard answers whichever enemy struck.

### Patterns

Inside one opening, the order of taps and swipes changes what they do. Patterns are never
listed in the game; the player finds them. A clean hit taken, or the opening closing, clears
the sequence.

| Pattern | Name | Effect |
| --- | --- | --- |
| A slash, the opposite slash, the first again (left-right-left, up-down-up, and mirrors) | Rend | The third slash does double damage |
| Up, then down | Cleave | The downward slash holds the enemy open a little longer (once per opening) |
| Tap, tap, then any slash | Feint | That slash gives triple energy |
| The same slash twice running | Read | The enemy reads it: the repeat does half damage |

One slash can complete more than one pattern (up-down-up is a Cleave, then a Rend).

### Spells

Each element has three spells, unlocked at levels 1, 3 and 5, costing 30 to 60 energy, and one
ultimate at 100 energy once the player has evolved. Spells work whether or not the enemy is
guarding. The list is in `COMBAT_MODEL.md`, "Spells".

### Level and difficulty

Every stage gives the same XP however it is resolved, so level follows progress along the path and
no choice is punished; every path meets the Emberlord at level 6. A run starts at level 1 and
level resets with it.
Each enemy gets a rating from 1 to 10 from the level difference, its rank (pack member, lone
creature, boss) and how the player's element and form match it. The rating sets the enemy's
health, damage, pace and chain length. The player is never told it.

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
window and Burn are not in the slice.

---

### Onboarding

A player's first fight teaches the controls by having them used, one short line at a time, and
it is short: stepping out of a blow, slashing, guarding, the parry. A line goes away once the
player has done the thing, and anything done early is not taught. While a step is open, wind-ups
run slower and a strike is held just before impact until the player answers it, but only for the
first two blows of each step: after that the step is left behind, learnt or not, and the fight is
the real one (`DuelLesson`, driven by duel events; it scales the time step and changes no rule).
The lines name gestures on iPhone and keys on Mac. A loss in that fight starts it over without counting,
and its wounds do not carry on. Steps left over go on into the next fights, except the boss. The
lesson can be skipped, and once finished or skipped it never returns. Patterns, ratings and traits
are never mentioned. A newly unlocked spell gets one line at the start of the next fight.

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

Silhouette and glow. Creatures are dark shapes against a layered, ember-lit forest; the
only saturated colour on a creature is its glow (eyes, cracks, flame), tinted at runtime.
All images are white-on-transparent masks so code controls every colour.

Images live in `src/ProjectFenrir/Assets/_Project/Resources/Art/` and are loaded by name.
All sizes are powers of two.

| File | Size | Content |
| --- | --- | --- |
| `<enemy>_body.png` | 1024×1024 | Creature silhouette, facing the viewer, feet near the bottom edge |
| `<enemy>_glow.png` | 1024×1024 | Eyes and other glowing parts, aligned to the body image |
| `<enemy>_<frame>_body.png`, `_glow.png` | 1024×1024 | Combat frames: `windup_left`, `windup_center`, `windup_right`, `strike_left`, `strike_center`, `strike_right`, `recover`, `stagger`; the Emberlord adds `windup_plunge`, `strike_plunge` |
| `shrine_body.png`, `shrine_glow.png` | 1024×1024 | Evolution shrine |
| `waystone_body.png`, `waystone_glow.png` | 1024×1024 | Waystone |
| `lore_tree.png`, `lore_camp.png`, `lore_doctrine.png` | 1024×1024 | Lore objects |
| `bg_far.png`, `bg_mid.png`, `bg_near.png` | 2048×1024 | Tree-line layers; `bg_near` frames the left and right edges and leaves the centre open |
| `glow_soft.png` | 256×256 | Soft radial falloff |
| `ember.png` | 64×64 | Single ember particle |
| `slash.png` | 512×128 | Attack streak |
| `vignette.png` | 1024×1024 | Dark edge vignette, transparent centre |

`<enemy>` is one of `ash_wolf`, `flame_sprite`, `ember_stag`, `ash_revenant`,
`inferno_wisp`, `emberlord`.

The Ash Wolf and the Ember Stag are rendered from 3D models (`tools/art/blender`); everything else
is drawn by `tools/art/build.py`, which also copies those two creatures' finished frames into the
game. `tools/art/preview/drawn_vs_rendered.png` compares them with the drawn versions they replaced.

Only the current fight's creature frames are kept in memory. They load behind the encounter card
and are released when the next screen after the fight appears (`Art.Hold`, `Art.Sweep`). On iOS the
large masks are imported as ASTC 4x4.

---

## Code layout

| Namespace | Folder | Content |
| --- | --- | --- |
| `Fenrir.Duel` | `Scripts/Duel/` | Engine-free combat simulation: `DuelEngine`, enemy attack library, spells, difficulty scale, results |
| `Fenrir.Run` | `Scripts/Run/` | Engine-free run model: stages, node resolution, run state, codex |
| `Fenrir.Presentation` | `Scripts/Presentation/` | Unity layer: screens, sprites, particles, input |

`Fenrir.Duel` and `Fenrir.Run` do not reference `UnityEngine`, so they are unit-tested
directly. The whole game runs from the Bootstrap scene; every screen is built in code.

---

## Open questions for the owner

- Approve or change the twelve signature thresholds, after playing.
- Currency has no designed source and is left out of the slice.
- Open combat questions are in `COMBAT_MODEL.md`; the full list of decisions is in
  `DECISIONS.md`.
