# Decisions waiting on the owner

Each item has a recommendation. Approve it, pick another option, or say what you want instead.

**2026-12-25, owner:** development toward a playable V1 does not wait for these. Open items are
built as recommended, provisionally, and he judges them by playing. All values stay configurable.

| Item | Built for V1 as | State |
| --- | --- | --- |
| 2 Ash Armour | A: keep the rebuilt rule | Built provisionally |
| 3 Trait signals | A: one judgement per fight for dodging and for the attack mix | Built provisionally |
| 4 Thresholds | A: re-size from simulated runs, after items 3, 8 and 9 are in | Built provisionally |
| 5 No matching form | A: finish the run unchanged | Built provisionally |
| 6 Orientation | A: landscape only, now also in Player Settings | Built provisionally |
| 7 Old 3D code | Kept until the slice has been played in the Editor, then deleted | Code still there |
| 8 Shrine placement | A: first shrine after the Ashwood waystone, second before the boss, together with item 4 | Built provisionally |
| 9 XP | A: the same XP for every stage | Built provisionally |
| 10 Forms in combat | A: the table in `COMBAT_MODEL.md` section 9, three numbers lowered | Built provisionally |
| 11 Feedback | A: the sheet in `COMBAT_MODEL.md` section 10, with sounds generated in code | Built provisionally; not heard or felt |
| 12 Boss matchup | Revised A: weakness +1 against a boss, strength stays at -2 | Built provisionally |
| 13 Run length | A: wait for the first playtest | Waiting |
| 14 Death | A: retry the same fight at the health it was entered with, floor 35% rising 15% | Built provisionally |
| 15 Creature art | Blender wolf and stag go in; the other four keep the drawn art for V1 | Built provisionally |
| 16 Rerolls | A: keep both rules | Built provisionally |

The text under each item describes the game as it was when the question was asked. The table says
what is built now.

## 1. Fights are too easy to win by tapping (decided 2026-12-11)

Decided by the owner: combat is defend-then-punish. Enemies guard; the player dodges, blocks or
parries the enemy's chain to earn an opening, then slashes into it. Rules are in
`SLICE_DESIGN.md`, "Duel rules". Still open within it: the feel numbers (opening length, combo
bonus, deflect penalty), to be settled from play.

## 2. Ash Armour on the Emberlord

The old design broke the armour after three hits in a row without being hit, which three quick
taps did before the boss had attacked once. The combat rebuild already changed this
(`COMBAT_MODEL.md`, "Ash Armour"): only attacks landed in openings count, deflected hits do not,
and a clean hit taken resets the count. Tapping can no longer break it.

- **A (recommended):** keep the rebuilt rule.
- B: something else; say what.

## 3. When combat changes the hidden traits

The trait design says dodging and the light/heavy mix are judged once per fight. The code sends a
signal for every single dodge and hit, so Patience and Recklessness hit their limits in every run
and decide the form almost alone.

- **A (recommended):** follow the trait design: one judgement per fight for dodging and for the
  attack mix. Thresholds are then re-sized from simulated runs and brought back to you.
- B: keep per-action signals and only re-size the thresholds.

## 4. Thresholds for the twelve forms

First drafts are in `EvolutionSignatures.json`. In simulated runs Bedrock and Plasma are never
reached, Fire players often finish unchanged, and Seismic absorbs most combat-heavy Earth runs.
Loyalty, Mercy and Exploration can each move only 3 to 5 points per run because very few
encounters feed them.

- **A (recommended):** wait for decisions 1 and 3, then I re-size the thresholds and add a few more
  encounters that feed Loyalty, Mercy and Exploration, and show you which play style reaches
  which form.
- B: approve the current drafts as they are.

## 5. A player who matches no form

- **A (recommended):** they finish the run unchanged, and the codex counts it. Staying unchanged
  is itself an outcome.
- B: the Sanctum Shrine gives the closest form so every run ends in an evolution.

## 6. Screen orientation

The game is locked to landscape because the forest art is twice as wide as it is tall.

- **A (recommended):** keep landscape.
- B: portrait, which needs the backgrounds and layouts redone.

If A: Player Settings still allow auto-rotation, so the app can open in portrait for a moment
before the code turns it. Setting Player Settings to landscape only is the follow-through.

## 7. The old 3D code

The scripts and scene of the dropped 3D game are still in the repository and still compile.

- **A (recommended):** delete them once the slice has been played in the Editor.
- B: delete now.
- C: keep.

## 8. Evolving comes too late to matter in a fight

Raised by the design review (`DESIGN_GAPS.md`, C5). The shrines are at stages 9 and 12 of the 12-stage path.
A player who evolves at the first shrine has one fight left (the boss); at the second, none. The
build matchup in `COMBAT_MODEL.md` only works if the player fights as their new form.

- **A (recommended):** move the first shrine to just after the Ashwood waystone (about stage 6),
  keep the second before the boss, and remove the one after it. About half the run is then
  fought evolved.
- B: keep the shrines where they are and treat the form as the reward shown at the end.

**Simulated 2026-12-22** (6,400 bot runs, branch `chore/decision-sims`): with today's draft
thresholds almost nobody qualifies by stage 6 (6% of runs), so fights fought evolved only rise
from 5% to 7%. Removing the shrine after the boss raises unevolved runs from 52% to 74% and makes
Bedrock and Mirror Surface unreachable. **Revised recommendation:** decide this together with
the thresholds (items 3 and 4); moving the shrine pays off only once forms are reachable earlier.

## 9. A quiet path meets a harder boss

Raised by the design review (C4). XP comes mostly from kills, so a player who spares, reads and
rests arrives at the boss a level lower, which makes it one step harder. Those are the choices
the mercy and exploration forms come from, and the levelling rule already locked in
`COMBAT_SYSTEM.md` says exploring should level as fast as fighting.

- **A (recommended):** every stage gives the same XP however it is resolved, so level follows
  progress along the path and never punishes a peaceful choice. Difficulty then varies by build
  matchup and by skill, not by how many fights were taken.
- B: keep kill-weighted XP, so avoiding fights has a price at the boss.

**Simulated 2026-12-22:** option A holds up. The quiet path now meets the boss at level 6,
like the fighting path (was 5); quiet-path boss deaths fall from 2.45 to 2.11 per run, and to
0.75 with item 12. The fighting path does not change. It also stops two Fire bots giving up on
the three-wolf pack. Recommendation unchanged: A.

## 10. What every form does in combat

Raised by the design review (C5). Eight of the twelve forms have no combat design at all.

- **A (recommended):** approve the drafted table in `COMBAT_MODEL.md`, "Forms in combat
  (proposal)": one passive and one changed spell for each of the twelve, fitted to its trait
  family. Nothing is built from it until you approve it.
- B: forms change only the matchup for now.

## 11. Sound and touch feedback

Raised by the design review (C1). No document says what the player hears or feels: no sound
design, no haptics. In a duel that depends on reading a strike on a phone, this is half of
readability.

- **A (recommended):** approve the drafted sheet in `COMBAT_MODEL.md`, "Feedback sheet
  (proposal)" (what is seen, heard and felt for each combat event); haptics are then built in
  code, and sound waits until there are audio files.
- B: leave it until the first playtest.

## 12. A form that is weak against the boss makes it a 10

Found by the simulator after the matchup rule went in. The Emberlord is a Brute. A character
whose form is weak against Brutes (Verdant Growth, Galeform) meets it at rating 9 or 10 and dies
to it about five times in a run; other characters die to it about once. On the quiet path Earth
always becomes Verdant Growth, so that path always ends this way.

- **A (recommended):** against a boss, the form's weakness counts +1 instead of +3 (and its
  strength −1 instead of −2). The boss stays the hardest fight for everyone, between 6 and 8,
  and no form walks into a near-certain loss it was never warned about.
- B: keep it. Some forms are simply bad against this boss, and finding out is part of the game.
- Also depends on decision 9: equal XP per stage removes the extra step the quiet path adds.

**Simulated 2026-12-22:** option A as written backfires. Cutting the strength term from −2 to −1
makes the Emberlord harder for forms strong against it (Phoenix Flame: rating 7 → 8, boss deaths
1.8 → 5.6 per run). Alone, A moves Verdant Growth and Galeform only from 10 to 9. **Revised
recommendation:** against a boss the weakness counts +1 instead of +3 and the strength stays at
−2, together with item 9. Then every form meets the boss at rating 6 to 8, and all three items
together cut boss deaths from 3.2 to 1.0 per run and give-ups from 12% to 1%.

## 13. Runs are short

The simulator finishes a run in 7 to 9 minutes of fight time against the 20 to 30 minutes the
slice aims for. Reading, choosing and walking between stages add time the simulator does not
count, so the real figure is unknown until the game is played.

- **A (recommended):** leave it until the first playtest gives a real number, then lengthen
  fights or add stages.
- B: lengthen fights now (more openings to kill at every rating).

## 14. What happens when the player dies

Raised by the design review (`DESIGN_GAPS.md`, C11). `SLICE_DESIGN.md` says the player wakes at
the last waystone with full health. The code instead retries the same fight at full health. Either
way death costs only time, so a hard fight has no stakes, and dying refills health that limping on
would not.

- **A (recommended):** retry the same fight at the health the player entered it with, keep
  death's trait signal, and leave waystones as the only full heal.
- B: return to the last waystone at full health and replay the stages since, as the design text
  says.
- C: keep what the code does now (same fight, full health).

Built as A with a floor, so that a player who limps into a fight cannot be held there for good: a
retry never starts below 35% of maximum health, and the floor rises by 15% with each further death
in the same fight.

## 15. Blender for the creature art

A scripted Blender pipeline now builds the Ash Wolf as a rigged 3D model and renders its ten
fight frames in the game's mask format (`tools/art/blender/`, previews in
`tools/art/preview/blender_wolf/`). After four passes (2026-12-22), version 4 beats the drawn wolf
in colour at fight size: a low lunging bite with a fanged maw in three-quarter view, better
anatomy, depth and seams. In pure silhouette the drawn strikes are still slightly cleaner. The
game still uses the drawn wolf.

- **A (recommended):** switch the game to the v4 wolf, then build the other five creatures the
  same way, one at a time, each compared with its drawn version before it replaces it.
- B: switch the wolf only.
- C: keep the drawn art.

## 16. Rerolls at the edges

The spent reroll is now kept in the iOS Keychain beside the slot's seed, so deleting the app no
longer gives it back (the rule in `AWAKENING_SYSTEM.md`). It is marked spent the moment the
player confirms the reroll, before the new element is shown, so quitting cannot be used to roll
again and again.

- **A (recommended):** keep both: a player who confirms a reroll and quits before finishing the
  awakening keeps the original element with the reroll spent; a new device, which has no
  Keychain entry, gives a new element and a fresh reroll, as the awakening design already
  accepts for the first release.
- B: let a quit before finishing the awakening keep the rerolled element instead. This needs the
  rolled element saved in the Keychain too.
