# The sounds of the duel on the stage

Made by `build.py` from `revenant.py`, `fire.py` and `ravine.py`. The older cues of the 2D fights and the
menus are in `cues.py`. In the game every line below is a call on `StageSounds` (`DuelFeedback.Stage` in a
real duel, `SoundPlayer.Stage` elsewhere). Calls marked * describe a state and may be made every frame.

## The enemy

| Cue | Moment | Call |
| --- | --- | --- |
| `gather_left` | Dark, two swells, the steel's note sinking | `BlowStarted(blow, seconds)` |
| `gather_right` | Brighter, a tightening flutter, the note climbing | same |
| `gather_overhead` | Climbs thin and high, hangs, falls | same |
| `gather_low` | The point dragged over stone | same |
| `gather_thrust` | A breath in, a silence, one narrow line | same |
| `gather_heavy` | Cannot be guarded: voice, embers, a pulse closing in | same |
| `gather_thrown` | The burning shard torn off, thrown, whistling in | `ShardStarted(seconds)` |
| `gather_rush` | It rushes: a bark, feet falling faster | `Rushes(seconds)` |
| `gather_held` | A blow kept back at its height | `BlowHeld(seconds)` |
| `blade_pass` | A blow goes by | `BlowMissed()` |
| `shard_pass` | The shard goes by and breaks behind | `BlowMissed()` |
| `revenant_feint` | A blow taken back | `BlowPulled()` |
| `revenant_step`, `revenant_step_far` | One foot down, near to far | `Walks(clip, from, to, near)`, `EnemyStep(near)`, `Approaches()` |
| `revenant_cloak` | It steps in or slips aside | `Approaches()`, `EnemySlips()` |
| `revenant_breath` | Between its strings | `Breathes(time, idle)`* |
| `revenant_taunt` | It shows contempt | `Taunts()` |
| `revenant_hurt` | A cast gets in | `Landed(weight, false)` |
| `revenant_stagger` | It reels | `Staggered()`, `Finisher()` |
| `revenant_changes` | Half its life is gone, once | `Changes()` |
| `revenant_death` | It falls | `EnemyDies()` |
| `guard_solid`, `guard_cracked`, `guard_thin`, `guard_failing` | Its guard takes wear: each quarter gone sounds higher and looser | `GuardWorn(whose, left)` |
| `guard_mends` | Fire poured into its standing guard gives it back | `GuardMends()` |
| `guard_break` | Its guard goes, and the music with it | `GuardBroken(whose)` |

## Fire

| Cue | Moment | Call |
| --- | --- | --- |
| `fire_rest_cold`, `fire_rest_flame`, `fire_rest_white` | Loops in each hand, by heat | `Heat(heat)`* |
| `fire_heat_up`, `fire_heat_white`, `fire_heat_down` | The heat changes | same |
| `fire_white_ending` | One second before white flares out | `WhiteEnding()` |
| `fire_white_out` | White flares out | `WhiteOut(left)` |
| `fire_bolt` | A punch or palm: sleeve, flame | `Bolt(hand)` |
| `fire_sweep`, `fire_rise`, `fire_fall` | A flick left or right, up, down | `Shape(hand, way)` |
| `fire_breath` | The breath behind it, on every third light cast; the pour, its burst and the great cast have their own | by itself |
| `fire_stream_start`, `fire_stream`, `fire_stream_end` | Pouring; the loop surges every 0.4 s | `Stream(hand, on)`* |
| `fire_pour_step` | A paid step bites, four notes climbing | `PourStep(hand, index)` |
| `fire_pour_burst` | The pour let go at the end of an opening | `PourBurst(hand)` |
| `fire_gather` | Loop: a cast gathering, louder and higher as it fills | `Gather(hand, charge)`* |
| `charge_full` | It is full | same |
| `fire_great` | The great cast leaves the hands | `Great(hand)` |
| `fire_kindle` | Kindle: struck inward | `Kindle(hand)` |
| `fire_ward_up` | The guard goes up | `Ward(up)`* |
| `fire_ward_struck`, `fire_ward_perfect` | A blow on the guard; on a guard raised in time | `BlowGuarded(perfect)` |
| `fire_deflect` | The parry: the blow split and thrown back | `Deflect(hand)` |
| `fire_conjure`, `fire_weapon_rest` | The greatsword forms; its hum while held | `Conjure(hand, held)`*, `WeaponLeft(left)`* |
| `fire_cut` | A cut with it | `Cut(hand, way, heavy)` |
| `fire_weapon_thin` | Nearly spent: the last moment to shatter it | `WeaponThin()` |
| `fire_shatter`, `fire_dissipate`, `fire_let_go` | Shattered; used up; let go on purpose | `Shatter()`, `Dissipate()`, `Conjure(hand, false)` |
| `fire_fizzle`, `energy_empty` | A cast that could not be paid for | `Fizzle(hand)` |
| `fire_hit_armour`, `fire_hit_heavy`, `fire_hit_guard` | Landing: gets in; bites hard; caught | `Landed(weight, onGuard)`, `Finisher()` |

## The player, the rules and the place

| Cue | Moment | Call |
| --- | --- | --- |
| `mark_one`, `mark_two`, `mark_three`, `mark_four` | A mark lights: as many strokes as marks | `Marks(count, spent)`* |
| `mark_lost` | A mark goes out | same, `spent` false |
| `fire_draw` | Loop: drawing energy, a slow breath that deepens | `DrawStarted()` |
| `draw_step` | A step drawn, four notes climbing | `DrawStep()` |
| `draw_full`, `draw_broken` | Nothing more to draw; broken off by a blow | `DrawFull()`, `DrawEnded(broken)` |
| `energy_low` | Energy falls below a quarter | `Energy(share)`* |
| `choose_bolt`, `choose_stream`, `choose_great`, `choose_spell`, `choose_ward` | A hand is given: the element, a spell that pours, one that gathers, one that strengthens, a ward | `Choose(hand, kind)` |
| `sidestep`, `duck`, `step_back` | The player's feet | `Steps(step)` |
| `player_hurt` | A blow lands | `BlowHit()` |
| `player_ward_break` | The player's guard goes | `GuardBroken(whose)` |
| `near_death` | Loop: the heart, below three tenths of health | `Health(share)`* |
| `ambience_ravine` | Wind, fire, something settling far off | `Begin(element)` |
| `music_low`, `music_pulse`, `music_strain`, `music_edge` | Four layers that come in one by one as a guard wears thin or health runs out | `Tension(tension)`* |
| `victory_ending`, `defeat_ending` | After the last blow | `EnemyDies()`, `PlayerDies()` |

## Wiring

`DuelFeedback` makes these calls by itself when the enemy is the Ash Revenant. A cast is heard twice, leaving
the hand and landing, each from its own event. `CasterSoundTests` holds this table against whole duels.

| Event | Call |
| --- | --- |
| `CastReleased` | `Bolt`, `Shape`, `Great`, or `Cut` when it is the weapon; a gathered spell was heard at `SpellCast` |
| `CastLanded` | `Landed`; nothing for the held cut, whose landing is `Shatter` |
| `SpellCast` | `Spell(hand, slot)`; nothing for a pour |
| `SpellLanded` | For a pour `PourStep`, with `GuardMends` when the guard rose, and `PourBurst` for its last burst; otherwise `Landed`, if it did damage |
| `StreamStarted`, `StreamEnded` | `Stream(hand, on)`, and `Fizzle` when it could not be paid for |
| `CastEnded` | `Gather(hand, 0)`, and `Fizzle` when it could not be paid for |
| `Finisher` | `Finisher`; only `Staggered` after a great cast, which has bitten as hard already |
| `SpellChosen` | `Choose(hand, kind)` |
| `WeaponConjured`, `WeaponFading`, `WeaponDropped` | `Conjure`, `WeaponThin`, and `Shatter`, `Dissipate` or `Conjure(hand, false)` |
| `ChannelStarted`, `ChannelStep`, `ChannelEnded` | `DrawStarted`, `DrawStep` and `DrawFull`, `DrawEnded(broken)` |
| `StatusChanged`, `StatusSpent` | `Marks(count, spent)` |
| `TemperChanged` | `Heat(heat)`, or `WhiteOut(left)` when the top stage ran out |
| `TelegraphStarted` | `BlowStarted`, `ShardStarted` for a thrown one, and for the first blow of a rush see below |
| `EnemyChanged`, `PunishAnswered` | `Changes`, `EnemySlips` |
| `PlayerJabHit`, `PlayerSlashHit`, `PlayerHeavyHit`, `AttackDeflected`, `CounterHit` from a caster | Nothing: they would say a cast or a parry again |
| Each frame | `Gather(hand, charge)`, `WeaponLeft`, `Ward`, `Energy`, `Health`, `Tension`, `Breathes`; `WhiteEnding` one second before white flares out, but not when it is cooling first |

**The rush.** Drawing before an enemy that waits provokes it, so `Rushes` begins with `ChannelStarted`. The
blow it carries gathers in its own way for the last 0.45 s before contact.

**Its feet.** Whoever moves its body calls `Walks(clip, from, to, near)` each frame, with the clip's name and
the two seconds of it that the frame went between; `near` is 1 in reach and 0 where it stalks. The approach
may run backwards. The seconds at which a foot falls are in `StageSounds`: `ash_revenant.json` has the clips'
lengths but no footfalls, so they come from the keys in `tools/art/blender/revenant_motion.py`. The rush has
its running feet in `gather_rush`, so its clip adds none. Nothing makes this call yet.
