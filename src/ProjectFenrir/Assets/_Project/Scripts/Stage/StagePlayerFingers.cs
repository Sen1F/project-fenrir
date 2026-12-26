#if DEVELOPMENT_BUILD || UNITY_EDITOR
using System;
using System.Collections.Generic;
using Fenrir.Casting;
using Fenrir.Config;

namespace Fenrir.Stage
{
    using CastingHand = Fenrir.Casting.Hand;

    /// <summary>The exact timing of a gesture, where it matters. Seconds from the first touch; 0 is as a person does it.</summary>
    public struct PlayTiming
    {
        public float Hold;       // until the fingers are lifted
        public float FlickAt;    // the pointer jumps then, all at once
        public float Apart;      // from the first finger to the second
        public float FirstUp;    // the first finger is lifted this much before the second
        public float Drift;      // screen heights a second the pointer wanders while it is down
    }

    /// <summary>
    /// The player's fingers: which keys and buttons are down and where the pointer is, frame by frame,
    /// while the gestures it was told to make play out. Knows no engine; a device or a test reads it.
    /// </summary>
    public sealed class StagePlayerFingers
    {
        private const float TapSeconds   = 0.07f;
        private const float FlickSeconds = 0.09f, FlickWaits = 0.012f, FlickTravels = 0.05f;
        private const float FlickReach   = 0.2f;      // of the screen's height
        private const float PointerSpeed = 7f;        // screen heights a second

        private sealed class Doing
        {
            public PlayMove Move;
            public PlayGesture Way;
            public PlayInput Input;
            public string[] Touches;
            public PlayTiming Timing;
            public float Start, End, FromX, FromY;
            public int   Frames;         // how many it has been down for
            public bool  Seen;           // the game had a frame with the button down and the pointer moved
        }

        private readonly PlayRig _rig;
        private readonly StagePlayerLedger _ledger;
        private readonly Func<PlayMove, CastingHand, bool, bool> _free;
        private readonly Func<PlayMove, float> _gathers;
        private readonly List<Doing> _doing = new();
        private readonly int[] _turn = new int[Enum.GetValues(typeof(PlayMove)).Length];

        /// <summary>The keys and buttons that are down.</summary>
        public readonly HashSet<string> Down = new();
        /// <summary>The pointer, in screen heights from the lower left.</summary>
        public float X { get; private set; }
        public float Y { get; private set; }
        /// <summary>Where it goes back to between gestures.</summary>
        public float RestX, RestY;

        public StagePlayerFingers(PlayRig rig, StagePlayerLedger ledger, Func<PlayMove, CastingHand, bool, bool> free, Func<PlayMove, float> gathers)
        {
            _rig     = rig;
            _ledger  = ledger;
            _free    = free;
            _gathers = gathers;
        }

        public bool AtRest => Math.Abs(X - RestX) + Math.Abs(Y - RestY) < 0.001f;
        public bool Idle   => _doing.Count == 0;
        public bool Does(PlayMove move) => _doing.Exists(d => d.Move == move);

        public void Rest(float x, float y, bool atOnce = false)
        {
            RestX = x;
            RestY = y;
            if (atOnce) { X = x; Y = y; }
        }

        // ── Starting something ────────────────────────────────────────────────

        /// <summary>Begins a move, by each of its ways in turn. Null if the fingers it needs are busy.</summary>
        public PlayInput Do(in PlayOrder order, float now)
        {
            PlayRow row = StagePlayerMoves.Of(order.Move);
            CastingHand hand = order.Move == PlayMove.Great ? CastingHand.Both : order.Hand;
            List<PlayGesture> ways = WaysOf(row, hand, needsPointer: order.Timing.FlickAt > 0f || order.Timing.Drift > 0f);
            for (int i = 0; i < ways.Count; i++)
            {
                PlayGesture way = ways[(_turn[(int)order.Move] + i) % ways.Count];
                Doing doing = Press(order.Move, way, hand, order.Timing, now);
                if (doing == null) continue;
                _turn[(int)order.Move] += i + 1;
                doing.Input = _ledger.Begin(order.Move, hand, way.AnyHand, now, _free(order.Move, hand, way.AnyHand));
                if (!row.ByHand && order.Move != PlayMove.Great || way.AnyHand || order.Move == PlayMove.Change)
                    _ledger.Count(doing.Input, now, _gathers(order.Move));
                return doing.Input;
            }
            return null;
        }

        private List<PlayGesture> WaysOf(PlayRow row, CastingHand hand, bool needsPointer)
        {
            var fit = new List<PlayGesture>();
            foreach (PlayGesture way in row.Ways)
                if (way.Fits(_rig, hand) && (!needsPointer || way.UsesMouse)) fit.Add(way);
            // An arrow lets the game pick the hand, and it picks the right one first.
            if (hand == CastingHand.Left && fit.Exists(w => !w.AnyHand)) fit.RemoveAll(w => w.AnyHand);
            // Whoever has a mouse uses it.
            if (_rig == PlayRig.Mouse && fit.Exists(w => w.UsesMouse)) fit.RemoveAll(w => !w.UsesMouse);
            return fit;
        }

        private Doing Press(PlayMove move, PlayGesture way, CastingHand hand, PlayTiming timing, float now)
        {
            string[] touches = way.Touches(hand);
            foreach (Doing other in _doing)
            {
                foreach (string touch in touches)
                    if (Array.IndexOf(other.Touches, touch) >= 0) return null;
                // One pointer cannot flick for one hand and lie still for the other.
                if (way.UsesMouse && other.Way.UsesMouse && (way.IsFlick || other.Way.IsFlick)) return null;
            }
            float seconds = way.IsFlick ? Math.Max(FlickSeconds, timing.FlickAt + FlickWaits)
                          : StagePlayerMoves.IsHeld(move) ? Math.Max(timing.Hold, TapSeconds)
                          : timing.Hold > 0f ? timing.Hold : TapSeconds;
            var doing = new Doing { Move = move, Way = way, Touches = touches, Timing = timing, Start = now, End = now + seconds, FromX = X, FromY = Y };
            _doing.Add(doing);
            return doing;
        }

        /// <summary>A key or button that is no move of the fight: a menu, a step on the walk.</summary>
        public bool Press(string touch, float now)
            => Press(PlayMove.Pause, new PlayGesture { Left = touch, Right = touch }, CastingHand.Right, default, now) != null;

        public void LetGo(PlayMove move, float now)
        {
            foreach (Doing doing in _doing) if (doing.Move == move) Stop(doing, now);
        }

        public void LetGoAll(float now)
        {
            foreach (Doing doing in _doing) Stop(doing, now);
        }

        private static void Stop(Doing doing, float now)
        {
            doing.End  = Math.Min(doing.End, now);
            doing.Seen = true;
        }

        // ── Each frame ────────────────────────────────────────────────────────

        public void Step(float now, float seconds)
        {
            // Each change falls on the frame nearest to its time, not on the first one after it.
            now += seconds * 0.5f;
            bool pressed = _doing.Exists(d => d.Way.UsesMouse);
            for (int i = _doing.Count - 1; i >= 0; i--)
            {
                Doing doing = _doing[i];
                float gone = now - doing.Start;
                // The game reads a flick from where the pointer was when the button went down, and only while
                // it is down. However long a frame takes, whatever is pressed is down for one, and a flick has
                // one to be seen in.
                if (doing.Way.UsesMouse && !(doing.Way.IsFlick && doing.Frames == 0)) Move(doing, gone);
                bool over = now >= doing.End && doing.Frames > 0 && (!doing.Way.IsFlick || doing.Seen);
                CountIt(doing, over, now - seconds * 0.5f);
                doing.Frames++;
                doing.Seen |= Travelled(doing);
                if (over) _doing.RemoveAt(i);
            }

            Down.Clear();
            foreach (Doing doing in _doing)
                for (int i = 0; i < doing.Touches.Length; i++)
                {
                    bool first = i == 0;
                    if (!first && now < doing.Start + doing.Timing.Apart) continue;
                    if (first && doing.Touches.Length > 1 && now >= doing.End - doing.Timing.FirstUp) continue;
                    Down.Add(doing.Touches[i]);
                }

            // Only with the buttons up, or going back would itself be a flick. The frame they come up in is still
            // part of the press to the game: whoever moves within it has flicked.
            if (!pressed && !_doing.Exists(d => d.Way.UsesMouse)) GoBack(PointerSpeed * seconds);
        }

        private void Move(Doing doing, float gone)
        {
            if (doing.Way.IsFlick)
            {
                float at    = doing.Timing.FlickAt;
                float share = at > 0f ? (gone >= at ? 1f : 0f) : Math.Clamp((gone - FlickWaits) / FlickTravels, 0f, 1f);
                X = doing.FromX + doing.Way.Across * share * FlickReach;
                Y = doing.FromY + doing.Way.Up * share * FlickReach;
            }
            else if (doing.Timing.Drift > 0f) X = doing.FromX + gone * doing.Timing.Drift;
        }

        /// <summary>The instant the game has all it needs to know which move this is.</summary>
        private void CountIt(Doing doing, bool over, float now)
        {
            if (doing.Input == null) return;
            float held  = now - doing.Start;
            bool longer = doing.Move == PlayMove.Hold || doing.Move == PlayMove.Great;
            bool known = doing.Way.IsFlick ? Travelled(doing)
                       : longer ? held >= GameConfig.StreamAfterSeconds + doing.Timing.Apart
                       : false;
            if (over && longer && !known) _ledger.CutShort(doing.Input, now, _gathers(PlayMove.Tap));
            else if (known || over) _ledger.Count(doing.Input, now, _gathers(doing.Move));
        }

        private bool Travelled(Doing doing) => Math.Abs(X - doing.FromX) + Math.Abs(Y - doing.FromY) >= GameConfig.FlickScreenFraction;

        private void GoBack(float most)
        {
            float x = RestX - X, y = RestY - Y, far = (float)Math.Sqrt(x * x + y * y);
            if (far <= most) { X = RestX; Y = RestY; return; }
            X += x / far * most;
            Y += y / far * most;
        }
    }
}
#endif
