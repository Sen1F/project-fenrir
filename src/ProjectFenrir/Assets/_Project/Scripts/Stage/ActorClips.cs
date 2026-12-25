using System;
using System.Collections.Generic;
using Fenrir.Config;

namespace Fenrir.Stage
{
    /// <summary>The names every fighting creature's clips go by, and which one shows what.</summary>
    public static class ActorClips
    {
        public const string Idle = "idle", Guard = "guard", Approach = "approach", Taunt = "taunt";
        public const string AsideLeft = "aside_left", AsideRight = "aside_right", AsideUp = "aside_up";
        public const string GuardHit = "guard_hit", GuardBreak = "guard_break", Open = "open";
        public const string FinisherHit = "finisher_hit", Recover = "recover", Death = "death";

        private static readonly HashSet<string> Looping = new() { Idle, Guard, Open };

        public static readonly string[] All =
        {
            Idle, Guard, Approach, Taunt,
            For(Blow.Left), For(Blow.Right), For(Blow.Overhead), For(Blow.Low), For(Blow.Thrust), For(Blow.Heavy),
            AsideLeft, AsideRight, AsideUp, GuardHit, GuardBreak, Open,
            For(Slash.Left), For(Slash.Right), For(Slash.Up), For(Slash.Down), FinisherHit, Recover, Death,
        };

        public static bool Loops(string clip) => Looping.Contains(clip);

        public static string For(Blow blow) => blow switch
        {
            Blow.Left     => "blow_left",
            Blow.Right    => "blow_right",
            Blow.Overhead => "blow_overhead",
            Blow.Low      => "blow_low",
            Blow.Thrust   => "blow_thrust",
            _             => "blow_heavy",
        };

        /// <summary>The body goes the way the blade that cut it was travelling.</summary>
        public static string For(Slash slash) => slash switch
        {
            Slash.Left  => "reel_left",
            Slash.Right => "reel_right",
            Slash.Up    => "reel_up",
            _           => "reel_down",
        };

        /// <summary>A parried blade is thrown back to the side it came from.</summary>
        public static string Aside(Blow blow) => blow switch
        {
            Blow.Left  => AsideLeft,
            Blow.Right => AsideRight,
            _          => AsideUp,
        };
    }

    public readonly struct ClipTiming
    {
        public readonly float Length;
        /// <summary>Seconds in at which a blow lands; 0 for anything that is not a blow.</summary>
        public readonly float Contact;

        public ClipTiming(float length, float contact = 0f)
        {
            Length  = length;
            Contact = contact;
        }

        /// <summary>
        /// Reads the timings written beside a model: <c>{ "clips": { "idle": { "length": 2.0 }, ... } }</c>,
        /// or the same without the outer "clips". Every blow must have a contact inside its length.
        /// </summary>
        public static Dictionary<string, ClipTiming> Parse(string json)
        {
            var root = JsonLite.Parse(json) as Dictionary<string, object>
                       ?? throw new FormatException("Clip timings should be an object.");
            if (root.TryGetValue("clips", out object nested))
                root = nested as Dictionary<string, object> ?? throw new FormatException("'clips' should be an object.");

            var timings = new Dictionary<string, ClipTiming>();
            foreach (string clip in ActorClips.All)
            {
                if (!root.TryGetValue(clip, out object value)) continue;    // the model decides what it has
                if (!(value is Dictionary<string, object> fields)) throw new FormatException($"Clip '{clip}' should be an object.");
                float length  = Number(fields, "length", clip);
                float contact = fields.ContainsKey("contact") ? Number(fields, "contact", clip) : 0f;
                if (length <= 0f) throw new FormatException($"Clip '{clip}' has no length.");
                bool blow = clip.StartsWith("blow_", StringComparison.Ordinal);
                if (blow && (contact <= 0f || contact >= length)) throw new FormatException($"Clip '{clip}' has its contact at {contact}, outside its {length} seconds.");
                timings[clip] = new ClipTiming(length, blow ? contact : 0f);
            }
            return timings;
        }

        private static float Number(Dictionary<string, object> fields, string key, string clip)
            => fields.TryGetValue(key, out object value) && value is double number
                ? (float)number
                : throw new FormatException($"Clip '{clip}' has no number '{key}'.");
    }

    /// <summary>
    /// Fits a blow's clip to the time the rules allow it, so that contact falls on the instant. A clip
    /// is only stretched so far: past that a slow blow is held back at the start, and a quick one joins
    /// the clip part of the way in.
    /// </summary>
    public readonly struct BlowPacing
    {
        private const float SlowestRate = 0.55f;
        private const float FastestRate = 2.2f;

        /// <summary>Seconds to wait before the clip moves.</summary>
        public readonly float Hold;
        /// <summary>Where in the clip it starts.</summary>
        public readonly float Start;
        /// <summary>Clip seconds per second of fight, up to contact.</summary>
        public readonly float Rate;

        private BlowPacing(float hold, float start, float rate)
        {
            Hold  = hold;
            Start = start;
            Rate  = rate;
        }

        public static BlowPacing Fit(float contact, float untilContact)
        {
            if (contact <= 0f || untilContact <= 0f) return new BlowPacing(0f, contact, 1f);
            float rate = contact / untilContact;
            if (rate < SlowestRate) return new BlowPacing(untilContact - contact / SlowestRate, 0f, SlowestRate);
            if (rate > FastestRate) return new BlowPacing(0f, contact - untilContact * FastestRate, FastestRate);
            return new BlowPacing(0f, 0f, rate);
        }

        /// <summary>The moment of the clip to show this long after the blow began, up to its contact.</summary>
        public float At(float elapsed) => elapsed <= Hold ? Start : Start + (elapsed - Hold) * Rate;
    }
}
