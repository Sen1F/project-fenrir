using System;
using System.Collections.Generic;

namespace Fenrir.Stage
{
    /// <summary>
    /// A written-out exchange that shows everything the stage can do, spoken through the same
    /// interface the rules will use. No rules of its own: only what happens, and when.
    /// </summary>
    public sealed class DemoDuel
    {
        public readonly struct Beat
        {
            public readonly float At;
            /// <summary>What is happening, for whoever is watching or photographing.</summary>
            public readonly string Label;
            public readonly Action<IDuelStage> Do;
            public Beat(float at, string label, Action<IDuelStage> act) { At = at; Label = label; Do = act; }
        }

        private readonly List<Beat> _beats = new();
        private int _next;

        public float Clock { get; private set; }
        public string Now { get; private set; } = "";
        public bool Done => _next >= _beats.Count;
        public IReadOnlyList<Beat> Beats => _beats;

        /// <param name="played">Seconds of fight, as returned by <see cref="IDuelStage.Advance"/>.</param>
        public void Tick(IDuelStage stage, float played)
        {
            Clock += played;
            while (_next < _beats.Count && _beats[_next].At <= Clock)
            {
                Beat beat = _beats[_next++];
                Now = beat.Label;
                beat.Do(stage);
            }
        }

        // ── Writing it ────────────────────────────────────────────────────────

        private float _at;

        private void Then(float wait, string label, Action<IDuelStage> act)
        {
            _at += wait;
            _beats.Add(new Beat(_at, label, act));
        }

        /// <summary>A blow, the player's answer some time before it is due, and what comes of it.</summary>
        private void Exchange(Blow blow, float wait, float windup, float answerBefore, string answerLabel, Action<IDuelStage> answer,
                              string endLabel, Action<IDuelStage> end, bool canBeGuarded = true)
        {
            Then(wait, $"{Name(blow)} begins", s => s.BlowStarted(blow, windup, canBeGuarded));
            if (answer != null) Then(windup - answerBefore, answerLabel, answer);
            Then(answer != null ? answerBefore : windup, endLabel, end);
        }

        private static string Name(Blow blow) => blow.ToString().ToLowerInvariant();

        public static DemoDuel Written()
        {
            const float step = 0.42f;
            var d = new DemoDuel();
            d.Then(0.9f, "it steps in", s => s.Approaches());

            d.Exchange(Blow.Left, 0.9f, 0.95f, 0.22f, "step right", s => s.PlayerSteps(Step.Right, step), "left misses", s => s.BlowEnded(BlowEnd.Missed));
            d.Exchange(Blow.Right, 0.50f, 0.80f, 0.40f, "guard up", s => s.PlayerGuards(true), "right on the guard", s => { s.BlowEnded(BlowEnd.Guarded); s.GuardWorn(Fighter.Player, 0.6f); });
            d.Then(0.45f, "guard down", s => s.PlayerGuards(false));
            d.Exchange(Blow.Overhead, 0.35f, 1.00f, 0f, null, null, "overhead parried", s => s.KnockedAside(Blow.Overhead));
            d.Then(0.30f, "cut on its guard", s => { s.SlashMissed(Slash.Right); s.GuardWorn(Fighter.Enemy, 0.5f); });

            d.Exchange(Blow.Thrust, 0.80f, 0.85f, 0.20f, "step left", s => s.PlayerSteps(Step.Left, step), "thrust misses", s => s.BlowEnded(BlowEnd.Missed));
            d.Exchange(Blow.Low, 0.55f, 0.90f, 0.24f, "step back", s => s.PlayerSteps(Step.Back, step), "low misses", s => s.BlowEnded(BlowEnd.Missed));
            d.Exchange(Blow.Right, 0.55f, 0.75f, 0.20f, "duck", s => s.PlayerSteps(Step.Duck, step), "right goes over", s => s.BlowEnded(BlowEnd.Missed));
            d.Exchange(Blow.Left, 0.55f, 0.70f, 0f, null, null, "left lands", s => s.BlowEnded(BlowEnd.Hit));
            d.Then(0.70f, "it taunts", s => s.Taunts());
            d.Exchange(Blow.Heavy, 1.90f, 1.45f, 0.22f, "step left from heavy", s => s.PlayerSteps(Step.Left, step), "heavy misses", s => s.BlowEnded(BlowEnd.Missed), canBeGuarded: false);

            d.Exchange(Blow.Left, 0.85f, 0.70f, 0f, null, null, "left parried", s => s.KnockedAside(Blow.Left));
            d.Exchange(Blow.Right, 0.60f, 0.62f, 0f, null, null, "right parried", s => s.KnockedAside(Blow.Right));
            d.Then(0.24f, "its guard breaks", s => { s.SlashMissed(Slash.Left); s.GuardBroken(Fighter.Enemy); s.Opened(4f); });
            d.Then(0.85f, "cut right", s => s.SlashLanded(Slash.Right, false));
            d.Then(0.42f, "cut left", s => s.SlashLanded(Slash.Left, false));
            d.Then(0.42f, "cut up", s => s.SlashLanded(Slash.Up, false));
            d.Then(0.52f, "heavy cut down", s => s.SlashLanded(Slash.Down, true));
            d.Then(0.75f, "finisher", s => s.Finisher(Slash.Right));
            d.Then(1.5f, "it falls", s => s.EnemyDies());
            d.Then(4.2f, "over", s => { });
            return d;
        }
    }
}
