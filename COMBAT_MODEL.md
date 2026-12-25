# Project Fenrir — Combat Model v0.1 (draft)

Status: **draft for the owner's approval.** Every number here is a starting value to be tuned
from simulated and real play. `SLICE_DESIGN.md`, "Duel rules", is the short version; this
document is the full model and wins where the two differ. Where it changes `COMBAT_SYSTEM.md`,
this document wins.

The rules are built in `Scripts/Duel` and `Scripts/Run`, and the numbers here are those in
`GameConfig.cs`, `EnemyDefinitions.json` and `Spells.json`. The duel screen has not been rebuilt
for them, and nothing has been run in the Unity Editor.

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
| Dodge | Safe for its first 0.2 s (Air 0.25 s). A dodge away from the strike's side is safe for the whole 0.4 s. An overhead strike is only avoided inside the first window. Ready again 0.6 s after it ends | No damage |
| Block | Held when the strike lands | 70% less damage (Earth and projectiles 80%) |
| Perfect block | Block raised no more than 0.2 s before impact | No damage; enemy stunned 1.5 s |
| Parry | A slash toward the strike (left against left, right against right, up against overhead) no more than 0.3 s before impact | No damage; enemy stunned 2 s and takes a light counter hit |
| Nothing, or a mistimed answer | | Full damage; a charge is interrupted; the current pattern is lost |

Unblockable strikes cannot be blocked or parried, and never deliver the killing blow: they
leave at least 1 health. From difficulty 6 upward some strikes are **delayed**: the wind-up
holds an extra 0.35 s to bait an early parry (each strike has a 30% chance).

Risk and reward rise together: dodge is safest and earns least, parry is riskiest and earns most.

---

## 4. Attacking

An enemy is **open** while stunned, staggered, or recovering after its chain.

| After the chain | Opening |
| --- | --- |
| The player took no clean hit during it | 1.4 s |
| The player took a clean hit | 0.4 s |
| Stunned (perfect block, some spells) | 1.5 s |
| Stunned by a parry | 2 s |
| Staggered (heavy attack) | 0.8 s |

| Attack | Damage | Recovery | Energy | Notes |
| --- | --- | --- | --- | --- |
| Jab | 0.55 × slash | 0.20 s | +5 | |
| Slash | 1.0 × slash | 0.30 s | +8 | Direction matters for patterns and parries |
| Heavy | 2.3 × slash | 0.60 s | +15 | 0.5 s charge; breaks a guard and staggers; cannot block or parry while charging, and a dodge drops the charge |
| Counter hit (from a parry) | 0.2 × slash | none | +25 | Automatic. Small on purpose: a parry is paid in opening time, so it is worth nothing to a player who does not attack |

Into a **guarding** enemy, a jab or slash is deflected: 10% damage, no energy, 0.45 s recovery.
After a stagger the enemy cannot be staggered again for 2.5 s, and a heavy into its guard in
that time is deflected too.

### Patterns

The order of taps and swipes inside one opening changes what they do. The game never lists
them. A clean hit taken, a heavy attack landing, or the opening closing, clears the sequence.

| Pattern | Name | Effect |
| --- | --- | --- |
| A slash, its opposite, the first again | Rend | The third slash does double damage |
| Up, then down | Cleave | Holds the enemy open 0.5 s longer (once per opening) |
| Tap, tap, then any slash | Feint | That slash gives triple energy |
| The same slash twice running | Read | The repeat does half damage |

### Ash Armour

The Emberlord starts the fight in Ash Armour, which cuts the damage it takes by 40%. It breaks
after three attacks landed in openings with no clean hit taken in between; deflected hits do not
count. It also falls away when the second phase begins.

---

## 5. Spells

Energy is the spell resource: 0 to 100, starts each fight at 0, built by acting. Attacks give
the amounts in section 4; a dodge gives 5 (Water 10), a block 10, a perfect block 20 and a clean
hit taken 3. Spells are the one tool that ignores the guard, so they are how a player under
pressure changes the pace.

Each element has three spells, unlocked by level, and one ultimate, unlocked by evolving. The
first spell of each element is the base ability already named in `COMBAT_SYSTEM.md`, adapted
to a face-off duel. Casting takes 0.3 s and cannot be done while blocking, charging, recovering
or reeling from a hit.

| Element | Level 1 | Level 3 | Level 5 |
| --- | --- | --- | --- |
| Fire | **Fire Surge** (50): 2.5 × slash through the guard; interrupts a wind-up (not a boss's) | **Kindle** (30): the next three slashes that land deal 50% more | **Backdraft** (40): the next strike that would land on you is thrown back for 2.3 × slash |
| Water | **Water Jet** (50): 1.5 × slash; the enemy's wind-ups take 50% longer for 4 s | **Mend** (40): restores 20% health over 3 s | **Undertow** (60): pulls the enemy off balance, stunned for 1.2 s |
| Earth | **Stone Slam** (60): 1.5 × slash and stuns 1.5 s | **Stoneskin** (40): the next two hits taken are cut by 70% | **Faultline** (50): the next opening lasts 50% longer |
| Air | **Wind Dash** (40): 1.5 × slash; strikes landing within 0.5 s pass through | **Tailwind** (30): recoveries 40% shorter for 5 s | **Stillness** (50): interrupts a wind-up, a boss's included, and returns the enemy to guard |

**Ultimate** (100 energy, after evolving): 5 × slash through the guard and a 1.5 s stun. One per
element in the slice; an ultimate per form is not yet designed (open question 3).

Spell damage, a Backdraft's included, is 25% lower against an enemy of your own element and 25%
higher against its opposite. Weapon attacks are not affected.

A stun from a spell or ultimate does not stop a boss's wind-up: the damage lands and the stun is
lost. Only Stillness interrupts a boss. An unblockable strike cannot be thrown back.

Spells are data (`Spells.json`): each is a cost plus a few effects from a fixed set (damage,
stun, slow, heal, shield, reflect, haste, interrupt, evade, extend opening, empower).

---

## 6. Level and build

A run starts at level 1. Every stage of the path gives 1 XP however it is resolved.

XP to the next level is `1 + 0.5 × (level − 1)`: levels 2 to 6 arrive at 1, 2.5, 4.5, 7 and 10
XP in total. Every path therefore reaches the Emberlord at level 6.
Level resets with the run.

| Per level above 1 | Gain |
| --- | --- |
| Slash damage (base 15) | +6% |
| Maximum health (base 100) | +5 |
| Unlocks | Spell 2 at level 3, spell 3 at level 5 |

Growth is deliberately small. Level opens options; it does not win fights (GDD, "Skill > Level").

A **build** is level + element + form. Element gives its passive: Fire, jabs and slashes deal
10% more and clean hits taken hurt 10% more; Water, 10 energy per dodge; Earth, blocks stop 80%;
Air, the dodge's first window lasts 0.25 s. A form changes the matchup (section 7), unlocks
the ultimate, and adds a passive and one changed spell (section 9).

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

So an enemy of the player's own level is a **4** when the matchup is neutral. A specialised
build moves that same enemy anywhere from a **2** to an **8** (see Matchup). The rating then sets
the enemy's numbers:

| Rating | Openings to kill | Clean hits that kill the player | Wind-up length | Longest chain | In words |
| --- | --- | --- | --- | --- | --- |
| 1 | 2.5 | 8.25 | 118% | 1 | Trivial |
| 2 | 3 | 7.5 | 112% | 1 | |
| 3 | 3.5 | 6.75 | 106% | 1 | Easy |
| 4 | 4 | 6 | 100% | 2 | **Even: careful play wins, at a cost in health** |
| 5 | 4.5 | 5.25 | 94% | 2 | |
| 6 | 5 | 4.5 | 88% | 2 | Hard; delayed strikes begin |
| 7 | 5.5 | 3.75 | 82% | 3 | A real threat |
| 8 | 6 | 3 | 76% | 3 | |
| 9 | 7 | 2.25 | 70% | 3 | |
| 10 | 9 | 1.5 | 64% | 3 | Near-certain death without mastery |

- **Enemy health** = openings to kill × the damage a reference build of the player's level deals
  in one standard opening (four slashes) × the creature's health factor. A boss's health is
  multiplied by 1.5 on top, spread over its phases.
- **Enemy strike damage** = the player's maximum health ÷ clean hits that kill × the strike's own
  multiplier × the creature's damage factor.
- **Wind-up length** scales every telegraph and is divided by the creature's tempo factor; the
  gap between chains (1.6 s at 100%) scales with it.
- **Longest chain** caps a creature's chain, and a high rating can lengthen a short one by
  repeating it.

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
| Form: the enemy has any tag your form is weak against | +3; +1 if it is a boss |

An unevolved character has no form term. Evolving is therefore a commitment: it makes some
fights much easier and others much harder, and the player is never told which.

Against a boss the weakness shrinks to +1 and the strength stays −2 (`DECISIONS.md`, item 12,
provisional): nobody can avoid the boss, so a form that is weak against it should meet a hard
fight and not a near-certain loss.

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

### Creatures

Each creature keeps its own character through three factors, set so that a lone creature still
plays like its rating:

| Creature | Level | Health | Damage | Tempo | Character |
| --- | --- | --- | --- | --- | --- |
| Ash Wolf | 1, in packs too | 1.0 | 1.0 | 1.0 | The baseline; single lunges |
| Flame Sprite | 2 | 1.0 | 1.5 | 1.2 | Quick, throws volleys of projectiles |
| Ember Stag | 3 | 1.0 | 0.6 | 0.85 | Slow, single charges |
| Inferno Wisp | 4 | 0.8 | 0.8 | 1.25 | Fast spiralling bursts; night only |
| Ash Revenant | 4 | 1.0 | 0.8 | 0.75 | Slow left and right chains; waits 40% less below 30% health |
| Emberlord | 6, Boss | 1.0 | 0.4 | 1.0 | Three phases; Ash Armour; Meteor Plunge |

The Emberlord's phases begin at 100%, 60% and 30% health. Each new phase adds 20% damage and
15% attack speed. Meteor Plunge, in the third phase, is unblockable.

Before matchup, a level 6 player meets the Emberlord at rating 7, a level 5 player at 8 and a
level 4 player at 9. That is the cost of a quiet path, and it is never stated. With the matchup, a
level 6 player meets it at 5 to 8 depending on element and form; only Plasma, with both against
it, meets a 9.

### How the 4 is tested

The simulator (`tools/offline-sim.sh calibrate`) plays each rating with a test player who dodges,
slashes into openings, casts no spells and **misses one reaction in five**. It starts each fight
at full health, unevolved, against one Ash Wolf.

| Rating | Target win rate | Measured win rate | Target health lost in a win | Measured health lost |
| --- | --- | --- | --- | --- |
| 2 | 98% or more | 100% | under 15% | 9% |
| 4 | 90% or more | 98% to 99% | 20% to 40% | 21% to 23% |
| 7 | 50% to 65% | 61% to 64% | | |
| 8 | 30% to 45% | 35% to 39% | | |
| 10 | under 10% | 5% to 9% | | |

A range is the spread across the four elements. No single input may be enough on its own; at
rating 4:

| Strategy | Measured win rate |
| --- | --- |
| Tapping only | 0% |
| Heavy attacks only | 4% |
| Blocking and casting only | 0% |
| Parrying only | 1% (47% for a player who misses only one in ten, after three minutes on average) |

`tools/offline-sim.sh forms` plays whole runs in twelve styles per element. A style that dies 41
times in one fight gives up. Measured with 60 runs per cell; "before" is the rules with a 2.3 ×
slash counter hit, 60% blocks and the Ember Fields pack at level 4.

| Style, at 20% missed reactions | Deaths a run, before | now | Runs given up, before | now |
| --- | --- | --- | --- | --- |
| Reckless (breaks guards, blocks half the time): Fire | 46 | 8 | 100% | 0% |
| the same: Earth, Air | 32, 43 | 1, 4 | 57%, 98% | 0% |
| Blocks and takes every pack: Fire, Air | 22, 20 | 7, 6 | 0% | 0% |
| Blocks, casts nothing: Air | 23 | 9 | 37% | 3% |

Every other style gives up in no run. At 35% missed the last row still gives up at the Emberlord in
42% of runs (85% before): such a player is mostly Galeform, whose block is the weaker one, against
a boss that form is weak to.

The simulated player reacts on the exact frame, so people will land below these numbers. If the
numbers in the rating table do not produce the targets, the table changes, not the targets.

---

## 8. Combat and the hidden traits

Which signals exist and what they weigh is in `HIDDEN_TRAIT_SYSTEM.md`. A parry sends the
counter signal. A spell sends the full-energy signal when cast from a full bar, or the
low-energy signal when cast with 30% or less in hand. Dodging and the attack mix are judged once,
when the fight is won. Jabs and slashes that land both count as light attacks; deflected attacks
count for nothing.

---

## 9. Forms in combat

Status: **built, with provisional numbers** (`DECISIONS.md`, item 10). The rules are tested offline
and measured with bots; nobody has played them.

Each form keeps its element's passive and adds one of its own, always on once evolved and never
named in the game. It also reshapes one of its element's three spells; the other two stay as they
are. The three forms of an element each reshape a different spell. A form changes the matchup
(section 7) as before; nothing here changes the rating.

How it is built. A passive is a row in `FormTraits.cs`, a table of numbers keyed by
`DuelSetup.PlayerForm` that `DuelEngine` reads where the rule applies; the numbers are in
`GameConfig.cs`. A changed spell is an entry in `Spells.json` with a `Form`; it replaces the
element's spell with the same unlock level. `HealthCost` is the share of maximum health a spell
takes on top of its energy. A stun that lands on an enemy already open never shortens its opening,
so Water Jet's short one is safe to cast at any time.

| Form | Element, family | Passive | Changed spell | Better at, worse at | Built from |
| --- | --- | --- | --- | --- | --- |
| Inferno | Fire, Force | Every slash after the second in one opening deals 30% more. | **Fire Surge** no longer stops a wind-up; it burns for 3.5 × slash instead of 2.5. | Relentless pressure: punishes long openings against slow enemies; worse at breaking a chain under pressure. | A damage factor in the slash rule, counted from the opening's sequence (`DuelEnemy.Sequence`, already kept for patterns). Fire Surge: `Damage` 3.5, no `Interrupt`. |
| Phoenix Flame | Fire, Endurance | Below a quarter of maximum health, each attack that lands in an opening heals 3% of maximum health (6% for a heavy). | **Kindle** costs 10 energy and 15% of maximum health instead of 30 energy (it never takes you below 1), and empowers four slashes instead of three. | Fighting on at low health instead of turtling; above a quarter health, no better. | `Heal` (at once) on `PlayerJabHit`, `PlayerSlashHit`, `PlayerHeavyHit` and `CounterHit` while health is under `SacrificeHpThreshold` (0.25). Kindle: `Empower` 0.5 × 4, `HealthCost` 0.15. |
| Plasma | Fire, Insight | Each Rend, Cleave or Feint gives 10 energy when it fires. | **Backdraft** splits: it throws back the next two strikes for 1.4 × slash each instead of one for 2.3. | Trying sequences and casting often; plain slashing gains nothing. | 10 energy on `PatternTriggered` (not Read). Backdraft: `Reflect` 1.4, 2 hits. |
| Abyssal Current | Water, Insight | While you have not struck the enemy's guard since its last opening, its wind-ups take 15% longer; one deflected attack ends this until the next opening. | **Undertow** holds the enemy for 2 s instead of 1.2 s. | Waiting for openings against quick enemies; nothing for a player who probes the guard. | A second `Slow` factor (0.15) on the front enemy, kept while no `AttackDeflected` has fired since the last `OpeningStarted`; it multiplies with Water Jet's. Undertow: `Stun` 2.0. |
| Tidal Wrath | Water, Force | Slashes deal more the fuller the energy bar: up to 25% more at a full bar, nothing at an empty one. | **Water Jet** crashes instead of slowing: 1.5 × slash and the enemy is knocked open for 0.6 s. | Weapon play from a saved bar; every spell cast costs damage until the bar refills. | A damage factor from `Energy` in the slash rule. Water Jet: `Damage` 1.5, `Stun` 0.6, no `Slow`. |
| Mirror Surface | Water, Endurance | A perfect block throws the strike back at the enemy for 0.25 × slash. | **Mend** also throws back the next strike that would land, for 1 × slash; it costs 50 instead of 40. | Timed blocking; nothing for dodging. | The `Reflect` damage rule (amount × slash × element) on `StrikePerfectBlocked`. Mend: `Heal` 0.2 over 3 s, `Reflect` 1.0, 1 hit. |
| Bedrock | Earth, Endurance | Blocking a strike makes the enemy's next opening last 15% longer; a dodge gives no energy. | **Stoneskin** holds for three hits instead of two; it costs 50 instead of 40. | Holding ground with the guard against armoured enemies; dodging builds nothing. | `ExtendOpening` 0.15 on `StrikeBlocked` or `StrikePerfectBlocked`, keeping the larger of it and Faultline's; dodge energy 0. Stoneskin: `Shield` 0.7, 3 hits. |
| Verdant Growth | Earth, Wandering | Every strike answered without losing health (a dodge, a perfect block or a parry) restores 1% of maximum health. | **Faultline** puts down roots: the next opening lasts 50% longer and the enemy's wind-ups take 30% longer for 5 s; it costs 60 instead of 50. | Long exchanges with many strikes, such as volleys; no gain in damage, and little against a brute's single charges. | `Heal` 0.01 (at once) on `StrikeDodged`, `StrikePerfectBlocked` and `StrikeParried`. Faultline: `ExtendOpening` 0.5, `Slow` 0.3 for 5 s. |
| Seismic | Earth, Force | A heavy that breaks the guard leaves an aftershock: the next slash that lands deals double. | **Stone Slam** stuns for 1 s instead of 1.5 s, and the next slash that lands deals double. | Breaking guards, then cutting; nothing for heavy attacks alone. | `Empower` 1.0, 1 hit, on `EnemyStaggered`. Stone Slam: `Stun` 1.0, `Damage` 1.5, `Empower` 1.0, 1 hit. |
| Galeform | Air, Wandering | Dodges come back twice as fast (0.3 s instead of 0.6 s), but blocks stop only 60% instead of 70% (projectiles still 80%). | **Wind Dash** lets strikes pass through for 1 s instead of 0.5 s, and hits for 1 × slash instead of 1.5. | Fast chains and volleys; blocking is weaker. | `DodgeCooldownSeconds` 0.3 and block reduction 0.6 for this form. Wind Dash: `Evade` 1.0, `Damage` 1.0. |
| Tempest | Air, Force | A parry holds the enemy open 30% longer (2.6 s instead of 2 s), but the dodge loses Air's longer safe window (0.2 s, as for other elements). | **Tailwind** also empowers the next two slashes by 50%; it costs 40 instead of 30. | Meeting strikes head-on; dodging is less forgiving. | Parry stun 2.6 s instead of 2 s for this form; `DodgeInvincibilitySeconds` instead of Air's. Tailwind: `Haste` 0.4 for 5 s, `Empower` 0.5, 2 hits. |
| Whisper | Air, Insight | Until an enemy lands a clean hit on you, your slashes deal 20% more; the first clean hit ends this for the rest of the fight. | **Stillness** lingers: the enemy's wind-ups also take 30% longer for 4 s. | Flawless, patient play; nothing once hit. | A damage factor in the slash rule while no `StrikeHitPlayer` has fired this fight. Stillness: `Interrupt` (boss too), `Slow` 0.3 for 4 s. |

Every passive asks for a correct read first: a long opening, a timed answer, a pattern or a guard
break. None rewards a jab, a heavy alone, or blocking and casting.

### What the simulator checks

`tools/offline-sim.sh formfights` fights one Ash Wolf at a set rating as every form and compares it with
an unevolved character of the same element played by the same bot. Measured with 1,000 fights per
cell, so a difference of 2 points is noise.

| Check | Limit | Measured |
| --- | --- | --- |
| The reference bot gains from evolving, rating 7 | at most 5 points | −8 to +3 |
| A bot that fights the form's way gains, rating 7 | at most 15 points | −5 to +10 |
| Tapping, heavies, blocking and casting, perfect blocks or dodges only, rating 4, 3 minutes | wins at most 5% | 0% to 3%, every form |
| Parries only, rating 4, fought to the end | wins at most 10% | 2%; Phoenix Flame 5%, Verdant Growth 9% |
| Parries only: gain from evolving, rating 7 | at most 15 points | 0; no form wins any |
| The form's own bot against the reference bot with that form | no worse | holds; Phoenix Flame only level |
| Playing against the form (Galeform blocking, Tempest or Bedrock dodging) | no gain | −9 to 0 |
| Phoenix Flame, health per fight at rating 7 | Kindle costs more than the passive heals | up to 11% paid, 5% healed |

Numbers that broke a check or stopped a style of play, and were changed:

| Number | Draft | Now | Why |
| --- | --- | --- | --- |
| Mirror Surface, strike thrown back by a perfect block | 0.8 × slash | 0.25 | Perfect blocks alone won 76% at rating 4; 0.3 still won 6% |
| Bedrock, opening after a block | +30% | +15% | With Stoneskin, blocking gained 25 points at rating 7 |
| Counter hit, everyone | 2.3 × slash | 0.2 | Parries alone won 98% at rating 4; 0.3 still won 4% to 6%, and 20% as Phoenix Flame or Verdant Growth |
| Opening after a parry | 1.5 s | 2 s | Pays for the counter hit: a parrying player who also slashes wins as often as before |
| Tempest | counter hit 3.45 × slash | parry stun 2.6 s | The counter hit no longer carries the reward |
| Phoenix Flame, heal from a counter hit | 6% | 3%, as a slash | At 6% a player who only parries could heal through the misses |
| Block | 60%, Earth 70% | 70%, Earth 80% | Fire and Air players who mainly block died about 20 times a run |
| Galeform, block | 40% | 60% | Blocking as Galeform could not get past the Emberlord |
| Ember Fields pack | level 4 | level 1 | Three wolves stopped the reckless style in most runs |

Known limits:

- Tempest's longer parry stun saves health at rating 4 but wins no more fights at rating 7, where
  the bot needs three openings with it or without it.
- Kindle as Phoenix Flame costs 15% of maximum health. The bots cast it only with health to spare; a
  blocking one that casts it whenever it can gives up at the Ember Fields pack in every run.
- The bots react on the exact frame, so longer wind-ups (Abyssal Current, Faultline, Stillness) are
  worth nothing to them. People should gain more than the table shows.
- Galeform measures 4 to 8 points below unevolved. A bot whose dodge is still cooling down raises
  its guard at the last moment and gets a perfect block, which pays better than the extra dodge.

---

## 10. Feedback sheet

Status: **built for V1, provisionally** (`DECISIONS.md`, item 11). Compiled and tested offline;
nobody has heard or felt it yet, so loudness, tone and strength are first drafts.

- Heard: `tools/audio/build.py` generates every sound and checks it; `SoundPlayer` plays them.
- Felt: `HapticsPlugin.swift`, iOS only.
- `DuelFeedback` turns duel events into both columns and holds the rules below
  (`DuelFeedbackTests`). `FeedbackSettings.SoundOn` and `HapticsOn` switch them off.
- **(new)** now marks only what is still to build: the level-up flare in Seen.

Rules: every cue reads with sound off and without colour; sounds tied to a side are panned to
that side. Haptics stay sparse: only the parry uses a double tap, and only a clean hit taken and
the player's death use heavy, so the two cannot be confused with eyes closed. When several
haptics fall in one instant only the most important is felt: a parry also begins an opening, and
the player feels the parry.

| Event | Seen | Heard | Felt |
| --- | --- | --- | --- |
| Enemy guarding | Idle frame, breathing; dim glow; no opening bar. | A low, steady ember crackle from the creature. | None |
| Opening begins | Recover or stagger frame; the glow turns bright and pales toward bone with a wide halo and a flare; a pale bar appears under the enemy, flashing white. | A short rising tone. | Light |
| Opening about to end | The bar shrinks toward its centre and turns ember in its last 30%. | A soft falling tone as the bar turns ember; not in an opening under 0.6 s, where the rising tone has barely ended. | None |
| Wind-up from the left | Left wind-up frame; the body rears to the left, glows brighter and trembles near impact; a glow on the left edge with a growing streak, ember turning hot; a projectile adds a growing orb. | A rising whoosh, panned left, quickening near impact; a projectile hisses. | None |
| Wind-up from the right | As from the left, mirrored. | As from the left, panned right. | None |
| Overhead wind-up | Centre wind-up frame; the body rears up; a centred cue glow and an upright streak. | A rising whoosh, centred and higher pitched. | None |
| Unblockable wind-up | Plunge frame; the glow surges and turns blood red; the cue is blood red, larger and pulsing; the backdrop flashes blood; the dodge buttons' frames pulse blood. | A deep rumble swelling to impact, unlike any other wind-up. | Pattern: one long soft rumble at the start, the only haptic before an impact |
| Delayed strike | The wind-up reaches its peak and holds 0.35 s, cue at full; while held, the glow stops rising and the tremble stills. | The whoosh stalls on one held note, then breaks into the strike. | None |
| Parry | Strike frame; the enemy recoils into its stagger frame; hit-stop; the backdrop flashes the element colour; small shake; ring and white sparks on the strike's side; the counter hit follows as a vertical cut with sparks. | A bright metallic ring with a hard click, then the counter's cut. | Pattern: two sharp taps 60 ms apart |
| Perfect block | Strike frame; the guard surges white; the enemy recoils; hit-stop; white backdrop flash; small shake; white ring and sparks at the guard. | A clear ring, lower than the parry's, with no click. | Medium |
| Block | Strike frame; the guard flashes; small shake toward the strike's side; dull sparks at the guard; the health bar drops behind a lagging ghost. | A muffled thud. | Light |
| Dodge | The view leans away and the backdrop slides; if the strike comes, an ember streak cuts through the space just left. | A short rush of air; a missed strike hisses past. | None |
| Clean hit taken | Strike frame; blood backdrop flash; large shake from the strike's side; that edge of the screen reddens; a blood claw mark; the health bar drops behind a lagging ghost. | A heavy, dull impact panned to the strike's side, with a brief ringing. | Heavy, one long pulse |
| Attack deflected | The enemy braces (shrinks a little, body lightens, glow rises); dull grey sparks; a dull cut for a slash; a small shake, except during a wind-up, where it is drawn small. | A dull clank, stone rather than metal. | None |
| Jab | A short bone-coloured thrust; the enemy flinches; sparks; a brief hit-stop. | A quick, light cut. | None |
| Slash | A bone-coloured cut in the swipe's direction; the enemy flinches that way; sparks; a brief hit-stop. | A cutting swish ending in a hit, pitch varied by direction. | None |
| Heavy charge ready | A charge glow grows with the charge; once ready it turns the element colour and pulses. | A rising hum that locks into a steady note when ready. | Light, once when ready |
| Heavy lands | Two crossing bone-coloured cuts; larger sparks; heavy shake; a long hit-stop. | A deep crunching blow. | Medium |
| Rend | The third slash tears through as a white-hot crossing cut, with a heavy shake and a longer hit-stop. | A tearing cut with a bright overtone. | Medium |
| Cleave | A long vertical white cut through the enemy; the opening bar flashes white and grows; the enemy flares. | A long downward swoosh and a low held tone. | None |
| Feint | The energy bar flashes white, with sparks at the bar. | A quick shimmer. | None |
| Read | A dull grey, glancing cut with no shake. | A dull scrape. | None |
| Spell cast | A ring and embers at the player's hands; the backdrop flashes the element colour; the button flashes; a spell that hits leaves a ring on the enemy and a shake. An ultimate has a larger ring, a longer flash, a hit-stop and a big shake. | One sound per element: Fire a roar of flame, Water a rushing surge, Earth a grinding crack, Air a sharp gust; the ultimate deeper and longer. | Light; ultimate medium |
| Spell not ready | The button shakes sideways. An unaffordable button shows how much of its cost is saved; a locked one is greyed with its unlock level. | A short dull click. | None |
| Ultimate ready | The button appears after evolving; once affordable its fill pulses in the element colour, and the energy bar turns that colour (as for any spell ready). The button flares once when its cost is first met. | A low chime, once. | Light, once |
| Enemy stagger | A small shake; the enemy wobbles in its stagger frame, bright and pale. | A stumbling crack as the guard breaks. | None (the heavy's haptic covers it) |
| Enemy death | The enemy flares, swells, sinks and fades; a burst of sparks and rising embers; heavy shake. | A last crack, then the crackle dies out. | Medium |
| Player death | Everything freezes for 0.18 s, while grey is laid over the frame; then the result screen follows. | Sound cuts to a low ringing, then silence. | Heavy, then nothing |
| Level up | Not shown in the duel: it happens after the fight, and the level label shows it at the next one, where a newly unlocked spell loses its lock. **(new)** On the screen after the fight, the level label flares and the new spell button lights once. | A rising three-note chime. | Pattern: three light taps |
| Strike reflected by a spell | A ring at the guard; a streak in the element colour flies back at the enemy. | A ring played backwards, snapping forward. | Light |
| Ash Armour breaks | The armour frame flashes and goes; dull sparks; heavy shake. | A burst of cracking stone. | None |
| Boss changes phase | The boss swells and glows hotter; the backdrop flashes ember; embers rise; big shake. | A growl under a flare of flame. | None |

Outside the duel: a quiet bed for the forest and a heavier one from the boss's card to the end of
that fight; a tick for buttons and a low note for a choice on the path; a warm swell for a
waystone; a swell for the awakening; and for a shrine a strain that breaks (with one medium tap),
a cold hollow note when it stays silent, or a soft pulse when it has already answered.

---

## 11. Open questions for the owner

1. **Approve the model**, or say what to change: the scale, the spell list, the patterns.
2. **What a form changes in combat.** Built provisionally as in section 9, "Forms in combat":
   after playing, approve the table or say which rows to change.
3. **Ultimates.** One per element now; one per form later?
4. **Matchup table.** The four enemy tags and which form family is strong or weak against
   each are first drafts (section 7, Matchup).
5. **Drawing a shape to cast** instead of spell buttons. Recommended: buttons first; they are
   readable and fast to build.
