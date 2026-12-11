# Decisions waiting on the owner

Each item has a recommendation. Approve it, pick another option, or say what you want instead.

## 1. Fights are too easy to win by tapping (decided 2026-12-11)

Decided by the owner: combat is defend-then-punish. Enemies guard; the player dodges, blocks or
parries the enemy's chain to earn an opening, then slashes into it. Rules are in
`SLICE_DESIGN.md`, "Duel rules". Still open within it: the feel numbers (opening length, combo
bonus, deflect penalty), to be settled from play.

## 2. Ash Armour on the Emberlord

The design says the armour breaks after three hits in a row without being hit. Three quick taps do
that before the boss has attacked once.

- **A (recommended):** only heavy attacks and counters count toward breaking it.
- B: leave as is.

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

## 7. The old 3D code

The scripts and scene of the dropped 3D game are still in the repository and still compile.

- **A (recommended):** delete them once the slice has been played in the Editor.
- B: delete now.
- C: keep.
