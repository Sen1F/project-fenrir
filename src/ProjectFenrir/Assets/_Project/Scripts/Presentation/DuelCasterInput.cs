using System;
using Fenrir.Casting;
using Fenrir.Config;
using Fenrir.Duel;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.InputSystem.Controls;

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
        public void Wait()
        {
            Keyboard keys = Keyboard.current;
            Mouse mouse   = Mouse.current;
            if (keys != null)
            {
                if (keys.aKey.wasPressedThisFrame) Ask(e => e.Evade(Evasion.Left));
                if (keys.dKey.wasPressedThisFrame) Ask(e => e.Evade(Evasion.Right));
                if (keys.sKey.wasPressedThisFrame) Ask(e => e.Evade(Evasion.Back));
                if (keys.cKey.wasPressedThisFrame) Ask(e => e.Evade(Evasion.Duck));
                if (keys.qKey.wasPressedThisFrame) Ask(e => e.ChooseNext(Hand.Left));
                if (keys.eKey.wasPressedThisFrame) Ask(e => e.ChooseNext(Hand.Right));
                if (keys.fKey.wasPressedThisFrame) Ask(e => e.Conjure(Hand.Right));
                if (keys.rKey.wasPressedThisFrame || keys.spaceKey.wasPressedThisFrame) Ask(null);     // held or nothing
                _drawAsked = keys.rKey.isPressed && (_drawAsked || keys.rKey.wasPressedThisFrame);
            }
            Track(null, _left,  keys?.jKey, mouse?.leftButton,  mouse);
            Track(null, _right, keys?.lKey, mouse?.rightButton, mouse);
            if (keys == null) return;
            if (keys.leftArrowKey.wasPressedThisFrame)  Ask(e => Sweep(e, CastWay.Left));
            if (keys.rightArrowKey.wasPressedThisFrame) Ask(e => Sweep(e, CastWay.Right));
            if (keys.upArrowKey.wasPressedThisFrame)    Ask(e => Sweep(e, CastWay.Rising));
            if (keys.downArrowKey.wasPressedThisFrame)  Ask(e => Sweep(e, CastWay.Falling));
        }

        private void Ask(Action<DuelEngine> what) => _asked = what;

        public void Update(DuelEngine engine)
        {
            if (engine == null || !engine.IsCaster || engine.Outcome != DuelOutcome.Ongoing) return;
            Keyboard keys = Keyboard.current;
            Mouse mouse   = Mouse.current;

            Action<DuelEngine> asked = _asked;
            _asked = null;
            asked?.Invoke(engine);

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

                if (keys.rKey.wasPressedThisFrame || _drawAsked && keys.rKey.isPressed) _drawing = engine.Channel(true);
                _drawAsked = false;
                if (_drawing && !keys.rKey.isPressed) { _drawing = false; engine.Channel(false); }
            }

            Track(engine, _left,  keys?.jKey, mouse?.leftButton,  mouse);
            Track(engine, _right, keys?.lKey, mouse?.rightButton, mouse);

            if (keys == null) return;
            if (keys.leftArrowKey.wasPressedThisFrame)  Sweep(engine, CastWay.Left);
            if (keys.rightArrowKey.wasPressedThisFrame) Sweep(engine, CastWay.Right);
            if (keys.upArrowKey.wasPressedThisFrame)    Sweep(engine, CastWay.Rising);
            if (keys.downArrowKey.wasPressedThisFrame)  Sweep(engine, CastWay.Falling);
        }

        private void Track(DuelEngine engine, HandGesture hand, ButtonControl key, ButtonControl button, Mouse mouse)
        {
            bool keyed = key != null && (key.isPressed || key.wasPressedThisFrame), clicked = button != null && button.wasPressedThisFrame;
            bool held  = key != null && key.isPressed || button != null && button.isPressed;
            Vector2 at = mouse != null ? mouse.position.ReadValue() : Vector2.zero;
            if (engine == null)
            {
                bool pressed = clicked || key != null && key.wasPressedThisFrame;
                Action<DuelEngine> asked = hand.Wait(held, pressed, clicked, at.x, at.y, Screen.height);
                if (pressed || asked != null) Ask(asked);     // a newer press undoes an older wish
                return;
            }
            hand.Frame(engine, held, keyed || clicked, clicked, at.x, at.y, Screen.height);
        }

        /// <summary>An arrow key sweeps with the hand that is free, the right one first.</summary>
        private static void Sweep(DuelEngine engine, CastWay way)
            => engine.Sweep(way, engine.Hands.IsFree(Hand.Right) || !engine.Hands.IsFree(Hand.Left) ? Hand.Right : Hand.Left);
    }
}
