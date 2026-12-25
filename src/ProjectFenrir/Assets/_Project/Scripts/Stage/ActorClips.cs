using System;
using System.Collections.Generic;
using Fenrir.Config;

namespace Fenrir.Stage
{
    /// <summary>The names every fighting creature's clips go by, and which one shows what.</summary>
    public static class ActorClips
    {
        public const string Idle = "idle", Guard = "guard", Approach = "approach", Taunt = "taunt";
        /// <summary>Pacing at a distance; a creature without it stands on guard there.</summary>
        public const string Prowl = "prowl";
        public const string AsideLeft = "aside_left", AsideRight = "aside_right", AsideUp = "aside_up";
        public const string GuardHit = "guard_hit", GuardBreak = "guard_break", Open = "open";
        public const string FinisherHit = "finisher_hit", Recover = "recover", Death = "death";

        private static readonly HashSet<string> Looping = new() { Idle, Guard, Open, Prowl };

        public static readonly string[] All =
        {
            Idle, Guard, Approach, Taunt,
            For(Blow.Left), For(Blow.Right), For(Blow.Overhead), For(Blow.Low), For(Blow.Thrust), For(Blow.Heavy),
            AsideLeft, AsideRight, AsideUp, GuardHit, GuardBreak, Open,
            For(Slash.Left), For(Slash.Right), For(Slash.Up), For(Slash.Down), FinisherHit, Recover, Death,
        };

        /// <summary>
        /// A movement straight from one blow into the next, for creatures that have it. It replaces the
        /// second blow's own clip and so needs a contact of its own.
        /// </summary>
        public static string Link(Blow from, Blow to) => $"{Side(from)}_to_{Side(to)}";

        private static string Side(Blow blow) => For(blow).Substring(BlowPrefix.Length);
        private const string BlowPrefix = "blow_";

        /// <summary>Every link a creature might have.</summary>
        public static IEnumerable<string> Links
        {
            get
            {
                foreach (Blow from in Enum.GetValues(typeof(Blow)))
                    foreach (Blow to in Enum.GetValues(typeof(Blow))) yield return Link(from, to);
            }
        }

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
        /// <summary>Metres behind its mark the creature starts, for a clip that walks it there.</summary>
        public readonly float Travel;

        public ClipTiming(float length, float contact = 0f, float travel = 0f)
        {
            Length  = length;
            Contact = contact;
            Travel  = travel;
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
            foreach (string clip in new List<string>(ActorClips.All) { ActorClips.Prowl })
            {
                if (!root.TryGetValue(clip, out object value)) continue;    // the model decides what it has
                if (!(value is Dictionary<string, object> fields)) throw new FormatException($"Clip '{clip}' should be an object.");
                float length  = Number(fields, "length", clip);
                float contact = fields.ContainsKey("contact") ? Number(fields, "contact", clip) : 0f;
                if (length <= 0f) throw new FormatException($"Clip '{clip}' has no length.");
                bool blow = clip.StartsWith("blow_", StringComparison.Ordinal);
                float travel = fields.ContainsKey("travel") ? Number(fields, "travel", clip) : 0f;
                if (blow && (contact <= 0f || contact >= length)) throw new FormatException($"Clip '{clip}' has its contact at {contact}, outside its {length} seconds.");
                timings[clip] = new ClipTiming(length, blow ? contact : 0f, travel);
            }
            foreach (string link in ActorClips.Links)
            {
                if (!root.TryGetValue(link, out object value) || !(value is Dictionary<string, object> fields)) continue;
                float length = Number(fields, "length", link), contact = Number(fields, "contact", link);
                if (contact <= 0f || contact >= length) throw new FormatException($"Clip '{link}' has its contact at {contact}, outside its {length} seconds.");
                timings[link] = new ClipTiming(length, contact);
            }
            return timings;
        }

        private static float Number(Dictionary<string, object> fields, string key, string clip)
            => fields.TryGetValue(key, out object value) && value is double number
                ? (float)number
                : throw new FormatException($"Clip '{clip}' has no number '{key}'.");
    }

    /// <summary>
    /// Fits a blow's clip to the time the rules allow it, so that contact falls on the instant. Only the
    /// wind-up gives way: it is drawn quickly, hangs, and lets go, while the swing itself stays close to
    /// its own speed, because a swing played slowly or evenly looks like a machine's. Past a point a slow
    /// blow is held back before it starts, and a quick one joins its clip part of the way in.
    /// </summary>
    public readonly struct BlowPacing
    {
        private const float SwingClip    = 0.30f;   // the last seconds of clip before contact are the swing
        private const float SwingShare   = 0.45f;   // of the way to contact, at most
        private const float SwingSlowest = 0.90f, SwingFastest = 1.50f, SwingRushed = 2.2f;
        private const float SwingTimeMost = 0.60f;  // of the time allowed
        private const float WindSlowest  = 0.50f, WindFastest = 2.4f;
        private const float WindDraw     = 1.40f;   // it starts this much quicker than its average
        private const float WindRelease  = 2.60f;   // and may end this much quicker; more would run backwards in between
        private const float SettleSeconds = 0.15f;  // after contact the clip falls back to its own speed

        /// <summary>Seconds to wait before the clip moves.</summary>
        public readonly float Hold;
        /// <summary>Where in the clip it starts.</summary>
        public readonly float Start;
        /// <summary>Clip seconds per second of fight during the swing.</summary>
        public readonly float SwingRate;

        private readonly float _contact, _until, _windTime, _windClip;

        private BlowPacing(float contact, float until, float hold, float start, float windTime, float windClip, float swingRate)
        {
            _contact  = contact;
            _until    = until;
            Hold      = hold;
            Start     = start;
            _windTime = windTime;
            _windClip = windClip;
            SwingRate = swingRate;
        }

        public static BlowPacing Fit(float contact, float untilContact)
        {
            if (contact <= 0f || untilContact <= 0f) return new BlowPacing(contact, 0f, 0f, contact, 0f, 0f, 1f);

            float swing = Math.Min(SwingClip, contact * SwingShare);
            float rate  = Math.Min(Math.Max(contact / untilContact, SwingSlowest), SwingFastest);
            float swingTime = swing / rate;
            if (swingTime > untilContact * SwingTimeMost)
            {
                swingTime = untilContact * SwingTimeMost;
                rate      = Math.Min(swing / swingTime, SwingRushed);
                swing     = swingTime * rate;
            }

            float windTime = untilContact - swingTime, windClip = contact - swing, hold = 0f;
            if (windClip > windTime * WindFastest) windClip = windTime * WindFastest;
            else if (windClip < windTime * WindSlowest)
            {
                hold     = windTime - windClip / WindSlowest;
                windTime = windClip / WindSlowest;
            }
            return new BlowPacing(contact, untilContact, hold, contact - swing - windClip, windTime, windClip, rate);
        }

        /// <summary>The moment of the clip to show this long after the blow began.</summary>
        public float At(float elapsed)
        {
            if (elapsed <= Hold) return Start;
            if (elapsed >= _until)
            {
                float past = elapsed - _until;
                return _contact + past + (SwingRate - 1f) * SettleSeconds * (1f - (float)Math.Exp(-past / SettleSeconds));
            }
            float t = elapsed - Hold;
            if (t >= _windTime) return _contact - (_until - elapsed) * SwingRate;

            // A cubic that sets out quickly and arrives at the speed of the swing.
            float x = t / _windTime, x2 = x * x, x3 = x2 * x;
            float release = Math.Min(SwingRate * _windTime / _windClip, WindRelease);
            return Start + _windClip * ((x3 - 2f * x2 + x) * WindDraw + (3f * x2 - 2f * x3) + (x3 - x2) * release);
        }
    }
}
