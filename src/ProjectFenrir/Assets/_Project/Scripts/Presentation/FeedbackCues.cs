using System;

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
    /// tools/audio/build.py, which also checks that this list and the files match.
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
    }

    /// <summary>
    /// Where <see cref="DuelFeedback"/> sends its cues. The game plays them; tests write them down.
    /// A held voice is a sound that may have to stop early: a wind-up or a charge.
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
        void Release(int voice);
        void ReleaseAll();
        /// <summary>Plays held sounds at the fight's own speed, 0 being frozen, so a wind-up still ends on its blow.</summary>
        void SetHeldRate(float rate);
        /// <summary>The enemy's ember crackle, 0 to 1.</summary>
        void SetCrackle(float level);
        /// <summary>Cuts everything, the ambience included.</summary>
        void Silence();
        void Feel(HapticCue cue);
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
