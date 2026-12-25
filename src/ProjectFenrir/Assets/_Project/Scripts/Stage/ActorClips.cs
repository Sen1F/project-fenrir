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
        /// <summary>Steps on the spot, for a body that is moved at the speed written beside them.</summary>
        public const string StalkLeft = "stalk_left", StalkRight = "stalk_right", StalkForward = "stalk_forward", StalkBack = "stalk_back";
        /// <summary>Closes a long way at a run; a link takes it straight into a blow.</summary>
        public const string Rush = "rush";
        /// <summary>Something burning thrown from a distance; it leaves the hand at the clip's contact.</summary>
        public const string Thrown = "blow_thrown";
        public const string AsideLeft = "aside_left", AsideRight = "aside_right", AsideUp = "aside_up";
        public const string GuardHit = "guard_hit", GuardBreak = "guard_break", Open = "open";
        public const string FinisherHit = "finisher_hit", Recover = "recover", Death = "death";

        private static readonly HashSet<string> Looping = new() { Idle, Guard, Open, Prowl, StalkLeft, StalkRight, StalkForward, StalkBack };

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
        public static string Link(Blow from, Blow to) => Side(from) + Joined + Side(to);
        public static string RushInto(Blow to)        => Rush + Joined + Side(to);

        private static string Side(Blow blow) => For(blow).Substring(BlowPrefix.Length);
        internal const string BlowPrefix = "blow_", Joined = "_to_";

        /// <summary>Another take of a clip has its name with a letter after it: blow_left, blow_left_b, blow_left_c.</summary>
        public static IEnumerable<string> Takes(string clip)
        {
            yield return clip;
            for (char letter = 'b'; letter <= 'z'; letter++) yield return clip + "_" + letter;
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

        /// <summary>The same clip for something that comes from one side of the screen: -1 the left, 1 the right.</summary>
        public static string From(string clip, int side) => side < 0 ? clip + "_left" : side > 0 ? clip + "_right" : clip;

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
        private const float ChainAfter = 0.24f;     // seconds past contact, for a blow that does not say

        public readonly float Length;
        /// <summary>Seconds in at which a blow lands; 0 for anything that is not a blow.</summary>
        public readonly float Contact;
        /// <summary>Metres behind its mark the creature starts, for a clip that walks it there.</summary>
        public readonly float Travel;
        /// <summary>The swing is spent: from this moment the next blow may take over.</summary>
        public readonly float Chain;
        /// <summary>Metres per second the ground must pass under a clip that steps on the spot.</summary>
        public readonly float Speed;

        public ClipTiming(float length, float contact = 0f, float travel = 0f, float chain = 0f, float speed = 0f)
        {
            Length  = length;
            Contact = contact;
            Travel  = travel;
            Chain   = chain > 0f ? chain : contact > 0f ? Math.Min(contact + ChainAfter, length) : length;
            Speed   = speed;
        }

        /// <summary>
        /// Reads the timings written beside a model: <c>{ "clips": { "idle": { "length": 2.0 }, ... } }</c>,
        /// or the same without the outer "clips". Every blow and every link into one must have a contact
        /// inside its length.
        /// </summary>
        public static Dictionary<string, ClipTiming> Parse(string json)
        {
            var root = JsonLite.Parse(json) as Dictionary<string, object>
                       ?? throw new FormatException("Clip timings should be an object.");
            if (root.TryGetValue("clips", out object nested))
                root = nested as Dictionary<string, object> ?? throw new FormatException("'clips' should be an object.");

            var timings = new Dictionary<string, ClipTiming>();
            foreach (KeyValuePair<string, object> entry in root)
            {
                string clip = entry.Key;
                if (!(entry.Value is Dictionary<string, object> fields)) continue;      // something about the model itself
                float Optional(string key) => fields.ContainsKey(key) ? Number(fields, key, clip) : 0f;

                float length = Number(fields, "length", clip), contact = Optional("contact"), chain = Optional("chain");
                if (length <= 0f) throw new FormatException($"Clip '{clip}' has no length.");
                bool lands = clip.StartsWith(ActorClips.BlowPrefix, StringComparison.Ordinal) || clip.Contains(ActorClips.Joined);
                if (lands && (contact <= 0f || contact >= length)) throw new FormatException($"Clip '{clip}' has its contact at {contact}, outside its {length} seconds.");
                if (chain > length || lands && chain > 0f && chain < contact) throw new FormatException($"Clip '{clip}' cannot be left at {chain}.");
                timings[clip] = new ClipTiming(length, lands ? contact : 0f, Optional("travel"), chain, Optional("speed"));
            }
            return timings;
        }

        private static float Number(Dictionary<string, object> fields, string key, string clip)
            => fields.TryGetValue(key, out object value) && value is double number
                ? (float)number
                : throw new FormatException($"Clip '{clip}' has no number '{key}'.");
    }

    /// <summary>
    /// Fits a blow's clip to the time the rules allow it, so that contact falls on the instant. The swing
    /// and the gathering for it stay close to their own speed, because either played slowly looks like a
    /// machine. Time left over is spent gathered, the blow about to fall; time that is missing is taken
    /// from the wind-up, which goes quicker and in the end starts part of the way in.
    /// </summary>
    public readonly struct BlowPacing
    {
        private const float SwingClip    = 0.30f;   // the last seconds of clip before contact are the swing
        private const float SwingShare   = 0.45f;   // of the way to contact, at most
        private const float SwingSlowest = 0.90f, SwingFastest = 1.50f, SwingRushed = 2.2f;
        private const float SwingTimeMost = 0.60f;  // of the time allowed
        private const float WindSlowest  = 0.85f, WindFastest = 2.4f;
        private const float WindDraw     = 1.40f;   // it starts this much quicker than its average
        private const float WindRelease  = 2.60f;   // and may end this much quicker; more would run backwards in between
        private const float WindSettles  = 0.30f;   // or this slowly, when it is going to hang there
        private const float Creep        = 0.05f;   // seconds of clip the gathered body still draws further back
        private const float SettleSeconds = 0.15f;  // after contact the clip falls back to its own speed

        /// <summary>Seconds it hangs, gathered.</summary>
        public readonly float Hold;
        /// <summary>Where in the clip it starts.</summary>
        public readonly float Start;
        /// <summary>Clip seconds per second of fight during the swing.</summary>
        public readonly float SwingRate;

        private readonly float _contact, _until, _windTime, _windClip, _creep;

        private BlowPacing(float contact, float until, float hold, float start, float windTime, float windClip, float creep, float swingRate)
        {
            _contact  = contact;
            _until    = until;
            Hold      = hold;
            Start     = start;
            _windTime = windTime;
            _windClip = windClip;
            _creep    = creep;
            SwingRate = swingRate;
        }

        public static BlowPacing Fit(float contact, float untilContact)
        {
            if (contact <= 0f || untilContact <= 0f) return new BlowPacing(contact, 0f, 0f, contact, 0f, 0f, 0f, 1f);

            float swing = Math.Min(SwingClip, contact * SwingShare);
            float rate  = Math.Min(Math.Max(contact / untilContact, SwingSlowest), SwingFastest);
            float swingTime = swing / rate;
            if (swingTime > untilContact * SwingTimeMost)
            {
                swingTime = untilContact * SwingTimeMost;
                rate      = Math.Min(swing / swingTime, SwingRushed);
                swing     = swingTime * rate;
            }

            float windTime = untilContact - swingTime, windClip = contact - swing, hold = 0f, creep = 0f, start = 0f;
            if (windClip > windTime * WindFastest)
            {
                start    = windClip - windTime * WindFastest;
                windClip = windTime * WindFastest;
            }
            else if (windClip < windTime * WindSlowest)
            {
                creep     = Math.Min(Creep, windClip * 0.5f);
                windClip -= creep;
                hold      = windTime - windClip / WindSlowest;
                windTime  = windClip / WindSlowest;
            }
            return new BlowPacing(contact, untilContact, hold, start, windTime, windClip, creep, rate);
        }

        /// <summary>It hangs, about to fall.</summary>
        public bool Gathered(float elapsed) => Hold > 0f && elapsed >= _windTime && elapsed < _windTime + Hold;

        /// <summary>The moment of the clip to show this long after the blow began.</summary>
        public float At(float elapsed)
        {
            if (elapsed >= _until)
            {
                float past = elapsed - _until;
                return _contact + past + (SwingRate - 1f) * SettleSeconds * (1f - (float)Math.Exp(-past / SettleSeconds));
            }
            if (elapsed <= 0f) return Start;
            if (elapsed >= _windTime + Hold) return _contact - (_until - elapsed) * SwingRate;
            if (elapsed >= _windTime) return Start + _windClip + _creep * (elapsed - _windTime) / Hold;

            // A cubic that sets out quickly and arrives at the speed of what follows.
            float x = elapsed / _windTime, x2 = x * x, x3 = x2 * x;
            float release = Hold > 0f ? WindSettles : Math.Min(SwingRate * _windTime / _windClip, WindRelease);
            return Start + _windClip * ((x3 - 2f * x2 + x) * WindDraw + (3f * x2 - 2f * x3) + (x3 - x2) * release);
        }
    }
}
