using System;
using Fenrir.Casting;
using Fenrir.Config;
using Fenrir.Duel;

namespace Fenrir.Presentation
{
    /// <summary>One hand in one frame, whichever devices hold it.</summary>
    public struct HandFrame
    {
        public bool Held;
        /// <summary>It went down since the last frame, even if it is up again.</summary>
        public bool Pressed;
        /// <summary>It was the pointer's own button that did, so that moving the pointer means something.</summary>
        public bool Clicked;
    }

    /// <summary>What all the devices together ask for in one frame. The pointer is in pixels.</summary>
    public struct CasterFrame
    {
        public HandFrame Left, Right;
        public bool StepLeft, StepRight, StepBack, Duck;
        public bool SweepLeft, SweepRight, SweepRising, SweepFalling;
        public bool NextLeft, NextRight, Conjure;
        public PadButton Guard, Draw;
        public float X, Y, Height;
    }

    /// <summary>
    /// Turns what the devices ask for into the fight's intents. Knows no device and holds no rules of its own,
    /// so that everything a player can press can be tested.
    /// </summary>
    public sealed class CasterControls
    {
        private readonly HandGesture _left = new(Hand.Left), _right = new(Hand.Right);
        private bool _drawing;
        private Action<DuelEngine> _asked;     // the last thing asked for before the fight began
        private bool _drawAsked;

        /// <summary>Lets go of everything, for a pause or the end of a fight. Nothing held is cast or paid for.</summary>
        public void ReleaseAll(DuelEngine engine)
        {
            (_asked, _drawAsked) = (null, false);
            _left.Forget(engine);
            _right.Forget(engine);
            if (engine == null) return;
            if (_drawing) { _drawing = false; engine.Channel(false); }
            engine.SetBlock(false);
        }

        /// <summary>
        /// Call once a frame instead while the enemy is still coming up and nothing can be done. The last thing asked
        /// for, and whatever is still held, happen in the first <see cref="Update"/>.
        /// </summary>
        public void Wait(in CasterFrame now)
        {
            if (now.StepLeft)  Ask(e => e.Evade(Evasion.Left));
            if (now.StepRight) Ask(e => e.Evade(Evasion.Right));
            if (now.StepBack)  Ask(e => e.Evade(Evasion.Back));
            if (now.Duck)      Ask(e => e.Evade(Evasion.Duck));
            if (now.NextLeft)  Ask(e => e.ChooseNext(Hand.Left));
            if (now.NextRight) Ask(e => e.ChooseNext(Hand.Right));
            if (now.Conjure)   Ask(e => e.Conjure(Hand.Right));
            if (now.Draw.Pressed || now.Guard.Pressed) Ask(null);     // held or nothing
            _drawAsked = now.Draw.Held && (_drawAsked || now.Draw.Pressed);

            Wait(_left,  now.Left,  now);
            Wait(_right, now.Right, now);

            if (now.SweepLeft)    Ask(e => Sweep(e, CastWay.Left));
            if (now.SweepRight)   Ask(e => Sweep(e, CastWay.Right));
            if (now.SweepRising)  Ask(e => Sweep(e, CastWay.Rising));
            if (now.SweepFalling) Ask(e => Sweep(e, CastWay.Falling));
        }

        private void Wait(HandGesture hand, HandFrame at, in CasterFrame now)
        {
            Action<DuelEngine> asked = hand.Wait(at.Held, at.Pressed, at.Clicked, now.X, now.Y, now.Height);
            if (at.Pressed || asked != null) Ask(asked);     // a newer press undoes an older wish
        }

        private void Ask(Action<DuelEngine> what) => _asked = what;

        public void Update(DuelEngine engine, in CasterFrame now)
        {
            if (engine == null || !engine.IsCaster || engine.Outcome != DuelOutcome.Ongoing) return;

            Action<DuelEngine> asked = _asked;
            _asked = null;
            asked?.Invoke(engine);

            // Defences first: an evasion in the same frame as a press must not be answered by the press.
            if (now.StepLeft)  engine.Evade(Evasion.Left);
            if (now.StepRight) engine.Evade(Evasion.Right);
            if (now.StepBack)  engine.Evade(Evasion.Back);
            if (now.Duck)      engine.Evade(Evasion.Duck);
            engine.SetBlock(now.Guard.Held);

            if (now.NextLeft)  engine.ChooseNext(Hand.Left);
            if (now.NextRight) engine.ChooseNext(Hand.Right);
            if (now.Conjure)   engine.Conjure(Hand.Right);

            if (now.Draw.Pressed || _drawAsked && now.Draw.Held) _drawing = engine.Channel(true);
            _drawAsked = false;
            if (_drawing && !now.Draw.Held) { _drawing = false; engine.Channel(false); }

            _left.Frame(engine,  now.Left.Held,  now.Left.Pressed,  now.Left.Clicked,  now.X, now.Y, now.Height);
            _right.Frame(engine, now.Right.Held, now.Right.Pressed, now.Right.Clicked, now.X, now.Y, now.Height);

            if (now.SweepLeft)    Sweep(engine, CastWay.Left);
            if (now.SweepRight)   Sweep(engine, CastWay.Right);
            if (now.SweepRising)  Sweep(engine, CastWay.Rising);
            if (now.SweepFalling) Sweep(engine, CastWay.Falling);
        }

        /// <summary>A sweep that no hand was named for is made with the one that is free, the right one first.</summary>
        private static void Sweep(DuelEngine engine, CastWay way)
            => engine.Sweep(way, engine.Hands.IsFree(Hand.Right) || !engine.Hands.IsFree(Hand.Left) ? Hand.Right : Hand.Left);
    }
}
