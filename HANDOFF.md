# Project Fenrir — current state

Updated 2026-12-23. Read `CLAUDE.md` first; this file says only what is in flight and what comes
next. Branch `feature/first-person-slice`, all work committed locally, **nothing pushed**: pushing
waits for the owner's yes, and has been asked once without an answer.

## Where things stand

- The slice is written end to end and has never been run: the Unity Editor has no licence on the
  development machine. The only checks are `tools/offline-test.sh` (311 passed, 0 failed),
  `tools/offline-compile.sh` (all three assemblies compile) and `tools/offline-sim.sh`.
- Combat is rebuilt as defend then punish and calibrated against the targets in
  `COMBAT_MODEL.md`, "How the 4 is tested". An independent review of the rebuild found five rule
  gaps; all five are fixed with tests.
- The duel screen is rebuilt for the new input and the new creature frames, and the app loads
  `Spells.json`. None of it has been seen running.
- `COMBAT_MODEL.md` holds two proposals that are **not built**: "Forms in combat" and "Feedback
  sheet".

## Waiting on the owner

Everything in `DECISIONS.md`. Design choices, numbers and UX are his to make; code bugs are fixed
without asking. The ones that block the most work:

- Items 9 and 12, simulated 2026-12-22 (branch `chore/decision-sims`, evidence only, not to be
  merged): equal XP per stage plus a softer boss weakness (+1, strength kept at −2) put every
  form at rating 6 to 8 against the boss. Item 12's text in `DECISIONS.md` is revised.
- Item 8, shrine placement: simulation shows moving the shrine does nothing with today's
  thresholds, so it now goes with items 3 and 4.
- Item 10, forms in combat: approve or change the proposal table, then it can be built.
- Item 3, when combat feeds the hidden traits; the twelve evolution thresholds (item 4) are
  re-sized from the simulator only after that.
- Item 14, what death does: the code retries the fight at full health; the design says wake at
  the last waystone.
- Whether to push the branch and open a pull request.

## Next work that needs no decision

1. When the Editor has a licence: run the Unity Test Runner suite, then the first playtest. Check
   first: guard held with one thumb while the other swipes; whether quick jabs are dropped by the
   0.22 s tap limit; controls overlapping the creature on a phone; whether guarding and open look
   different enough. Also check: the name-entry field (an old uGUI `InputField` running with
   only the new Input System); memory on an older iPhone (creature images import uncompressed,
   about 4 MB each, and are never unloaded, so the boss fight can hold about 0.5 GB). UX points
   to judge in that playtest, for the owner: control hints show only in the first fight, for
   7 s; the charge bar's track stays faintly visible when idle; death and shrine sequences can
   be shortened but not skipped.
   Done (2026-12-24), from a code review before the first run: the Bootstrap scene had two
   bootstraps (double services, two UIs, two save writers); the scene carried the legacy input
   module; lore, spare and waystone stops could never finish (the reveal stopped itself); optional
   frames logged false missing-image warnings; the EditMode tests sat outside `Assets/`, so Unity
   would not have compiled them (now `Assets/Tests/EditMode`); the Keychain plugin's bool and
   string return did not match across the interop boundary. 306 offline tests pass.
   A second review (2026-12-24) of save, awakening and startup: saves made when the app was
   backgrounded or quit never reached disk (the final swap needed the main thread, which iOS
   stops), and a change marked mid-write was cleared from the dirty flag; the spent reroll lived
   only in the save, so deleting the app gave it back; one failed Keychain read could replace a
   slot's seed for good (the plugin deleted before adding; it is now add-only). 311 offline tests
   pass; three new `SaveManagerTests` run only in Unity. Engineering left for later: a save that
   fails to parse is overwritten at the next save rather than moved aside; the save's version is
   never read, so there is no migration path; the dead iCloud plugin still has the old string
   pattern. When Unity first imports, commit the `.meta` files it makes for `Assets/Tests`.
2. Done (2026-12-22): `DuelEnemy.CurrentAttackId` exposes the attack winding up or striking,
   and the plunge frames are chosen by it. 306 offline tests pass.
3. The boss's per-phase speed bonus shortens only the gap between chains, not the wind-ups.
   This was carried over from the old engine, not chosen. The Emberlord's measured results
   (58% at rating 7, 28% at 8) assume full-length wind-ups in every phase, so applying the bonus
   to wind-ups makes phases 2 and 3 harder and needs the boss recalibrated. Ask the owner which
   he wants before changing it.
4. Documents: the settled contradictions in `DESIGN_GAPS.md` section 4 are resolved and its
   section 5 dead sections are marked superseded (2026-12-12). The rows still open there wait on
   the owner. Still to do: `EVOLUTION_SYSTEM.md`'s evolution sequence needs a first-person
   rewrite (design work, not started), and deleting the three superseded copies in `docs/` is the
   owner's call.

5. Art (2026-12-22): Blender 4.5 LTS is installed. `python3 tools/art/blender/make_wolf.py`
   builds the Ash Wolf as a rigged 3D model and renders its frames into
   `tools/art/preview/blender_wolf/` (about 75 s). Version 4 beats the drawn wolf in colour;
   the game still uses the drawn one until the owner answers `DECISIONS.md` item 15. The
   owner may also bring a model made with an outside tool through ChatGPT: the brief is
   `art-exchange/astra/PROMPT.md`, and returns land in `art-exchange/astra/from-chatgpt/`
   (not committed). Open any returned `.blend` with automatic script execution off, check it,
   then compare it with v4.

## Known and left alone

- An ordinary spell cast can send the low-energy trait signal (it fires when 25% or less is left
  after paying). Part of item 3.
- Quitting mid-fight keeps that fight's trait signals and replays the fight. Part of item 3.
- A simulated run takes 7 to 9 minutes of fight time against the 20 to 30 aimed for (item 13).
- The drawn stag is the weakest of the six creatures. A Blender stag (2026-12-23, preview only,
  `tools/art/preview/blender_stag/`) beats it in seven of nine frames; its weak spots are the
  rack losing its points in the charge, one antler upright in the side wind-ups, and the centre
  wind-up and charge looking alike. It waits on `DECISIONS.md` item 15 with the wolf.

## How work is done here

- Verify, then commit in small logical commits, `type(scope): subject`, with no tool or
  assistant attribution. Audit the diff before each commit.
- Heavy local jobs (the test script, the simulator) run one at a time.
- Rules code in `Scripts/Duel` and `Scripts/Run` stays free of `UnityEngine`; every screen is
  built in code in `Scripts/Presentation`; the new Input System only.
