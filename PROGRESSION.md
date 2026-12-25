# Project Fenrir: Power Progression, the Path

Status: draft. Nothing here is built, and no number here has been measured in a fight. It is written for the
three-dimensional duel in which the player is a caster (`SPELLCASTING.md`); energy, marks, tempers, openings and the
conjured weapon mean what they mean there. One clean hit is about a fifth of the player's life.

Fixed by the owner: after each choice the player sees the next three paths and nothing beyond them; the choice is
final, and the two not taken are gone with all that lay behind them; the skills are absurd and belong to this game
only. Everything else here is a proposal.

---

## 1. The idea

1. When you have done something you had never done before, three doors open, and you walk through one.
2. Each door teaches your element one impossible thing, and names what that thing will cost you.
3. The other two close for good, with everything that lay behind them, and nobody will ever tell you what that was.
4. Nine times in the life of a character you choose like this; there is no map, no way back and no second chance.
5. No door makes you stronger by a number: each one changes what you dare to do in a fight.

### Why such a path exists

Every Awakening gives an element, and the world holds that this is all a person is. The Fenrir Principle says
otherwise, and the path is built out of its three sentences:

| The Principle | In the game |
| --- | --- |
| Fate determines your beginning | The element, given once, locked |
| Choice determines your evolution | Nine doors, each final |
| Mastery determines your destiny | A door opens only for something proven, never for something repeated |

Others walked before Fenrir. The world has forgotten them; the Doctrine kept their names. Behind every door stands one
of these predecessors, and the skill is what they had become when their path ended. The player learns what they knew,
not how it ended for them.

### The scene

The fight is over. In every place there stand three frames of black stone without walls, which the player has walked
past until now. The grey light drops a little. The hands, still raised, stop obeying: the element leaves them, runs
over the wet rock and fills the three frames.

**Seen.** In each frame stands somebody, seen as the player sees themselves: two bare forearms, the same element, one
enemy made of ash. Each does their one thing, once: swallows a blow, leaves a sword standing in a chest, keeps still
while their shadow fights. Whoever steps closer reads two sentences in plain words, what it does and what it costs, and
one line that hints at where it goes on. No icon, no rank, no number that needs explaining, and no word about why this
door is here.

**Heard.** Three fires, three waters, three stones or three winds, each breathing differently. Near a frame the other two
grow quiet, and one voice says one sentence of its own.

**Done.** The player stands before a frame, presses and holds. The hand goes in, slowly, for two full seconds, and it can
be drawn back until the very end. This is the only confirmation. A tap or an accident can never choose. The doors do
not hurry anyone: they wait, saved exactly as they are, and quitting does not change them.

**Lost.** When the hand closes, the other two look up. They see the player for the first time. Then the element goes out
of their frames, one voice breaks off in the middle of its sentence, and it is dark there. In the journal stand three
names; two are scored through until nobody can read them. The game never says what else was behind them.

**Learned.** The one who remains steps out of the frame as the ash enemy and throws one harmless string, so that the new
thing can be tried once. The next real fight is the lesson.

The hint is one of seven lines, chosen by the kind of thing the door leads to (its "seat", below), so it is always true:

| Leads to | The line |
| --- | --- |
| Hand | Further in, two hands were not enough for them. |
| Guard | Further in, they stopped stepping aside. |
| Breath | Further in, somebody is counting what is left. |
| Blade | Further in, something lies on the ground that was once held. |
| Ground | Further in, the place itself takes a side. |
| Blood | Further in, it stops being free to be hurt. |
| Echo | Further in, everything happens twice. |

---

## 2. How the next three doors are picked

### What a skill carries

| Tag | Meaning |
| --- | --- |
| Element | One of the four, or none: the shared pool |
| Depth | One, two or three: a habit changes; the body gives something up; a rule of the fight is gone |
| Seat | The part of the fight it lives in: hand (casting), guard (answers to blows), breath (drawing and energy), blade (weapon), ground (place and distance), blood (life and death), echo (time and order) |
| Building block | What the rules need for it; section 7 |
| Turn | A second door that exists only for someone who holds the skill: the same skill, stranger. Every element skill of depth one and two has one |
| Leads to | Skills this one can call to the next choice |
| Trait | Only in the shared pool: which hidden trait can open it |
| Vow | It takes a move away for good |
| Move | Only some: the construct the skill is cast with, which is learned with it (section 5) |

### Three doors, three reasons

The three stand in random order, and it is never said which is which.

1. **Deeper.** The turn of the last choice, or a skill it leads to. If both have been shown already, the turn of
   something carried longer.
2. **Wider.** What the element wants: a skill of the present depth on a seat the path does not have yet.
3. **Truer.** How the player really fought. The game looks at which hidden trait stands highest above neutral at that
   moment and opens that trait's skill from the shared pool; if it has been shown or does not fit beside the other two,
   the next trait's. Nothing is written down and nothing is said.

Choices one to three are depth one, four to six depth two, seven to nine depth three. A lead may open one depth early,
at the third and the sixth choice. The first choice has nothing to go deeper into and shows two wider doors.

### What always holds

- A door that has been shown is spent. Taken or refused, it never returns.
- What lies behind a refused door is gone too: its turn, and every strange door that needed it. A skill it would have led
  to can still be reached by another way, as long as it has not itself been refused.
- Three doors always lie on three different seats, so they are never three versions of one thing.
- At most one of the three is a vow, and its door says "for good".
- No door is shown that would kill a skill already held, or be paid for by it (the list below).
- The three are drawn from a seed of their own, made with the character and kept in the save. They are fixed and saved
  before they are shown.
- If a rule cannot be met, it gives way in this order: something left over from an earlier depth, something one depth
  ahead, the turn of something carried, a second shared skill. The seats, the vows, the list below and "never twice"
  never give way.

### Why the pool is larger than eighteen

Nine choices of three doors that never return are twenty-seven different doors. Eighteen skills cannot fill them. So
each element has its eighteen skills and twelve turns, and all four share twenty that belong to the person rather than
the element: fifty doors for a path that shows twenty-seven, and two more behind a strange order.

`tools/offline/check_progression.py` reads the pools out of this document and walks every order of choices, 19,683 for
each element, under eleven ways of playing: each trait always on top, and one that changes at every step.

| Checked | Result |
| --- | --- |
| Orders that ever come to fewer than three valid doors | None |
| Finished paths walked | 4,330,260, over five path seeds for each element, and 80,000 blind ones with a seed each |
| Choices at which a rule had to give way | 8 to 17 in 100, by element; most in Air |
| Own skills of the element that one path shows | 14 to 15 of 18 |
| Doors that show the trait standing highest at that moment | 70 in 100; otherwise the next one |
| What two characters of one element, both choosing blindly, have in common | 18 of 27 doors seen, 2 of 9 skills held |

The first version of the rules failed this check: about one Air path in 150 came to a last choice without a third door.
The last two steps of the order in which rules give way were added for that. The check walks many seeds, not all.

### Skills that never meet

- **One Breath** never meets **Eat the Fire Back**: without drawing it would be dead.
- **One Breath** never meets **Let It Finish**: the pause it wins is for drawing.
- **Candle Sword** never meets **Leave It In**: one burns by time, the other by blows.
- **Nobody Dies at Flood** never meets **Stopped Tide**: on a flood that stands still nobody would ever die.
- **Nobody Dies at Flood** never meets **Walk Away**: the last drop cannot be both held and let go.
- **Never Step Again** never meets **The Statue You Were**: it has to be stepped out of.
- **Never Step Again** never meets **The Ground Steps for You**: both want the same keys.
- **Stone Seed** never meets **Sediment**: both want the same light casts.
- **Hollow** never meets **Weigh Less**: its price is a guard that slides, and there is no guard.
- **Hollow** never meets **Drop Your Guard**: there is none to drop.
- **The Great Nothing** never meets **Upside Down**: it gives up the great cast that turns the room.
- **Silence** never meets **Nobody Home**: an enemy that hears nothing cannot strike at sounds.

### The strange order

Two skills in each element open only if one was taken before another and a third was refused. When that has happened, the
strange door takes the place of the wider one at the next choice, once. Nothing announces it. A player who chooses
blindly is shown a given one about once in twenty to fifty-five characters.

---

## 3. The pools

### Laws every skill obeys

1. Energy comes back only by drawing, standing still. No skill gives it in any other way; some change what drawing does.
2. A conjured weapon always has a limit and always costs its energy.
3. One element. A skill bends it and never adds another.
4. Every press does something. Where a skill takes a move away, its key gives the nearest move that is left, and the door
   says which. A burnt hand that is held throws a bolt.
5. Every blow keeps a whole warning, never shorter than the shortest fair one (0.35 s), that can be read by eye alone.
6. No new button. A skill lives in the moves the hands already know.
7. Blood comes back only from the last exchange.
8. Prices are counted in hits, energy, marks and seconds. No skill is a bonus in percent, and none changes the enemy's
   life or its rating.
9. Every state is seen in the hands, on the enemy or on the ground. No new bar.

How skills meet:

- Two rules that make a hit worse do not multiply: the worse one counts.
- Two rules that make an opening longer do not add up: the longer one counts, and no opening lasts longer than two.
- An opening made by a skill, rather than by wearing the guard down, is followed by at least one whole string before a
  skill can make another.
- The enemy bears four marks at most, and no cast ever counts more than eight.
- On a clean hit: first what stops it, then what moves it elsewhere, then what it costs.
- When a fight is won, debts and waiting wounds are collected after the win, and Funeral does not protect from them.

How to read an entry: the name; in brackets its seat and its building block; what it does; its price; the moment it changes
a decision; its turn, with a price of its own or a harder version of the same; the move it is cast with, if it teaches
one; what it leads to.

### Fire: what will you feed it?

Heat is the heart of it. Fire is appetite: every skill burns something that was yours.

#### Fire, depth one

**Swallow** (guard, store). A blow you parry goes down your throat instead of aside, and your next pour breathes it out on top of its own fire. **Price:** kept longer than three seconds, it burns you for half a clean hit. **When:** you parry the first blow of four and must carry it through the other three, or let the parry go and stay safe. **Turn, Second Stomach:** you can hold two, on one clock; raising the guard while full spits both on the floor. **Leads to:** Debt, Eat the Fire Back.

**Afterburn** (echo, echo). Your shadow repeats every cast one second after you, as a light cast, whatever it was. **Price:** it repeats your mistakes as well: the enemy counts its casts as yours, slips the repeat and knocks the third away. **When:** you want to flick once more at an idle guard, and remember that you have in fact flicked twice. **Turn, Longer Shadow:** it waits for you to duck and then throws your last three casts together; duck in fear and they are gone. **Leads to:** Slow Match, Third Hand.

**Debt** (breath, debt). You can cast with energy you do not have, down to a hundred below nothing. **Price:** what you have not drawn back when the fight ends is taken in blood, one clean hit for every fifty, and it can kill you over the body of the enemy. **When:** the guard breaks and your hands are empty. **Turn, The Ledger Burns:** while you owe, a clean hit adds fifty to the debt and leaves your body alone; past a hundred, all of it falls due at once. **Leads to:** Swallow, Cauterise.

**Floor of Coals** (ground, floor). A falling sweep spills coals on the side of the hand that threw it. The enemy will not cross them: its next string cannot begin from that side. **Price:** you cannot cross them either; stepping there costs half a clean hit until they die, after two strings. **When:** you choose which side of the fight to close, knowing which step you will miss. **Turn, Swept Up:** a sweep across lifts the coals into the enemy as two marks, and leaves your hands cold. **Leads to:** Candle Sword, The Burning Doorway.

**Candle Sword** (blade, now). Your greatsword no longer wears out with cuts. It burns down: twelve seconds from the moment it is lit, whatever you do with it. **Price:** it burns while you duck, wait and doubt; the last inch can still be shattered, and one moment later there is nothing. **When:** you light it before the guard breaks, and gamble on when that will be. **Turn, Pinch the Wick:** a step back puts it out with its seconds kept, and only a parry lights it again; until then you hold a hilt. **Leads to:** Floor of Coals, Its Own Blade.

**Slow Match** (hand, store). A bolt thrown during a string does not strike. It sticks to the enemy as a lit fuse, three at most, and all of them go off when its guard breaks. **Price:** a fuse wears nothing, so it delays the very break it waits for; a clean hit on you puts all of them out. **When:** a gap in a string is wide enough for one cast: flick for wear and a mark, or tap for later. **Turn, Short Match:** a parry sets them all off at once, guard or no guard, each wearing it like a flick. **Move:** Cinder Bow; its three arrows are the three fuses. **Leads to:** Afterburn, Burnt Bridges.

#### Fire, depth two

**Third Hand** (hand, body). A hand of flame grows beside your two and holds a third spell. The moment a guard breaks it casts, with your energy, because it wants to. **Price:** it does not ask what you were saving for; the only word it knows is a duck, which makes it wait for the next opening. **When:** the guard is about to break, and you have one second to decide whether to duck at nothing. **Turn, Spite:** it stops waiting for openings and casts the instant a clean hit lands on you, whatever is in front of it. **Leads to:** Burnt Bridges, Burn the Daylight.

**Cauterise** (blood, body). Draw within a second of being hit and you press the flame to the wound: the blood of that hit comes back. **Price:** one hand is burnt shut until the guard next breaks; holding it throws a bolt and nothing more. **When:** right after a mistake: your life, or your left hand? **Turn, Stumps:** you can burn both hands shut, one hit each; with no paid spell left, every parry wears the guard like two. **Leads to:** Eat the Fire Back, Funeral.

**Eat the Fire Back** (breath, now). When you draw beside an open enemy you draw from its marks: each half second eats one, and each is worth the last and largest step of drawing. **Price:** eaten marks are gone, and with them most of what a pour would have done. **When:** four marks, an open enemy and no energy: burn it now with the little you have, or eat and be rich for the next exchange. **Turn, Nothing on the Plate:** eat all four in one sitting and its next string cannot change its ending halfway. **Leads to:** The Burning Doorway, Burn the Page.

**Burnt Bridges** (echo, oath). A finisher no longer ends an opening: it tears a second, shorter one behind it. **Price:** each of the four ways to sweep can do this once a fight, and a way that has done it can never finish again in that fight. **When:** the first opening comes and you must decide which of your four bridges is the cheap one. **Turn, The Last Bridge:** with all four burnt, your next great cast finishes in every way at once, and your hands stay cold until the fight is over. **Move:** Crown of Coals; four coals circle your palm, one for each way, and each finisher sends one in. **Leads to:** Its Own Blade, All of It at Once.

**Its Own Blade** (blade, foe). Shatter your weapon on an enemy and the next one you conjure is the enemy's own: its reach, its weight, five cuts, and its guard does not know how to stop it. **Price:** it picks up what you broke. Until your five cuts are done its blows burn, and each clean hit puts out two marks. **When:** your sword is on its last cut: shatter it and arm you both, or let it go out quietly. **Turn, Return to Sender:** shatter its blade on it as well and it fights bare-handed for two strings, shorter and much faster. **Move:** Chain Lash; the links coil round its weapon and come back in that shape. **Leads to:** Burnt Bridges, Leave It In.

**The Burning Doorway** (ground, floor). A step back at white heat leaves a wall of fire between you. The enemy must leap through it to reach you, and arrives alight with one mark. **Price:** nothing of yours crosses it either, for three seconds, except a great cast; and the leap is its fastest blow. **When:** you are hot and empty, and three seconds of drawing cost you three seconds of white. **Turn, Take the Door With You:** a great cast through the wall carries the wall along, and the marks it spends are lit again behind it. **Leads to:** Cauterise, One Breath.

#### Fire, depth three

**Funeral** (blood, oath). Killed, you fight on for ten seconds as fire. Win in that time and you live, with the last drop. **Price:** the pyre is built in advance: from now on you live through one clean hit less in every fight. In those ten seconds you cannot draw, and every clean hit burns two of them away. **When:** the blow lands, and you have ten seconds, whatever energy you kept, and no reason left to be careful. **Leads to:** Burn the Daylight, Leave It In.

**Burn the Daylight** (hand, omen). Once a fight, a great cast can be paid with the light of the place instead of energy. **Price:** the light does not come back until the fight ends: every later blow is lit only by its own ember. The warning is as long as before, and all of it is there, but nothing else is. **When:** the guard is broken, you are empty, and the enemy still has half its life in the dark ahead of you. **Leads to:** Funeral, Burn the Page.

**One Breath** (breath, oath, vow). You give up drawing for good. You enter every fight with two full breaths of energy instead of one. **Price:** when they are gone they are gone; the rest of that fight is free casts, parries and whatever you kept. **When:** the first opening of every fight, for ever: how much of a life do you spend on a beginning? **Leads to:** Funeral, All of It at Once.

**Burn the Page** (guard, foe). A blow you parry at white heat is burnt out of the enemy's memory: it never throws that blow again in this fight. **Price:** its strings close over the gap, so the blow after it follows sooner; two pages a fight, and the parry spends all your heat. **When:** you know which blow is killing you, and must wait for exactly that one, white, without flinching. **Leads to:** All of It at Once, Leave It In.

**All of It at Once** (echo, store). Nothing you cast into an opening lands while it is open. As it closes everything lands together, as one finisher. **Price:** use the same cast twice in it and the whole of it is ash; be hit before it closes and it is ash too. **When:** you have four different things to throw, two seconds, and nothing yet to show for it. **Move:** Forge Hammer; it grows above your joined fists with every cast you put into it, and falls once. **Leads to:** Burn the Page, Leave It In.

**Leave It In** (blade, store). A held cut leaves the weapon standing in the enemy. Every blow the enemy throws then costs it a cut and the weapon one use; at the last use it shatters by itself. **Price:** that hand stays empty as long as the weapon stands there, bolts only, and only an enemy that is attacking you drives it deeper. **When:** the enemy is about to begin its longest string and you have one second to give your weapon away. **Move:** Furnace Spear; the sword draws out long as it goes in. **Leads to:** Burn the Daylight, Burn the Page.

#### Fire, behind a strange order

**The Arsonist** (echo, echo). Your shadow picks up the sword you shattered and fights on the enemy's far side. Every second string goes to it instead of you. **Price:** it is still your shadow: struck twice, it comes home, and the next clean hit on you counts as two. **When:** a string goes the other way, and you choose between using its back and ending the string before your shadow falls. **Opens:** Afterburn, then Its Own Blade, with Slow Match refused.

**One Flame** (blood, foe). Your heat and the ember in the enemy become the same fire. When you go white, so does it: both strike hardest, both guards take least. **Price:** it does not cool because you are afraid. **When:** one more parry would make you both white, and only one of you knows what is coming. **Opens:** Swallow, then Burn the Page, with Debt refused.

### Water: what comes back?

Tide is the heart of it. Nothing done in Water is over: it goes out, and the only question is when it returns, and to whom.

#### Water, depth one

**Borrowed Blow** (guard, store). A perfect guard keeps the blow whole, with its side and its weight. Your next sweep in that same way is that blow. **Price:** it goes only the way it came; a sweep in any other way lets it run out through your fingers. **When:** you hold an overhead in your hands and the enemy opens for a flick from the left. **Turn, Its Own Voice:** the enemy cannot guard its own blow, but it hears it: its next string begins with the one you gave back. **Leads to:** Unbroken, Overfull.

**What Went Out** (echo, echo). A cast that is stopped or slipped on the ebb is not lost. When the flood comes it returns through the hand that threw it and goes out again by itself. **Price:** it returns whether it suits you or not, and washes away whatever that hand was gathering. **When:** on the ebb you throw at a guard you know will stop you, and count how many are out there. **Turn, The Seventh Wave:** nothing returns until seven are out, and then all seven do; a clean hit starts the count again. **Leads to:** Ankle Deep, Upstream.

**Unbroken** (hand, oath). Cast left, right, left without a pause and it is one stream. The eighth cast of a stream carries all the others and throws the enemy out of whatever it was doing. **Price:** half a second of hesitation breaks it, and the water falls back on you: your next paid cast is slow to rise. A parry keeps the stream; a guard ends it. **When:** you are at six and a blow comes that would be easier to guard. **Turn, Both Banks:** evasions no longer break it, but the enemy no longer waits for you while it runs: no pause between its strings. **Leads to:** What Went Out, Kept Below.

**Drawing Near** (breath, foe). When you draw on the ebb you draw the enemy in as well, one step for each half second, in place of its rush. **Price:** what arrives is an enemy in reach, and you are kneeling in front of it. **When:** you need two more half seconds and it needs only one more step. **Turn, Down the Drain:** let go in the instant it arrives and it falls past you, open; one beat late and the blow it brings is a heavy one. **Leads to:** The Slow Leak, Same Water.

**Ankle Deep** (ground, floor). Every paid cast leaves water on the floor, and it rises: ankle, knee, waist. At the knee nobody rushes and nobody steps back; at the waist nobody ducks and no blow comes low. **Price:** the water does not take sides. A key whose move is drowned gives a guard instead. **When:** its next string is the one you hate, and the depth of the floor decides whether it can be thrown at all. **Turn, Pull the Plug:** a great cast drains the floor at once and takes its feet from under it; the floor stays dry for the rest of the fight. **Leads to:** Drawing Near, Own Weather.

**The Slow Leak** (blood, debt). A clean hit no longer takes its blood at once: it runs out of you over the whole of the next string. A perfect guard in that time stops what is left. **Price:** left alone, the wound takes half as much again as the blow would have. **When:** you have just been hit, everything in you wants to step away, and only the hardest defence will do. **Turn, Bail Out:** while you leak, a paid cast pours the rest of the wound into the enemy's guard as wear; you lose the blood for certain. **Leads to:** Borrowed Blow, Same Water.

#### Water, depth two

**The Length of Water** (blade, body). Your blade has no length of its own: on the flood it reaches the enemy wherever it stands, on the ebb it is a knife, and a parry with the knife turns the tide. **Price:** a cut at the wrong distance spends two uses. **When:** you hold a knife, the enemy is stalking far away, and the next parry would make it a spear. **Turn, Between the Tides:** at the very turning the blade is both, and one cut then lands twice; a moment off and you drop it. **Move:** Surge Sabre; it swells and shrinks in the hand with the tide. **Leads to:** Upstream, What the Blade Left.

**Kept Below** (hand, store). A spell gathered on the ebb does not fade. It sinks, and rises by itself with the next flood. **Price:** until then that hand holds water and nothing else, and the spell comes up when the tide says so, open enemy or not. **When:** the ebb is nearly over and you guess whether the flood will meet a broken guard. **Turn, Two Below:** both hands can be kept under, leaving you nothing but your feet and your guard until the tide turns. **Move:** Tidal Bow; drawn under the surface, and the flood lets go of the string. **Leads to:** Own Weather, Let It Fight the Sea.

**Overfull** (guard, store). Every blow you guard fills you, and guarding costs you no blood while there is room. You hold three; your next paid cast pours them all out as wear. **Price:** a fourth spills you: your guard is thrown open and the string goes on. **When:** three blows guarded, a string of five, and no idea yet which of its two endings this is. **Turn, A Smaller Cup:** you hold only two, but when the tide turns they pour out by themselves, at no cost, towards the enemy. **Leads to:** Kept Below, Open Your Arms.

**Upstream** (echo, foe). Take the last blow of a string with a perfect guard and the river turns: the enemy throws the same string again, backwards. Answer that as well and its guard breaks. **Price:** every blow on the way back counts as two if it lands. **When:** the last blow is coming, and you decide with your guard hand whether this is over. **Turn, There and Back and There:** it runs a third time, forwards and without a pause; answer all three and the opening does not begin to close until you strike. **Leads to:** The Length of Water, First Wave Last.

**Same Water** (blood, foe). At four marks you and the enemy are one body of water. A clean hit on you throws its own guard open. **Price:** the paid cast that spends those marks costs you half a clean hit. **When:** you are tied, it winds up its smallest blow, and you wonder whether to let it. **Turn, Drowning Pair:** while you are tied neither of you can leave: no stalking, no stepping back, no pause between strings. **Move:** Harpoon; its line, taut between your chest and its own, is how you see that you are tied. **Leads to:** Overfull, Nobody Dies at Flood.

**Own Weather** (ground, omen). A great cast against a standing guard does not strike. It fills the place with mist for two strings, and in the mist the enemy does not see you draw and does not come for it. **Price:** eighty energy, and you do not see it either until it is in reach; each warning is still whole, but it is the first thing you see. **When:** you spend nearly all you have on the chance to sit down and draw it back. **Turn, Where the Splash Was:** in the mist it strikes at the side of your last cast, so a bolt from the left hand is an invitation. **Leads to:** Same Water, Stopped Tide.

#### Water, depth three

**Stopped Tide** (breath, oath). Once a fight, draw for two full seconds across a turning, and the tide stands still where it is until the end. **Price:** you live the rest of the fight in one half of yourself: all flood and no mending, or all ebb and no force. **When:** it turns in a moment, you are kneeling, and both halves are about to be a mistake. **Leads to:** What the Blade Left, Let It Fight the Sea.

**What the Blade Left** (blade, store). A blade that runs out does not vanish; it lies in the water. When the third of a fight runs out, all three rise for one cut together, and it lands as a finisher whatever the guard. **Price:** three conjurings are more energy than you own, so you must draw for this in front of it. A blade you shatter is not in the water. **When:** the second blade has one cut left and shattering it now would be so good. **Leads to:** First Wave Last, Open Your Arms.

**Nobody Dies at Flood** (blood, oath, vow). For good, in every fight: on the flood nobody dies. A last drop of blood holds, yours and the enemy's, until the ebb. **Price:** then it falls. Your strongest casts can no longer kill, and at the ebb the last drop kills whoever is down to it; if both are, you fall with it, and the fight is lost. **When:** one of you is on the last drop, the tide is high, and a perfect guard would turn it. **Leads to:** First Wave Last, Open Your Arms.

**Open Your Arms** (guard, body). A red blow, which no guard stops, can be met with a perfect one. You take it whole, its weight goes into the ground, and its arm goes with it: the guard is broken. **Price:** a moment early or late, it counts as two clean hits. **When:** it glows red, your feet already know the safe answer, and you stay. **Move:** Twin Hooks; they catch the arm as it arrives and bind it. **Leads to:** Let It Fight the Sea, Stopped Tide.

**First Wave Last** (echo, echo). The first paid cast of a fight goes out and does nothing. It returns once, when you are one clean hit from death, with every mark you have laid since. **Price:** the energy is gone from the first second, and if you are never in danger it never comes back. **When:** the fight has not begun yet and you are choosing the spell that will save you. **Leads to:** What the Blade Left, Nobody Dies at Flood.

**Let It Fight the Sea** (hand, foe). A great cast on the flood, thrown into a string that has begun, does not strike. It carries the enemy off, and the string is fought against the water: each remaining blow wears the enemy's own guard. **Price:** eighty energy and not one point of damage; thrown before the string or after it, it is only a wave. **When:** you recognise the longest string it has by its first blow. **Move:** Manta Fold; the wings close round the enemy and take it away. **Leads to:** Stopped Tide, Open Your Arms.

#### Water, behind a strange order

**The Other Shore** (guard, foe). Once a fight, at four marks, a perfect guard on the turning changes your places. For one string you throw its blows, each flick one of them, and it has to answer. **Price:** it answers the way you usually do, and what it answers it learns. **When:** you have its arms for five seconds, and it steps the way you always step. **Opens:** Borrowed Blow, then Same Water, with Overfull refused.

**Dry Season** (ground, oath). Your marks draw water out instead of laying it on. They no longer add to your casts; each one is a crack in the enemy's guard that never mends. **Price:** a paid cast is only itself from now on, and an ultimate, which drinks four marks, drinks your four best cracks. **When:** every fight, from the first mark: you are no longer building a wave, you are drying out a wall. **Opens:** Ankle Deep, then Upstream, with Own Weather refused.

### Earth: what do you refuse to move?

Root is the heart of it. Earth keeps things: blows, wounds, weights, places. Its skills are buried first and paid for when a foot is lifted.

#### Earth, depth one

**Stuck Fast** (guard, body). A blow guarded while you are deep sticks in your stone arm. The string ends there: the enemy has to pull itself free. **Price:** so do you: that hand can only throw bolts until it lets go, and all your root is spent. **When:** the third of five blows comes and you can stop the string, with the hand you meant to answer with. **Turn, Snap It Off:** a sweep across while it is stuck breaks the piece off; all its blows are shorter for this fight, and your stone arm is gone with it: until the next opening your guard key only ducks. **Leads to:** Waist High, Buried Blow.

**Stone Seed** (hand, store). A bolt at an idle guard sinks in and wears nothing. It is a seed: it grows by one ring for each string you live through without a step, and bursts out when the guard breaks, as heavy as its rings. **Price:** one step or one clean hit and it is dead. **When:** the seed has three rings, a sweep comes at your legs, and stepping back is the easy answer. **Turn, Orchard:** you can grow three at once, and now a duck kills them too. **Leads to:** The Well, Root It Too.

**Waist High** (ground, floor). A falling sweep raises a slab between you. No low blow passes it. **Price:** the enemy climbs it: its overheads come from higher and an ordinary guard no longer stops them. It stands until one red blow breaks it. **When:** the sweeps cost you your root, and you decide whether you would rather look up. **Turn, Kick It Over:** a paid cast while deep throws the slab at the enemy as well, wearing its guard like a great cast; it takes all your root and the wall. **Leads to:** Stone Seed, The Ceiling Counts.

**The Well** (breath, foe). Kneeling, you go on drawing past the fourth step without a pause, and every further half second gives as much as the fourth. **Price:** the well echoes. After one second it sends its rush, after two a rush of two blows, after three its longest string, begun beside you. **When:** you have enough, you know what more will cost, and you hear it start to walk. **Turn, Something Down There:** past the third second a hand of stone comes up and holds the enemy's foot for that string, and yours: a step comes out as a duck. **Leads to:** Stone Where It Hurt, Slow Heart.

**Sediment** (echo, store). Your light casts no longer wear the guard. They settle on it, layer on layer, and the tenth brings the weight of all ten down at once. **Price:** nine layers are worth nothing, and a clean hit on you shakes off three. **When:** you stand at nine. The next flick breaks its guard, so you wait for the moment, and it does not wait for you. **Turn, Fossil:** a tenth layer landed during a warning turns that blow to stone in the air; it hangs there while you work, and falls when you have finished. **Leads to:** Stuck Fast, Say Nothing.

**Stone Where It Hurt** (blood, body). Where a clean hit lands you turn to stone. An ordinary blow from that side cannot hurt you again in this fight. **Price:** a stone side cannot parry, and its hand is slow. **When:** you have to be hit by something, sooner or later, and could choose by what. **Turn, Statue:** hit from the left, the right and above, you are stone altogether: only red blows can hurt you, each counts as two, and your step keys only duck. **Leads to:** Sediment, Slow Heart.

#### Earth, depth two

**The Hammer Decides** (blade, body). Your hammer grows heavier for each blow you answer while holding it, and every cut lands with all of that weight. **Price:** after three it is too heavy to carry: a step means letting it go, uses and all. **When:** the hammer is at its best and a low sweep begins. **Turn, Leave It There:** a hammer you let go of stays on the ground between you, and the next time the enemy comes in with a rush it falls over it, open. **Move:** Boulder Maul; each answered blow adds rock to the head, and you see less past it. **Leads to:** Root It Too, Headstone.

**Buried Blow** (guard, store). A blow you guard goes into the ground under your feet and stays there. You can bury three. They come up together when you next lift a foot, in front of you if the enemy is in reach. **Price:** if it is not in reach, they come up under you. A clean hit wakes them too. **When:** three are buried, you want to step, and the enemy is one pace too far away. **Turn, Full Cemetery:** the ground holds six, and hums; the enemy no longer likes to come close and throws at you instead. **Move:** Stone Lance; every buried blow comes up as one. **Leads to:** The Ceiling Counts, Hammered In.

**Root It Too** (hand, foe). A paid cast that lands while you are deep grows into the enemy's feet as well. Neither of you can leave: no stalking, no rush, no sweeps, no steps, until a clean hit or a broken guard tears one out. **Price:** a step key gives a duck, and there is no pause left in which to draw. **When:** you are sure that you are better than it is from the waist up. **Turn, Tug of Root:** every perfect answer pulls its root by one and every clean hit yours; the first to three has the other open, and that can be you. **Leads to:** The Hammer Decides, Throw the Floor.

**Say Nothing** (echo, oath). For every whole string you answer without casting, your next paid cast lands as if the enemy bore one more mark, up to four beyond its own. **Price:** silence wears nothing but what your answers wear, and the guard grows back. A flick is speaking, even a parry. **When:** three silent strings, an opening too small, and one more string to reach four. **Turn, Say One Thing:** after four silent strings your next paid cast breaks a standing guard, and spends the silence doing it. **Move:** Millwheel; it grinds one turn behind you for each silent string, and rolls when you speak. **Leads to:** Buried Blow, The Statue You Were.

**The Ceiling Counts** (ground, floor). The rock above keeps count of every red blow and every great cast, whoever makes it. At the third it comes down on whoever is not rooted; the enemy is never rooted. **Price:** you sometimes are not either, and it asks about your feet at that instant and nothing else. **When:** two have been counted, it glows red, you are loose, and you need two blows' time to be deep. **Turn, Pillar:** if you are deep when it falls, you are what holds it up: no overhead can be thrown at you, and the first foot you lift lets it fall on you both. **Leads to:** Say Nothing, Never Step Again.

**Slow Heart** (blood, debt). You do not bleed while your feet stay. Up to three wounds wait. **Price:** a step brings them all at once, and so does a fourth. When the enemy falls they are collected too, though they leave you the last drop. **When:** three wounds are waiting, you have two left to live, and the only safe answer is a step. **Turn, Dead Weight:** each waiting wound makes your paid casts leave one mark behind, and with wounds waiting you cannot hold a guard: the key makes you duck. **Leads to:** Stone Where It Hurt, Winter Sleep.

#### Earth, depth three

**Never Step Again** (ground, oath, vow). You give up stepping for good. The three step keys now lean you left, right and back: a lean in the last moment beats a thrust or an overhead, and never costs root. **Price:** nothing but a downward parry or a perfect guard will ever again save you from a low sweep. **When:** every sweep, for ever. **Leads to:** Throw the Floor, Hammered In.

**Winter Sleep** (breath, oath). Once a fight you can kneel and turn to stone altogether. Nothing hurts you there, and you draw until you are full. **Price:** the enemy does not wait idly: its guard mends, your marks fall off, and it wakes you as what it becomes at half its life, whatever life it has left. After half its life, it wakes you with its longest string. **When:** you are beaten, and could have all your strength back against something worse. **Leads to:** The Statue You Were, Headstone.

**Hammered In** (guard, body). Every blow you guard drives you into the ground: knee, waist, chest. At the knee sweeps break on you; at the waist side blows pass over you; at the chest only an overhead or a red blow can reach you at all. **Price:** you cannot step or duck out of a hole: a key for either gives a guard, and in a hole you cannot draw. Only a great cast brings you out, and it takes the floor along into the enemy. **When:** you are waist deep, holding exactly eighty energy, and an overhead goes up. **Leads to:** Winter Sleep, Throw the Floor.

**The Statue You Were** (echo, store). Step out of a deep root in the middle of a gather and you leave a stone of yourself behind, still casting. The enemy strikes at it for one string; when it breaks, the spell goes off. **Price:** all your root and the whole cost of the spell, before anyone knows whether it falls for it. It believes in two statues a fight and walks past the third. **When:** you hold a gathered spell, it is not open, and both hands and feet want to be somewhere else. **Leads to:** Headstone, Hammered In.

**Throw the Floor** (hand, floor). A great cast while deep throws the ground itself, from the left or the right. Where it was there is a hole for the rest of the fight: nothing can come at you from that side. **Price:** nothing can step there either, and there is only one such hole in a fight, so choose. **When:** you decide which half of its blows you would like never to see again, and which half of your escapes. **Move:** Ridge Split; the crack opens between your feet and one side of it goes. **Leads to:** Never Step Again, Winter Sleep.

**Headstone** (blade, oath). Plant the weapon with its last use and it is a gravestone. Break the guard within three strings and the next opening is as long as two. **Price:** if you fail, the name on it is yours: the next clean hit counts as two. **When:** one use is left; you could shatter it for a sure thing. **Move:** Obsidian Axe; the hammer splits to glass as it bites the floor, and stands. **Leads to:** The Statue You Were, Throw the Floor.

#### Earth, behind a strange order

**The Ground Steps for You** (ground, body). You no longer step; you move the ground. A step key slides the enemy that way instead, in the middle of its blow, and the blow goes with it. **Price:** each slide costs all your root, and it lands where you put it: in reach. **When:** an overhead comes down and you may decide what it comes down on. **Opens:** Waist High, then Slow Heart, with The Ceiling Counts refused.

**Old Growth** (hand, store). A seed you do not harvest is not lost. It goes with you, and the next enemy you meet already has it, rings and all. **Price:** if you are hit there before its guard is broken, the seed is yours: it bursts in you, as heavy as it is. **When:** a fight is nearly won and you could leave the best of it standing. **Opens:** Stone Seed, then Say Nothing, with The Hammer Decides refused.

### Air: what is not there?

Current is the heart of it. Air is absence: a side that is not the side, a cast before its cause, a body that has already left.

#### Air, depth one

**Wrong Side of It** (guard, foe). A late evasion carries you around the blow, and the rest of the string comes at you mirrored: left is right. The enemy, turned about, cannot change its ending. **Price:** you know its strings by heart, and every one of them is now wrong. **When:** you know this string, and must decide whether you know it well enough to read it in a mirror. **Turn, Behind It:** do it twice in one string and you stand behind it; the remaining blows go at nobody, and its next string starts without a pause, from either side. **Leads to:** Throw Nothing, Nobody Home.

**Throw Nothing** (hand, omen). A gathered spell that you drop with an evasion is thrown all the same, only there is nothing in it. The enemy defends against it, and its next string starts late. **Price:** you pay for the nothing in full. **When:** a spell is ready, the opening is gone, and you ask what an empty hand is worth. **Turn, The Third Lie:** after two nothings the third cast, a real one, is not believed and passes its guard; from then on it believes nothing you leave empty. **Leads to:** From Where You Were, Effect Before Cause.

**Take Its Breath** (breath, foe). Begin to draw inside a warning and you take the breath it was winding up with: that half second counts as the fourth step of drawing. **Price:** without breath it cannot wait. The blow comes a beat sooner, never sooner than the shortest fair warning, and you are standing still in front of it. **When:** every warning of the whole fight is now also an offer. **Turn, Thin Air:** after the third breath taken, the air is gone for both of you: its strings are one blow shorter, and everything you pay, you pay twice. **Leads to:** Weather Vane, Winded.

**From Where You Were** (echo, echo). A light cast thrown just before an evasion goes off after it, from the place you left. The enemy has turned to follow you, so it lands in its side, with a mark, even between strings. **Price:** a cast left behind parries nothing. **When:** a blow comes, and the flick in your hand can be a parry now or a mark in a moment. **Turn, Three of You:** at full current your last three places cast together, and then you have no current at all. **Move:** Tempest Bow; the arrow flies from the string you have already let go of. **Leads to:** Weigh Less, Knot Two Blows.

**Weather Vane** (ground, floor). A sidestep sets the wind that way for two strings. Your casts from the side it comes from land at once; so do its blows. **Price:** the blows from that side come a beat sooner and those against the wind a beat later, and you have to know which are which. **When:** you sidestep to live, and notice afterwards what weather you have made. **Turn, Whirl:** two winds in a row from different sides meet in the middle and throw whoever is in reach out to range, open; if you have just cast, that is you. **Leads to:** Take Its Breath, Open Window.

**Weigh Less** (blood, body). Every clean hit knocks some weight off you, three at most: each lets one more evasion follow at once. **Price:** what weighs little cannot stand: a blow you guard sends you sliding out to range, and nothing you cast lights a mark from there. **When:** you have been hit twice, everything is easier to avoid, and you can no longer afford to stand your ground. **Turn, Feather:** at three you no longer touch the ground. No low blow finds you again in this fight, and every overhead counts as two. **Leads to:** Wrong Side of It, Winded.

#### Air, depth two

**The Blade Nobody Holds** (blade, body). Let go of your blade and it stays in the air where you left it, and cuts across every time you evade in a new way, one use a cut. Your hand is free. **Price:** evade the same way twice and it is you it crosses: half a clean hit. **When:** you have gone left, right and down; the blade hangs there, and the next blow is one that only left beats. **Turn, Two Nobodies:** a second blade can hang beside it, each with its own way that is forbidden to you. **Move:** Fan Blades; the vanes peel off your fingers and stay. **Leads to:** Knot Two Blows, Lend It the Blade.

**Effect Before Cause** (hand, echo). Your paid spell goes off the moment you press, and you gather it afterwards. **Price:** the gathering is owed: before the next string ends you must stand and hold it out in full. Break that off, or never do it, and the spell lands on you. **When:** the opening is a blink long: any other caster is too slow, and you only have to be still later. **Turn, On Account:** you can owe two and pay both in one long stillness. **Move:** Cloud Lance; it strikes first, and then winds itself together in your palm. **Leads to:** The Blade Nobody Holds, The Great Nothing.

**Nobody Home** (guard, omen). Answer a whole string with answers that are all different and the enemy loses you. It strikes at sounds until your next cast, and that cast lands as if it were open. **Price:** you lose yourself as well: you do not see your hands, so not your current, your energy or your blade. **When:** you are gone, you could cast now, or draw a little, if only you knew how much you have. **Turn, Not Even You:** you can stay gone through a second string if you make no sound; cast after that and it lands as a finisher, but that string is thrown at where you really are. **Move:** Kite Wing; it folds over you and there is only weather. **Leads to:** Open Window, Hollow.

**Knot Two Blows** (echo, foe). Duck in a gap of a string, when there is nothing to duck, and you take that beat out of it: the blows on either side come as one. **Price:** one answer beats both or neither; if it is the wrong one, both land. Two blows that no single answer beats cannot be knotted, and the duck is only a duck. **When:** you have read the string to its end and see that one step back would beat the next two. **Turn, Knot Three:** duck in two gaps running and three blows come as one. **Leads to:** Winded, Already Gone.

**Open Window** (ground, floor). A sweep across at full current opens a gap on that side for two strings. Whatever goes out through it has left the fight: thrown blows, marks, casts. A blow that you evade towards it pulls the enemy after it, open. **Price:** your own casts from that hand go out as well, and one of your marks with every string. **When:** a blow comes from the other side, and it would only take one step to the window. **Turn, Draught:** there are two windows; what goes out of one comes in at the other a second later, at whoever is standing there. **Leads to:** Nobody Home, Upside Down.

**Winded** (blood, debt). At full current a clean hit finds no body. It takes your breath instead of your blood: all your energy, whatever you had, and all your current. **Price:** if you had less than fifty it takes the blood as well. Either way you stand there with nothing. **When:** you are full, you hold eighty energy, and you are deciding whether this is a sword or a shield. **Turn, Catch It Again:** the breath hangs in the air until the next string ends; draw in that time and the first half second brings back half of it. **Leads to:** Effect Before Cause, Silence.

#### Air, depth three

**Upside Down** (ground, omen). A rising great cast stands you on the ceiling. Its overheads come up from below, its sweeps come down from above, left is right, and it has no guard against anything from there: every flick wears it like a parry. **Price:** until your next great cast or the next clean hit, everything you have learned is the wrong way up. **When:** you are winning by habit, and wonder what you could do without it. **Leads to:** Already Gone, Lend It the Blade.

**Silence** (breath, omen). Once a fight, draw for two full seconds and you take the sound out of the place. It no longer hears you, so it never again answers when you draw. **Price:** your hands fall silent too: they no longer show your current or your energy, and you must count both yourself. **When:** you are at two, or was it three? **Leads to:** Upside Down, Hollow.

**The Great Nothing** (hand, oath, vow). You give up the great cast for good. Both hands held now open a nothing between you that eats whatever enters it, blows, casts and marks, for as long as you pay twenty energy a half second. **Price:** when you let go it closes, with the weight of all it has eaten, on everyone in reach. That includes you, unless you leave in the same instant. **When:** it has eaten three blows, you have twenty energy left, and both of you are in reach. **Leads to:** Hollow, Already Gone.

**Already Gone** (echo, omen). Evade before a warning has begun, in the last half second before it, and if that way would have beaten the first blow, the whole string is thrown at where you were. **Price:** if it would not have, the first blow finds you and counts as two. **When:** it stops stalking, it has shown you nothing, and you know. **Leads to:** Silence, Lend It the Blade.

**Hollow** (guard, body, vow). You give up the guard for good. The same key now makes you hollow for an instant: any blow at all, red ones too, goes straight through. **Price:** it takes your current with it, and whatever you were gathering. A moment early or late, and it is a clean hit and a half. **When:** every blow, for ever, that you were too tired to step away from. **Leads to:** The Great Nothing, Silence.

**Lend It the Blade** (blade, foe). Let go of the blade in reach and the enemy takes it. A blade of wind does not obey whoever holds it: for one string each of its blows goes the way you flick, and wears its own guard. **Price:** a blow you do not lead is a long, sharp blade in the hands of something that wants to kill you, and stepping back does not beat it. **When:** you have four cuts left, and it has five blows. **Leads to:** Upside Down, The Great Nothing.

#### Air, behind a strange order

**Wind With No One in It** (blood, oath). There is nobody left to hit. While your current moves, every blow passes through you and only takes a step of it. **Price:** when it is still, you are there, all of you, and one clean hit kills. **When:** one step of current is left, the string has two more blows, and you have already used both sides. **Opens:** Weigh Less, then Knot Two Blows, with Winded refused.

**It Breathes When You Do** (breath, foe). The enemy begins nothing while you do nothing. Hold your breath, still, five seconds at most, and it stands there. **Price:** the moment you move it begins two strings without a pause between them. Drawing counts as breathing. **When:** you need to look at it, really look, once. **Opens:** Take Its Breath, then Nobody Home, with Weather Vane refused.

### The shared pool: how you fought

These belong to the person and not to the element, so each works in all four and is shown in the matter of each. There are two for every hidden trait: an early one, and a late one that appears from the fourth choice on. They have no turns. The trait stands here for the builder only; nothing in the game ever names it.

**No Manners** (ground, foe; Aggression, early). A light cast thrown while the enemy draws off calls it straight back. A string begun like that has no fakes and no second ending. **Price:** there is no pause left: no breath, no drawing, no thinking, for as long as you insist. **When:** it turns away, you have it where you want it, and you have eleven energy. **Leads to:** Too Angry to Look, anything of the hand.

**Too Angry to Look** (blood, body; Aggression, late). A clean hit no longer knocks anything out of your hands: gather, pour and weapon go on. **Price:** nothing tells you any more how badly you are hurt. No colour, no sound, no bar. **When:** you have been hit three times, or four, and the pour is halfway. **Leads to:** No Manners, anything of the blade.

**Let It Up** (echo, oath; Mercy, early). Let an opening pass without touching the enemy and it does not forget: the next one lasts as long as both. **Price:** a whole opening, and a guard that must be broken all over again. A clean hit before then, and it has forgotten. **When:** it kneels in front of you, open, and you are nearly empty. **Leads to:** Walk Away, anything of the breath.

**Walk Away** (blood, oath; Mercy, late). When one light cast would kill it, you can lower your hands instead. Answer one more whole string without casting and it leaves. The fight is won, and what its last clean hit took from you is given back. **Price:** that string is its hardest, at the end of the fight, when you could already have won. The lord of a place does not leave. **When:** it is beaten, and only you know it. **Leads to:** Let It Up, anything of the ground.

**First Time for Everything** (hand, oath; Curiosity, early). The first time in a fight that you use any one thing, a way to sweep, a spell, a cut, the great cast, it lands as if the guard were open. **Price:** the second time it wears nothing at all. From the third on it is itself again. **When:** you still have four things it has never seen, and are tempted to repeat the one that worked. **Leads to:** Ask, anything of the ground.

**Ask** (guard, omen; Curiosity, late). Stand in reach for one full second with your hands down, and it shows you its next string, all of it, pale and quick, before it begins. **Price:** the first blow follows without a pause, and it does not show you which of the two endings it means. **When:** it stands there, you stand there, and you do nothing on purpose. **Leads to:** First Time for Everything, anything of the echo.

**Drop Your Guard** (guard, foe; Sacrifice, early). Lower a raised guard in the last instant before a blow and it lands clean, and the string ends there, with the enemy bent over its own blow and open. **Price:** one clean hit, every time, and you have about five. **When:** it is a long string, you have energy for one good cast, and nothing else is going to open it. **Leads to:** An Arm for an Arm, anything of the blood.

**An Arm for an Arm** (hand, foe; Sacrifice, late). Once a fight: a clean hit taken while you hold a paid spell burns out that hand, and the enemy's arm on the same side. No blow comes from there again. **Price:** neither does yours: that hand throws bolts until the fight ends, and there is no great cast with one hand. **When:** its left side has beaten you all evening, and a spell is ready in your left. **Leads to:** Drop Your Guard, anything of the blade.

**Stay** (ground, foe; Dominance, early). Three perfect answers running and the enemy does not dare to draw off: it stays in reach until it has landed a blow. **Price:** staying, it stalks no more and pauses no more, and the thing you have cornered is in the same corner. **When:** you have answered two perfectly and must decide whether you want the third. **Leads to:** I Say When, anything of the guard.

**I Say When** (echo, store; Dominance, late). Duck during an opening and it is over, because you said so. What was left of it is added to the next one, and never to more than that one. **Price:** a clean hit loses all you have saved. **When:** the guard breaks and you have no energy: strike a little now, or put the time away. **Leads to:** Stay, anything of the hand.

**Never Let Go** (hand, oath; Loyalty, early). From the third time you cast the same spell from the same hand, it leaves two of the marks where they are. **Price:** change the spell in either hand and this is over for the fight. And the enemy has learned your habit by then: it has an answer ready for the third time. **When:** the third cast is coming, it knows, and you have to break its answer first. **Leads to:** The One Who Died Here, anything of the breath.

**The One Who Died Here** (blood, echo; Loyalty, late). When you try a fight again, whoever you were last time stands beside you. The blow that killed them, they answer for you, once. **Price:** they take their share: you live through one clean hit less in that try. If the same blow kills you again, they do not come back. **When:** you know which blow is covered, and may be careless with exactly one. **Leads to:** Never Let Go, anything of the echo.

**Call It** (guard, omen; Wisdom, early). While it stalks, a flick into the empty air names the side of the next first blow. If you are right, that blow is parried before it lands. **Price:** if you are wrong, the hand you called with is out of place: it parries nothing in that string. **When:** it has begun with the left twice, and it knows that you know. **Leads to:** Bad Teacher, anything of the guard.

**Bad Teacher** (echo, foe; Wisdom, late). The enemy learns: punish two broken guards in the same way and it has an answer to the third. Now, if the third is something else, its answer goes into the empty air and it is open twice as long. **Price:** you have to teach it first: two openings spent on the same lesson. The trick works once for each lesson. **When:** a better cast is ready, and you throw the worse one again for the sake of the next. **Leads to:** Call It, anything of the hand.

**Other Side of the Room** (ground, foe; Exploration, early). Three different evasions in one string take you all the way round. On its far side is a place nobody has struck before: your first cast there lays two marks and cannot be guarded. **Price:** once for each fight, and from then on it turns with you: its first blow can come from either side with the same stance. **When:** two evasions are done and the third, the unnecessary one, would close the circle. **Leads to:** Souvenir, anything of the ground.

**Souvenir** (blade, foe; Exploration, late). Your conjured weapon takes the shape of the last kind of enemy you beat for the first time: jaws that close twice, a thrown splinter, a charge, a long slow blade. **Price:** you get its faults as well, and you cannot go back to your own. **When:** you choose which stranger to fight next, because you will be carrying it. **Leads to:** Other Side of the Room, anything of the blade.

**One More** (echo, debt; Recklessness, early). When an opening has closed you can still land one more cast, whole, as if it had not. **Price:** the first blow of the next string cannot be evaded, only guarded or parried, and you have a cast in your hands. **When:** always, and that is the trouble. **Leads to:** Bet You Can't, anything of the echo.

**Bet You Can't** (blood, oath; Recklessness, late). Flick at the enemy in the moment it begins a string, and the bet is on. Answer the whole string and its guard is broken. **Price:** any clean hit in that string counts as three. **When:** you have four hits left to live, or three, or two. **Leads to:** One More, anything of the blood.

**Let It Finish** (breath, oath; Patience, early). Answer a whole string without one cast and the pause after it is as long as the string was: a second for each blow. **Price:** no parry, no mark, and nothing thrown into its gaps. **When:** the string has begun, there is a gap you know, and you leave it alone because you need to breathe. **Leads to:** The Longest Second, anything of the breath.

**The Longest Second** (guard, omen; Patience, late). An answer given in the last tenth of a second makes the next warning one beat longer. **Price:** an answer given early makes it one beat shorter, down to the shortest fair warning. **When:** you see the blow, you know the answer, and you wait. **Leads to:** Let It Finish, anything of the guard.

---

## 4. When a choice comes, and how it sits with the rest

### What earns a door

A character has nine choices in all. A choice is earned by a first time, and by nothing else.

**First victories.** The first time each named kind of enemy falls: the Ash Wolf, the Flame Sprite, the Ash Revenant, the
Inferno Wisp, the Emberlord. Five, of which one is met only by going on through the night.

**Proven feats.** Each counts once for a character, in any fight against an enemy of at least the player's level:

| Feat | What must happen |
| --- | --- |
| Untouched | Win without taking a clean hit |
| Four answers | In one won fight, beat blows by evading, by guarding perfectly, by parrying and by ducking |
| Three whole strings | Answer every blow of three strings running |
| Never knelt | Win without drawing once |
| In its face | Draw for two full seconds while it is not open, and beat the rush that answers |
| The worse half | Take no clean hit from the change at half its life to the end |
| Three endings | End three openings of one fight with three different finishers |
| Above yourself | Win against an enemy two levels higher |

That is thirteen ways to nine doors. No single one is needed: who waits for dawn and never meets the Wisp, or never
learns to parry, still reaches the ninth. But the victories alone give five. The last four have to be proven, and a
player who proves nothing keeps a shorter path.

A second victory over the same kind gives nothing. A fight opens one choice at most; what was earned beyond that waits
for the next fight won, and is not lost. Losing takes nothing away. When the last door closes, the frames stay dark.

When new places are built, their enemies and feats join the list. The number stays nine.

### Four kinds of growth, each with its own question

| | Question it answers | Comes from | Lasts for |
| --- | --- | --- | --- |
| Element | What were you given? | The awakening | The character |
| Path | What have you chosen? | First victories and feats, nine at most | The character (question 1) |
| Level | How far into this run are you? | Every stage of the run | The run |
| Form, and its ultimate | What did your behaviour make of you? | The hidden traits, at a shrine | The run |

- **Level** stays small: a little life, a little weight behind a cast, and the core spells at levels 1, 3 and 5. It is
  what makes the end of a run different from its beginning.
- **Spells** are the material and skills are the grammar. A skill never replaces a spell. It changes when it goes off,
  what it is paid with, or what is left behind.
- **Form** changes what a spell is; the path changes how the element obeys. A form brings its passive, its changed spell
  and its ultimate, and is gone with the run. The next run can end in another form on the same path.
- **Traits** open one door in three at the moment of choosing and are read, not spent. As they start afresh in each run,
  the door follows how the player fights now.

### Enemies grow with the place

An enemy's level belongs to its place and never to the player. The path adds nothing to the rating in `COMBAT_MODEL.md`,
section 7, and the rating does not look at it. Further places answer a longer path with longer strings, better answers
and habits that ask about a particular seat: something that steals weapons, something that strikes whoever kneels.

So the first wolf stays the first wolf. Someone who comes back with six skills is meant to feel what has happened to
them. The hard fight is always ahead, at the edge of what has been reached.

What nine skills may be worth, to be checked in the simulator with the limits that forms already have:

| Check | Limit |
| --- | --- |
| One skill, played by a bot that ignores it, rating 7 | wins at most 5 in 100 more |
| One skill, played its own way, rating 7 | wins at most 15 in 100 more |
| One way of playing alone (only taps, only guard, only parries, only the weapon), with any skill, rating 4 | no more wins than now |
| A whole path of nine, played well, at rating 8 | no better than the same bot without a path at rating 7 |

If a skill breaks a limit, its price goes up. Its idea is not watered down.

---

## 5. The eighty moves

The owner supplied eighty named moves, twenty for each element. They are how the hands and the element look when something
is done, and they belong to four different kinds of growth.

| Tier | Moves | How they are learned |
| --- | --- | --- |
| Basics | 27 | Known from the first fight: the taps and flicks of each element |
| Core | 18 | Known from the start (the guards) or with levels (the paid spells) |
| Advanced | 19 | Through a door, each with one skill |
| Ultimate | 16, as twelve ultimates | One for each evolved form |

### Advanced moves come with a skill, never alone

A door that offered nothing but a bow would be a shop. So an advanced move is always the shape of an absurd skill, and
the skill decides how it is used. Nineteen of the ninety-two ordinary skills teach one. A move whose door was refused is
never learned by that character.

| | The move, and the skill that brings it |
| --- | --- |
| Fire | Cinder Bow: Slow Match. Crown of Coals: Burnt Bridges. Chain Lash: Its Own Blade. Forge Hammer: All of It at Once. Furnace Spear: Leave It In |
| Water | Surge Sabre: The Length of Water. Tidal Bow: Kept Below. Harpoon: Same Water. Twin Hooks: Open Your Arms. Manta Fold: Let It Fight the Sea |
| Earth | Boulder Maul: The Hammer Decides. Stone Lance: Buried Blow. Millwheel: Say Nothing. Ridge Split: Throw the Floor. Obsidian Axe: Headstone |
| Air | Tempest Bow: From Where You Were. Fan Blades: The Blade Nobody Holds. Cloud Lance: Effect Before Cause. Kite Wing: Nobody Home |

The construct is also how the state is read. The coals left round the palm are the finishers left; the line of the Harpoon
means "you are tied"; the turns of the Millwheel are the silent strings. The same holds for the guard, which in Fire
is a shield of layered flame before the forearm: a skill that touches the guard is seen in it. Second Stomach spits two
swallowed blows through the shield on to the floor, Overfull fills Water's shield blow by blow, and Stuck Fast leaves the
enemy's blade standing in Earth's slab.

### Ultimates belong to the form

One for each form, matched by what the move does and not only by its name:

| Form | Ultimate | Fit | The one thing it does that nothing else can |
| --- | --- | --- | --- |
| Inferno | Molten Ram | Strong | Drives the enemy back across the place. Each flick that follows without a pause drives it one step further; at the edge its guard breaks |
| Phoenix Flame | Ash Falcon, then Featherfall | Strong | The falcon circles through the next string and gains a feather for every blow answered. The second press brings them all down |
| Plasma | Pyre Gate | Weak | Two walls leave the enemy only its straight blows for two strings. A second flame that understands: it closes on the side the enemy tries first |
| Abyssal Current | Deep Bell, then Crush Depth | Strong | Under the bell every warning is a beat longer. The second press, exactly as the tide turns, brings the depth down |
| Tidal Wrath | Reef Serpent | Strong | The serpent bites into the weapon arm and stays: for two strings no blow comes from that side |
| Mirror Surface | Maelstrom | Weak | The next string goes round and comes back: each blow answered perfectly is one the enemy takes itself |
| Bedrock | Golem Shoulder | Strong | Walks into a blow, red ones too, at the instant it lands; blow and guard break together |
| Seismic | Twin Pillars, then Mountain Collapse | Strong | The pillars let no side blow through. The second press fells them, on whoever is between them |
| Verdant Growth | Shale Jaws | Weakest | The jaws grow out of the cracks and hold the enemy, for eight seconds at most, until the player's next cast |
| Galeform | Twin Funnels | Fair | For two strings no way of evading counts as used, and the current cannot be emptied |
| Tempest | Storm Cage | Strong | Closes round both: no stalking, no range, no pause, for two strings; every perfect answer wears like a parry |
| Whisper | Hollow Eye, then Skyfall | Strong | In the eye nothing begins for four seconds. The second press in the last moment brings the storm down; any cast before that brings it down on the player |

Where the match is weak: **Pyre Gate** is force, and Plasma is a form of insight, so it was given a decision to read.
**Maelstrom** is violence, and Mirror Surface gives back what it receives, so it was made to return blows; Reef Serpent
fits worse. **Shale Jaws** has nothing of growth in it, and the only cure is in how it is shown: ridges that grow slowly
like roots and hold rather than bite. If one new picture can be made, it should be this one.

### The proposed rules for ultimates, tested

The proposal: both hands, a full bar, four marks, the temper at its height, once in a fight, a long wind-up that a hit
breaks with everything lost, pairs with a second press, and never a way out of a lost fight. What a player would do with it:

| Abuse | Answer |
| --- | --- |
| The bar is full when a fight begins: four marks, and the ultimate opens every fight | Only after the enemy has changed at half its life |
| It is wound up inside an opening, where nothing can hit | The wind-up is three seconds and an opening 2.4. It has to be begun under blows, or finished under them |
| Long openings (Let It Up, Headstone, I Say When) shelter the whole wind-up | They may: they were paid for with an opening, a weapon or a risk. No opening lasts longer than two |
| Winding up is simply a gather, so one step carries it out of danger | It is dropped by any step, duck or guard, like a great cast |
| It is paid for with energy that was never there (Debt), or cast twice (Afterburn, What Went Out), or sheltered (Too Angry to Look, The Statue You Were, Effect Before Cause) | An ultimate belongs to the form and not to the path: no skill pays for it, copies, moves, delays or protects it |
| It is only the biggest number, so the right play is to save for it all fight | It strikes no harder than a great cast with four marks and never counts as a finisher. A great cast that finishes hits harder. What is worth saving for is the one thing it does |
| It rescues a lost fight | No blood, no safety while it winds up, not in the ten seconds of Funeral |
| The second press is a formality | Too early: only the first half happens. Too late: nothing more does. Both are seen |
| The enemy just stands there while it is prepared | It answers as it answers drawing: with its rush, the moment it notices |

"The temper at its height" needs one word for Water, which has no height: the flood. A tide stopped on the ebb therefore
means no ultimate for that fight, and Stopped Tide says so at the moment of stopping. The temper is judged when the wind-up
begins, or Fire's four seconds of white would never be enough.

A player who meets no signature stays unevolved and has no ultimate in that run. That is as it is today.

---

## 6. Three paths through Fire

These are not invented. The script gives exactly these doors for these seeds and choices, with three hidden traits taking
turns at the top. The doors stand in the order deeper, truer, wider; the player sees them shuffled. **Bold** is taken; the
rest are closed for good.

### The one who owes

Fights recklessly, hits first, takes blows for it. (`--walk Fire --seed 44 --style Recklessness,Aggression,Sacrifice`)

| | The three doors | Why this one |
| --- | --- | --- |
| 1 | **Debt**, One More, Swallow | Always one pour short when it mattered |
| 2 | **The Ledger Burns**, No Manners, Slow Match | A hit that costs energy instead of blood sounds like a bargain |
| 3 | **Cauterise**, Drop Your Guard, Afterburn | Debt leads here a depth early: another way not to pay in blood. Afterburn is gone, and the Arsonist with it |
| 4 | **Stumps**, An Arm for an Arm, Its Own Blade | Both hands may burn now |
| 5 | Eat the Fire Back, Too Angry to Look, **Third Hand** | If both hands are burnt shut, somebody has to cast |
| 6 | Burnt Bridges, **Bet You Can't**, The Burning Doorway | They were going to take the hit anyway |
| 7 | **Funeral**, Let It Up, Leave It In | Four hits to live from now on, and ten seconds after the last |
| 8 | **Burn the Daylight**, Walk Away, Burn the Page | One great cast that costs only the light |
| 9 | **Spite**, Ask, All of It at Once | The third hand strikes when they are struck |

**Who that is.** Someone who treats being hit as a way of casting. They bet on strings, take the blow, let the Third Hand
answer it, burn their own hands shut and parry with the stumps. They hardly ever kneel. Funeral is their second wind and a
trap as well: a debt is still collected after it, so whoever burns while owing wins the fight and dies of it.

### The one who edits

Watches, tries things, waits. (`--walk Fire --seed 6 --style Wisdom,Curiosity,Patience`)

| | The three doors | Why this one |
| --- | --- | --- |
| 1 | Candle Sword, First Time for Everything, **Swallow** | They parry well, and want more from it |
| 2 | Debt, **Call It**, Floor of Coals | They already know which blow comes first. Debt is refused, and a strange door begins to be possible |
| 3 | **Second Stomach**, Let It Finish, Afterburn | One blow held was easy. Two are not |
| 4 | **Eat the Fire Back**, Bad Teacher, Cauterise | Four marks are now a meal as well as a weapon |
| 5 | The Burning Doorway, Ask, **Its Own Blade** | They want to know what it is like to hold it |
| 6 | Burnt Bridges, **The Longest Second**, Third Hand | They answer late anyway |
| 7 | **Burn the Page**, No Manners, Burn the Daylight | A blow that is parried at white is never thrown again |
| 8 | All of It at Once, Drop Your Guard, **One Flame** | The strange door: Swallow, then Burn the Page, with Debt refused |
| 9 | **Return to Sender**, Let It Up, Funeral | Two pages gone from its memory, and now the blade as well |

**Who that is.** Someone who takes the enemy apart. They name its first blow, answer in the last tenth of a second, burn two
pages out of its strings and take its weapon. Then One Flame makes both of them white at once, and only one of them still
has all their blows. They live by parries, and one missed parry at white heat costs them more than anyone else.

### The one who builds

Patient, sparing, in command. (`--walk Fire --seed 67 --style Patience,Mercy,Dominance`)

| | The three doors | Why this one |
| --- | --- | --- |
| 1 | Candle Sword, Let It Finish, **Slow Match** | A bow whose arrows wait |
| 2 | Afterburn, First Time for Everything, **Floor of Coals** | One side of the fight closed, to think on the other |
| 3 | The Burning Doorway, **Let It Up**, Debt | The first opening they ever gave away |
| 4 | **Walk Away**, The Longest Second, Its Own Blade | They have let it up so often that they may as well let it go |
| 5 | Swept Up, **I Say When**, Eat the Fire Back | Openings can be saved now |
| 6 | Stay, Too Angry to Look, **Burnt Bridges** | Four finishers, each once |
| 7 | **The Last Bridge**, No Manners, Leave It In | A reason to burn the fourth |
| 8 | **All of It at Once**, An Arm for an Arm, Burn the Page | Everything in one blow |
| 9 | **Short Match**, Ask, One Breath | One Breath would have been the end of all this patience |

**Who that is.** Someone whose fights look like nothing is happening. Fuses stick, coals lie, an opening goes by unused, a
second is closed early. Then one opening as long as two comes, with four different casts inside it, and a hammer that falls
once. One clean hit in the wrong second turns a minute of work to ash. And now and then, at the very end, they lower
their hands.

**What the three show.** They began with the same six Fire skills of depth one. The first never saves anything, the second
plays the enemy more than the element, the third plays time. They share no skill at all.

---

## 7. What it needs

### As data

A skill is an entry in one file, beside the casting data, read by a parser that throws on bad content:

```json
{ "Id": "swallow", "Name": "Swallow", "Element": "Fire", "Depth": 1, "Seat": "Guard",
  "Vow": false, "Trait": null, "TurnOf": null, "Move": null,
  "LeadsTo": [ "debt", "eat_the_fire_back" ],
  "Opens": null, "Never": [],
  "Does": "...", "Price": "...", "Voice": "...",
  "Rules": [ { "On": "Parry", "Do": "Store", "Of": "Blow", "Most": 1, "Seconds": 3, "Else": "HitSelf", "Hits": 0.5 },
             { "On": "PourEnds", "Do": "Release", "As": "Pour" } ] }
```

- **On the character, in the save:** the path's own seed, the doors taken in order, the doors seen, the three standing open
  (if any), choices waiting, first victories, proven feats. This is a new save version. The seed must not be made from the
  slot's awakening seed, which never leaves the Keychain.
- **In the duel:** the list of held skills in `DuelSetup`, and events for every state that must be seen.
- **In the run:** a picker without engine code, tested as the script tests it, and the feats, which are read from the duel's
  events. The traits are read by the picker and not changed; opening a door sends no trait signal.
- **Each enemy** needs an entry for what it strikes with (jaws, splinter, horns, blade), for Its Own Blade and Souvenir.
- **Still to be written:** each predecessor's name and one sentence.

### Building blocks

The bracket after each skill names the block that carries it. Turns use the block of their skill.

| Block | What the rules must learn | Exists already |
| --- | --- | --- |
| now | Nothing: numbers and conditions on casts, marks, weapon and drawing | Yes |
| store | Keep a blow, a cast or seconds, and give them back on a signal | Marks and the kept input are close |
| echo | A cast that happens later without a press | Partly: flight times |
| debt | Energy or life below its line, collected on a signal | No |
| oath | A promise watched through a string or a fight, with its end good or bad | Partly: the combo and the death classes count such things |
| body | What a key gives, or what a hand can do, changes for a time | Partly: cast modifiers |
| floor | A state of the ground or of one side, for a number of strings | No |
| omen | What is shown before a blow, or of oneself, changes | No, and it needs the most work on screen |
| foe | The choice, order, direction or end of the enemy's strings changes | Partly: rushes, forks, learned answers |

Doors by block, turns counted: foe 31, store 22, oath 22, body 21, floor 15, omen 13, echo 11, debt 9, now 4. Foe, floor
and omen are the expensive ones. The others are mostly bookkeeping on
events the engine already sends.

### The six to build first

The six Fire skills of depth one, without their turns and without the shared pool:

| | Skill | Why |
| --- | --- | --- |
| 1 | Debt | The smallest change (energy may go below nothing, collected at the end), and it sharpens the oldest question in the fight: when to draw |
| 2 | Swallow | Makes the first blow of a string matter for the last. First use of store |
| 3 | Candle Sword | The weapon counts seconds instead of uses, and feels like a different weapon |
| 4 | Slow Match | A new use for a tap, the plainest move there is. A second kind of mark that waits for the guard to break |
| 5 | Afterburn | The most visible skill of all. First use of echo |
| 6 | Floor of Coals | The first thing that changes the place. First use of floor; it needs the enemy to choose strings by side |

Six skills are exactly two choices of three doors: the smallest build in which the owner can feel the closing of a door
and judge it. They lie on six different seats, and between them they need five of the nine blocks. Funeral and Its Own
Blade are the ones people will talk about, but they need two more blocks, oath and foe, and belong in the second build.

---

## 8. Questions for the owner

1. **Does the path belong to the character or to the run?** *Recommended: to the character, for good.* Forms already change
   with each run, and a choice that is undone by the next run is not a choice. Against it: only a new character sees other
   doors, and in one element that one meets about two thirds of the same doors again.
2. **May a door take a move away for good?** Four skills do: One Breath (no drawing), Never Step Again, Hollow (no guard),
   The Great Nothing (no great cast). A fifth, Nobody Dies at Flood, changes when anything can die. *Recommended: yes*, at most
   one such door in three, only from the seventh choice on, and always with "for good" on it. They are the doors people will remember, and the ones that
   can be regretted most.
3. **Are first times the only thing that opens a door?** Then the ninth door asks for four real feats, and some players will
   never see it. *Recommended: yes.* The alternative is to give the last doors for finished runs, which is repetition.

---

## 9. Against this design

Written as someone who wants it to fail, then answered. What changed is marked; what is still open stays open.

### What was wrong and was changed

| Objection | Change |
| --- | --- |
| Eighteen skills cannot fill twenty-seven doors that never return | Turns and the shared pool |
| The hidden traits hardly mattered: a shared pool of twelve in three depths showed almost everything to everybody | Twenty shared skills, two for each trait, in no depth but early and late |
| Some paths ran out of a third door at the ninth choice | Two more steps when a rule must give way, and a script that walks all orders |
| A Water skill that levelled both lives would have been the best heal in the game | Removed. Same Water ties the two together without giving blood |
| An Earth skill that hid the heart in the ground made a player who never moved immortal | Removed. Slow Heart only delays three wounds, and the fourth brings all |
| Debt could be paid off by a parry, which gave energy for defending | Removed: only drawing pays it back |
| Winded cost "all your energy", so a player kept five energy and was immune | Below fifty it takes the blood as well |
| Silence took away only sound, which is no price for someone playing with the sound off | It takes away the sight of current and energy in the hands |
| Dry Season ended the tide, and killed seven Water skills a player might already hold | It changes what marks do, and leaves the tide alone |
| Never Let Go spared all marks, so four marks fed every cast for ever | It spares two |
| Throw the Floor twice left no side to be attacked from | One hole in a fight |
| Winter Sleep, used after half its life, cost nothing | Then it wakes the player with the enemy's longest string |
| Headstone and Upstream made openings without an end | No opening lasts longer than two |
| Skills could hold the enemy open for ever (Drop Your Guard, Same Water, Upstream, Bet You Can't in turn) | After an opening made by a skill, one whole string must pass |
| Several skills quietly made a key do nothing | Law 4, and a named replacement for each |
| Ultimates made every fight begin with the same great blow | The rules in section 5 |

### Is there one best path?

The likeliest, by the size of what they give:

- **Debt with anything.** A hundred extra energy is two full pours for two clean hits, and good players have hits to spare.
  If the simulator agrees, the limit goes from a hundred to fifty before anything else is touched.
- **Same Water with Drop Your Guard.** Take a small hit on purpose and it is open. It costs a fifth of life each time and
  works at most every other string, so it should lose. It must be tried.
- **Say Nothing in Earth**, where silence is what a patient player does anyway. Its price is only time, and time is the
  cheapest price in a duel. The guard that grows back while silent has to hurt.
- **One More.** Its own text says that the moment is always. If players use it after every opening it is no decision, and it
  becomes once for each time the guard is broken by wear.

None of this can be settled on paper.

### Doors nobody would open

- **Sediment, First Wave Last and Throw Nothing** sound like losses. They pay late or invisibly. The scene must show the payoff
  and not the wait: the tenth layer, the returning wave, the enemy bowing to an empty hand.
- **Let It Up** asks for the hardest thing in the game, to stop hitting. Few will take it. It stays, because it is opened by
  mercy, and those who see it are those who might.
- **The vows** will be refused by most. That is right, as long as the other two doors are good.
- Turns are the weak spot. After choosing something new, a player wants something new. If turns are mostly refused in
  play, they should replace the price as well as the effect.

### Does it break the owner's rules?

- *Energy only by drawing.* Take Its Breath, The Well, Eat the Fire Back and Catch It Again change how much a draw gives, always
  standing still. Burn the Daylight and Winter Sleep come closest: one pays without energy, once a fight; the other fills the
  bar, but only by drawing. One Breath starts with more and never gets any back.
- *The weapon has a limit.* Its Own Blade, The Blade Nobody Holds and Leave It In still spend uses, Candle Sword spends seconds.
- *One element.* Its Own Blade and Souvenir take a shape from the enemy, made of the player's own element.
- *No swallowed input.* The hardest cases are Weigh Less, Stone Where It Hurt and burnt hands: each gives a weaker move, and
  never none. A cast that turns to ash was still cast, and is seen to fail.
- *Fair warnings.* Burn the Daylight, Own Weather and Knot Two Blows come closest to breaking this. They change what surrounds a
  warning, and may never change its length below the limit.

### Is the regret cheap?

It would be if a player lost something by not knowing. So a door says everything about itself, and only what lies beyond is
hidden. Two traps remain. A price can be understood and still be underestimated, above all by a vow. And a player who later
reads the pool somewhere will know what they gave up. The first is why the hand can be drawn back for two seconds. The
second cannot be prevented, and it is the price of a choice that means something.

A second character in the same element sees about two thirds of the same doors. The mystery is thinner the second time,
and only a larger pool would cure that. What stays new is what is held: two of nine in common.

### Does it make the fight easy?

Each skill alone, probably not. Nine together, perhaps: each price is paid in a different coin, and a good player holds the
coins they do not miss. The limits in section 4 are there for this, and the last of them, the whole path against one step of
rating, is the one to watch.

The greater danger is the opposite. Nine rules, each with its own condition, on top of tempers, marks and forks, may be more
than anyone can hold in mind while an overhead comes down. The path adds them one at a time, over hours, and that is its best
defence. Whether it is enough is decided by the first two choices in the first build, and by nothing written here.

### What is still open

- No skill has been fought with. Every number is a guess.
- A simulator cannot judge the mirrored and inverted skills (Wrong Side of It, Upside Down): it has no habits to lose. They need
  people. Upside Down also needs a comfort setting that mirrors the enemy instead of turning the picture.
- Fifty-nine of the hundred and forty-eight doors belong to blocks that change what the enemy does, what the ground is or
  what is seen. That is far more work than Fire's first six suggest.
- Kindle, Mend, Stoneskin, Tailwind and Stillness exist as spells and have no move among the eighty.
- `CLAUDE.md` and the older design documents do not mention the path yet.
