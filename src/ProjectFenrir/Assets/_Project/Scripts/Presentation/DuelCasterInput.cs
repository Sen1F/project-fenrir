using Fenrir.Duel;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.InputSystem.Controls;

namespace Fenrir.Presentation
{
    /// <summary>
    /// Keyboard, mouse and pad for a caster's duel. Call <see cref="Update"/> once a frame with the fight
    /// under way; it reads the devices, any of which may be used in turn, and <see cref="CasterControls"/>
    /// does the rest.
    ///
    /// Left and right mouse button, or J and L, are the two hands: tap for a bolt, flick (or an
    /// arrow key) for a sweep, hold for the hand's paid spell, both held for the great cast. Q and E
    /// change the left and right hand's spell. Space is the guard, F conjures the weapon or lets it
    /// go, R draws energy while held. A and D sidestep, S steps back, C ducks. Every move is within
    /// reach of the keys alone, so a bare trackpad is enough. A pad's layout is <see cref="CasterPad"/>'s.
    /// </summary>
    public sealed class DuelCasterInput
    {
        private readonly CasterControls _controls = new();
        private readonly CasterPad _pad = new();

        /// <summary>Lets go of everything, for a pause or the end of a fight. Nothing held is cast or paid for.</summary>
        public void ReleaseAll(DuelEngine engine)
        {
            _controls.ReleaseAll(engine);
            _pad.Rest();
        }

        /// <summary>
        /// Call once a frame instead while the enemy is still coming up and nothing can be done. The last thing asked
        /// for, and whatever is still held, happen in the first <see cref="Update"/>.
        /// </summary>
        public void Wait() => _controls.Wait(Read(null));

        public void Update(DuelEngine engine) => _controls.Update(engine, Read(engine));

        private CasterFrame Read(DuelEngine engine)
        {
            var frame = new CasterFrame { Height = Screen.height };
            // A pad pulled out holds nothing any more, and what it held was not let go of on purpose.
            if (!_pad.Add(PadInUse.Read(), ref frame)) _controls.ReleaseAll(engine);

            Keyboard keys = Keyboard.current;
            Mouse mouse   = Mouse.current;
            if (keys != null)
            {
                frame.StepLeft     |= keys.aKey.wasPressedThisFrame;
                frame.StepRight    |= keys.dKey.wasPressedThisFrame;
                frame.StepBack     |= keys.sKey.wasPressedThisFrame;
                frame.Duck         |= keys.cKey.wasPressedThisFrame;
                frame.NextLeft     |= keys.qKey.wasPressedThisFrame;
                frame.NextRight    |= keys.eKey.wasPressedThisFrame;
                frame.Conjure      |= keys.fKey.wasPressedThisFrame;
                frame.SweepLeft    |= keys.leftArrowKey.wasPressedThisFrame;
                frame.SweepRight   |= keys.rightArrowKey.wasPressedThisFrame;
                frame.SweepRising  |= keys.upArrowKey.wasPressedThisFrame;
                frame.SweepFalling |= keys.downArrowKey.wasPressedThisFrame;
                Add(keys.spaceKey, ref frame.Guard);
                Add(keys.rKey,     ref frame.Draw);
                Add(keys.jKey,     ref frame.Left);
                Add(keys.lKey,     ref frame.Right);
            }
            if (mouse != null)
            {
                Vector2 at = mouse.position.ReadValue();
                (frame.X, frame.Y) = (at.x, at.y);
                Add(mouse.leftButton,  ref frame.Left);
                Add(mouse.rightButton, ref frame.Right);
                frame.Left.Clicked  = mouse.leftButton.wasPressedThisFrame;
                frame.Right.Clicked = mouse.rightButton.wasPressedThisFrame;
            }
            return frame;
        }

        private static void Add(ButtonControl key, ref PadButton button)
        {
            button.Held    |= key.isPressed;
            button.Pressed |= key.wasPressedThisFrame;
        }

        private static void Add(ButtonControl key, ref HandFrame hand)
        {
            hand.Held    |= key.isPressed;
            hand.Pressed |= key.wasPressedThisFrame;
        }
    }
}
