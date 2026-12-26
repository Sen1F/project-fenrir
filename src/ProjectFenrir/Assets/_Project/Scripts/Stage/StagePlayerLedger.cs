#if DEVELOPMENT_BUILD || UNITY_EDITOR
using System;
using System.Collections.Generic;
using Fenrir.Casting;
using Fenrir.Config;
using Fenrir.Duel;

namespace Fenrir.Stage
{
    using CastingHand = Fenrir.Casting.Hand;

    /// <summary>What became of an input.</summary>
    public enum PlayFate
    {
        Waiting,
        Done,         // the player was free and it happened
        Kept,         // the player was busy; it was kept and happened as soon as it could
        Replaced,     // a newer input took its place while it was kept
        Refused,      // the player was busy for longer than an input is kept, or it was not affordable
        Interrupted,  // a blow or the end of the fight came first
        Lost,         // the player was free and nothing happened
        Unwatched,    // the rules have no event to know it by
    }

    public sealed class PlayInput
    {
        public PlayMove Move;
        public CastingHand     Hand;
        public bool     AnyHand;
        public PlayFate Fate;
        public float Begun;          // the first touch
        public float Counts = float.PositiveInfinity;    // the moment the game could know what was meant
        public float Due;            // from when the rules could answer, their own gathering over
        public float Late;           // seconds from there to the answer
        public bool  Timed;          // no picture was being saved meanwhile
        public int   Repeats;        // further answers to this one input

        internal bool Free, Replaced, Interrupted;
        internal PlayMove Meant;     // what it was begun as: a hold let go early is a tap
        internal int  FreeFrames;

        public bool Answered => Fate == PlayFate.Done || Fate == PlayFate.Kept;
        internal bool Counted => !float.IsPositiveInfinity(Counts);
    }

    /// <summary>
    /// Every input sent, matched with what the rules did about it. An input that the rules had good
    /// reason to leave alone is told apart from one that went missing on the way.
    /// </summary>
    public sealed class StagePlayerLedger
    {
        private const float AnswerWithin = 0.9f;     // a kept input can be held up by a hit-stop as well
        private const float EchoWithin   = 0.5f;
        private const int   FreeEnough   = 3;        // frames free without an answer before it counts as lost

        private readonly List<PlayInput> _all = new();
        private readonly List<PlayInput> _waiting = new();

        public IReadOnlyList<PlayInput> All => _all;
        /// <summary>Things the player did that no input asked for.</summary>
        public readonly List<string> Unasked = new();

        // ── Sending ───────────────────────────────────────────────────────────

        /// <param name="free">Whether the rules would begin this move at once.</param>
        public PlayInput Begin(PlayMove move, CastingHand hand, bool anyHand, float now, bool free)
        {
            PlayRow row = StagePlayerMoves.Of(move);
            bool watched = row.Shows != null || row.ByState;
            var input = new PlayInput
            {
                Move = move, Meant = move, Hand = hand, AnyHand = anyHand, Begun = now, Free = free, Timed = true,
                Fate = watched ? PlayFate.Waiting : PlayFate.Unwatched,
            };
            _all.Add(input);
            if (watched) _waiting.Add(input);
            // The one place an input is kept in is emptied by either.
            if (move == PlayMove.Guard || StagePlayerMoves.IsStep(move)) Interrupt(i => i != input && IsCast(i.Move));
            return input;
        }

        private static bool IsCast(PlayMove move) => move <= PlayMove.Great;
        private static bool IsLong(PlayMove move) => move == PlayMove.Hold || move == PlayMove.Great;

        /// <summary>The game has now been given all it needs to know which move this is.</summary>
        /// <param name="gathers">Seconds from the first touch that the rules themselves wait.</param>
        public void Count(PlayInput input, float now, float gathers = 0f)
        {
            if (input == null || input.Counted) return;
            input.Counts = now;
            input.Due    = Math.Max(now, input.Begun + gathers);
            if (!StagePlayerMoves.Of(input.Move).Kept) return;
            foreach (PlayInput older in _waiting)
                if (older != input && StagePlayerMoves.Of(older.Move).Kept && older.Counts <= now && older.FreeFrames < FreeEnough) older.Replaced = true;
        }

        /// <summary>
        /// A hold or a great cast was let go before the game could tell it from a tap: it is one, or one
        /// with each hand, whatever was meant.
        /// </summary>
        public void CutShort(PlayInput input, float now, float gathers)
        {
            if (input == null || input.Counted || input.Fate != PlayFate.Waiting) return;
            input.Move = PlayMove.Tap;
            if (input.Hand == CastingHand.Both) input.AnyHand = true;
            Count(input, now, gathers);
        }

        // ── The game's answers ────────────────────────────────────────────────

        public void Hear(DuelEvent e, float now)
        {
            foreach (PlayRow row in StagePlayerMoves.Table)
                if (row.Shows != null && row.Shows(e)) Shown(row, row.ByHand ? HandOf(e.Side) : CastingHand.Both, now);

            switch (e.Type)
            {
                case DuelEventType.StrikeHitPlayer:
                case DuelEventType.AttackParried:
                    Interrupt(_ => true);
                    break;
                case DuelEventType.CastEnded:
                    CastingHand hand = HandOf(e.Side);
                    Interrupt(i => IsCast(i.Move) && (hand == CastingHand.Both || i.Hand == CastingHand.Both || i.Hand == hand));
                    break;
            }
        }

        public static CastingHand HandOf(StrikeSide side) => side == StrikeSide.Left ? CastingHand.Left : side == StrikeSide.Right ? CastingHand.Right : CastingHand.Both;

        /// <summary>The player now stands as this move would have them stand.</summary>
        public void Taken(PlayMove stance, float now) => Shown(StagePlayerMoves.Of(stance), CastingHand.Both, now);

        private void Shown(PlayRow row, CastingHand hand, float now)
        {
            // A press on a busy hand begins only once that is free, and is a hold only if it lasts long enough from there.
            bool Waited(PlayInput i) => !i.Free && IsLong(i.Meant) && (row.Move == PlayMove.Tap || row.Move == PlayMove.Hold);
            bool Fits(PlayInput i) => (i.Move == row.Move || i.Meant == row.Move || Waited(i)) && (!row.ByHand || i.AnyHand || i.Hand == hand || i.Hand == CastingHand.Both);

            // What is not kept has its only chance as it is given, so an older one was already turned down.
            // Of those that are, the game keeps only the newest: one that was replaced or cut off since cannot
            // be what is answered while there is another.
            bool Alive(PlayInput i) => Fits(i) && !i.Replaced && !i.Interrupted;
            PlayInput input = row.Kept ? _waiting.Find(Alive) : _waiting.FindLast(Alive);
            bool alive = input != null;
            input ??= _waiting.FindLast(Fits);
            if (input != null)
            {
                input.Fate = input.Free && alive ? PlayFate.Done : PlayFate.Kept;
                input.Late = input.Counted ? Math.Max(0f, now - input.Due) : 0f;
                // Pressed with both hands: the other one may have an answer of its own.
                if (row.ByHand && input.Hand == CastingHand.Both) (input.Hand, input.AnyHand) = (hand == CastingHand.Left ? CastingHand.Right : CastingHand.Left, false);
                else _waiting.Remove(input);
                return;
            }
            if (!row.Exact) return;

            for (int i = _all.Count - 1; i >= 0 && now - _all[i].Begun < EchoWithin; i--)
                if (Fits(_all[i]) && _all[i].Answered) { _all[i].Repeats++; return; }
            Unasked.Add($"{row.Move}{(row.ByHand ? " " + hand : "")} at {now:F2} s");
        }

        private void Interrupt(Predicate<PlayInput> which)
        {
            foreach (PlayInput input in _waiting) if (which(input)) input.Interrupted = true;
        }

        // ── Each frame ────────────────────────────────────────────────────────

        /// <param name="free">Whether the rules would do a move at once if asked now.</param>
        public void Look(float now, Func<PlayMove, CastingHand, bool, bool> free)
        {
            for (int i = _waiting.Count - 1; i >= 0; i--)
            {
                PlayInput input = _waiting[i];
                float waited = now - input.Due;
                if (!input.Counted || waited <= 0f) continue;      // still being given
                if (waited <= GameConfig.InputBufferSeconds && free(input.Move, input.Hand, input.AnyHand)) input.FreeFrames++;
                if (waited > AnswerWithin) Settle(input);
            }
        }

        /// <summary>A picture is being saved, which holds a frame up: what is under way is not timed.</summary>
        public void Disturbed()
        {
            foreach (PlayInput input in _waiting) input.Timed = false;
        }

        /// <summary>The fight is over: nothing still waiting can be answered.</summary>
        public void Close()
        {
            Interrupt(_ => true);
            while (_waiting.Count > 0) Settle(_waiting[_waiting.Count - 1]);
        }

        private void Settle(PlayInput input)
        {
            if (input.Answered) { _waiting.Remove(input); return; }
            // What is not kept had its one chance as it was given.
            bool could = StagePlayerMoves.Of(input.Move).Kept ? input.FreeFrames >= FreeEnough : input.Free && input.FreeFrames > 0;
            input.Fate = input.Interrupted ? PlayFate.Interrupted
                       : input.Replaced    ? PlayFate.Replaced
                       : could             ? PlayFate.Lost
                       :                     PlayFate.Refused;
            _waiting.Remove(input);
        }

        // ── Sums ──────────────────────────────────────────────────────────────

        public int Count(PlayFate fate) => CountOf(i => i.Fate == fate);

        public int CountOf(Predicate<PlayInput> which)
        {
            int n = 0;
            foreach (PlayInput input in _all) if (which(input)) n++;
            return n;
        }

        public int Repeated
        {
            get
            {
                int n = Unasked.Count;
                foreach (PlayInput input in _all) n += input.Repeats;
                return n;
            }
        }

        /// <summary>Milliseconds from when the rules could answer an input to when they did, for those done at once.</summary>
        public PlaySpread Lateness(PlayMove? only = null)
        {
            var spread = new PlaySpread();
            foreach (PlayInput input in _all)
                if (input.Fate == PlayFate.Done && input.Timed && (only == null || input.Move == only)) spread.Add(input.Late * 1000.0);
            return spread;
        }
    }

    /// <summary>A pile of measurements and the few numbers that describe it.</summary>
    public sealed class PlaySpread
    {
        private const double WorstShare = 0.01;

        private readonly List<double> _values = new();

        public int Count => _values.Count;
        public void Add(double value) => _values.Add(value);

        public double Average
        {
            get
            {
                double sum = 0;
                foreach (double v in _values) sum += v;
                return _values.Count == 0 ? 0 : sum / _values.Count;
            }
        }

        public double Longest
        {
            get
            {
                double most = 0;
                foreach (double v in _values) most = Math.Max(most, v);
                return most;
            }
        }

        /// <summary>The average of the highest one percent: what the stutters feel like.</summary>
        public double Worst
        {
            get
            {
                if (_values.Count == 0) return 0;
                var sorted = new List<double>(_values);
                sorted.Sort();
                int n = Math.Max(1, (int)Math.Ceiling(sorted.Count * WorstShare));
                double sum = 0;
                for (int i = sorted.Count - n; i < sorted.Count; i++) sum += sorted[i];
                return sum / n;
            }
        }
    }

    /// <summary>
    /// Whether the enemy's blade arrives on screen at the instant the rules say it lands. Follows the
    /// blow's clip and, at that instant, asks how far it was from the clip's own contact.
    /// </summary>
    public sealed class StagePlayerContacts
    {
        private string _clip = "";
        private float  _time, _contact, _fight, _rate;
        private float  _landed = -1f, _arrived = -1f;    // of a thing thrown, until the other half is known
        private const float Together = 1f;             // seconds within which the two must be the same throw

        /// <summary>Milliseconds between the two, early or late.</summary>
        public readonly PlaySpread Gaps = new();
        /// <summary>Blows that landed in the rules while the picture showed none.</summary>
        public int Unseen { get; private set; }
        /// <summary>Things thrown whose arrival was compared.</summary>
        public int Thrown { get; private set; }
        /// <summary>Things that landed in the rules and were not seen to arrive.</summary>
        public int NeverCame { get; private set; }
        /// <summary>The blow that was furthest off, and what was on screen then; empty if there was none.</summary>
        public string Furthest { get; private set; } = "";

        /// <param name="contact">Where in the clip the blade arrives; 0 if this clip is not a blow.</param>
        /// <param name="fight">The rules' clock.</param>
        public void Watch(string clip, float time, float contact, float fight)
        {
            float passed = fight - _fight;
            if (clip == _clip && passed > 0f && time > _time) _rate = (time - _time) / passed;
            else if (clip != _clip) _rate = 0f;
            _clip    = clip;
            _time    = time;
            _contact = contact;
            _fight   = fight;
            Await(fight);
        }

        /// <summary>A blow has just landed, been met or been avoided in the rules. Judged from the frame before,
        /// because the picture may already be showing what came of it.</summary>
        public void Landed(float fight)
        {
            if (_contact <= 0f) { Unseen++; return; }
            if (_rate <= 0f) return;         // seen for less than two frames
            float shown = _time + _rate * (fight - _fight);
            double gap = Math.Abs(_contact - shown) / _rate * 1000.0;
            if (gap > Gaps.Longest)
                Furthest = FormattableString.Invariant($"at {fight:F2} s of its fight, {_clip} stood at {shown:F3} s with its contact at {_contact:F3}, playing at {_rate:F2} of the fight's speed");
            Gaps.Add(gap);
        }

        /// <summary>A throw has landed in the rules, and the picture has yet to show it arrive.</summary>
        public bool ThrowDue => _landed >= 0f;

        // ── What it throws ────────────────────────────────────────────────────

        /// <summary>The rules landed a throw. Its clip ended with the hand; what counts is the thing itself.</summary>
        public void ThrowLanded(float fight)
        {
            if (_landed >= 0f) NeverCame++;
            _landed = fight;
            Match();
        }

        /// <summary>The thing thrown reached the player on screen.</summary>
        public void ThrowArrived(float fight)
        {
            _arrived = fight;
            Match();
        }

        private void Match()
        {
            if (_landed < 0f || _arrived < 0f) return;
            double gap = Math.Abs(_landed - _arrived) * 1000.0;
            if (gap > Together * 1000.0) { _arrived = -1f; return; }
            if (gap > Gaps.Longest)
                Furthest = FormattableString.Invariant($"at {_landed:F2} s of its fight a throw landed, which was seen to arrive at {_arrived:F2} s");
            Gaps.Add(gap);
            Thrown++;
            _landed = _arrived = -1f;
        }

        private void Await(float fight)
        {
            if (_landed >= 0f && fight - _landed > Together) { NeverCame++; _landed = -1f; }
            // One that the rules never landed was broken off in the air.
            if (_arrived >= 0f && fight - _arrived > Together) _arrived = -1f;
        }

        /// <summary>The fight is over: what has not come will not.</summary>
        public void Close()
        {
            if (_landed >= 0f) NeverCame++;
            _landed = _arrived = -1f;
        }
    }
}
#endif
