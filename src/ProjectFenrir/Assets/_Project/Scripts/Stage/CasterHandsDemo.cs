using System;
using System.Collections.Generic;
using UnityEngine;

namespace Fenrir.Stage
{
    /// <summary>
    /// Plays every move of the hands, one after another, without any rules behind it. For looking at
    /// them: in a development build, or picture by picture in a test.
    /// </summary>
    public sealed class CasterHandsDemo
    {
        public readonly struct Beat
        {
            public readonly float At, Lasts;
            public readonly string Label;
            public readonly Action<ICasterHands> Do;
            public Beat(float at, float lasts, string label, Action<ICasterHands> act) { At = at; Lasts = lasts; Label = label; Do = act; }
        }

        private const float Flight = 0.15f, LashFlight = 0.16f, GreatFlight = 0.32f;
        private const float Lasting = 100f;
        private const float InTurn = 0.30f;      // between casts of a flowing string

        private readonly List<Beat> _beats = new();
        private readonly Func<Vector3> _target;
        private float _end;
        private int _next;

        public float Clock { get; private set; }
        public bool Done => Clock >= _end && _next >= _beats.Count;
        public IReadOnlyList<Beat> Beats => _beats;

        /// <param name="target">Where the enemy's breast is now.</param>
        public CasterHandsDemo(Func<Vector3> target)
        {
            _target = target;
            Show("stance", 2.4f, h => { h.Hold(Hand.Both, "bolt"); });
            Alone("tap_right", 0.75f, h => h.Bolt(Hand.Right, T, Flight));
            Alone("tap_left", 0.75f, h => h.Bolt(Hand.Left, T, Flight));
            In("taps_in_turn", h => h.Bolt(Hand.Left, T, Flight), h => h.Bolt(Hand.Right, T, Flight), h => h.Bolt(Hand.Left, T, Flight), h => h.Bolt(Hand.Right, T, Flight));
            foreach (Hand hand in new[] { Hand.Right, Hand.Left })
                foreach (Slash way in new[] { Slash.Left, Slash.Right, Slash.Up, Slash.Down })
                    Alone($"flick_{hand}_{way}".ToLowerInvariant(), 0.75f, h => h.Shape(hand, way, T, LashFlight));
            In("flicks_in_turn", h => h.Shape(Hand.Right, Slash.Left, T, LashFlight), h => h.Shape(Hand.Left, Slash.Up, T, LashFlight),
                                 h => h.Shape(Hand.Right, Slash.Right, T, LashFlight), h => h.Shape(Hand.Left, Slash.Down, T, LashFlight));
            _end += 0.4f;
            // The jab, the straight and the wing, run together: each fist is loaded while the other is out.
            _beats.Add(new Beat(_end + 0.23f, 0f, null, h => h.Bolt(Hand.Right, T, Flight)));
            _beats.Add(new Beat(_end + 0.52f, 0f, null, h => h.Shape(Hand.Left, Slash.Left, T, LashFlight)));
            Show("form", 1.3f, h => h.Bolt(Hand.Left, T, Flight));
            _beats.Sort((a, b) => a.At.CompareTo(b.At));
            _end += 1.2f;
            Show("guard", 0.7f, h => h.Ward(Hand.Both, true));
            Show("guard_struck", 0.6f, h => h.WardStruck(1f, false));
            Show("guard_perfect", 0.6f, h => h.WardStruck(1f, true));
            Show("guard_beaten", 0.8f, h => h.Throw(1f));
            Show("guard_cold", 0.7f, h => { h.Heat(0, Lasting); h.Ward(Hand.Both, true); });
            Show("guard_white", 0.7f, h => { h.Heat(2, Lasting); h.WardStruck(1f, false); });
            Show("guard_blows", 1.2f, h => h.WardStruck(1f, false));
            _beats.Add(new Beat(_end - 0.7f, 0f, null, h => h.WardStruck(0.7f, false)));
            Show("guard_down", 0.6f, h => { h.Heat(1, Lasting); h.Ward(Hand.Both, false); });
            Show("hurt", 1.0f, h => h.Throw(1f));
            Show("parry_left", 0.7f, h => h.Deflect(Hand.Left, Blow.Left));
            Show("parry_overhead", 0.7f, h => h.Deflect(Hand.Right, Blow.Overhead));
            Show("parry_right", 0.7f, h => h.Deflect(Hand.Left, Blow.Right));
            Show("fizzle", 0.9f, h => h.Fizzle(Hand.Right));
        }

        private Vector3 T => _target();

        private void Show(string label, float lasts, Action<ICasterHands> act)
        {
            _beats.Add(new Beat(_end, lasts, label, act));
            _end += lasts;
        }

        // A cast on its own, long enough after the last that the hand starts from its stance.
        private void Alone(string label, float lasts, Action<ICasterHands> act)
        {
            Show(label, lasts, act);
            _end += 0.55f;
        }

        private void In(string label, params Action<ICasterHands>[] casts)
        {
            for (int i = 0; i < casts.Length; i++) _beats.Add(new Beat(_end + i * InTurn, i == 0 ? casts.Length * InTurn + 0.3f : 0f, i == 0 ? label : null, casts[i]));
            _end += casts.Length * InTurn + 0.9f;
        }

        public void Tick(ICasterHands hands, float seconds)
        {
            Clock += seconds;
            while (_next < _beats.Count && _beats[_next].At <= Clock) _beats[_next++].Do(hands);
        }
    }
}
