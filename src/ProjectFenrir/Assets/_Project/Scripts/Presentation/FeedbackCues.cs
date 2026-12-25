using System;
using System.Collections.Generic;
using Fenrir.Config;

namespace Fenrir.Presentation
{
    /// <summary>
    /// What the hand feels. The numbers are passed to HapticsPlugin.swift; keep the two in step.
    /// </summary>
    public enum HapticCue
    {
        None      = 0,
        Light     = 1,
        Medium    = 2,
        Heavy     = 3,   // one long pulse: a clean hit taken and the player's death, nothing else
        DoubleTap = 4,   // the parry, nothing else
        Rumble    = 5,   // an unblockable wind-up
        TripleTap = 6,   // level up
    }

    /// <summary>
    /// Every sound. The file is the name in snake case under Resources/Audio, made by
    /// tools/audio/build.py, which also checks that this list and the files match. A cue with
    /// several takes has more files (name_2, name_3), and the player picks among them.
    /// tools/audio/CUES.md says when each cue of the duel on the stage is heard.
    /// </summary>
    public enum SoundCue
    {
        None,

        // Wind-ups: each clip ends at the moment of impact.
        WindupSide,
        WindupOverhead,
        WindupProjectile,
        WindupUnblockable,
        WindupHeld,

        // The player's answers.
        Parry,
        PerfectBlock,
        Block,
        Reflect,
        Dodge,
        StrikeMiss,
        HitTaken,

        // The player's attacks.
        Deflect,
        Jab,
        Slash,
        Counter,
        Heavy,
        Rend,
        Cleave,
        Feint,
        Read,
        ChargeRise,
        ChargeReady,

        // Openings and the enemy.
        Opening,
        OpeningEnding,
        EnemyStagger,
        EnemyDeath,
        ArmourBreak,
        PhaseChange,
        PlayerDeath,

        // Spells.
        SpellFire,
        SpellWater,
        SpellEarth,
        SpellAir,
        UltimateFire,
        UltimateWater,
        UltimateEarth,
        UltimateAir,
        SpellDenied,
        UltimateReady,

        // Between fights.
        LevelUp,
        UiTap,
        UiConfirm,
        Waystone,
        Awakening,
        ShrineResist,
        ShrineBreak,
        ShrineSilent,
        ShrineAnswered,

        // Loops.
        GuardCrackle,
        AmbienceForest,
        AmbienceBoss,

        // The duel on the stage. Each gather ends at the moment of contact.
        GatherLeft,
        GatherRight,
        GatherOverhead,
        GatherLow,
        GatherThrust,
        GatherHeavy,
        GatherThrown,
        GatherRush,
        GatherHeld,
        BladePass,
        ShardPass,

        // The Ash Revenant's body and voice, and its guard from whole to gone.
        RevenantStep,
        RevenantStepFar,
        RevenantCloak,
        RevenantFeint,
        RevenantBreath,
        RevenantHurt,
        RevenantStagger,
        RevenantTaunt,
        RevenantChanges,
        RevenantDeath,
        GuardSolid,
        GuardCracked,
        GuardThin,
        GuardFailing,
        GuardMends,
        GuardBreak,

        // Casting: the element, then what it does. CastSounds finds them by those two names.
        FireRestCold,
        FireRestFlame,
        FireRestWhite,
        FireHeatUp,
        FireHeatWhite,
        FireHeatDown,
        FireWhiteEnding,
        FireWhiteOut,
        FireBolt,
        FireSweep,
        FireRise,
        FireFall,
        FireBreath,
        FireStreamStart,
        FireStream,
        FireStreamEnd,
        FirePourStep,
        FirePourBurst,
        FireGather,
        FireGreat,
        FireKindle,
        FireWardUp,
        FireWardStruck,
        FireWardPerfect,
        FireDeflect,
        FireConjure,
        FireWeaponRest,
        FireCut,
        FireWeaponThin,
        FireShatter,
        FireDissipate,
        FireLetGo,
        FireDraw,
        FireFizzle,
        FireHitArmour,
        FireHitHeavy,
        FireHitGuard,

        // The player's body.
        Sidestep,
        Duck,
        StepBack,
        PlayerHurt,
        PlayerWardBreak,
        NearDeath,
        ChargeFull,

        // Marks, energy, and choosing a spell for a hand: the same for every element.
        MarkOne,
        MarkTwo,
        MarkThree,
        MarkFour,
        MarkLost,
        DrawStep,
        DrawFull,
        DrawBroken,
        EnergyLow,
        EnergyEmpty,
        ChooseBolt,
        ChooseStream,
        ChooseGreat,
        ChooseWard,
        ChooseSpell,

        // The ravine, the layers of the music, and the two endings.
        AmbienceRavine,
        MusicLow,
        MusicPulse,
        MusicStrain,
        MusicEdge,
        VictoryEnding,
        DefeatEnding,
    }

    /// <summary>
    /// Where <see cref="DuelFeedback"/> sends its cues. The game plays them; tests write them down.
    /// A held voice is a sound that may have to stop early or go on for as long as something lasts.
    /// </summary>
    public interface IFeedbackOutput
    {
        /// <summary>Lets the ambience back in after a death.</summary>
        void BeginFight();
        void Play(SoundCue cue, float pan = 0f, float pitch = 1f, float volume = 1f, float delay = 0f);
        /// <summary>Drops a cue that is still sounding or waiting on its delay.</summary>
        void Cancel(SoundCue cue);
        /// <summary>Starts a held sound timed to end <paramref name="seconds"/> from now, or looping when 0.</summary>
        void Hold(int voice, SoundCue cue, float pan, float pitch, float seconds);
        /// <summary>Moves a held sound's level and pitch: a loop that says how full or how near something is.</summary>
        void SetHeld(int voice, float level, float pitch);
        void Release(int voice);
        void ReleaseAll();
        /// <summary>Plays held sounds at the fight's own speed, 0 being frozen, so a wind-up still ends on its blow.</summary>
        void SetHeldRate(float rate);
        /// <summary>The enemy's ember crackle, 0 to 1.</summary>
        void SetCrackle(float level);
        /// <summary>The place around the fight; asking for the one already heard changes nothing.</summary>
        void SetAmbience(SoundCue bed);
        /// <summary>The duel's music in or out.</summary>
        void SetMusic(bool on);
        /// <summary>How near something is to giving way, 0 to 1. The music thickens with it.</summary>
        void SetTension(float tension);
        /// <summary>Drops the music away, and lets it back in.</summary>
        void HushMusic(bool hushed);
        /// <summary>Cuts everything, the ambience and the music included.</summary>
        void Silence();
        void Feel(HapticCue cue);
    }

    /// <summary>The held voices: one sound at a time on each, a new one taking over from the last.</summary>
    public static class HeldVoices
    {
        public const int Charge      = 0;
        public const int Windups     = 1;     // one for each enemy of a pack
        public const int WindupCount = 5;
        // One for each hand, the left one first; what both hands do together is on the left one's, in the middle.
        public const int Rest        = Windups + WindupCount;
        public const int Pour        = Rest + 2;
        public const int Gather      = Pour + 2;
        public const int Weapon      = Gather + 2;
        public const int Draw        = Weapon + 1;
        public const int Heart       = Draw + 1;
        public const int Count       = Heart + 1;
    }

    /// <summary>What a sound is for. Decides who gives way to whom.</summary>
    public enum SoundGroup
    {
        Warning,    // a blow on its way: nothing covers it and nothing takes its voice
        Answer,     // what became of a blow, and everything the rules need heard
        Enemy,      // its body, voice and guard
        Cast,       // the player's element
        Place,      // the ravine, a heartbeat
        Music,
    }

    /// <summary>
    /// The rules of the mix. The build script reads the three numbers named UnderWarning, so its
    /// check that every blow can be heard uses the levels the game plays at.
    /// </summary>
    public static class SoundMix
    {
        public const float CastUnderWarning  = 0.4f;
        public const float PlaceUnderWarning = 0.4f;
        public const float MusicUnderWarning = 0.4f;
        private const float EnemyUnderWarning = 0.7f;

        /// <summary>The rest gives way over this last part of a wind-up, in which the blow must be read.</summary>
        public const float WarningSeconds = 0.6f;
        public const float GiveWaySeconds = 0.08f;
        public const float ReturnSeconds  = 0.35f;

        // Small differences each time, so nothing sounds stamped out.
        public const float PitchJitter = 0.04f;
        public const float LevelJitter = 0.12f;

        private static readonly SoundGroup[] Groups = SortCues();

        public static SoundGroup GroupOf(SoundCue cue) => Groups[(int)cue];

        private static SoundGroup[] SortCues()
        {
            var cues = (SoundCue[])Enum.GetValues(typeof(SoundCue));
            var groups = new SoundGroup[cues.Length];
            foreach (SoundCue cue in cues) groups[(int)cue] = Sort(cue, cue.ToString());
            return groups;
        }

        private static SoundGroup Sort(SoundCue cue, string name)
        {
            if (name.StartsWith("Gather") || name.StartsWith("Windup")) return SoundGroup.Warning;
            if (name.StartsWith("Music"))                               return SoundGroup.Music;
            if (name.StartsWith("Ambience") || cue == SoundCue.GuardCrackle || cue == SoundCue.NearDeath) return SoundGroup.Place;
            if (name.StartsWith("Revenant") || cue == SoundCue.GuardSolid || cue == SoundCue.GuardCracked
                || cue == SoundCue.GuardThin || cue == SoundCue.GuardFailing) return SoundGroup.Enemy;
            foreach (Element element in CastSounds.Elements)
                if (name.StartsWith(element.ToString()))
                    // Defence answers a blow, so it is heard over the next one's beginning.
                    return name.EndsWith("Deflect") || name.EndsWith("WardStruck") || name.EndsWith("WardPerfect")
                        || name.EndsWith("Fizzle") || name.EndsWith("WhiteEnding") || name.EndsWith("WeaponThin")
                        ? SoundGroup.Answer : SoundGroup.Cast;
            return SoundGroup.Answer;
        }

        /// <summary>How loud a group plays while a warning sounds.</summary>
        public static float UnderWarning(SoundGroup group) => group switch
        {
            SoundGroup.Cast  => CastUnderWarning,
            SoundGroup.Place => PlaceUnderWarning,
            SoundGroup.Music => MusicUnderWarning,
            SoundGroup.Enemy => EnemyUnderWarning,
            _                => 1f,
        };

        /// <summary>The most one-shots of a group that may sound together.</summary>
        public static int VoicesOf(SoundGroup group) => group switch
        {
            SoundGroup.Answer => 7,
            SoundGroup.Enemy  => 5,
            SoundGroup.Cast   => 6,
            _                 => 3,
        };

        public const int MusicLayers = 4;

        /// <summary>
        /// The level of a layer of music, lowest first. The low note is always there; the drum, the
        /// bowed strain and the ticking edge come in one after another as a guard wears thin.
        /// </summary>
        public static float LayerLevel(int layer, float tension) => layer switch
        {
            0 => 0.7f + 0.3f * Between(tension, 0f, 0.5f),
            1 => Between(tension, 0.15f, 0.45f),
            2 => Between(tension, 0.40f, 0.75f),
            _ => Between(tension, 0.70f, 0.92f),
        };

        public static SoundCue LayerCue(int layer) => layer switch
        {
            0 => SoundCue.MusicLow,
            1 => SoundCue.MusicPulse,
            2 => SoundCue.MusicStrain,
            _ => SoundCue.MusicEdge,
        };

        private static float Between(float value, float from, float to)
            => Math.Min(1f, Math.Max(0f, (value - from) / (to - from)));
    }

    /// <summary>What the element is doing. With the element's name in front, this is the name of a cue.</summary>
    public enum CastSound
    {
        RestCold, RestFlame, RestWhite,                             // loops: the hands at rest, by heat
        HeatUp, HeatWhite, HeatDown, WhiteEnding, WhiteOut,
        Bolt, Sweep, Rise, Fall, Breath,
        StreamStart, Stream, StreamEnd, PourStep, PourBurst,        // Stream is a loop
        Gather, Great, Kindle,                                      // Gather is a loop
        WardUp, WardStruck, WardPerfect, Deflect,
        Conjure, WeaponRest, Cut, WeaponThin, Shatter, Dissipate, LetGo,   // WeaponRest is a loop
        Draw, Fizzle,                                               // Draw is a loop
        HitArmour, HitHeavy, HitGuard,
    }

    public static class CastSounds
    {
        public static readonly Element[] Elements = { Element.Fire, Element.Water, Element.Earth, Element.Air };

        private static readonly Dictionary<(Element, CastSound), SoundCue> Found = new();

        /// <summary>
        /// The cue for an element's cast. The rarer elements borrow the nearest of the four, and an
        /// element whose sounds are not made yet borrows Fire's.
        /// </summary>
        public static SoundCue Of(Element element, CastSound cast)
        {
            element = Nearest(element);
            if (Found.TryGetValue((element, cast), out SoundCue cue)) return cue;
            if (!Enum.TryParse($"{element}{cast}", out cue)) cue = (SoundCue)Enum.Parse(typeof(SoundCue), $"{Element.Fire}{cast}");
            Found[(element, cast)] = cue;
            return cue;
        }

        public static Element Nearest(Element element)
        {
            switch (element)
            {
                case Element.Fire:
                case Element.Lightning:
                case Element.Light:
                    return Element.Fire;
                case Element.Water:
                case Element.Ice:
                case Element.Life:
                    return Element.Water;
                case Element.Earth:
                case Element.Metal:
                case Element.Nature:
                case Element.Death:
                    return Element.Earth;
                default:
                    return Element.Air;
            }
        }
    }

    /// <summary>
    /// Hands out a fixed number of voices. A group that has all it may have gives up its own oldest,
    /// so ten sparks cannot silence a parry.
    /// </summary>
    public sealed class VoicePool
    {
        private readonly SoundGroup[] _groups;
        private readonly float[] _started;

        public VoicePool(int voices)
        {
            _groups  = new SoundGroup[voices];
            _started = new float[voices];
        }

        public int Take(SoundGroup group, float now, Func<int, bool> busy)
        {
            int free = -1, own = -1, ownCount = 0, least = 0;
            for (int i = 0; i < _groups.Length; i++)
            {
                if (!busy(i)) { if (free < 0) free = i; continue; }
                if (_groups[i] == group)
                {
                    ownCount++;
                    if (own < 0 || _started[i] < _started[own]) own = i;
                }
                // With no voice free, the least important group gives up its oldest.
                if (_groups[i] > _groups[least] || (_groups[i] == _groups[least] && _started[i] < _started[least])) least = i;
            }
            int taken = ownCount >= SoundMix.VoicesOf(group) ? own : free >= 0 ? free : least;
            _groups[taken]  = group;
            _started[taken] = now;
            return taken;
        }
    }

    public static class SoundTakes
    {
        /// <summary>Any take but the one heard last. <paramref name="roll"/> is a random number from 0 to 1.</summary>
        public static int Next(int takes, int last, float roll)
        {
            if (takes <= 1) return 0;
            bool first = last < 0 || last >= takes;
            int choices = first ? takes : takes - 1;
            int next = Math.Min(choices - 1, (int)(roll * choices));
            return !first && next >= last ? next + 1 : next;
        }
    }

    /// <summary>
    /// Keeps the sum of everything under full scale. A parry, a guard breaking and a killing blow can
    /// fall on one instant, and together they are twice as loud as the device can play.
    /// </summary>
    public static class SoundLimit
    {
        public const float Ceiling = 0.97f;
        private const float Knee = 0.75f;             // rounded off from here, untouched below
        private const float ReturnPerSecond = 2.5f;

        /// <summary>Works on one block in place; <paramref name="gain"/> carries over to the next.</summary>
        public static void Process(float[] data, int channels, float sampleRate, ref float gain)
        {
            float peak = 0f;
            for (int i = 0; i < data.Length; i++) peak = Math.Max(peak, Math.Abs(data[i]));
            float seconds = data.Length / channels / sampleRate;
            float target = Math.Min(peak > Ceiling ? Ceiling / peak : 1f, gain + ReturnPerSecond * seconds);
            if (gain >= 1f && target >= 1f && peak <= Knee) return;

            // Down at once, or the front of the blow would clip; back up evenly across the block.
            float from = Math.Min(gain, target), step = (target - from) / data.Length;
            for (int i = 0; i < data.Length; i++) data[i] = Rounded(data[i] * (from + step * i));
            gain = target;
        }

        private static float Rounded(float x)
        {
            float size = Math.Abs(x);
            if (size <= Knee) return x;
            const float room = Ceiling - Knee;
            return Math.Sign(x) * (Knee + room * (float)Math.Tanh((size - Knee) / room));
        }
    }

    public static class SoundTiming
    {
        private const float MinPitch = 0.5f;

        /// <summary>
        /// Fits a clip whose last moment is the impact into a wind-up of any length: a short one
        /// starts part-way in, one longer than the clip plays slower.
        /// </summary>
        public static void Fit(float clipSeconds, float seconds, float pitch, out float startAt, out float fittedPitch)
        {
            fittedPitch = pitch;
            if (seconds * pitch > clipSeconds) fittedPitch = Math.Max(MinPitch, clipSeconds / seconds);
            startAt = Math.Max(0f, clipSeconds - seconds * fittedPitch);
        }
    }
}
