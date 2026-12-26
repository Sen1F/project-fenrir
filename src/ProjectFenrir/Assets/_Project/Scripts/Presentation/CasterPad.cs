using System;
using Fenrir.Casting;
using Fenrir.Config;

namespace Fenrir.Presentation
{
    /// <summary>One button in one frame.</summary>
    public struct PadButton
    {
        public bool Held;
        /// <summary>It went down since the last frame, even if it is up again.</summary>
        public bool Pressed;
    }

    /// <summary>What a pad's controls say in one frame, by where they lie. Sticks and triggers are 0 to 1, up and right positive.</summary>
    public struct PadFrame
    {
        /// <summary>Tells one pad from another; 0 when there is none.</summary>
        public int Id;
        public float LeftX, LeftY, RightX, RightY, LeftTrigger, RightTrigger;
        public PadButton LeftShoulder, South, East, West, North, DpadLeft, DpadRight;
    }

    /// <summary>A stick that says one thing for each push: it has to come back towards the middle before the next.</summary>
    public sealed class PadStick
    {
        private bool _armed;     // not until it has been seen at rest: a stick already pushed over means nothing new

        public void Rest() => _armed = false;

        public CastWay Read(float x, float y)
        {
            float far = x * x + y * y;
            if (far < GameConfig.PadStickRearm * GameConfig.PadStickRearm) _armed = true;
            if (!_armed || far < GameConfig.PadStickFlick * GameConfig.PadStickFlick) return CastWay.None;
            _armed = false;
            return Math.Abs(x) >= Math.Abs(y) ? (x < 0f ? CastWay.Left : CastWay.Right) : (y > 0f ? CastWay.Rising : CastWay.Falling);
        }
    }

    /// <summary>
    /// A pad's layout in a caster's duel, by the position of its buttons so that any pad will do. Reads no
    /// device: it turns what the pad says in a frame into what the player wants, and adds it to what the keys say.
    ///
    /// The triggers are the two hands and the right stick sweeps, as the arrow keys do. The left shoulder guards.
    /// East evades to the side the left stick leans, or back; south ducks. West draws, north conjures or lets go,
    /// and the d-pad's sides change the hands' spells.
    /// </summary>
    public sealed class CasterPad
    {
        private readonly PadStick _sweeps = new();
        private bool _left, _right;     // the triggers
        private bool _known;            // seen since the last rest, so that a trigger already down is not a new press
        private int  _id;

        /// <summary>Starts afresh. What is held goes on being held, but counts as pressed no more.</summary>
        public void Rest()
        {
            _sweeps.Rest();
            _left = _right = _known = false;
        }

        /// <summary>Adds what the pad asks for. False if the pad used until now is gone, and with it whatever it held.</summary>
        public bool Add(in PadFrame pad, ref CasterFrame frame)
        {
            bool stays = _id == 0 || pad.Id == _id;
            if (pad.Id != _id) Rest();
            _id = pad.Id;
            if (_id == 0) return stays;

            Trigger(pad.LeftTrigger,  ref _left,  ref frame.Left);
            Trigger(pad.RightTrigger, ref _right, ref frame.Right);
            _known = true;

            switch (_sweeps.Read(pad.RightX, pad.RightY))
            {
                case CastWay.Left:    frame.SweepLeft    = true; break;
                case CastWay.Right:   frame.SweepRight   = true; break;
                case CastWay.Rising:  frame.SweepRising  = true; break;
                case CastWay.Falling: frame.SweepFalling = true; break;
            }

            if (pad.East.Pressed)
            {
                // Down and up both mean back: nothing in the duel steps towards the enemy.
                bool aside = Math.Abs(pad.LeftX) >= GameConfig.PadStickLean && Math.Abs(pad.LeftX) >= Math.Abs(pad.LeftY);
                if (!aside) frame.StepBack = true;
                else if (pad.LeftX < 0f) frame.StepLeft = true;
                else frame.StepRight = true;
            }
            frame.Duck      |= pad.South.Pressed;
            frame.Conjure   |= pad.North.Pressed;
            frame.NextLeft  |= pad.DpadLeft.Pressed;
            frame.NextRight |= pad.DpadRight.Pressed;
            frame.Guard.Held   |= pad.LeftShoulder.Held;
            frame.Guard.Pressed |= pad.LeftShoulder.Pressed;
            frame.Draw.Held    |= pad.West.Held;
            frame.Draw.Pressed |= pad.West.Pressed;
            return stays;
        }

        private void Trigger(float value, ref bool down, ref HandFrame hand)
        {
            bool was = down;
            down = value >= (was ? GameConfig.PadTriggerRelease : GameConfig.PadTriggerPress);
            hand.Held    |= down;
            hand.Pressed |= down && !was && _known;
        }
    }
}
