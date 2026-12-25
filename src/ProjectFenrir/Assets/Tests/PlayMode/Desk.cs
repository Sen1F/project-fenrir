using System;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.InputSystem.LowLevel;

namespace Fenrir.Tests.PlayMode
{
    /// <summary>
    /// A keyboard and a mouse of the tests' own, whose events the game cannot tell from real ones. Whatever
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

        public readonly HashSet<Key> Keys = new();
        public bool LeftButton, RightButton;
        /// <summary>In screen heights from the lower left.</summary>
        public Vector2 Pointer = new Vector2(0.5f, 0.5f);

        public Desk()
        {
            _background = InputSystem.settings.backgroundBehavior;
            InputSystem.settings.backgroundBehavior = InputSettings.BackgroundBehavior.IgnoreFocus;
#if UNITY_EDITOR
            _editor = InputSystem.settings.editorInputBehaviorInPlayMode;
            InputSystem.settings.editorInputBehaviorInPlayMode = InputSettings.EditorInputBehaviorInPlayMode.AllDeviceInputAlwaysGoesToGameView;
#endif
            foreach (InputDevice device in InputSystem.devices)
                if ((device is Keyboard || device is Pointer) && device.enabled) _others.Add(device);
            foreach (InputDevice device in _others) InputSystem.DisableDevice(device);
            _keys  = InputSystem.AddDevice<Keyboard>();
            _mouse = InputSystem.AddDevice<Mouse>();
            _keys.MakeCurrent();
            _mouse.MakeCurrent();
            Send();
        }

        /// <summary>The game hears of what is down now in its next frame.</summary>
        public void Send()
        {
            var down = new Key[Keys.Count];
            Keys.CopyTo(down);
            InputSystem.QueueStateEvent(_keys, new KeyboardState(down));
            InputSystem.QueueStateEvent(_mouse, new MouseState { position = Pointer * Screen.height }
                .WithButton(MouseButton.Left, LeftButton).WithButton(MouseButton.Right, RightButton));
        }

        public void Dispose()
        {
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
