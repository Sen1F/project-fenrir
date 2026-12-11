# Project Fenrir — Combat Model v0.1 (draft)

Status: **draft for the owner's approval.** Every number here is a starting value to be tuned
from simulated and real play. `SLICE_DESIGN.md`, "Duel rules", is the short version; this
document is the full model and wins where the two differ. Where it changes `COMBAT_SYSTEM.md`,
that is stated.

---

## 1. The loop

Defend, then punish.

1. The enemy **guards**. Attacks into a guard are deflected.
2. The enemy attacks in a **chain** of one to three telegraphed strikes.
3. The player answers each strike: **dodge**, **block** or **parry**.
4. Answering well makes the enemy **open**. The player attacks into the opening with jabs,
   slashes and patterns.
5. The opening closes, the enemy guards again.

Two things break the rhythm on the player's side: a **heavy attack** breaks a guard by force,
and **spells** work whether or not the enemy is guarding.

---

## 2. Inputs

| Touch | Key (Editor) | Action |
| --- | --- | --- |
| Tap | J | Jab |
| Swipe left / right / up / down | Arrow keys | Slash in that direction; also the parry |
| Press and hold, release | K (hold) | Heavy attack |
| Dodge buttons, bottom left and right | A / D | Dodge |
| Guard button, bottom centre (hold) | S (hold) | Block |
| Spell buttons, right edge | 1 / 2 / 3 | Cast that spell |
| Ultimate button (appears after evolving) | 4 | Ultimate |

Buttons for dodge and block, not swipes, so a swipe always means an attack or a parry and is
never misread.

---

## 3. Defending

| Answer | Rule | Result |
| --- | --- | --- |
| Dodge | Safe for its first 0.2 s (Air 0.25 s). A dodge away from the strike's side is safe for the whole 0.4 s. An overhead strike is only avoided inside the 0.2 s | No damage |
| Block | Held when the strike lands | 60% less damage (Earth 70%, projectiles 80%) |
| Perfect block | Block raised no more than 0.2 s before impact | No damage; enemy stunned 1.5 s |
| Parry | A slash toward the strike (left against left, right against right, up against overhead) no more than 0.3 s before impact | No damage; enemy stunned 1.5 s and takes a counter hit |
| Nothing, or a mistimed answer | | Full damage; a charge is interrupted; the current pattern is lost |

Unblockable strikes cannot be blocked or parried. From difficulty 6 upward some strikes are
**delayed**: the wind-up holds an extra beat to bait an early parry.

Risk and reward rise together: dodge is safest and earns least, parry is riskiest and earns most.

---

## 4. Attacking

An enemy is **open** while stunned, staggered, or recovering after its chain.

| After the chain | Opening |
| --- | --- |
| The player took no clean hit during it | 1.4 s |
| The player took a clean hit | 0.4 s |
| Stunned (parry, perfect block, some spells) | 1.5 s |
| Staggered (heavy attack) | 0.8 s |

| Attack | Damage | Recovery | Energy | Notes |
| --- | --- | --- | --- | --- |
| Jab | 0.55 × slash | 0.20 s | +5 | |
| Slash | 1.0 × slash | 0.30 s | +8 | Direction matters for patterns and parries |
| Heavy | 2.3 × slash | 0.60 s | +15 | 0.5 s charge; breaks a guard and staggers; cannot defend while charging |
| Counter hit (from a parry) | 2.3 × slash | none | +25 | Automatic |

Into a **guarding** enemy, a jab or slash is deflected: 10% damage, no energy, 0.45 s recovery.
After a stagger the enemy cannot be staggered again for 2.5 s.

### Patterns

The order of taps and swipes inside one opening changes what they do. The game never lists
them. A clean hit taken, or the opening closing, clears the sequence.

| Pattern | Name | Effect |
| --- | --- | --- |
| A slash, its opposite, the first again | Rend | The third slash does double damage |
| Up, then down | Cleave | Holds the enemy open 0.5 s longer (once per opening) |
| Tap, tap, then any slash | Feint | That slash gives triple energy |
| The same slash twice running | Read | The repeat does half damage |

---

## 5. Spells

Energy is the spell resource: 0 to 100, starts each fight at 0, built by acting (values in
`COMBAT_SYSTEM.md`, "Energy System"). Spells are the one tool that ignores the guard, so they
are how a player under pressure changes the pace.

Each element has three spells, unlocked by level, and one ultimate, unlocked by evolving. The
first spell of each element is the base ability already named in `COMBAT_SYSTEM.md`, adapted
to a face-off duel. Casting takes 0.3 s and cannot be done while reeling from a hit.

| Element | Level 1 | Level 3 | Level 5 |
| --- | --- | --- | --- |
| Fire | **Fire Surge** (50): 2.5 × slash through the guard; interrupts a wind-up (not a boss's) | **Kindle** (30): the next three slashes burn for +50% | **Backdraft** (40): the next strike that lands on you is thrown back at the enemy |
| Water | **Water Jet** (50): 1.5 × slash; the enemy's wind-ups take 50% longer for 4 s | **Mend** (40): restores 20% health over 3 s | **Undertow** (60): pulls the enemy off balance, open for 1.2 s |
| Earth | **Stone Slam** (60): 1.5 × slash and stuns 1.5 s | **Stoneskin** (40): the next two hits taken are cut by 70% | **Faultline** (50): the next opening lasts 50% longer |
| Air | **Wind Dash** (40): 1.5 × slash and passes through the strike in flight | **Tailwind** (30): recoveries 40% shorter for 5 s | **Stillness** (50): cancels the enemy's chain and returns it to guard |

**Ultimate** (100 energy, after evolving): 5 × slash through the guard and a 1.5 s stun. One per
element in the slice; an ultimate per form is not yet designed (open question 3).

Spells are data (`Spells.json`): each is a cost plus a few effects from a fixed set (damage,
stun, slow, heal, shield, reflect, haste, interrupt, evade, extend opening).

---

## 6. Level and build

A run starts at level 1. XP uses the weights already locked in `COMBAT_SYSTEM.md`.

| Source | XP |
| --- | --- |
| Enemy killed | 1 |
| Boss killed | 5 |
| Secret found (the hidden path) | 2 |
| Rare creature met (the stag, spared or hunted) | 1.5 |
| Lore read | 0.5 |

XP to the next level is `1 + 0.5 × (level − 1)`: levels 2 to 6 arrive at 1, 2.5, 4.5, 7 and 10
XP in total. A player who takes every fight reaches the Emberlord at level 6; one who avoids
every optional fight arrives at level 5. Level resets with the run.

| Per level above 1 | Gain |
| --- | --- |
| Slash damage (base 15) | +6% |
| Maximum health (base 100) | +5 |
| Unlocks | Spell 2 at level 3, spell 3 at level 5 |

Growth is deliberately small. Level opens options; it does not win fights (GDD, "Skill > Level").

A **build** is level + element + form. Element gives the passives in `COMBAT_SYSTEM.md`. What a
form adds in combat is open question 2.

---

## 7. Difficulty scale

Every enemy has a level. How hard it is for *this* player is a rating from 1 to 10:

```text
rating = 4 + (enemy level − player level) + rank modifier + matchup      (kept between 1 and 10)
```

| Rank | Modifier | Used for |
| --- | --- | --- |
| Minion | −1 | Each member of a pack |
| Standard | 0 | A lone creature |
| Boss | +3 | The Emberlord |

So an enemy of the player's own level is a **4** for an unspecialised character. A specialised
build moves that same enemy anywhere from a **2** to an **8** (see Matchup). The rating then sets
the enemy's numbers:

| Rating | Openings to kill | Clean hits that kill the player | Wind-up length | Longest chain | In words |
| --- | --- | --- | --- | --- | --- |
| 1 | 1.5 | 11 | 118% | 1 | Trivial |
| 2 | 2 | 10 | 112% | 1 | |
| 3 | 2.5 | 9 | 106% | 1 | Easy |
| 4 | 3 | 8 | 100% | 2 | **Even: careful play wins comfortably; careless play costs a third of your health** |
| 5 | 3.5 | 7 | 94% | 2 | |
| 6 | 4 | 6 | 88% | 2 | Hard; delayed strikes begin |
| 7 | 4.5 | 5 | 82% | 3 | A real threat |
| 8 | 5 | 4 | 76% | 3 | |
| 9 | 5.5 | 3 | 70% | 3 | |
| 10 | 6 | 2 | 64% | 3 | Near-certain death without mastery |

- **Enemy health** = openings to kill × the damage a reference build of the player's level deals
  in one standard opening (four slashes) × the creature's health factor. A boss's health is
  multiplied by 2.5 on top, spread over its phases.
- **Enemy strike damage** = the player's maximum health ÷ clean hits that kill × the strike's own
  multiplier × the creature's damage factor.
- **Wind-up length** scales every telegraph; the gap between chains scales with it.

"Reference build" means level only. Enemies keep pace with level, so grinding never trivialises
a fight; what the build is good and bad at enters through the matchup, and what the player does
with it is skill.

### Matchup

A specialised build is strong against some enemies and exposed to others. Matchup is the sum of
two terms, kept between −2 and +4, so a same-level enemy runs from a 2 to an 8.

| Term | Value |
| --- | --- |
| Element: the enemy's element is the opposite of yours | −1 |
| Element: the enemy shares your element | +1 |
| Form: the enemy has a tag your form is strong against | −2 |
| Form: the enemy has a tag your form is weak against | +2 (both of its tags: +3) |

An unevolved character has no form term. Evolving is therefore a commitment: it makes some
fights much easier and others much harder, and the player is never told which.

| Enemy tag | Creatures |
| --- | --- |
| Swift | Ash Wolf, Flame Sprite, Inferno Wisp |
| Ranged | Flame Sprite, Inferno Wisp |
| Brute | Ember Stag, Ash Revenant, Emberlord |
| Armoured | Ash Revenant, Emberlord |

| Form family (by the traits that lead to it) | Forms | Strong against | Weak against |
| --- | --- | --- | --- |
| Force: Aggression, Recklessness, Dominance | Inferno, Tidal Wrath, Seismic, Tempest | Brute | Swift |
| Insight: Patience, Wisdom | Plasma, Abyssal Current, Whisper | Swift | Armoured |
| Endurance: Sacrifice, Loyalty, Mercy | Phoenix Flame, Mirror Surface, Bedrock | Armoured | Ranged |
| Wandering: Exploration, Curiosity | Verdant Growth, Galeform | Ranged | Brute |

Every enemy in the Ember Forest is Fire, so there a Water character has the element on their
side and a Fire character has it against them.

The rating is how hard the fight is on paper. Skill decides it: nothing in an 8 is unavoidable,
and a careless player can still lose a 2.

Each creature keeps its own character through three factors that roughly cancel out, so the
rating stays honest:

| Creature | Level | Health | Damage | Tempo | Character |
| --- | --- | --- | --- | --- | --- |
| Ash Wolf | 1 (pack at the Ember Fields: 4) | 1.0 | 1.0 | 1.0 | The baseline; single lunges |
| Flame Sprite | 2 | 0.7 | 0.9 | 1.2 | Fragile, quick, throws projectiles |
| Ember Stag | 3 | 1.3 | 1.2 | 0.85 | Slow, heavy charges |
| Inferno Wisp | 4 | 0.8 | 1.1 | 1.25 | Fast spiralling bursts; night only |
| Ash Revenant | 4 | 1.4 | 1.3 | 0.75 | Slow three-strike chains that punish a missed answer |
| Emberlord | 6, Boss | 1.0 | 1.0 | 1.0 | Three phases; Ash Armour; Meteor Plunge |

Before matchup, a player who fights everything meets the Emberlord at rating 7; one who avoided
fights meets it at 8. That is the cost of a quiet path, and it is never stated.

### How the 4 is tested

The simulator plays each rating with a reference player who misses one reaction in five:

| Rating | Target win rate | Health lost in a win |
| --- | --- | --- |
| 2 | 98% or more | under 15% |
| 4 | 90% or more | 20% to 40% |
| 7 | 50% to 65% | |
| 8 | 30% to 45% | |
| 10 | under 10% | |

If the numbers in the table above do not produce these results, the table changes, not the
targets.

---

## 8. Combat and the hidden traits

Unchanged: which signals exist and what they weigh is in `HIDDEN_TRAIT_SYSTEM.md`. A parry sends
the counter signal; a spell sends the full-energy or low-energy ability signal; jabs and slashes
both count as light attacks. Whether signals are judged per action or once per fight is decision
3 in `DECISIONS.md`.

---

## 9. Open questions for the owner

1. **Approve the model**, or say what to change: the scale, the spell list, the patterns.
2. **What a form changes in combat.** Recommended: each form gives one passive that fits its
   trait family (for example Inferno: the third slash of any opening burns) and reshapes one
   spell. Twelve small designs to write.
3. **Ultimates.** One per element now; one per form later?
4. **Matchup table.** The four enemy tags and which form family is strong or weak against
   each are first drafts (section 7, Matchup).
5. **Ash Armour** under this model. Recommended: it breaks after three attacks landed in
   openings with no clean hit taken in between; deflected hits do not count.
6. **Drawing a shape to cast** instead of spell buttons. Recommended: buttons first; they are
   readable and fast to build.
