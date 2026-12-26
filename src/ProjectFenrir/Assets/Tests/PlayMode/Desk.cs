using System;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.InputSystem.LowLevel;

namespace Fenrir.Tests.PlayMode
{
    /// <summary>
    /// A keyboard, a mouse and, once plugged in, a pad of the tests' own, whose events the game cannot tell from real ones. Whatever
    /// else is plugged in is deaf meanwhile. Works without window focus.
    /// </summary>
    internal sealed class Desk : IDisposable
    {
        private readonly List<InputDevice> _others = new();
        private readonly InputSettings.BackgroundBehavior _background;
#if UNITY_EDITOR
        private readonly InputSettings.EditorInputBehaviorInPlayMode _editor;
#endif
        private readonly Keyboard _keys;
        private readonly Mouse _mouse;
        private Gamepad _pad;

        public readonly HashSet<Key> Keys = new();
        public bool LeftButton, RightButton;
        /// <summary>In screen heights from the lower left.</summary>
        public Vector2 Pointer = new Vector2(0.5f, 0.5f);
        /// <summary>What the pad says, once it is plugged in.</summary>
        public readonly HashSet<GamepadButton> Buttons = new();
        public Vector2 LeftStick, RightStick;
        public float LeftTrigger, RightTrigger;

        public Desk()
        {
            _background = InputSystem.settings.backgroundBehavior;
            InputSystem.settings.backgroundBehavior = InputSettings.BackgroundBehavior.IgnoreFocus;
#if UNITY_EDITOR
            _editor = InputSystem.settings.editorInputBehaviorInPlayMode;
            InputSystem.settings.editorInputBehaviorInPlayMode = InputSettings.EditorInputBehaviorInPlayMode.AllDeviceInputAlwaysGoesToGameView;
#endif
            foreach (InputDevice device in InputSystem.devices)
                if ((device is Keyboard || device is Pointer || device is Gamepad) && device.enabled) _others.Add(device);
            foreach (InputDevice device in _others) InputSystem.DisableDevice(device);
            _keys  = InputSystem.AddDevice<Keyboard>();
            _mouse = InputSystem.AddDevice<Mouse>();
            _keys.MakeCurrent();
            _mouse.MakeCurrent();
            Send();
        }

        public void PlugPadIn()
        {
            _pad = InputSystem.AddDevice<Gamepad>();
            Send();
        }

        public void PullPadOut()
        {
            if (_pad != null) InputSystem.RemoveDevice(_pad);
            _pad = null;
        }

        /// <summary>The game hears of what is down now in its next frame.</summary>
        public void Send()
        {
            var down = new Key[Keys.Count];
            Keys.CopyTo(down);
            InputSystem.QueueStateEvent(_keys, new KeyboardState(down));
            InputSystem.QueueStateEvent(_mouse, new MouseState { position = Pointer * Screen.height }
                .WithButton(MouseButton.Left, LeftButton).WithButton(MouseButton.Right, RightButton));
            if (_pad == null) return;
            var state = new GamepadState { leftStick = LeftStick, rightStick = RightStick, leftTrigger = LeftTrigger, rightTrigger = RightTrigger };
            foreach (GamepadButton button in Buttons) state = state.WithButton(button);
            InputSystem.QueueStateEvent(_pad, state);
        }

        public void Dispose()
        {
            PullPadOut();
            InputSystem.RemoveDevice(_keys);
            InputSystem.RemoveDevice(_mouse);
            foreach (InputDevice device in _others)
                if (device.added) InputSystem.EnableDevice(device);
            InputSystem.settings.backgroundBehavior = _background;
#if UNITY_EDITOR
            InputSystem.settings.editorInputBehaviorInPlayMode = _editor;
#endif
        }
    }
}
