using Fenrir.Casting;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.InputSystem.Controls;

namespace Fenrir.Presentation
{
    /// <summary>
    /// The pad in the player's hands, if there is one, and whether it was the last thing they used: hints
    /// name its buttons then, and the keys otherwise. Looks once a frame.
    /// </summary>
    public static class PadInUse
    {
        private static int _frame = -1;
        private static Gamepad _pad;
        private static bool _last, _pulled;

        /// <summary>A pad was used last, not the keys, the mouse or a finger.</summary>
        public static bool Last { get { Look(); return _last; } }

        /// <summary>The pad last used went away in this frame: pulled out, switched off or asleep.</summary>
        public static bool Pulled { get { Look(); return _pulled; } }

        public static Gamepad Device { get { Look(); return _pad; } }

        private static bool Here(InputDevice device) => device != null && device.added && device.enabled;

        private static void Look()
        {
            if (Time.frameCount == _frame) return;
            _frame = Time.frameCount;

            _pulled = _last && !Here(_pad);
            if (_pulled) _last = false;
            if (Here(Gamepad.current)) _pad = Gamepad.current;
            else if (!Here(_pad))
            {
                _pad = null;
                foreach (Gamepad pad in Gamepad.all)
                    if (Here(pad)) { _pad = pad; break; }
            }

            if (Touched()) _last = false;
            if (_pad != null && Touched(_pad)) _last = true;
        }

        // A stick at rest is never quite still, so only a push counts.
        private static bool Touched(Gamepad pad)
        {
            foreach (InputControl control in pad.allControls)
                if (control is ButtonControl button && !button.synthetic && button.wasPressedThisFrame) return true;
            return Pushed(pad.leftStick) || Pushed(pad.rightStick);
        }

        private static bool Pushed(StickControl stick) => stick.ReadValue().magnitude >= Config.GameConfig.PadStickFlick;

        private static bool Touched()
        {
            Mouse mouse = Mouse.current;
            return Keyboard.current != null && Keyboard.current.anyKey.wasPressedThisFrame
                || mouse != null && (mouse.leftButton.wasPressedThisFrame || mouse.rightButton.wasPressedThisFrame)
                || Touchscreen.current != null && Touchscreen.current.primaryTouch.press.wasPressedThisFrame;
        }

        public static PadFrame Read()
        {
            Gamepad pad = Device;
            if (pad == null) return default;
            Vector2 left = pad.leftStick.ReadValue(), right = pad.rightStick.ReadValue();
            return new PadFrame
            {
                Id = pad.deviceId,
                LeftX = left.x, LeftY = left.y, RightX = right.x, RightY = right.y,
                LeftTrigger = Pull(pad.leftTrigger), RightTrigger = Pull(pad.rightTrigger),
                LeftShoulder = Of(pad.leftShoulder),
                South = Of(pad.buttonSouth), East = Of(pad.buttonEast), West = Of(pad.buttonWest), North = Of(pad.buttonNorth),
                DpadLeft = Of(pad.dpad.left), DpadRight = Of(pad.dpad.right),
            };
        }

        // Pulled and let go between two frames is a pull all the same.
        private static float Pull(ButtonControl trigger) => trigger.wasPressedThisFrame ? 1f : trigger.ReadValue();
        private static PadButton Of(ButtonControl button) => new PadButton { Held = button.isPressed, Pressed = button.wasPressedThisFrame };

        // ── Menus ─────────────────────────────────────────────────────────────

        /// <summary>The lower button of the right hand: yes, this one.</summary>
        public static bool Confirms => Device != null && _pad.buttonSouth.wasPressedThisFrame;
        /// <summary>The right button of the right hand: back.</summary>
        public static bool GoesBack => Device != null && _pad.buttonEast.wasPressedThisFrame;
        /// <summary>The right shoulder, which does nothing in a fight: past this part of practice.</summary>
        public static bool Skips    => Device != null && _pad.rightShoulder.wasPressedThisFrame;
        public static bool Pauses   => Device != null && _pad.startButton.wasPressedThisFrame;

        /// <summary>Which way the d-pad was pressed or the left stick pushed in this frame. Each reader brings a stick of its own.</summary>
        public static Vector2 Moves(PadStick stick)
        {
            if (Device == null)
            {
                stick.Rest();
                return Vector2.zero;
            }
            Vector2 at = _pad.leftStick.ReadValue();
            CastWay way = stick.Read(at.x, at.y);
            if (_pad.dpad.up.wasPressedThisFrame    || way == CastWay.Rising)  return Vector2.up;
            if (_pad.dpad.down.wasPressedThisFrame  || way == CastWay.Falling) return Vector2.down;
            if (_pad.dpad.left.wasPressedThisFrame  || way == CastWay.Left)    return Vector2.left;
            if (_pad.dpad.right.wasPressedThisFrame || way == CastWay.Right)   return Vector2.right;
            return Vector2.zero;
        }

        // ── Rumble ────────────────────────────────────────────────────────────

        private const float HitLow = 0.45f, HitHigh = 0.2f, HitSeconds = 0.18f;
        private const float BlockLow = 0.12f, BlockHigh = 0.1f, BlockSeconds = 0.07f;
        private const float ParryLow = 0f, ParryHigh = 0.4f, ParrySeconds = 0.09f;
        private static float _stillAt;
        private static Gamepad _shaken;

        /// <summary>A short, light shake for a hit taken, a block and a parry; nothing for the rest. The caller has asked the setting.</summary>
        public static void Feel(HapticCue cue)
        {
            if (!Last) return;
            (float low, float high, float seconds) = cue switch
            {
                HapticCue.Heavy     => (HitLow, HitHigh, HitSeconds),
                HapticCue.Light     => (BlockLow, BlockHigh, BlockSeconds),
                HapticCue.DoubleTap => (ParryLow, ParryHigh, ParrySeconds),
                _                   => (0f, 0f, 0f),
            };
            if (seconds <= 0f) return;
            _pad.SetMotorSpeeds(low, high);
            _shaken  = _pad;
            _stillAt = Time.unscaledTime + seconds;
        }

        /// <summary>So that no press goes unnoticed on a screen that does not ask, and because a pad shakes until it is told to stop.</summary>
        public static void EachFrame()
        {
            Look();
            if (_shaken == null || Time.unscaledTime < _stillAt) return;
            if (Here(_shaken)) _shaken.ResetHaptics();
            _shaken = null;
        }
    }
}
