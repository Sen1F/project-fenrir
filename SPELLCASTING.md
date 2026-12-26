# Spellcasting

The player in a duel is a caster. `Fenrir.Casting` (Scripts/Casting, no UnityEngine) holds the two
hands and their casts; `DuelEngine` (Scripts/Duel/DuelCasting.cs) decides what each cast does when it
lands. This page is the surface other code builds against. Numbers are starting values and live in
`StreamingAssets/Config/Casting.json`, `Spells.json` and `GameConfig`.

## Switching it on

```csharp
CastingBook book = CastingBook.Parse(text of StreamingAssets/Config/Casting.json);
setup.Kit = book.KitFor(setup.PlayerElement);      // null if the element has no kit yet: only Fire has
setup.Spells.AddRange(spellBook.ForElement(element, form));
```

With `DuelSetup.Kit` set the player is a caster: energy starts full and nothing in the fight gives
it back except drawing. Without a kit the old sword rules run unchanged (the 2D slice still uses
them). Optional: `CasterEnergy` (starting energy), `EnemyGuardStart` (below 1 until the first
break, for a player defeated without ever breaking the guard), `CastModifiers` (where forms and
traits change times, costs, drawing and marks).

## Intents (all on `DuelEngine`)

| Call | Meaning |
| --- | --- |
| `HandPress(hand)`, `HandRelease(hand)` | The press on a hand. Let go within 0.22 s: a bolt. Held: the paid spell of that hand. Both held with the same spell: the great cast, let go by either hand |
| `HandFlick(hand, way)` | The press moved: a sweep, and the parry of a blow it meets. Not read after 0.22 s |
| `HandForget(hand)` | The press ends and means nothing, as for a pause: nothing is cast or paid |
| `Bolt(hand)`, `Sweep(way, hand)` | The same in one call, for keys |
| `Choose(hand, slot)`, `ChooseNext(hand)` | Puts a spell in a hand, mid-fight, also while it recovers; while it casts, kept like a press |
| `Conjure(hand)` | Conjures the weapon into a hand, or lets it go. With it, a tap or flick is a cut and a hold is the cut that shatters it. Kept like a press if the hand is busy |
| `Channel(held)` | Draws energy while held. Asked for in the middle of a step or a cast it begins when that ends, if still held; never while the guard is held |
| `Evade`, `SetBlock` | As before. A sidestep or duck carries one gathered spell; it drops a great cast and stops a pour or drawing. A cast lowers the guard for its length; the guard returns by itself but is perfect only from a fresh press with free hands |

A press that cannot begin yet is kept for 0.30 s and happens at the first instant it can.

State to draw from: `Hands` (`StateOf(hand)`, `ChoiceOf`, `InHand`, `InFlight`, `GreatProgress`,
`GreatReady`, `WeaponLeft`, `ChannelSeconds`), `Energy`, `Marks`, `WeaponLeft`, `IsChannelling`,
`IsArmed`, `IsStreaming`; on the enemy `Distance` (0 in reach, 1 far), `Movement`, `Near`, `Statuses`.
`DuelCasterInput` (Presentation) maps keyboard and mouse to these calls.

## Events (`DuelEngine.OnEvent`)

In these, `Side` names the hand: Left, Right, Center for both. A cast is shown landing when
`CastLanded` or `SpellLanded` arrives; `CastReleased.Amount` says how many seconds ahead that is.

| Event | Payload |
| --- | --- |
| `HandsChanged` | A hand's state changed; read `Hands` |
| `CastGathering` | A gathered spell began. Amount = seconds to gather, Detail = slot |
| `CastReleased` | Amount = seconds until it lands, Flag = judged as landing in an opening, Detail = `CastShape`, Count = `CastWay` |
| `CastLanded` | Bolt, sweep, cut, great cast. Amount = damage, Flag = in an opening, Detail = `CastShape`, Count = combo, or marks spent by a great cast |
| `CastEnded` | It never landed. Detail = `CastShape`, Count = `CastEnd` (Cancelled, Broken, Fizzled) |
| `SpellCast` | A paid spell was paid for (for a pour, at its first step). Detail = slot |
| `StreamStarted`, `StreamEnded` | A pour. Ended: Amount = the closing burst, Flag = there was one, Count = `CastEnd` or -1 for let go |
| `SpellLanded` | A gathered spell landed, or one step of a pour. Amount = damage, Flag = in an opening, Detail = slot, Count = marks spent or the step |
| `SpellChosen` | Detail = slot |
| `WeaponConjured`, `WeaponFading`, `WeaponDropped` | Fading: Amount = share of uses left, Count = uses left (sent for the last two). Dropped: Flag = shattered, Detail 1 = ran out |
| `EvasionPhaseChanged` | Detail = `EvasionPhase` now begun (Drop, Protected, Rise; None = free again), Count = the `Evasion`, Amount = seconds the phase lasts, Flag = a blow was evaded. `DuelEngine.Phase` gives the same as a state |
| `ChannelStarted`, `ChannelStep`, `ChannelEnded` | Started: Flag = the enemy was not open, Amount = seconds until its next string begins (`DuelEnemy.SecondsToString`). Step: Amount = energy gained. Ended: Amount = total drawn, Flag = a blow ended it |
| `StatusChanged`, `StatusSpent`, `StatusHurt` | Marks on the enemy. Detail = `StatusKind`, Count = marks now, or marks spent |
| `RangeChanged` | Amount = distance, Detail = `EnemyMovement` |
| `TemperChanged` | Detail = stage now, Count = stage before, Flag = the top stage ran out |
| `StringStarted` | Now also Flag = the other ending, Detail = `StringUse` (Ordinary, Rush, Thrown) |
| `EnemyChanged` | It passed the health at which it changes |
| `EnemyWary` | Sent as the guard breaks. Detail = the punish it is ready for, as in `PunishAnswered` |
| `PunishAnswered` | Detail = 1 great cast, 2 drawing, 10 + slot a spell: the opening has just closed |

The earlier events (`TelegraphStarted`, `StrikeParried`, `GuardWorn`, `GuardBroken`, `OpeningStarted`,
`AttackParried`, `AttackSlipped`, `Finisher`, `KillingBlow` and the rest) are unchanged. When a cast
kills, `EnemyDied`, `KillingBlow` and the won outcome are raised from inside the damage, so the
`CastLanded` or `SpellLanded` of that same cast arrives after them: show a killing cast from
`KillingBlow`, and do not wait for its hit event.

## Rules in short (Fire, first duel)

- A bolt or sweep is free. In an opening it does 0.15 S. On a standing guard it wears 5 or 8; during
  a string it also lays a mark; an idle guard steps out of a repeat and knocks the third away.
- A flick within 0.4 s of the last one, from either hand, attacks but does not parry.
- A guard or a step does not shorten the recovery of a cast already let go.
- While the weapon is being conjured a second ask is ignored, and a step asked for happens when
  the conjuring ends.
- Evasions have weight. From the press: a duck protects from 0.05 to 0.37 s, a sidestep from 0.03 to
  0.35 s, a step back from 0.03 to 0.39 s. If nothing was evaded a rise follows of 0.22, 0.14 or
  0.18 s; if a blow was evaded the rise ends 0.12 s after the blow, however early the press. In the
  rise there is no evasion and no guard, but the hands may strike; an evasion or guard asked for
  then happens when the rise ends. `IsDodging` covers all three parts.
- The rise takes the place of the sword's repeat time. A form that repeats evasions sooner
  (Galeform) rises sooner by the same share; Air's longer evasion lengthens the protected part;
  Water's energy for an evasion does not exist for a caster, who gains none in a fight.
- The Revenant has 1.2 times its health against a caster (`CasterHealthScale`): 38.4 S at rating 4.
- Marks, up to four: from a parry and from a flick landed during a string. A clean hit taken puts
  one out. Paid casts landing in an opening spend them.
- Fire Surge pours: every 0.4 s held, 12.5 energy, 0.625 S and 1.25 S for a mark, four steps at most.
  Let go in the last 0.4 s of an opening it adds a burst of half of what was poured. Into a standing
  guard a paid cast does 30% and spends no marks; against the Revenant the pour also mends the guard.
- Other paid spells gather (0.6 s), may be held ready 1.5 s, are paid on release and fizzle without
  the energy. What a spell does to the caster happens on release, to the enemy on landing.
- Great cast: 80 energy, 0.9 s, 3.5 S and 1.5 S a mark. Kindle does not feed it.
- Weapon: 50 energy, eight cuts (0.5 S, or wear 8, no mark), then it dissipates. A held cut shatters
  it for 1.5 S and 1 S a mark.
- Drawing: 5, 10, 15, 20 for each half second. It ends the combo; an enemy that is not open answers
  within half a second, with a warning as always. It comes with one of its rush strings, never the
  same twice running, but only after two strings of other kinds; until then it comes with one of
  those. Any cast, defence or clean hit ends it.
- Heat (`engine.Temper`): cold, flame, white. Up one for a parry or a flick landed during a string,
  down one after 2 s without either. Pouring does 1, 1.15, 1.35 times as much; at white the player's
  guard stops only 70% of what it would, and after 4 s white flares out to cold.
- The enemy learns. Each of its strings may take another ending after the first blow. The first
  paid thing done with a broken guard is remembered (a spell, the great cast, drawing); done the
  same way twice, the third is answered: it gets away before the cast counts, and a draw brings
  it on at once. It is never a surprise: as the guard breaks, an enemy ready for a punish says
  so (`EnemyWary`, and `DuelEnemy.Wary` holds what it expects), anything else gets the full opening,
  and the answer comes a quarter of a second after the expected punish begins. At half health it changes once: two more strings and less stalking. From a
  distance it sometimes throws one blow instead of closing in.
- Healing gives back only what the exchange under way and the one before it took, each point once.
  Health paid for a spell counts as taken.
- `CastSpell(slot)` and `CastUltimate()` are closed in a caster's fight: spells leave the hands.
  Ultimates wait.
- The enemy stalks for three seconds at most, closes in with its string and draws off after it.

## A new element or spell is data

A kit in `Casting.json` gives an element its light casts, great cast, pour, weapon (with `Uses`),
mark (`Mark`, `MarksFrom`: Parry, FlickInString, PerfectGuard, Guard, LateEvasion), what its answers
wear (`ParryWear`, `PerfectGuardWear`, `EvadeWear`, `LateEvadeSeconds`, `LateEvadeWear`), how it
draws (`Draw`: `Steps`, `StepSeconds`, `HoldsThroughHit`), a light cast that bites harder in a row
(`RowAt`, `RowBonus`) and its pair against an enemy (`Against`: `EmpowerCasts`, `MarkEffectScale`,
`GuardedPourMend`). A spell in `Spells.json` adds `Delivery` (Gather or Pour), `PerMark` and `Gather`.

A temper is the kit's `Temper` block (`Stages`, `UpOn`, `CoolSeconds`, `TopSeconds`, `PourScale`,
`GuardScale`). An enemy's strings in `EnemyDefinitions.json` take `Fork` (the other ending), `Use`
(Rush, Thrown), `AfterChange`, and the enemy `ChangeAtHealth` and `CasterHealthScale`.

Not built yet: effects by a cast's direction or by the order of two casts, states on a place
of the body or the ground, the ward spell. `CastModifiers`, `Cast.Way`, `StatusBoard` and the
`Against` block are where they attach.
