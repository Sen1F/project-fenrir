# Project Fenrir — First-Person Slice Design v0.1

Decided 2026-12-11. This document supersedes the 3D semi-open-world scope in `PLAN.md`
and the free-movement parts of `WORLD_DESIGN.md` and `ARCHITECTURE.md`. The trait system
(`HIDDEN_TRAIT_SYSTEM.md`), evolution rules (`EVOLUTION_SYSTEM.md`), combat actions and
energy (`COMBAT_SYSTEM.md`), awakening (`AWAKENING_SYSTEM.md`) and lore are unchanged.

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

A run is a fixed sequence of stages. A fork offers two nodes; the player takes one.

| # | Zone | Stage |
| --- | --- | --- |
| 1 | The Threshold | Awakening: element reveal |
| 2 | The Threshold | Fight: Ash Wolf |
| 3 | The Threshold | Fork: read the scratch-marked tree, or fight the Ash Wolf pack (2) |
| 4 | The Ashwood | Fight: Flame Sprite |
| 5 | The Ashwood | Fork: meet the Ember Stag, or read the abandoned camp |
| 6 | The Ashwood | Waystone |
| 7 | The Ember Fields | Fork: press on through the night (Inferno Wisp), or wait for dawn |
| 8 | The Ember Fields | Fight: Ash Revenant |
| 9 | The Ember Fields | Fork: take the hidden path (Doctrine Shrine), or the direct path (Ash Wolf pack of 3) |
| 10 | Char Ravine | Ravine Shrine |
| 11 | Char Ravine | Waystone |
| 12 | The Sanctum | Boss: The Emberlord |
| 13 | The Sanctum | Sanctum Shrine |
| 14 | — | Run summary; form recorded in the codex |

### Node types and their trait signals

| Node | Choices | Signal |
| --- | --- | --- |
| Fight | — | All combat signals |
| Lore object | Read / walk on | `LoreObjectReadEvent` on read |
| Creature (Ember Stag) | Watch and leave / hunt | `CreatureSparedEvent` on leave; hunting starts a fight |
| Waystone | Rest | Full heal, checkpoint; `ExtendedSafeZoneEvent` |
| Night fork | Press on / wait | `NightExplorationEvent` + `ExtendedDangerZoneEvent` on press on; `ExtendedSafeZoneEvent` on wait |
| Hidden path | Take it / direct path | `SecretAreaDiscoveredEvent` + `LoreObjectReadEvent` on hidden path |
| Shrine | Touch | Evolution if a signature is met; otherwise a one-line journal hint |
| Any repeat kill | — | `CreatureHuntedRepeatEvent` on the 3rd kill of one enemy type in a run |

No currency, XP or levels in the slice; none has a designed source yet.

---

## Duel rules

`COMBAT_MODEL.md` is the full combat model (spells, levels, the difficulty scale, every
number); this section is the short version.

Defend, then punish. The enemy guards itself and attacks in short chains; the player earns an
opening by answering those attacks well, then cuts into it. Swinging at a guarding enemy achieves
almost nothing. Timings and energy values are the ones in `COMBAT_SYSTEM.md` and `GameConfig.cs`.

| Input (touch) | Key (Editor) | Action |
| --- | --- | --- |
| Tap | J | Jab: fast and light |
| Swipe across the screen | Arrow keys | Slash in that direction. Also the parry (see below) |
| Press and hold, release | K (hold) | Heavy attack: breaks an enemy's guard |
| Dodge buttons, bottom left / right | A / D | Dodge to that side |
| Guard button, bottom centre (hold) | S (hold) | Block |
| Ability button | L | Elemental ability (50 energy) |

### The enemy's turn

- Every strike is telegraphed: the enemy winds up, showing whether the strike comes from the
  left, the right or overhead, then strikes. A chain is one to three strikes.
- **Dodge:** any dodge is safe during its first 0.2 s. A dodge away from the strike's side is
  safe for the whole 0.4 s. An overhead strike is avoided by either side during the
  invincibility window only.
- **Block:** 60% damage reduction. A block raised within 0.2 s before impact is a perfect
  block: no damage, enemy stunned 1.5 s.
- **Parry:** a slash *toward* the incoming strike (swipe left against a strike from the left,
  right against one from the right, up against an overhead) in the last 0.3 s before impact
  turns the strike aside: no damage, the enemy is stunned 1.5 s and takes a counter hit. A parry
  that is early, late or in the wrong direction is just a slash at a guarding enemy, and the
  strike lands in full.
- **Unblockable strikes** (the Emberlord's Meteor Plunge) cannot be blocked or parried; dodge only.

### The player's turn

- An enemy is **open** while it is stunned, staggered, or recovering after its chain. If the
  player took no clean hit during the chain, the recovery is a long opening; if they were hit, it
  is brief.
- **Jabs and slashes** into an open enemy do full damage. A jab is quicker and weaker than a
  slash. What the player strings together matters: see Patterns.
- A jab or slash into a **guarding** enemy (waiting or winding up) is deflected: a sliver of
  damage, no energy, and a longer recovery that leaves the player exposed.
- **Heavy attack:** hold to charge (0.5 s), release to strike. It breaks the guard: full damage
  and the enemy is staggered, which is an opening. The player cannot defend while charging and a
  clean hit interrupts the charge. An enemy cannot be staggered again for a short while.
- Energy starts each fight at 0 and is built by acting. It does not carry between fights.
- Element passives (Fire, Water, Earth, Air) apply as in `COMBAT_SYSTEM.md`.
- Health carries between fights. Waystones restore it.
- In a pack fight every living enemy attacks on its own timer; the player's attacks hit the
  front enemy, and a parry or perfect block answers whichever enemy struck.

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

### Death

Death is classified exactly as before (ambush, pattern failure, sacrifice, reckless,
overwhelmed) and emits the matching trait event. The screen fades to black with a quiet
two-line message; the player wakes at the last waystone (or the run start) with full
health and the fight reset. Death does not end the run.

### The Emberlord

Three phases at the health thresholds in `EnemyDefinitions.json`. Each phase adds 20%
damage and 15% speed. **Ash Armour** (phase 1): 40% damage reduction until the player
lands 3 hits in a row without being hit. **Meteor Plunge** (phase 3): unblockable,
2 s telegraph. Ember Storm, the enrage window and Burn are not in the slice.

---

## Evolutions

Twelve Tier 1 forms, three per Common element, using the names already reserved in
`EVOLUTION_SYSTEM.md`. A form is permanent for the run. Thresholds live in
`EvolutionSignatures.json` and are sized for one run, not for hours of play.
**The threshold numbers are a first draft awaiting the owner's approval.**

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

A player who meets no signature at either shrine finishes the run unevolved. The codex
records every form reached across runs.

---

## Persistence

- Traits reset to neutral and session event counts reset at the start of each run.
- The element seed, the one-reroll rule and the Keychain rules are unchanged.
- The save holds the active run (stage, health, choices, deaths and kills per enemy)
  and the codex. `SaveData.CurrentVersion` is bumped to `0.2.0`.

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

---

## Code layout

| Namespace | Folder | Content |
| --- | --- | --- |
| `Fenrir.Duel` | `Scripts/Duel/` | Engine-free combat simulation: `DuelEngine`, enemy attack library, results |
| `Fenrir.Run` | `Scripts/Run/` | Engine-free run model: stages, node resolution, run state, codex |
| `Fenrir.Presentation` | `Scripts/Presentation/` | Unity layer: screens, sprites, particles, input |

`Fenrir.Duel` and `Fenrir.Run` do not reference `UnityEngine`, so they are unit-tested
directly. The whole game runs from the Bootstrap scene; every screen is built in code.

---

## Open questions for the owner

- Approve or change the twelve signature thresholds.
- Should a player who meets no signature at the Sanctum Shrine receive the closest form
  instead of finishing unevolved?
- Currency and XP have no designed source; both are left out of the slice.
