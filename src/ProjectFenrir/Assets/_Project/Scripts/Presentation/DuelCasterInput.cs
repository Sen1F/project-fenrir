using Fenrir.Casting;
using Fenrir.Config;
using Fenrir.Duel;
using UnityEngine;
using UnityEngine.InputSystem;

namespace Fenrir.Presentation
{
    /// <summary>
    /// Keyboard and mouse for a caster's duel. Call <see cref="Update"/> once a frame with the fight
    /// under way; it turns the devices into the fight's intents and holds no rules of its own.
    ///
    /// Left and right mouse button, or J and L, are the two hands: tap for a bolt, flick (or an
    /// arrow key) for a sweep, hold for the hand's paid spell, both held for the great cast. Q and E
    /// change the left and right hand's spell. Space is the guard, F conjures the weapon or lets it
    /// go, R draws energy while held. A and D sidestep, S steps back, C ducks. Every move is within
    /// reach of the keys alone, so a bare trackpad is enough.
    /// </summary>
    public sealed class DuelCasterInput
    {
        private readonly bool[]    _down  = new bool[2];
        private readonly bool[]    _mouse = new bool[2];   // the press on that hand came from the mouse
        private readonly Vector2[] _from  = new Vector2[2];
        private bool _drawing;

        /// <summary>Lets go of everything, for a pause or the end of a fight. Nothing held is cast or paid for.</summary>
        public void ReleaseAll(DuelEngine engine)
        {
            if (engine == null) return;
            for (int i = 0; i < _down.Length; i++)
                if (_down[i]) { _down[i] = false; engine.HandForget((Hand)i); }
            if (_drawing) { _drawing = false; engine.Channel(false); }
            engine.SetBlock(false);
        }

        public void Update(DuelEngine engine)
        {
            if (engine == null || !engine.IsCaster || engine.Outcome != DuelOutcome.Ongoing) return;
            Keyboard keys = Keyboard.current;
            Mouse mouse   = Mouse.current;

            // Defences first: an evasion in the same frame as a press must not be answered by the press.
            if (keys != null)
            {
                if (keys.aKey.wasPressedThisFrame) engine.Evade(Evasion.Left);
                if (keys.dKey.wasPressedThisFrame) engine.Evade(Evasion.Right);
                if (keys.sKey.wasPressedThisFrame) engine.Evade(Evasion.Back);
                if (keys.cKey.wasPressedThisFrame) engine.Evade(Evasion.Duck);
                engine.SetBlock(keys.spaceKey.isPressed);

                if (keys.qKey.wasPressedThisFrame) engine.ChooseNext(Hand.Left);
                if (keys.eKey.wasPressedThisFrame) engine.ChooseNext(Hand.Right);
                if (keys.fKey.wasPressedThisFrame) engine.Conjure(Hand.Right);

                if (keys.rKey.wasPressedThisFrame) _drawing = engine.Channel(true);
                if (_drawing && !keys.rKey.isPressed) { _drawing = false; engine.Channel(false); }
            }

            bool left  = (keys != null && keys.jKey.isPressed) || (mouse != null && mouse.leftButton.isPressed);
            bool right = (keys != null && keys.lKey.isPressed) || (mouse != null && mouse.rightButton.isPressed);
            // A trackpad's tap can begin and end inside one frame.
            bool tapLeft  = (keys != null && keys.jKey.wasPressedThisFrame) || (mouse != null && mouse.leftButton.wasPressedThisFrame);
            bool tapRight = (keys != null && keys.lKey.wasPressedThisFrame) || (mouse != null && mouse.rightButton.wasPressedThisFrame);
            Track(engine, Hand.Left, left, tapLeft, mouse != null && mouse.leftButton.isPressed, mouse);
            Track(engine, Hand.Right, right, tapRight, mouse != null && mouse.rightButton.isPressed, mouse);

            if (keys == null) return;
            if (keys.leftArrowKey.wasPressedThisFrame)  Sweep(engine, CastWay.Left);
            if (keys.rightArrowKey.wasPressedThisFrame) Sweep(engine, CastWay.Right);
            if (keys.upArrowKey.wasPressedThisFrame)    Sweep(engine, CastWay.Rising);
            if (keys.downArrowKey.wasPressedThisFrame)  Sweep(engine, CastWay.Falling);
        }

        private void Track(DuelEngine engine, Hand hand, bool held, bool tapped, bool byMouse, Mouse mouse)
        {
            int i = (int)hand;
            if (held && !_down[i])
            {
                _down[i]  = true;
                _mouse[i] = byMouse;
                if (byMouse) _from[i] = mouse.position.ReadValue();
                engine.HandPress(hand);
            }
            else if (!held && _down[i])
            {
                // A quick flick may cross the distance in the very frame it is let go.
                ReadFlick(engine, hand, mouse);
                _down[i] = false;
                engine.HandRelease(hand);
            }
            else if (!held && tapped)
            {
                engine.HandPress(hand);
                engine.HandRelease(hand);
            }
            else if (held && byMouse) ReadFlick(engine, hand, mouse);
        }

        private void ReadFlick(DuelEngine engine, Hand hand, Mouse mouse)
        {
            int i = (int)hand;
            if (!_mouse[i] || mouse == null) return;
            // The fight itself refuses a flick once the press has become a hold.
            Vector2 moved = mouse.position.ReadValue() - _from[i];
            if (moved.magnitude < GameConfig.FlickScreenFraction * Screen.height) return;
            _mouse[i] = false;
            engine.HandFlick(hand, WayOf(moved));
        }

        /// <summary>An arrow key sweeps with the hand that is free, the right one first.</summary>
        private static void Sweep(DuelEngine engine, CastWay way)
            => engine.Sweep(way, engine.Hands.IsFree(Hand.Right) || !engine.Hands.IsFree(Hand.Left) ? Hand.Right : Hand.Left);

        private static CastWay WayOf(Vector2 moved)
            => Mathf.Abs(moved.x) >= Mathf.Abs(moved.y)
                ? (moved.x < 0f ? CastWay.Left : CastWay.Right)
                : (moved.y > 0f ? CastWay.Rising : CastWay.Falling);
    }
}
