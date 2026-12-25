# Project Fenrir — World Design v0.1 (Ember Forest)

> **Status:** Draft  
> **Last Updated:** 2026-06-01  
> **Scope:** MVP region only — Ember Forest  
> **Depends on:** GDD.md §4 (World Structure), COMBAT_SYSTEM.md, HIDDEN_TRAIT_SYSTEM.md
>
> **Superseded in the slice:** the free-movement parts of this file. The slice walks a fixed path
> through the zones named here (`SLICE_DESIGN.md`, "Run structure"). Zone names, shrines and lore
> still apply. Sections marked below (size, sub-zone traversal and creature counts, village NPCs,
> day/night cycle, merchant, traversal, and discoveries not in the slice) do not.

---

## Design Goals for Ember Forest

1. Teach every core mechanic without a tutorial screen
2. Contain enough behavioral variety to push traits in all 10 directions
3. House the evolution system's first shrine trigger
4. End with a boss that validates everything the player has learned
5. Leave the player wanting to find what's past the elemental barrier

---

## Region Overview

**Biome:** Ash woodland — a forest scorched long ago, slowly regenerating. Ember-lit at dusk. Ash-grey at dawn. The air smells of old fire.

**Tone:** Dangerous but navigable. Not oppressive. The danger feels earned, not imposed.

**Size:** Designed for 8–15 hours of focused play (targeting first evolution within this window).

> **Superseded in the slice:** a run takes 20 to 30 minutes and ends with at most one evolution
> (`SLICE_DESIGN.md`).

**Elemental alignment:** Fire — creatures here are Fire-attuned or Fire-resistant. Non-fire players are at a slight disadvantage. Fire players feel native.

---

## Sub-Zones

### 1. The Threshold

*Where the player enters after the Awakening ceremony.*

A wide, open clearing. Ash Wolves roam in small packs of 2. No hazards. Long sight lines. This is where the player learns basic movement and light attack — not through a prompt, but through necessity.

**Points of interest:**

- **The Village Edge** — the origin village is visible in the distance (Loyalty signal for players who linger and look back)
- **First Waystone** — immediately accessible; teaches checkpoint system implicitly
- **Dead tree with scratch marks** — lore object: claw marks too large for any known creature (Curiosity signal if examined)

**Creatures:** Ash Wolves (2–3 packs), Flame Sprites (2 isolated)

---

### 2. The Ashwood

*Deep forest. Tighter paths, more cover, more ambush opportunity.*

The main traversal zone. Players pass through here multiple times. Sub-paths reward exploration. Ash Revenant enemies here teach the guard-break mechanic.

**Points of interest:**

- **Hidden hollow** — accessible only by leaving the main path; contains a rare lore fragment and a Curiosity/Exploration signal
- **Abandoned camp** — a dead fire with scattered items; suggests others came before; Wisdom signal if the player reads the camp carefully (lore object)
- **Flame Sprite nest** — a cluster of 5–6 sprites protecting a resource cache; rewards aggressive clearing

**Creatures:** Ash Wolves, Flame Sprites, Ash Revenants

**Trait signals concentrated here:** Curiosity (exploration), Wisdom (lore), Dominance (Revenant combat)

---

### 3. The Ember Fields

*An open, ember-lit meadow. Ember Stags graze here.*

The player's first encounter with a creature that is not purely hostile. Ember Stags are passive until provoked. Players who attack them increment Mercy↓ and Aggression↑. Players who walk among them without attacking increment Curiosity↑ and Mercy↑.

**Points of interest:**

- **The Scorched Circle** — a perfect ring of ash with no explanation; lore object; Wisdom signal; later revealed to be the site of an ancient elemental confrontation
- **Waystone 2** — located here
- **Hidden path** — a trail behind a cluster of rocks leads to the Doctrine Shrine (see §Doctrine Shrine)

**Creatures:** Ember Stags (passive), Ash Wolves (2 packs at perimeter), Inferno Wisps (3, nocturnal — appear after the player has rested at a waystone)

> **Superseded in the slice:** night is a fork choice in the run, press on through the night or wait for dawn
> (`SLICE_DESIGN.md`, "Run structure"); resting does not summon Wisps. Creature counts and
> traversal in this section do not apply to a fixed path.

**Trait signals concentrated here:** Mercy (creature interaction), Curiosity (scorched circle, hidden path), Exploration (finding the hidden path)

---

### 4. The Doctrine Shrine

*Hidden. Requires leaving the main path in the Ember Fields and navigating a narrow passage.*

A stone shrine unlike any other in the forest — older, deliberately maintained despite the surrounding decay. It is not an Evolution Shrine. It is a record shrine. A hidden archive left by the Fenrir Doctrine.

**Contents:**

- A lore fragment, partially legible:

> *"...the element does not choose the worthy. It becomes what you make it. This is what they erased. This is what we preserve. If you are reading this, you found us before we found you."*

- Beneath the text: a symbol that matches no known faction — it will appear again later in the game in contexts the player will recognise

**Mechanics:**

- No combat encounter here
- Interacting with the lore fragment increments Curiosity↑, Wisdom↑
- The shrine is a lore node only. It is never an evolution shrine; the earlier idea of a dormant evolution shrine here is dropped (see "Shrine Placement Summary" and `SLICE_DESIGN.md`)
- Players who find this before their first evolution will have a different reaction to it than those who find it after

---

### 5. The Char Ravine

*A narrow gorge carved by an ancient fire event. High walls, tight quarters, limited dodge space.*

This is the highest-difficulty zone in Ember Forest before the boss. Combat encounters here are designed to punish reckless play — there is no room to reset distance. Players who rely on dodge-heavy play must adapt. Players who rely on blocking are at home.

**Points of interest:**

- **Ravine Shrine** — an Evolution Shrine in stirring or active state depending on player progress; the most likely location for a first evolution given it is encountered after significant play time
- **The Ash Titan's Mark** — a massive handprint burned into the ravine wall; no context given; lore object for Wisdom signal; connects to post-MVP content (Tidal Marsh has a corresponding mark)
- **Hidden alcove** — reachable by a narrow ledge path; contains a rare resource and an Exploration signal

**Creatures:** Ash Revenants (3–4, including one Elite with increased HP and a second attack pattern), Inferno Wisps, Ember Stags (2 — blocked path, players must decide whether to fight or find another route)

**Trait signals concentrated here:** Sacrifice (taking hits in tight space), Patience (waiting for gaps in confined combat), Recklessness (rushing through without reading the space)

---

### 6. The Emberlord's Sanctum

*The boss arena. Reached after clearing the Char Ravine.*

A wide circular arena — open enough for movement, enclosed enough that there is no running. The floor is cracked volcanic stone. The air is hot. Flame Sprites circle the perimeter but do not engage unless summoned in Phase 2.

**Pre-boss waystone:** Directly before the arena entrance. Cannot be missed.

**Post-boss:**

- Elemental barrier at the far end of the sanctum deactivates
- A path opens toward the border of Ember Forest
- A brief environmental shift — the ash in the area begins to cool; as if the forest is exhaling
- A lore object appears beside the fallen Emberlord: a fragment that references Fenrir by implication without naming him

---

## Shrine Placement Summary

> **Superseded in the slice:** the evolution shrines are the Ashwood Shrine (after the Ashwood waystone)
> and the Ravine Shrine (before the boss). There is no shrine after the boss (`SLICE_DESIGN.md`, "Run
> structure").

| Shrine | Location | Default State |
| --- | --- | --- |
| Doctrine Shrine | Hidden path off Ember Fields | Not an evolution shrine — lore only |
| Ravine Shrine | Mid-Char Ravine | Stirring (active if threshold met) |
| Sanctum Shrine | Post-boss in the Emberlord's Sanctum | Active (post-boss; highest-signal location) |

Players who evolve at the Ravine Shrine: traits dominated by combat and creature behavior.  
Players who evolve at the Sanctum Shrine post-boss: the boss kill is the final high-signal event — this is the intended first-time experience.  
A player who finds neither shrine in time will have them available on return.

---

## Exploration Rewards Summary

> **Superseded in the slice:** the hidden hollow, Scorched Circle, hidden alcove, Ash Titan's Mark and return
> visits are not in the slice. The slice's lore objects and the hidden path are listed in
> `SLICE_DESIGN.md`, "Node types and their trait signals".

| Discovery | Location | Trait Signal |
| --- | --- | --- |
| Dead tree with scratch marks | The Threshold | Curiosity↑ |
| Hidden hollow | The Ashwood | Curiosity↑, Exploration↑ |
| Abandoned camp (read carefully) | The Ashwood | Wisdom↑ |
| Scorched Circle | Ember Fields | Wisdom↑, Curiosity↑ |
| Doctrine Shrine fragment | Hidden path, Ember Fields | Curiosity↑, Wisdom↑ |
| Ash Titan's Mark | Char Ravine | Wisdom↑ |
| Hidden alcove | Char Ravine | Exploration↑ |
| Post-boss lore object | Sanctum | Wisdom↑ |
| Watching Ember Stags (no attack) | Ember Fields | Curiosity↑, Mercy↑ |
| Revisiting The Threshold after hours of play | Any return visit | Loyalty↑ |

---

## Locked Decisions

> **Superseded in the slice:** village NPCs, the merchant and traversal below belong to the dropped open-world
> game.

### Village NPCs (Locked)

Three key characters in the origin village:

**The Elder** — Runs the Awakening ceremony. Reacts to element rarity with body language, not words. Post-evolution, their dialogue shifts — subtle acknowledgment that something has changed.

**A Friend** — Childhood connection. Gives the player their first task (a simple errand that teaches movement and world interaction). Provides a Loyalty anchor — returning to them increments Loyalty↑.

**A Rival** — Another villager who Awakens around the same time. Their element and reaction to yours creates immediate social stakes. If the player has a Rare/Supreme element and the rival has Common, the tension reverses the usual hierarchy. Returns later in the story.

### Day/Night Cycle (Locked)

> **Superseded in the slice:** there is no clock. Night is a fork choice on the run path (`SLICE_DESIGN.md`).

Real-time cycle. One full cycle = 20 real-world minutes.

| Time | Effect |
| --- | --- |
| Dawn | Ash-grey light, creatures low activity, safe exploration window |
| Day | Standard lighting, all creature types active |
| Dusk | Ember-lit, creature aggression increases, best atmosphere for combat |
| Night | Dark (torchlight radius applies), Inferno Wisps spawn, stealth viable |

Resting at a waystone advances time to next dawn.

### Merchant (Locked)

One merchant in the origin village. Sells:

- Consumables (health restores, temporary buffs)
- Basic equipment upgrades (weapon/armour tier 1)
- One "knowledge item" (a lore fragment that hints at the trait system without naming it)

Spending patterns are tracked for trait signals (offensive vs defensive vs knowledge purchases).

### Traversal (Locked)

Ground-level only for MVP. No jump mechanic. Vertical paths (ledges, elevated zones) introduced in Phase 4 or post-MVP when Galeform's traversal advantage can be properly implemented.

## Open Questions

- [ ] What is the region transition moment — cutscene, loading screen with lore line, or seamless?
- [ ] Does the rival NPC Awaken with a specific element, or is it random?
- [ ] Does the day/night cycle affect trait tracking (e.g. night exploration increments Curiosity more)?
