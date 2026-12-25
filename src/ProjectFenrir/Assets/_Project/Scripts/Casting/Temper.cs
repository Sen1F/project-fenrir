using System;

namespace Fenrir.Casting
{
    /// <summary>
    /// An element's temper as data: one quality with named stages, lowest first, moved by what
    /// happens in the fight and changing what the caster's moves do.
    /// </summary>
    public sealed class TemperDefinition
    {
        public string   Name = "";
        public string[] Stages = Array.Empty<string>();
        /// <summary>What in the fight raises it by one stage.</summary>
        public MarkSource[] UpOn = Array.Empty<MarkSource>();
        /// <summary>It falls one stage after this long without being raised. 0 = it never falls by itself.</summary>
        public float CoolSeconds;
        /// <summary>At its top stage it lasts this long and then drops to the lowest. 0 = it stays.</summary>
        public float TopSeconds;
        /// <summary>By stage: multiplies what a pour does, and how much of a blow the caster's guard stops.</summary>
        public float[] PourScale  = Array.Empty<float>();
        public float[] GuardScale = Array.Empty<float>();

        public int Top => Stages.Length - 1;
        public bool RisesOn(MarkSource source) => Array.IndexOf(UpOn, source) >= 0;
    }

    /// <summary>The temper during one fight.</summary>
    public sealed class Temper
    {
        private readonly TemperDefinition _definition;
        private float _sinceUp;
        private float _atTop;

        public Temper(TemperDefinition definition) => _definition = definition ?? throw new ArgumentNullException(nameof(definition));

        public TemperDefinition Definition => _definition;
        public int    Stage     { get; private set; }
        public string StageName => _definition.Stages[Stage];
        public bool   AtTop     => Stage == _definition.Top && Stage > 0;
        /// <summary>Something is keeping it from cooling by itself. Its top stage still runs out. Set by the fight.</summary>
        public bool   Held      { get; set; }
        public float  PourScale  => Of(_definition.PourScale);
        public float  GuardScale => Of(_definition.GuardScale);

        /// <summary>Up one stage, and the clock that cools it starts again. True if the stage changed.</summary>
        public bool Raise()
        {
            _sinceUp = 0f;
            if (Stage >= _definition.Top) return false;
            Stage++;
            _atTop = 0f;
            return true;
        }

        public float NextChangeIn
        {
            get
            {
                float next = float.PositiveInfinity;
                if (Stage > 0 && _definition.CoolSeconds > 0f && !Held) next = _definition.CoolSeconds - _sinceUp;
                if (AtTop && _definition.TopSeconds > 0f) next = Math.Min(next, _definition.TopSeconds - _atTop);
                return Math.Max(next, 0f);
            }
        }

        /// <summary>Moves time on. Returns true if the stage changed; <paramref name="spent"/> if the top stage ran out.</summary>
        public bool Tick(float dt, out bool spent)
        {
            spent = false;
            if (Stage == 0) return false;
            if (!Held) _sinceUp += dt;
            if (AtTop && _definition.TopSeconds > 0f && (_atTop += dt) >= _definition.TopSeconds - Epsilon)
            {
                Stage = 0;
                spent = true;
                return true;
            }
            if (_definition.CoolSeconds > 0f && _sinceUp >= _definition.CoolSeconds - Epsilon)
            {
                Stage--;
                _sinceUp = 0f;
                return true;
            }
            return false;
        }

        private float Of(float[] byStage) => byStage.Length == 0 ? 1f : byStage[Math.Min(Stage, byStage.Length - 1)];

        private const float Epsilon = 1e-5f;
    }
}
