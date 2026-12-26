#if DEVELOPMENT_BUILD || UNITY_EDITOR
using System;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.InputSystem.LowLevel;

namespace Fenrir.Stage
{
    /// <summary>
    /// The scripted player's keyboard and mouse, plugged into the Input System, whose events the game
    /// cannot tell from real ones. The Mac's own are unplugged meanwhile, so whoever is using it cannot
    /// lend a hand.
    /// </summary>
    internal sealed class StagePlayerBody
    {
        private readonly List<InputDevice> _unplugged = new(), _found = new();
        private readonly Dictionary<string, Key> _names = new();
        private readonly HashSet<string> _sent = new();
        private Keyboard _keys, _theirs;
        private Mouse _mouse;
        private Vector2 _at;
        private InputSettings.BackgroundBehavior _behaviour;

        private static bool Plays(InputDevice device) => device is Keyboard || device is Pointer || device is Gamepad;

        /// <param name="listen">Leave the real keyboard on, for whoever looks on to close the game with.</param>
        public void PlugIn(bool listen)
        {
            // Without this the devices go deaf whenever another window is in front.
            _behaviour = InputSystem.settings.backgroundBehavior;
            InputSystem.settings.backgroundBehavior = InputSettings.BackgroundBehavior.IgnoreFocus;
            _theirs = listen ? Keyboard.current : null;
            foreach (InputDevice device in InputSystem.devices)
                if (Plays(device) && device.enabled && device != _theirs) _unplugged.Add(device);
            foreach (InputDevice device in _unplugged) InputSystem.DisableDevice(device);

            _keys  = InputSystem.AddDevice<Keyboard>("StagePlayerKeyboard");
            _mouse = InputSystem.AddDevice<Mouse>("StagePlayerMouse");
            _keys.MakeCurrent();
            _mouse.MakeCurrent();
        }

        /// <summary>Unplugs whatever of the Mac's own came back, such as a mouse that had been asleep. Returns how many did.</summary>
        public int KeepOthersOut()
        {
            if (_keys == null) return 0;
            int found = 0;
            foreach (InputDevice device in InputSystem.devices)
            {
                if (!device.enabled || device == _keys || device == _mouse || device == _theirs || !Plays(device)) continue;
                _found.Add(device);
            }
            foreach (InputDevice device in _found)
            {
                InputSystem.DisableDevice(device);
                if (!_unplugged.Contains(device)) _unplugged.Add(device);
                found++;
            }
            if (found == 0) return 0;
            _found.Clear();
            _keys.MakeCurrent();
            _mouse.MakeCurrent();
            return found;
        }

        /// <summary>The real devices play from here on; Escape still closes the game.</summary>
        public void HandOver()
        {
            Keyboard theirs = _theirs;
            Unplug();
            _theirs = theirs;
            _theirs?.MakeCurrent();
        }

        public void Unplug()
        {
            if (_keys == null) return;
            InputSystem.RemoveDevice(_keys);
            InputSystem.RemoveDevice(_mouse);
            _keys  = null;
            _mouse = null;
            foreach (InputDevice device in _unplugged)
                if (device.added) InputSystem.EnableDevice(device);
            _unplugged.Clear();
            InputSystem.settings.backgroundBehavior = _behaviour;
        }

        public bool TheyPressedEscape => _theirs != null && _theirs.added && _theirs.escapeKey.wasPressedThisFrame;

        /// <summary>Queues whatever changed. The game hears of it at its next input update.</summary>
        public void Send(StagePlayerFingers fingers)
        {
            if (_keys == null) return;
            // Theirs would stay the current one after a stray press.
            if (_theirs != null && Keyboard.current != _keys) _keys.MakeCurrent();

            var at = new Vector2(fingers.X, fingers.Y) * Screen.height;
            if (at == _at && _sent.SetEquals(fingers.Down)) return;

            var down = new List<Key>();
            foreach (string touch in fingers.Down) if (!PlayGesture.IsMouse(touch)) down.Add(Named(touch));
            InputSystem.QueueStateEvent(_keys, new KeyboardState(down.ToArray()));

            var state = new MouseState { position = at, delta = at - _at };
            state = state.WithButton(MouseButton.Left,  fingers.Down.Contains(PlayGesture.MouseLeft));
            state = state.WithButton(MouseButton.Right, fingers.Down.Contains(PlayGesture.MouseRight));
            InputSystem.QueueStateEvent(_mouse, state);

            _at = at;
            _sent.Clear();
            _sent.UnionWith(fingers.Down);
        }

        private Key Named(string name)
        {
            if (!_names.TryGetValue(name, out Key key))
                _names[name] = key = (Key)Enum.Parse(typeof(Key), name);     // a slip in the table should be loud
            return key;
        }
    }
}
#endif
