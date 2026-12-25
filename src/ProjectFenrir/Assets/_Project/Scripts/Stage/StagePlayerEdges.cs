#if DEVELOPMENT_BUILD || UNITY_EDITOR
using System;
using System.Collections.Generic;
using Fenrir.Casting;
using Fenrir.Config;
using Fenrir.Duel;

namespace Fenrir.Stage
{
    using CastingHand = Fenrir.Casting.Hand;

    /// <summary>What the game took a gesture for.</summary>
    [Flags]
    public enum PlayReading { Nothing = 0, Tap = 1, Flick = 2, Hold = 4, Great = 8, TwoTaps = 16 }

    /// <summary>One gesture close to the line between two meanings, and which side it is on.</summary>
    public sealed class PlayEdge
    {
        public string Name;
        public PlayMove Move;
        public CastingHand Hand = CastingHand.Left;     // the one button every pointer has
        public PlayTiming Timing;
        public PlayReading Means;
        /// <summary>The time that decides, as it was asked for; 0 when nothing in it is close.</summary>
        public float Deciding;

        // ── What came of it ───────────────────────────────────────────────────
        public PlayReading Taken;
        public int  Tries;
        public bool Judged;
        public bool Right => Judged && Taken == Means;
    }

    /// <summary>
    /// The exact edges between tap, flick and hold, one after the other in the middle of a fight. A try
    /// that a blow broke into, or that a slow frame moved over the line, does not count and is repeated.
    /// </summary>
    public sealed class StagePlayerEdges
    {
        private const float SeenAfter  = 0.45f;      // everything a gesture can lead to has begun by then
        private const float NeedsRoom  = 1.4f;       // seconds an opening must have left
        private const float Between    = 0.25f;
        private const int   MostTries  = 6;
        // A frame shorter or longer moves a gesture by up to this; closer to the line than that proves nothing.
        private const float Line = GameConfig.StreamAfterSeconds, Clear = 0.004f;

        public readonly List<PlayEdge> All;
        private PlayEdge _at;
        private float _began, _until, _nextAt;
        private PlayReading _seen;
        private bool _spoilt;
        private float _pressed, _decided;

        public StagePlayerEdges(PlayRig rig) => All = List(rig);

        private static List<PlayEdge> List(PlayRig rig)
        {
            PlayTiming T(float hold = 0f, float flickAt = 0f, float apart = 0f, float drift = 0f, float firstUp = 0f)
                => new() { Hold = hold, FlickAt = flickAt, Apart = apart, Drift = drift, FirstUp = firstUp };

            var edges = new List<PlayEdge>
            {
                new() { Name = "tap let go after 0.05 s",             Move = PlayMove.Tap,  Timing = T(0.05f), Means = PlayReading.Tap },
                new() { Name = "tap let go after 0.19 s",             Move = PlayMove.Tap,  Timing = T(0.19f), Means = PlayReading.Tap, Deciding = 0.19f },
                new() { Name = "press let go after 0.26 s",           Move = PlayMove.Hold, Timing = T(0.26f), Means = PlayReading.Hold, Deciding = 0.26f },
                new() { Name = "tap by an unsteady hand",             Move = PlayMove.Tap,  Timing = T(0.12f, drift: 0.12f), Means = PlayReading.Tap },
                new() { Name = "flick at 0.05 s",                     Move = PlayMove.FlickRight, Timing = T(flickAt: 0.05f), Means = PlayReading.Flick },
                new() { Name = "flick at 0.20 s",                     Move = PlayMove.FlickLeft,  Timing = T(flickAt: 0.20f), Means = PlayReading.Flick, Deciding = 0.20f },
                new() { Name = "pointer thrown at 0.24 s",            Move = PlayMove.FlickRight, Timing = T(flickAt: 0.24f), Means = PlayReading.Hold, Deciding = 0.24f },
                new() { Name = "drift while holding",                 Move = PlayMove.Hold, Timing = T(0.60f, drift: 0.13f), Means = PlayReading.Hold },
                new() { Name = "both hands 0.03 s apart, held",       Move = PlayMove.Great, Hand = CastingHand.Both, Timing = T(0.50f, apart: 0.03f), Means = PlayReading.Great },
                new() { Name = "both hands 0.08 s apart, held",       Move = PlayMove.Great, Hand = CastingHand.Both, Timing = T(0.55f, apart: 0.08f), Means = PlayReading.Great },
                new() { Name = "both hands 0.03 s apart, tapped",     Move = PlayMove.Great, Hand = CastingHand.Both, Timing = T(0.10f, apart: 0.03f), Means = PlayReading.TwoTaps },
                new() { Name = "both hands 0.08 s apart, tapped",     Move = PlayMove.Great, Hand = CastingHand.Both, Timing = T(0.16f, apart: 0.08f), Means = PlayReading.TwoTaps },
            };
            if (rig == PlayRig.Mouse)
            {
                edges.Add(new PlayEdge { Name = "right button let go after 0.19 s", Move = PlayMove.Tap,  Hand = CastingHand.Right, Timing = T(0.19f), Means = PlayReading.Tap, Deciding = 0.19f });
                edges.Add(new PlayEdge { Name = "right button flick at 0.20 s", Move = PlayMove.FlickUp, Hand = CastingHand.Right, Timing = T(flickAt: 0.20f), Means = PlayReading.Flick, Deciding = 0.20f });
            }
            return edges;
        }

        public bool Over => _at == null && All.TrueForAll(e => e.Judged || e.Tries >= MostTries);

        // ── Trying ────────────────────────────────────────────────────────────

        public PlayOrder Next(in PlaySight see)
        {
            if (_at != null || see.Now < _nextAt) return PlayOrder.None;
            bool calm = see.LeftFree && see.RightFree && see.SameSpells && !see.Armed && !see.Held
                        && (see.Standing || see.Open && see.OpenLeft > NeedsRoom);
            if (!calm) return PlayOrder.None;

            // The least tried first, so that one that is always broken into does not hold up the rest.
            foreach (PlayEdge edge in All)
                if (!edge.Judged && edge.Tries < MostTries && (_at == null || edge.Tries < _at.Tries)) _at = edge;
            if (_at == null) return PlayOrder.None;

            _at.Tries++;
            _began   = see.Now;
            _until   = see.Now + Math.Max(_at.Timing.Hold, _at.Timing.FlickAt) + _at.Timing.Apart + SeenAfter;
            _seen    = PlayReading.Nothing;
            _spoilt  = false;
            _pressed = _decided = 0f;
            return new PlayOrder(_at.Move, _at.Hand, _at.Timing);
        }

        /// <summary>What really happened to the fingers, frame by frame: a frame may have made a gesture longer than asked.</summary>
        public void Fingers(float now, bool down, bool thrown)
        {
            if (_at == null) return;
            if (down && _pressed == 0f) _pressed = now;
            bool decides = _at.Timing.FlickAt > 0f ? thrown : !down;
            if (_pressed > 0f && _decided == 0f && decides) _decided = now;
        }

        // ── Seeing ────────────────────────────────────────────────────────────

        public void Hear(DuelEvent e)
        {
            if (_at == null) return;
            switch (e.Type)
            {
                case DuelEventType.CastReleased:
                    if (e.Detail == (int)CastShape.Bolt) _seen |= (_seen & PlayReading.Tap) != 0 ? PlayReading.TwoTaps : PlayReading.Tap;
                    else if (e.Detail == (int)CastShape.Sweep) _seen |= PlayReading.Flick;
                    break;
                case DuelEventType.StreamStarted:
                case DuelEventType.CastGathering:
                    _seen |= PlayReading.Hold;
                    break;
                case DuelEventType.StrikeHitPlayer:
                case DuelEventType.AttackParried:
                case DuelEventType.PlayerDodged:
                    _spoilt = true;
                    break;
            }
        }

        public void GreatBegins() { if (_at != null) _seen |= PlayReading.Great; }
        public void Spoil()       { if (_at != null) _spoilt = true; }

        public void Look(float now)
        {
            if (_at == null || now < _until && !_spoilt) return;
            PlayEdge edge = _at;
            _at     = null;
            _nextAt = now + Between;
            if (_spoilt || edge.Deciding > 0f && Moved(edge)) return;

            edge.Judged = true;
            // The second of two taps, and the hold that both hands grew out of, are part of the same reading.
            edge.Taken  = (_seen & PlayReading.TwoTaps) != 0 ? _seen & ~PlayReading.Tap
                        : (_seen & PlayReading.Great) != 0   ? _seen & ~PlayReading.Hold : _seen;
        }

        private bool Moved(PlayEdge edge)
        {
            if (_decided == 0f) return true;
            float took = _decided - _pressed;
            return edge.Deciding < Line ? took > Line - Clear : took < Line + Clear;
        }
    }
}
#endif
