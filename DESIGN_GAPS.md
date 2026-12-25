# Design gaps — Project Fenrir

Review of the design documents, 2026-12-11. Combat first. Documents read: `CLAUDE.md`,
`SLICE_DESIGN.md`, `COMBAT_MODEL.md` (draft), `DECISIONS.md`, `PLAN.md`, `ROADMAP.md`, `GDD.md`,
`COMBAT_SYSTEM.md`, `HIDDEN_TRAIT_SYSTEM.md`, `EVOLUTION_SYSTEM.md`, `AWAKENING_SYSTEM.md`,
`WORLD_DESIGN.md`, `ARCHITECTURE.md`, `AGENTS.md`, and the config JSON files. Items already in
`DECISIONS.md` are referred to by number, not repeated.

## 1. Verdict

The rules of a single duel are now written well enough to build: `SLICE_DESIGN.md` ("Duel
rules", "Patterns") and the `COMBAT_MODEL.md` draft give inputs, timings, damage, openings,
spells and a 1-10 difficulty scale with a test. They are not yet enough to tune from, and they
say almost nothing about what the player sees, hears and feels. The single biggest hole is the
evolved form: it is the payoff of the whole game, yet no document says what eight of the twelve
forms do in combat, and the run places the shrines so that an evolved player fights at most one
more fight (the boss after the stage 10 shrine) and none at all after the stage 13 shrine.
Close behind: there is no design for how "guarding", "open" and the side of a strike are shown on
a phone, and no sound or haptics design at all. Defend-then-punish fails if the player cannot
read those three things.

## 2. Combat gaps, most blocking first

### C1. Readability: what the player sees, hears and feels

- **Gap.** `SLICE_DESIGN.md` "The enemy's turn" says the wind-up shows left, right or overhead,
  but not how. Nothing defines how a guarding enemy looks different from an open one, how long
  the opening is shown, or what tells the player a pattern fired. Sound: the only mention is "audio
  cue" in `COMBAT_SYSTEM.md` "Enemy Design Principles" and "Unity Audio" in `ARCHITECTURE.md`
  "Stack". Haptics: not mentioned in any document. HUD (player health, enemy health, energy) is
  defined only as the colour-only energy bar in `COMBAT_SYSTEM.md` "Energy Bar (Locked)".
- **Why it matters.** The art is one silhouette plus one attack pose per creature (`PLAN.md`
  S-22, S-23). One pose cannot show three strike sides. Telegraphs are as short as 0.40 s
  (Spiral Burst). Hidden patterns are never learned if they have no visible or audible effect.
- **Recommend.** Write a one-page "Duel feedback" section: (a) strike side shown by the glow
  moving to that side plus the pose mirrored, overhead by the pose raised; (b) guard = dim glow,
  open = bright glow plus a short rising tone; (c) every answer has its own sound and haptic
  (dodge whoosh, block thud, perfect block ring, parry sharp click plus strong tap); (d) each
  pattern has a distinct hit effect and sound, never text; (e) health shown for both sides as
  bars without numbers. Rule: every cue must be readable with sound off, and with colour removed.

### C2. Difficulty: what "4 out of 10" means and how it is tested

- **Gap.** `COMBAT_MODEL.md` "Difficulty scale" defines a rating and a test ("a reference player
  who misses one reaction in five"; rating 4 = 90% wins, 20-40% health lost). Missing: which
  answer the reference player chooses (dodge, block or parry change the result a lot); whether
  the test starts at full health (health carries between fights, `SLICE_DESIGN.md` "The player's
  turn"); how a pack's rating is combined (each member is rated alone as a minion); and any
  target for human play.
- **Contradiction inside the draft.** The rating table caps the chain at 2 strikes up to rating
  5, but the creature table gives the Ash Revenant "three-strike chains" and the Flame Sprite's
  Ranged Burst is three strikes, both met at about rating 4.
- **Recommend.** Define three scripted players (careful: always dodges; skilled: parries 80%;
  careless: misses two in five). A rating-4 fight, from full health: skilled wins 95%+, careful
  wins 90%+ losing 20-40% health, careless wins about 50%. Rate a pack as one fight, not per
  member. For human play: a new player beats a rating-4 fight on the first or second try. Decide
  whether chain length is set by rating or by creature, not both.

### C3. Dominant strategies the rules do not rule out

- **Gap.** The old rules let tapping win (`DECISIONS.md` #1). The new rules have their own
  candidates, and no document says the test must check them: (a) heavy-attack spam, since a
  heavy breaks any guard and makes an opening (`COMBAT_MODEL.md` "Attacking"); (b) holding block
  through every chain (+10 energy each) and casting spells, which "ignore the guard"; (c) always
  dodging, which is "safest" and may be fast enough at rating 4.
- **Recommend.** Add to the difficulty test: no one-input strategy beats a rating-4 fight more
  often than the careless player does. If heavy spam passes, let enemies strike into a charge
  sooner. If block-and-cast passes, give blocked strikes less energy.

### C4. Level, build and the "skill over level" pillar

- **Gap.** `COMBAT_MODEL.md` "Level and build" adds levels 1-6 that reset each run. Enemy health
  and damage are computed from the player's own level, so the +6% slash damage and +5 health per
  level are cancelled exactly: they change no fight. What level really changes is the rating
  (`4 + enemy level − player level`), where one level is one full step of ten. `GDD.md` "Pillar
  1 — Skill > Level" says levelling must not give "automatic combat superiority".
- **Side effect.** The draft says a player who avoids optional fights meets the boss at rating 8
  instead of 7. The quiet path is the one that feeds Mercy and Exploration, so players heading
  for Phoenix Flame, Verdant Growth or Whisper get a harder boss. That is a hidden penalty on a
  play style the game says it rewards.
- **Recommend.** Drop the per-level stat growth (it does nothing); keep levels as unlocks only.
  Make one level worth half a rating step, so the whole run spans about two steps. Give the
  quiet path its own XP (spared stag, lore, waiting for dawn) so both paths reach the boss at
  the same level.
- **Alternatives.** (a) Levels persist across runs (replay motivation, see N2), with enemies
  scaled to level so the run stays at its curve. (b) No levels; spells unlock by stage.
- **Owner's word "build".** The draft defines build as level + element + form. If the owner
  means more (slots, chosen spells, gear), it is undefined everywhere.

### C5. What an evolved form changes in combat, and when it matters

- **Gap.** `EVOLUTION_SYSTEM.md` "MVP Evolutions — Tier 1" specifies abilities for four forms
  (Inferno, Abyssal Current, Bedrock, Galeform); the other eight are names only. The four specs
  are written for the 3D game: radius, movement speed, dodge distance, cooldowns, "passes through
  enemies". `COMBAT_MODEL.md` leaves it as open question 2. The shrines are at rows 10 and 13
  of `SLICE_DESIGN.md` "Run structure" (stages 9 and 12 of the path); only the boss comes after the first.
- **Why it matters.** The player cannot feel a form they never fight with. The codex then records
  a name, not an experience.
- **Recommend.** Move the first evolution shrine earlier (after stage 6) so two or three fights
  follow it, and keep the Sanctum Shrine as the late chance. Each form gets one passive and one
  changed spell, written in duel terms (openings, answers, patterns), as the draft suggests.
- **Alternative.** Keep the shrines; add two post-shrine fights before the boss.

### C6. Spells

- **Gap.** `COMBAT_MODEL.md` "Spells" gives three spells per element at levels 1, 3 and 5, plus
  an ultimate. Open: (a) element resistance — `COMBAT_SYSTEM.md` "Elemental Resistance System
  (Locked)" gives ability damage −25% against the same element and +25% against the opposite;
  every slice enemy is Fire, so Fire spells are always weak and Water spells always strong, and
  the draft does not mention it; (b) spell 3 arrives at about stage 9, so it is used in one or two
  fights; (c) whether a spell keeps or clears the pattern sequence; (d) whether casting during a
  wind-up counts as answering the strike (Fire Surge interrupts a wind-up; Stillness cancels a
  chain); (e) what "burn" is (Kindle) — Burn is "not in the slice" per `SLICE_DESIGN.md` "The
  Emberlord"; (f) screen layout: seven buttons plus swipes anywhere.
- **Recommend.** Turn element resistance off in the slice (one region, one enemy element). Spell
  unlocks at levels 1, 2 and 4. A spell clears the pattern sequence. Casting into a wind-up is an
  answer only for spells that say so. Spell buttons in one column on the right, out of the swipe
  zone. Drawing shapes to cast stays out of the slice (draft open question 6 agrees).

### C7. How each enemy differs in behaviour, not only in numbers

- **Gap.** `COMBAT_SYSTEM.md` "MVP Enemy Archetypes" defines each creature by movement: the Sprite
  "stays at distance", the Wisp "bait it into approaching", the Revenant "mirrors player attack
  patterns after 3 encounters", the Wolf "guards nothing". None of that exists in a face-off. The
  `COMBAT_MODEL.md` creature table gives health, damage and tempo factors plus a few words. The
  code gives most creatures one attack pattern each (`AttackLibrary`).
- **Recommend.** One table, one row per creature: its chains, how it guards, which answer is best
  against it, its one twist, and what it teaches. Example twists: Wolf — no guard but short
  openings; Sprite — projectiles can be blocked well (80%) but not parried; Stag — one huge charge
  with a long parry window; Revenant — punishes the same pattern twice in a fight; Wisp — delayed
  strikes. Each creature needs at least two chains so it is not solved by its first.

### C8. Pack fights

- **Gap.** `SLICE_DESIGN.md` "The player's turn": every pack member "attacks on its own timer",
  attacks hit the front enemy, a parry answers "whichever enemy struck". Undefined: whether the
  front enemy can be open while another is winding up; who takes the counter hit after a parry on
  a back enemy; how two enemies are drawn on one screen; what "minion" rank changes besides
  rating.
- **Why it matters.** Under defend-then-punish an opening that is always interrupted is no
  opening. Two packs (stage 3, stage 9) and the boss's old sprite summon depend on this.
- **Recommend.** One attacker at a time: pack members take turns; the others circle. A parry
  stuns and counters the striker; the opening belongs to the striker, who steps to the front.

### C9. The boss

- **Gap.** Phase changes, damage and speed are set (`SLICE_DESIGN.md` "The Emberlord"). Open:
  Ash Armour (`DECISIONS.md` #2, and `COMBAT_MODEL.md` open question 5 gives a different
  recommendation); target fight length; whether the boss guards and can be staggered like others;
  whether Meteor Plunge can kill (the code leaves 1 health; the slice text is silent;
  `COMBAT_SYSTEM.md` "Phase 3" says "no instant death"). `COMBAT_SYSTEM.md` "Design Principles" also
  promises an "element-responsive" boss; no document says how.
- **Recommend.** Target 90-120 s for a careful player. Meteor Plunge never kills. Drop
  "element-responsive" for the slice. Settle Ash Armour in one place.

### C10. Combat and the hidden traits

- **Gap.** Per action or per fight is `DECISIONS.md` #3. Beyond that: under defend-then-punish
  every player dodges, blocks and parries, and `COMBAT_MODEL.md` "Combat and the hidden traits"
  counts jabs and slashes as light attacks. So "Dodge used", "Blocked an attack" and "Light attack
  ratio > 70%" (`HIDDEN_TRAIT_SYSTEM.md` "Combat Signals") fire for everyone and stop telling
  players apart. The ability signals break too: the document says "used below 30% energy", the
  code says "ended at or below 25%"; with spells costing 30-60, a normal cast ends low and counts
  as Recklessness, and "used at full energy" competes with the ultimate at 100. No signal exists
  for deflected attacks, heavy guard breaks, patterns or spell variety. Parry, the skilled answer,
  feeds Dominance, so skill itself pushes toward Dominance forms.
- **Recommend.** Judge combat once per fight by mix: share of parries vs blocks vs dodges; deflects
  per fight (impatience); heavy share; how fast openings are used. Drop the raw "dodge used" and
  "blocked" signals. Decide whether skill should lean toward particular forms; if not, make each
  answer feed a different family equally.

### C11. Death and retry

- **Gap.** `SLICE_DESIGN.md` "Death": the player "wakes at the last waystone (or the run start)
  with full health and the fight reset". The code keeps the player at the same stage and heals
  them. Undefined: are stages between the waystone and the death replayed; does a retry cost
  anything; do repeat kills during retries count toward the 3-kill hunt signal.
- **Why it matters.** If death refills health and changes nothing, a rating-7 boss costs only
  time, and the difficulty scale has no stakes. Health carry-over then rewards dying over
  limping on.
- **Recommend.** Retry the same fight, but at the health you entered it with (not full), and
  keep death's trait signal. Waystones stay the only full heal.
- **Alternative.** Return to the waystone and replay the stages since, as the text implies.

### C12. Onboarding

- **Gap.** `WORLD_DESIGN.md` "Design Goals" says teach without a tutorial screen; patterns are
  never listed. No document says which fight teaches what. Parry is the hardest answer and is
  never shown. Delayed strikes begin at rating 6 (`COMBAT_MODEL.md`), so a player meets them
  first at the boss.
- **Recommend.** A teaching order on the path: stage 2 Wolf teaches dodge and the opening (long
  telegraph, one strike); stage 4 Sprite teaches block; the stag or Revenant teaches parry
  (generous window); the Wisp teaches delayed strikes before the boss. The first enemy strike of
  a new run plays slowed, once, with the side cue enlarged. One silent hint after three deaths to
  the same enemy (a journal line).

### C13. Accessibility and one-handed play

- **Gap.** Not covered by any document. Landscape is locked (`DECISIONS.md` #6). The layout needs
  two thumbs: dodge buttons bottom left and right, guard bottom centre, spells on the right,
  swipes anywhere.
- **Recommend.** For the slice: left-handed mirror of the button layout; every cue readable
  without colour and without sound (see C1); haptics on/off; a slower-telegraph option that
  lowers the rating by one step. Decide whether assist options affect traits (recommend: no).
  One-handed play is not practical with this input set; say so rather than promise it.

### C14. Element passives in a face-off

- **Adequate for a first build.** `COMBAT_SYSTEM.md` "Element × Combat Interactions" passives
  carry over and the draft confirms them. Two notes: the Water line is self-contradictory (see
  the contradictions table), and Fire is the weakest element in this forest (spells at −25%,
  damage taken at +10%) unless resistance is turned off (C6).

### What the `COMBAT_MODEL.md` draft covers well

Inputs, defence windows, opening lengths, attack damage ratios, deflect penalty, the pattern
list and the shape of the rating scale are clear and testable. It names its own open questions.
It should also say plainly that it replaces `COMBAT_SYSTEM.md` and the "no XP or levels" line in
`SLICE_DESIGN.md`.

## 3. Gaps outside combat

- **N1. Run length.** "20-30 minutes" (`SLICE_DESIGN.md` "What the slice is") has no budget. At
  the draft's numbers a rating-4 fight is about three openings, roughly 15 s (estimate: a 1.6 s gap,
  the chain and a 1.4 s opening, three times). Seven fights plus a ~2 min boss is under 5 minutes of
  combat. Node screens are one-tap choices. Recommend: write a time budget per stage, and either
  accept a 10-15 minute run or lengthen fights.
- **N2. Replay motivation.** Traits and level reset each run; only the codex persists. The element
  is fixed per slot and delete-and-recreate returns the same element (`AWAKENING_SYSTEM.md`
  "Reroll Rules"), so one slot can only ever show three forms, and the twelve-form codex needs
  other slots or the single reroll. No document says why a player starts run five. Recommend:
  decide what persists between runs (level, unlocked spells, codex rewards, a lore thread), or
  state that the slice tests one run only.
- **N3. Save and resume.** The save holds the active run and is written after each stage
  (`SLICE_DESIGN.md` "Persistence", `PLAN.md` S-14). Undefined: quitting mid-duel. Recommend:
  resume restarts the fight at the health it was entered with; quitting is not a free escape
  from a death.
- **N4. Shrine feedback.** `HIDDEN_TRAIT_SYSTEM.md` "Shrine Behavior States" defines dormant,
  stirring and active shrines; the slice mentions only "a one-line journal hint". Decide whether
  stirring exists in the slice; it is the only hint that behaviour matters.
- **N5. Monetisation.** No document makes a claim. Nothing to close for the slice.

## 4. Contradictions

| Statement A | Where | Statement B | Where | Should win | Status |
| --- | --- | --- | --- | --- | --- |
| `SLICE_DESIGN.md` is the source of truth | `CLAUDE.md` "Design documents" | `COMBAT_MODEL.md` "wins where the two differ" | `COMBAT_MODEL.md` header | The model, for combat, once approved; update `CLAUDE.md` | Resolved: `CLAUDE.md` now says the model also wins over `COMBAT_SYSTEM.md` |
| No currency, XP or levels in the slice | `SLICE_DESIGN.md` "Node types"; `ROADMAP.md` "Not planned" | Levels 1-6 and XP per run | `COMBAT_MODEL.md` "Level and build" | Owner decides (C4) | Open: owner decides |
| XP "Locked"; level count "to be defined in ARCHITECTURE.md" | `COMBAT_SYSTEM.md` "XP and Levelling" | Level curve defined | `COMBAT_MODEL.md` | The model | Resolved: note in `COMBAT_SYSTEM.md` |
| One ability, key L, 50 energy | `SLICE_DESIGN.md` "Duel rules"; `GameConfig` | Three spells, 30-60 energy, keys 1-3 | `COMBAT_MODEL.md` "Spells" | The model | Resolved: `SLICE_DESIGN.md` already lists three spells; no doc still says one ability (`GameConfig` not touched) |
| Base ability costs 40/50/60 by element | `COMBAT_SYSTEM.md` "Elemental Ability" | Flat 50 | `SLICE_DESIGN.md`; `GameConfig` | The model (per spell) | Resolved: note in `COMBAT_SYSTEM.md` |
| Counter = swipe down within 0.3 s after a telegraph (locked) | `COMBAT_SYSTEM.md` "Counter", "Locked Decisions" | Parry = swipe toward the strike in the last 0.3 s | `SLICE_DESIGN.md`; `COMBAT_MODEL.md` | Slice and model | Resolved: note in `COMBAT_SYSTEM.md` (header, Counter, Locked Decisions) |
| Dodge by swipe, block by swipe up, joystick | `COMBAT_SYSTEM.md` "Input Scheme" | Buttons for dodge and guard; swipes attack | `SLICE_DESIGN.md`; `COMBAT_MODEL.md` | Slice and model | Resolved: note in `COMBAT_SYSTEM.md` |
| Ash Armour breaks on 3 hits in a row | `SLICE_DESIGN.md`; `COMBAT_SYSTEM.md` "Phase 1" | Only heavy and counters count (rec.) / only hits in openings (rec.) | `DECISIONS.md` #2 / `COMBAT_MODEL.md` Q5 | One answer, recorded in `DECISIONS.md` | Open: one answer needed in `DECISIONS.md` |
| Boss phases at 65% and 30% | `COMBAT_SYSTEM.md` "Phase 1-3" | 60% and 30% | `EnemyDefinitions.json` | The JSON | Resolved: `COMBAT_SYSTEM.md` now says 60% |
| "No damage sponge — phases by behaviour, not HP" | `COMBAT_SYSTEM.md` "Design Principles" | Phases at health thresholds | `SLICE_DESIGN.md` "The Emberlord" | Slice | Resolved: note in `COMBAT_SYSTEM.md` |
| Unblockable only at 15% health ("Last Stand") | `COMBAT_SYSTEM.md` "Phase 3" | Meteor Plunge throughout phase 3 (from 30%) | `SLICE_DESIGN.md`; JSON | Slice | Resolved: note in `COMBAT_SYSTEM.md` |
| Ash Wolf "guards nothing" | `COMBAT_SYSTEM.md` "Ash Wolf" | Every enemy guards | `SLICE_DESIGN.md`; `COMBAT_MODEL.md` "The loop" | Decide per creature (C7) | Open: decide per creature (C7) |
| Stag: counter window 0.5 s, stun 2.5 s | `COMBAT_SYSTEM.md` "Ember Stag" | 0.3 s and 1.5 s for all | `SLICE_DESIGN.md`; `COMBAT_MODEL.md` | Decide per creature (C7) | Open: decide per creature (C7) |
| Revenant has three-strike chains | `COMBAT_MODEL.md` creature table | Chain cap 2 at ratings 4-5 | `COMBAT_MODEL.md` rating table | Decide (C2) | Open: decide (C2) |
| Perfect block "staggers enemy" | `COMBAT_SYSTEM.md` "Block" | Stun 1.5 s | `COMBAT_SYSTEM.md` "Hit States"; slice | Slice | Resolved: note in `COMBAT_SYSTEM.md` (Block) |
| Water: "Dodge costs −10 energy instead of +5 (refunded, not charged)" | `COMBAT_SYSTEM.md` "Element × Combat" | +10 energy per dodge | `GameConfig` | Rewrite the doc line as "+10" | Resolved: `COMBAT_SYSTEM.md` line now says +10 |
| Ability signal: "used below 30% energy" | `HIDDEN_TRAIT_SYSTEM.md` "Combat Signals" | "Ended at or below 25%" | `GameConfig`; code | Replace both (C10) | Open: replace both (C10) |
| Dampening halves "after the 5th and again after the 10th" | `HIDDEN_TRAIT_SYSTEM.md` "Frequency Dampening" | Halves every further 5, no end | `CLAUDE.md` "Traits" | `CLAUDE.md`; fix the doc formula | Resolved: `HIDDEN_TRAIT_SYSTEM.md` formula rewritten to match `CLAUDE.md` |
| First evolution after 8-15 hours | `HIDDEN_TRAIT_SYSTEM.md` "Tuning"; `WORLD_DESIGN.md` "Size" | Within a 20-30 minute run | `SLICE_DESIGN.md` | Slice | Resolved: notes in `HIDDEN_TRAIT_SYSTEM.md` and `WORLD_DESIGN.md` |
| Three evolution shrines, one per sub-zone | `HIDDEN_TRAIT_SYSTEM.md` "Shrine Placement" | Two evolution shrines | `SLICE_DESIGN.md` | Slice | Resolved: note in `HIDDEN_TRAIT_SYSTEM.md` |
| Doctrine Shrine is "lore only" | `WORLD_DESIGN.md` "Shrine Placement Summary" | It "is an Evolution Shrine in dormant state" | `WORLD_DESIGN.md` "The Doctrine Shrine" | Slice (lore node) | Resolved: `WORLD_DESIGN.md` Doctrine Shrine is a lore node only |
| One evolution per element | `GDD.md` "MVP Scope" | Three per element | `SLICE_DESIGN.md` | Slice | Resolved: notes in `GDD.md` and `EVOLUTION_SYSTEM.md` |
| Death costs 15-25% currency | `COMBAT_SYSTEM.md` "Death and Respawn"; `GDD.md` §12; `AGENTS.md` | No currency | `SLICE_DESIGN.md` | Slice | Resolved: notes in `COMBAT_SYSTEM.md`, `GDD.md`, `AGENTS.md` |
| Wake at the last waystone | `SLICE_DESIGN.md` "Death" | Same stage, full health | `RunController` | Decide (C11) | Open: decide (C11) |
| "12-stage path" | `CLAUDE.md`; `README.md` | 13 stages plus a summary | `SLICE_DESIGN.md` "Run structure" | Count from the table | Resolved: the table has 12 path stages (rows 2-13) between the awakening and the summary; `CLAUDE.md` and `README.md` now say so |
| Wisps appear after resting at a waystone | `WORLD_DESIGN.md` "The Ember Fields" | Night is a fork choice | `SLICE_DESIGN.md` | Slice | Resolved: note in `WORLD_DESIGN.md` |

## 5. Dead sections to mark superseded or remove

- **`AGENTS.md`**: the whole file describes the 3D game, Phase 2, currency loss, the day/night
  cycle and save version 0.1.0. Replace with a pointer to `CLAUDE.md`, or delete.
- **`docs/`**: older copies of `GDD.md`, `AWAKENING_SYSTEM.md` and `LORE.md` that differ from
  the root copies (open questions still unanswered there). Delete.
- **`GDD.md`**: "High Concept" (semi-open world), "Pillar 4" (PvP), "Genre" (its table names
  other commercial games), "World Structure", "Ascension", "Combat Success Factors" (positioning),
  "MVP Scope", "Awakening UX", "Combat Design (Locked)", "World Travel", "Social Layer". Keep
  Pillars 1-3 and "Narrative".
- **`COMBAT_SYSTEM.md`**: mark the whole file superseded by `COMBAT_MODEL.md` except "Energy
  System" (gains) and "Element × Combat Interactions". Dead in particular: "Input Scheme",
  "Design Rationale", the 3-hit light chain, out-of-combat energy decay, Knockback, the movement
  lines of each archetype, "Camera System", "Death and Respawn" step 1, Ember Storm, Enrage
  Window, Burn, the elemental barrier, "XP and Levelling", the swipe-down counter decision.
- **`HIDDEN_TRAIT_SYSTEM.md`**: "Economic Signals", "World / NPC Signals" (dialogue, NPCs,
  village, shortcuts, revisits), map-percentage and safe-zone time signals, "Fled combat", "Kill
  every creature in an area", "Decay", "Shrine Placement", the 8-15 hour target, and "Engineering
  Architecture" (written in Swift; the game is C#).
- **`EVOLUTION_SYSTEM.md`**: Tier 2 and 3, the 3D "Mechanical Changes" of the four forms,
  "World Reaction" (Tide Crawlers, Stonebacks, Storm Hawks are not in the slice), "Evolution and
  Region Access", and the MVP / post-MVP labels. The "Evolution Sequence" describes watching the
  character from outside; rewrite it for a first-person view.
- **`WORLD_DESIGN.md`**: "Size", sub-zone traversal, creature counts, "Village NPCs", "Day/Night
  Cycle", "Merchant", "Traversal", and the discoveries not in the slice (hidden hollow, Scorched
  Circle, alcove, Ash Titan's Mark, return visits). Keep zone names and the Doctrine fragment.
- **`ARCHITECTURE.md`**: "Unity Project Structure", "Component-Based Entities", the
  Exploration game state, "DayNightCycle", "Phase 1 Deliverables".
- **`AWAKENING_SYSTEM.md`**: "Awakening UX" step 1 (arriving at the site after a tutorial) and
  the village ceremony, plus the character-creation scope in `GDD.md` (gender, face, body): a
  first-person game never shows the body. Keep seeds, slots and rerolls.

**Status, 2026-12-12.** Every file above now carries an inline "Superseded in the slice" note on the sections listed; no text was deleted. `AGENTS.md` has a pointer to `CLAUDE.md` at the top. The three files in `docs/` carry a "superseded copy" note; deleting them is left to the owner. In `COMBAT_SYSTEM.md` the sections "Energy System" (gains) and "Element × Combat Interactions" stay live. `EVOLUTION_SYSTEM.md`'s evolution sequence still needs a first-person rewrite, which is design work and not done.

## 6. The ten things to decide first

1. Make `COMBAT_MODEL.md` the combat source of truth and mark `COMBAT_SYSTEM.md` superseded.
2. Accept the model's numbers as starting values (closes the open part of `DECISIONS.md` #1).
3. Write the duel feedback rules: guard, open, strike side, pattern hits, sound, haptics (C1).
4. Fix the difficulty test: three scripted players, full health, packs as one fight, the
   one-input strategies, a human target (C2, C3).
5. Levels: unlocks only or stat growth; per run or persistent; size of a level step (C4, N2).
6. Move the first evolution shrine earlier and give every form one passive and one spell (C5).
7. Spells: element resistance off in the slice, unlock levels, layout (C6).
8. One behaviour row per creature, the pack turn rule, the boss length and Ash Armour
   (C7, C8, C9, `DECISIONS.md` #2).
9. Combat traits judged once per fight by mix (`DECISIONS.md` #3, C10), then the thresholds
   (`DECISIONS.md` #4).
10. Death and quit rules: retry at entry health, no free escape (C11, N3).
