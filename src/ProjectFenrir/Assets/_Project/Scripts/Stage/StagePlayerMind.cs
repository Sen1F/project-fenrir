#if DEVELOPMENT_BUILD || UNITY_EDITOR
using System;
using System.Collections.Generic;
using Fenrir.Casting;
using Fenrir.Config;
using Fenrir.Duel;

namespace Fenrir.Stage
{
    using CastingHand = Fenrir.Casting.Hand;

    /// <summary>
    /// Chance that is the same on every machine and runtime. Made afresh from the seed and a count for
    /// each decision, so one frame more or less does not change everything that follows.
    /// </summary>
    public sealed class PlayDice
    {
        private ulong _state;

        public PlayDice(int seed, int purpose = 0, int count = 0)
        {
            _state = unchecked((ulong)(uint)seed * 0x9E3779B97F4A7C15UL
                             + (ulong)(uint)purpose * 0xBF58476D1CE4E5B9UL
                             + (ulong)(uint)count * 0x94D049BB133111EBUL);
            Next();
        }

        private ulong Next()
        {
            unchecked
            {
                _state += 0x9E3779B97F4A7C15UL;
                ulong z = _state;
                z = (z ^ (z >> 30)) * 0xBF58476D1CE4E5B9UL;
                z = (z ^ (z >> 27)) * 0x94D049BB133111EBUL;
                return z ^ (z >> 31);
            }
        }

        /// <summary>From 0 up to, never reaching, 1.</summary>
        public float Share() => (Next() >> 40) / (float)(1 << 24);
        public float Between(float low, float high) => low + (high - low) * Share();
        public bool  Chance(float share) => Share() < share;
        public int   Below(int count) => Math.Min(count - 1, (int)(Share() * count));
        public T     Of<T>(IReadOnlyList<T> list) => list[Below(list.Count)];

        /// <summary>Mostly near the middle, never more than two spreads from it.</summary>
        public float Around(float middle, float spread)
            => middle + spread * Math.Clamp(Share() + Share() + Share() + Share() - 2f, -1f, 1f) * 2f;
    }

    /// <summary>How somebody plays, and what a run of theirs must show to count as a pass.</summary>
    public sealed class PlayStyle
    {
        public string Name;

        // ── The person ────────────────────────────────────────────────────────
        public float React, ReactSpread;    // seconds from a tell to having understood it
        public float Aim;                   // seconds an answer is early or late by
        public float Blind;                 // share of blows not answered at all
        public float Wrong;                 // share answered with a move that does not beat them
        public float ParryShare, StepShare; // of the answers; the rest are guards
        public float Pace;                  // seconds between attacks
        public float Greed;                 // share of attacks and drawings made when waiting would be wiser
        public bool  Spends;                // knows what an opening is for
        public bool  Frantic, Idle;
        public bool  TriesEdges;            // gives gestures at the very edge between two meanings

        // ── The run ───────────────────────────────────────────────────────────
        public bool  Taught;                // skips the lesson of a first fight
        public int   MostFights;
        public float FightSeconds;          // given up after this long
        public float LaterFightSeconds;     // the same for the fights after the first
        public float AllFightsSeconds;      // no more fighting once this much is spent
        public bool  MustWin, MustLose, MustRetry;
        public bool  Finishes;              // giving up is a failure
        /// <summary>One thing at a time, so an input that goes missing or counts twice is the game's doing.</summary>
        public bool  Orderly = true;
        /// <summary>To be looked at: it is heard, closes with Escape, and leaves the game to whoever watched.</summary>
        public bool  ForShow;
        /// <summary>Plays the first fight instead.</summary>
        public PlayStyle First;

        public static readonly PlayStyle Good = new()
        {
            Name = "good", React = 0.24f, ReactSpread = 0.03f, Aim = 0.02f, Blind = 0.02f, Wrong = 0.01f,
            ParryShare = 0.45f, StepShare = 0.38f, Pace = 0.36f, Spends = true,
            MostFights = 3, FightSeconds = 200f, LaterFightSeconds = 200f, AllFightsSeconds = 400f, MustWin = true,
        };

        public static readonly PlayStyle Poor = new()
        {
            Name = "poor", React = 0.42f, ReactSpread = 0.08f, Aim = 0.09f, Blind = 0.45f, Wrong = 0.30f,
            ParryShare = 0.25f, StepShare = 0.35f, Pace = 0.50f, Greed = 0.75f,
            Taught = true, MostFights = 2, FightSeconds = 75f, LaterFightSeconds = 15f, AllFightsSeconds = 90f,
            MustLose = true, MustRetry = true,
        };

        public static readonly PlayStyle Wild = new()
        {
            Name = "frantic", Frantic = true, Orderly = false,
            MostFights = 6, FightSeconds = 40f, LaterFightSeconds = 25f, AllFightsSeconds = 45f,
        };

        public static readonly PlayStyle Still = new()
        {
            Name = "idle", Idle = true, Taught = true,
            MostFights = 1, FightSeconds = 75f, AllFightsSeconds = 75f, MustLose = true,
        };

        public static readonly PlayStyle Edges = new()
        {
            Name = "edges", Orderly = false, React = Good.React, ReactSpread = Good.ReactSpread, Aim = Good.Aim, ParryShare = 0.1f, StepShare = 0.8f,
            Pace = Good.Pace, TriesEdges = true, Taught = true, MostFights = 3, FightSeconds = 90f, LaterFightSeconds = 90f, AllFightsSeconds = 100f,
        };

        public static readonly PlayStyle Watch = new()
        {
            Name = "watch", React = Good.React, ReactSpread = Good.ReactSpread, Aim = Good.Aim, Blind = Good.Blind, Wrong = Good.Wrong,
            ParryShare = Good.ParryShare, StepShare = Good.StepShare, Pace = Good.Pace, Spends = true, First = Poor, ForShow = true,
            Taught = true, MostFights = 4, FightSeconds = 240f, LaterFightSeconds = 240f, AllFightsSeconds = 900f, MustRetry = true,
        };

        public static readonly PlayStyle[] All = { Good, Poor, Wild, Still, Edges, Watch };

        public const float EndlessSeconds = 600f;

        /// <summary>The same player, with one fight that is played until somebody falls.</summary>
        public PlayStyle ToTheEnd()
        {
            var style = (PlayStyle)MemberwiseClone();
            style.MostFights   = 1;
            style.MustRetry    = false;
            style.FightSeconds = style.AllFightsSeconds = EndlessSeconds;
            style.Finishes     = true;
            return style;
        }

        public static PlayStyle Named(string name) => Array.Find(All, s => s.Name == name);
    }

    /// <summary>What a player can tell from the screen in one frame. Read from the rules, never written to them.</summary>
    public struct PlaySight
    {
        public float Now;            // seconds of real time
        public bool  Held;           // the fight has stopped and is waiting for something
        public int   Blow;           // counts the wind-ups seen; 0 before the first
        public bool  Winding;        // one is under way
        public StrikeSide Side;
        public bool  Heavy;
        public float ToContact;
        public int   Break;          // counts the openings seen
        public bool  Open;
        public float OpenLeft;
        public bool  Standing;       // between strings
        public bool  Braced;
        public bool  LeftFree, RightFree, CanStep;
        public bool  SameSpells;     // in both hands
        public int   InLeft;         // the spell in the left hand, 0 for the paid one every element begins with
        public bool  Armed, NoWeapon;   // NoWeapon: this fight has none to conjure
        public bool  Pouring, Drawing;
        public float Energy;         // 0..1
    }

    /// <summary>One thing to do now, or a held thing to let go of.</summary>
    public readonly struct PlayOrder
    {
        public readonly PlayMove   Move;
        public readonly CastingHand       Hand;
        public readonly PlayTiming Timing;
        public readonly bool       Any, LetGo;

        public PlayOrder(PlayMove move, CastingHand hand = CastingHand.Right, float hold = 0f, bool letGo = false)
            : this(move, hand, new PlayTiming { Hold = hold }, letGo) { }

        public PlayOrder(PlayMove move, CastingHand hand, PlayTiming timing, bool letGo = false)
        {
            Move   = move;
            Hand   = hand;
            Timing = timing;
            LetGo  = letGo;
            Any    = true;
        }

        public static readonly PlayOrder None = default;
        public static PlayOrder Release(PlayMove move) => new(move, letGo: true);
    }

    /// <summary>
    /// Decides what to do now, from what can be seen now. Knows nothing of keys, frames or Unity.
    /// Sees a blow only a human reaction after it begins, and misjudges its moment by a little. Cracks
    /// the guard with flicks while a string is under way; pours, draws or cuts when it breaks.
    /// </summary>
    public sealed class StagePlayerMind
    {
        // Seconds before contact at which each answer is best begun.
        private const float StepLead   = 0.15f;
        private const float ParryLead  = 0.15f;
        private const float GuardLead  = 0.12f;
        private const float LetGoLead  = 0.05f;      // sooner than that, whatever is held must be let go
        private const float TooLate    = 0.03f;
        private const float GuardAfter = 0.12f;      // held on past the contact

        private const float FlickNeeds = 0.45f;      // seconds of warning left, to flick at it and still answer
        private const float Rearms     = GameConfig.FlickParryRearmSeconds + 0.04f;    // a flick sooner than this after another parries nothing
        private const float PourNeeds  = 0.75f, PourEnergy = 0.13f, PourMost = 1.9f;
        private const float PourStops  = 0.22f;      // before the opening closes: late enough for the closing burst
        private const float GreatNeeds = 1.7f, GreatEnergy = 0.85f, GreatHold = 1.02f, GreatShare = 0.35f;
        private const float DrawNeeds  = 0.9f, DrawBelow = 0.60f, DrawStops = 0.25f, DrawTo = 0.97f, DrawMost = 3.2f;
        private const float DrawProof  = 0.5f;       // nothing by then: it was broken, or never took
        private const float ConjureEnergy = 0.80f, ConjureShare = 0.2f;
        private const float ChangeShare = 0.12f, ChangeEnergy = 0.70f, GatherHold = 0.70f;
        private const float TapShare = 0.25f, LeftShare = 0.3f, PressShare = 0.35f;

        private const float TryEvery = 0.7f, TryHold = 0.75f;    // while the fight waits for a particular move

        // Pressing everything at random.
        private const float WildGapLow = 0.03f, WildGapHigh = 0.17f, WildHoldHigh = 0.6f, WildPause = 0.006f;

        // What each set of dice is for, so that they never share a roll.
        private const int ForBlow = 1, ForAttack = 2, ForTrying = 3, ForWild = 4, ForBreak = 5;

        private static readonly Evasion[] Steps = { Evasion.Left, Evasion.Right, Evasion.Duck, Evasion.Back };
        private static readonly SlashDirection[] Ways = { SlashDirection.Left, SlashDirection.Right, SlashDirection.Up, SlashDirection.Down };
        private static readonly PlayMove[] Everything = (PlayMove[])Enum.GetValues(typeof(PlayMove));

        private readonly PlayStyle _style;
        private readonly int _seed;
        private readonly StagePlayerEdges _edges;

        private int   _blow;
        private bool  _planned, _flicked;
        private PlayMove _answer;
        private float _understoodAt, _lead;

        private int   _break;
        private float _noticedAt;

        private int   _attacks, _tries, _wild;
        private float _attackAt, _tryAt, _wildAt;
        private int   _lastWay = -1;
        private float _flickedAt = float.NegativeInfinity;
        private bool  _conjured, _changed;

        private PlayMove? _holding;
        private float _heldFrom, _drawAgainAt;
        private bool  _took;

        public StagePlayerMind(PlayStyle style, int seed, StagePlayerEdges edges = null)
        {
            _style = style;
            _seed  = seed;
            _edges = edges;
        }

        /// <summary>Call once a frame. At most one thing to do; doing it is up to the fingers.</summary>
        public PlayOrder Decide(in PlaySight see)
        {
            if (_style.Idle) return PlayOrder.None;
            if (_style.Frantic) return Flail(see);

            if (see.Winding && see.Blow != _blow) Plan(see);
            if (see.Open && see.Break != _break) Notice(see);
            if (_holding != null) return KeepHolding(see);
            if (see.Held) return TryEverything(see);
            if (Answer(see, out PlayOrder answer)) return answer;
            if (_edges != null) return _edges.Next(see);
            return Attack(see);
        }

        // ── Defence ───────────────────────────────────────────────────────────

        private void Plan(in PlaySight see)
        {
            _blow    = see.Blow;
            _flicked = false;
            var dice = new PlayDice(_seed, ForBlow, _blow);
            _understoodAt = see.Now + dice.Around(_style.React, _style.ReactSpread);
            float late    = dice.Around(0f, _style.Aim);
            _planned      = !dice.Chance(_style.Blind);
            bool  wrong   = dice.Chance(_style.Wrong);
            float kind    = dice.Share();

            // A heavy blow leaves only the feet, and whoever has understood it knows that.
            if (kind < _style.ParryShare && !see.Heavy)
            {
                _answer = StagePlayerMoves.For(wrong ? dice.Of(Ways) : DuelRules.ParryFor(see.Side));
                _lead   = ParryLead - late;
            }
            else if (kind < _style.ParryShare + _style.StepShare || see.Heavy)
            {
                _answer = StagePlayerMoves.For(wrong ? dice.Of(Steps) : StepFrom(see.Side, dice));
                _lead   = StepLead - late;
            }
            else
            {
                _answer = PlayMove.Guard;
                _lead   = GuardLead - late;
            }
        }

        private static Evasion StepFrom(StrikeSide side, PlayDice dice)
        {
            int start = dice.Below(Steps.Length);
            for (int i = 0; i < Steps.Length; i++)
            {
                Evasion way = Steps[(start + i) % Steps.Length];
                if (DuelRules.Avoids(way, side)) return way;
            }
            return Evasion.Back;
        }

        private bool Due(in PlaySight see, float sooner = 0f)
            => _planned && see.Winding && see.Blow == _blow && see.Now >= _understoodAt && see.ToContact <= _lead + sooner;

        private bool Answer(in PlaySight see, out PlayOrder order)
        {
            order = PlayOrder.None;
            if (!Due(see)) return false;

            _planned = false;
            if (see.ToContact < TooLate) return false;
            PlayMove move = _answer;
            // Caught in the middle of something: the feet are free sooner than the hands.
            if (StagePlayerMoves.IsFlick(move) && (!see.LeftFree || see.Now - _flickedAt < Rearms)) move = StagePlayerMoves.For(DuelRules.EvasionFor(see.Side));
            if (StagePlayerMoves.IsStep(move) && !see.CanStep && !see.Heavy) move = PlayMove.Guard;
            if (StagePlayerMoves.IsFlick(move)) _flickedAt = see.Now;
            // The left hand parries, because the right one has just been attacking.
            order = new PlayOrder(move, CastingHand.Left, move == PlayMove.Guard ? see.ToContact + GuardAfter : 0f);
            return true;
        }

        // ── Holding on ────────────────────────────────────────────────────────

        private PlayOrder Hold(PlayMove move, CastingHand hand, float most, in PlaySight see)
        {
            _holding  = move;
            _heldFrom = see.Now;
            _took     = false;
            return new PlayOrder(move, hand, most);
        }

        /// <summary>Lets go for a blow it has understood, in time to answer it; as an opening closes; and when it has enough.</summary>
        private PlayOrder KeepHolding(in PlaySight see)
        {
            PlayMove move = _holding.Value;
            float lasted  = see.Now - _heldFrom;
            bool  going   = move == PlayMove.Draw ? see.Drawing : see.Pouring;
            _took |= going;
            float stops   = move == PlayMove.Draw ? DrawStops : PourStops;
            float most    = move == PlayMove.Draw ? DrawMost : PourMost;

            bool done = Due(see, LetGoLead) || lasted > most
                     || see.Open && see.OpenLeft <= stops
                     || !see.Open && !see.Standing && lasted > DrawProof
                     || !going && (_took || lasted > DrawProof)
                     || move == PlayMove.Draw && see.Energy >= DrawTo;
            if (!done) return PlayOrder.None;

            _holding     = null;
            _drawAgainAt = see.Now + _style.Pace;
            return PlayOrder.Release(move);
        }

        // ── Attack ────────────────────────────────────────────────────────────

        private void Notice(in PlaySight see)
        {
            _break     = see.Break;
            _noticedAt = see.Now + new PlayDice(_seed, ForBreak, _break).Around(_style.React, _style.ReactSpread) * 0.7f;
            _attackAt  = Math.Min(_attackAt, _noticedAt);
        }

        private PlayOrder Attack(in PlaySight see)
        {
            if (see.Winding) return FlickAtBlow(see);
            if (see.Now < _attackAt || see.Open && see.Now < _noticedAt || !see.RightFree) return PlayOrder.None;

            var dice = new PlayDice(_seed, ForAttack, _attacks++);
            _attackAt = see.Now + dice.Around(_style.Pace, _style.Pace * 0.2f);
            if (see.Open) return Punish(see, dice);
            return see.Standing ? Prepare(see, dice) : PlayOrder.None;
        }

        /// <summary>Early in a warning a flick cracks the guard and lays a mark, and leaves time for the answer.</summary>
        private PlayOrder FlickAtBlow(in PlaySight see)
        {
            float needs = _planned && StagePlayerMoves.IsFlick(_answer) ? Math.Max(FlickNeeds, _lead + Rearms) : FlickNeeds;
            if (_flicked || see.Now < _understoodAt || see.ToContact < needs || !see.RightFree) return PlayOrder.None;
            _flicked = true;
            return Flick(new PlayDice(_seed, ForAttack, _attacks++), CastingHand.Right, see.Now);
        }

        private PlayOrder Punish(in PlaySight see, PlayDice dice)
        {
            bool both = see.LeftFree && see.RightFree;
            if (_style.Spends && !see.Armed)
            {
                if (both && see.SameSpells && see.Energy >= GreatEnergy && see.OpenLeft > GreatNeeds && dice.Chance(GreatShare))
                {
                    _attackAt = see.Now + GreatHold;
                    return new PlayOrder(PlayMove.Great, CastingHand.Both, GreatHold);
                }
                if (see.Energy >= PourEnergy && see.OpenLeft > PourNeeds) return Hold(PlayMove.Hold, CastingHand.Right, PourMost + 1f, see);
                if (both && see.Energy < DrawBelow && see.OpenLeft > DrawNeeds) return Hold(PlayMove.Draw, CastingHand.Both, DrawMost + 1f, see);
            }
            return Flick(dice, both && dice.Chance(LeftShare) ? CastingHand.Left : CastingHand.Right, see.Now);
        }

        /// <summary>Between strings: something to make ready, or a light cast to wear the guard, never into one that is braced.</summary>
        private PlayOrder Prepare(in PlaySight see, PlayDice dice)
        {
            bool both = see.LeftFree && see.RightFree;
            if (_style.Greed > 0f && dice.Chance(_style.Greed))
            {
                if (both && see.Energy < DrawBelow && see.Now >= _drawAgainAt) return Hold(PlayMove.Draw, CastingHand.Both, DrawMost + 1f, see);
                return Flick(dice, CastingHand.Right, see.Now);
            }
            if (!_style.Spends) return PlayOrder.None;

            if (both && !see.Armed && !see.NoWeapon && !_conjured && see.Energy >= ConjureEnergy && dice.Chance(ConjureShare))
            {
                // Once a fight: afterwards energy is for pouring.
                _conjured = true;
                return new PlayOrder(PlayMove.Conjure);
            }
            if (both && !see.Armed && !_changed && see.Energy >= ChangeEnergy && dice.Chance(ChangeShare))
            {
                _changed = true;
                return new PlayOrder(PlayMove.Change, CastingHand.Left);
            }
            if (see.InLeft != 0)
            {
                // The second spell is gathered here, between strings, and then the hand goes back to the first.
                if (!_changed) return new PlayOrder(PlayMove.Change, CastingHand.Left);
                _changed  = false;
                _attackAt = see.Now + GatherHold + _style.Pace;
                return new PlayOrder(PlayMove.Hold, CastingHand.Left, GatherHold);
            }
            if (see.Braced || !dice.Chance(PressShare)) return PlayOrder.None;
            return Flick(dice, CastingHand.Right, see.Now);
        }

        private PlayOrder Flick(PlayDice dice, CastingHand hand, float now)
        {
            if (dice.Chance(TapShare)) return new PlayOrder(PlayMove.Tap, hand);
            // Never the same way twice: an idle guard steps out of that.
            int way = dice.Below(Ways.Length);
            if (way == _lastWay) way = (way + 1) % Ways.Length;
            _lastWay   = way;
            _flickedAt = now;
            return new PlayOrder(StagePlayerMoves.For(Ways[way]), hand);
        }

        // ── A fight that waits ────────────────────────────────────────────────

        /// <summary>A lesson can stop the fight until one certain move is made: tries each in turn, as a puzzled player would.</summary>
        private PlayOrder TryEverything(in PlaySight see)
        {
            if (see.Now < _tryAt) return PlayOrder.None;
            _tryAt = see.Now + new PlayDice(_seed, ForTrying, _tries).Around(TryEvery, 0.1f);
            PlayMove move;
            do move = Everything[_tries++ % Everything.Length];
            while (move == PlayMove.Pause || move == PlayMove.Change || move == PlayMove.Conjure);
            if (StagePlayerMoves.IsHeld(move)) _tryAt += TryHold;
            return new PlayOrder(move, hold: StagePlayerMoves.IsHeld(move) ? TryHold : 0f);
        }

        // ── Everything at once ────────────────────────────────────────────────

        private PlayOrder Flail(in PlaySight see)
        {
            if (see.Now < _wildAt) return PlayOrder.None;
            var dice = new PlayDice(_seed, ForWild, _wild++);
            _wildAt = see.Now + dice.Between(WildGapLow, WildGapHigh);
            if (dice.Chance(WildPause)) return new PlayOrder(PlayMove.Pause);
            PlayMove move = Everything[dice.Below(Everything.Length - 1)];     // the pause is last, and has its own chance
            return new PlayOrder(move, dice.Chance(0.5f) ? CastingHand.Left : CastingHand.Right,
                                 StagePlayerMoves.IsHeld(move) ? dice.Between(0f, WildHoldHigh) : 0f);
        }
    }
}
#endif
