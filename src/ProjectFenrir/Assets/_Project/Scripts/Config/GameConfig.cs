namespace Fenrir.Config
{
    /// <summary>
    /// All magic numbers live here. Nothing hardcoded elsewhere.
    /// </summary>
    public static class GameConfig
    {
        // ── Trait System ─────────────────────────────────────────────────────
        public const float TraitNeutral          = 50f;
        public const float TraitMin              = 0f;
        public const float TraitMax              = 100f;
        public const float TraitEvolutionCarryover = 0.30f; // 30% shift toward neutral on evolution
        public const float TraitDecayRatePerDay  = 0.02f;   // disabled in MVP
        public const int   FrequencyDampenAfter  = 5;       // dampening kicks in after N identical events/session
        public const float FrequencyDampenFactor = 0.5f;   // each extra step halves the delta
        /// <summary>A fight counts as heavy or light when more than this share of the attacks landed were of that kind.</summary>
        public const float AttackMixShare        = 0.70f;
        /// <summary>Casting with no more than this share of energy held counts as a low-energy cast.</summary>
        public const float AbilityLowEnergyFraction = 0.30f;

        // ── Awakening ────────────────────────────────────────────────────────
        public const int   MaxCharacterSlots     = 2;
        public const float SupremeWeight         = 0.001f;  // 0.1%
        public const float VeryRareWeight        = 0.009f;  // 0.9%
        public const float RareWeight            = 0.060f;  // 6.0%
        // Common fills remainder ~93%
        public const double CommonBandTop        = 0.930;   // rolls below this are Common

        // ── Combat (COMBAT_MODEL.md) ─────────────────────────────────────────
        public const float EnergyMax             = 100f;
        public const float EnergyLowThreshold   = 0.25f;   // bar colour shifts below 25%
        public const float EnergyDecayDelay      = 3f;      // seconds before out-of-combat decay
        public const float EnergyDecayRate       = 5f;      // per second
        /// <summary>A slash toward a strike no more than this long before impact parries it.</summary>
        public const float ParryWindowSeconds    = 0.3f;
        public const float PerfectBlockWindow    = 0.2f;
        public const float DodgeInvincibilitySeconds = 0.2f;
        public const float DodgeCooldownSeconds  = 0.6f;
        public const float HeavyAttackChargeSeconds = 0.5f;
        public const float BaseBlockDamageReduction = 0.70f;
        public const float DodgeDurationSeconds  = 0.4f;    // travel time; i-frames cover the first DodgeInvincibilitySeconds

        // ── Energy gains (COMBAT_MODEL.md §4; COMBAT_SYSTEM.md, Energy System) ─
        public const float EnergyGainJab          = 5f;
        public const float EnergyGainSlash        = 8f;
        public const float EnergyGainHeavyHit     = 15f;
        public const float EnergyGainDodge        = 5f;
        public const float EnergyGainBlock        = 10f;
        public const float EnergyGainPerfectBlock = 20f;
        public const float EnergyGainCounter      = 25f;    // a parry's counter hit
        public const float EnergyGainDamageTaken  = 3f;

        // ── Hit states and openings (COMBAT_MODEL.md §4) ─────────────────────
        public const float StaggerSeconds        = 0.8f;    // heavy attack breaks the guard
        public const float StunSeconds           = 1.5f;    // perfect block
        public const float ParryStunSeconds      = 2.0f;    // a parry's reward is this opening, not its counter hit
        public const float OpeningAfterCleanChainSeconds = 1.4f;
        public const float OpeningAfterHitChainSeconds   = 0.4f;

        // ── Element passives (COMBAT_SYSTEM.md, Element × Combat) ────────────
        public const float FireLightDamageBonus   = 0.10f;   // jabs and slashes
        public const float FireDamageTakenPenalty = 0.10f;
        public const float WaterDodgeEnergyGain   = 10f;
        public const float EarthBlockReduction    = 0.80f;
        public const float AirDodgeInvincibilitySeconds = 0.25f;

        // ── Duel: player attacks (COMBAT_MODEL.md §4, multiples of a slash) ──
        public const float PlayerMaxHp            = 100f;   // at level 1
        public const float BaseSlashDamage        = 15f;    // at level 1
        public const float JabDamageMultiplier    = 0.55f;
        public const float HeavyDamageMultiplier  = 2.3f;
        public const float CounterDamageMultiplier = 0.2f;  // small on purpose: from about 0.3 up, parries alone win fights
        /// <summary>Fraction of an attack's damage that gets through a guard.</summary>
        public const float DeflectedDamageFraction = 0.10f;
        public const float ProjectileBlockReduction = 0.80f;
        public const float JabRecoverSeconds      = 0.20f;
        public const float SlashRecoverSeconds    = 0.30f;
        public const float HeavyRecoverSeconds    = 0.60f;
        public const float DeflectRecoverSeconds  = 0.45f;
        public const float SpellCastSeconds       = 0.30f;
        public const float PlayerHitStunSeconds   = 0.20f;

        // ── Duel: patterns inside one opening (COMBAT_MODEL.md §4) ───────────
        public const float RendDamageMultiplier   = 2f;
        public const float ReadDamageMultiplier   = 0.5f;
        public const float FeintEnergyMultiplier  = 3f;
        public const float CleaveExtraSeconds     = 0.5f;

        // ── Duel: what each form adds (COMBAT_MODEL.md §9; the table is FormTraits.cs) ──
        public const float InfernoLateSlashBonus  = 0.30f;
        public const int   InfernoFreeSlashes     = 2;      // slashes in an opening before the bonus starts
        public const float PhoenixHitHeal         = 0.03f;  // of maximum health, while under SacrificeHpThreshold
        public const float PhoenixHeavyHeal       = 0.06f;
        public const float PlasmaPatternEnergy    = 10f;
        public const float AbyssalPatienceSlow    = 0.15f;
        public const float TidalFullEnergySlashBonus = 0.25f;
        public const float MirrorPerfectBlockThrow = 0.25f; // × slash; from 0.3 up, perfect blocks alone win fights
        public const float BedrockBlockedOpeningBonus = 0.15f;  // draft: 0.30; with Stoneskin that gained too much
        public const float VerdantAnsweredStrikeHeal = 0.01f;
        public const float SeismicAftershockBonus = 1f;     // the slash deals double
        public const int   SeismicAftershockHits  = 1;
        public const float GaleformDodgeCooldownSeconds = 0.3f;
        public const float GaleformBlockReduction = 0.60f;
        public const float TempestParryStunSeconds = 2.6f;
        public const float WhisperUnhurtSlashBonus = 0.20f;
        /// <summary>Health a spell's own health cost always leaves the player with.</summary>
        public const float HealthCostSurvivalHp   = 1f;

        // ── Level and build (COMBAT_MODEL.md §6) ─────────────────────────────
        public const int   PlayerStartLevel       = 1;
        public const float SlashDamagePerLevel    = 0.06f;  // fraction of the base, per level above 1
        public const float PlayerMaxHpPerLevel    = 5f;
        /// <summary>XP to the next level is XpToNextBase + XpToNextPerLevel × (level − 1).</summary>
        public const float XpToNextBase           = 1f;
        public const float XpToNextPerLevel       = 0.5f;
        /// <summary>Every stage gives this much however it is resolved, so level follows the path and never the choices.</summary>
        public const float XpPerStage             = 1f;

        // ── Difficulty scale (COMBAT_MODEL.md §7) ────────────────────────────
        public const int   RatingEven             = 4;
        public const int   RatingMin              = 1;
        public const int   RatingMax              = 10;
        public const int   RankModifierMinion     = -1;
        public const int   RankModifierStandard   = 0;
        public const int   RankModifierBoss       = 3;
        // Matchup (COMBAT_MODEL.md §7): how the build meets this enemy.
        public const int   MatchupElementOpposite = -1;
        public const int   MatchupElementSame     = 1;
        public const int   MatchupFormStrong      = -2;
        public const int   MatchupFormWeak        = 3;    // flat, so a same-level enemy can reach 8
        /// <summary>Against a boss the weakness shrinks, so no form walks into a near-certain loss; the strength does not.</summary>
        public const int   MatchupFormWeakBoss    = 1;
        public const int   MatchupMin             = -2;
        public const int   MatchupMax             = 4;
        /// <summary>Slashes in the standard opening a reference build is assumed to land.</summary>
        public const int   ReferenceSlashesPerOpening = 4;
        public const float BossHealthMultiplier   = 1.5f;   // model draft: 2.5; calibrated
        /// <summary>
        /// Indexed by rating − 1. Calibrated with tools/offline-sim.sh calibrate against a reference
        /// player who misses one reaction in five (COMBAT_MODEL.md §7, "How the 4 is tested").
        /// </summary>
        public static readonly float[] OpeningsToKillByRating  = { 2.5f, 3f, 3.5f, 4f, 4.5f, 5f, 5.5f, 6f, 7f, 9f };
        public static readonly float[] CleanHitsToKillByRating = { 8.25f, 7.5f, 6.75f, 6f, 5.25f, 4.5f, 3.75f, 3f, 2.25f, 1.5f };
        public static readonly float[] WindupScaleByRating     = { 1.18f, 1.12f, 1.06f, 1.00f, 0.94f, 0.88f, 0.82f, 0.76f, 0.70f, 0.64f };
        public static readonly int[]   LongestChainByRating    = { 1, 1, 1, 2, 2, 2, 3, 3, 3, 3 };
        public const int   DelayedStrikesFromRating = 6;
        public const double DelayedStrikeChance   = 0.3;
        /// <summary>Extra beat a delayed strike holds at the top of its wind-up.</summary>
        public const float DelayedStrikeExtraSeconds = 0.35f;

        // ── Duel: enemies (first-pass feel values) ───────────────────────────
        /// <summary>Pause between an enemy's chains at the reference move speed.</summary>
        public const float EnemyAttackGapSeconds  = 1.6f;
        /// <summary>MoveSpeed at which the gap above applies; faster enemies attack sooner (unscaled duels only).</summary>
        public const float EnemyReferenceMoveSpeed = 4.5f;
        /// <summary>After a stagger ends the enemy cannot be staggered again for this long (prevents stun-lock).</summary>
        // A heal over time raises PlayerHealed each time this share of max health has been restored.
        public const float HealEventFraction      = 0.05f;
        public const float StaggerImmunitySeconds = 2.5f;
        /// <summary>Delay added to each extra pack member's first attack so strikes do not stack.</summary>
        public const float PackAttackOffsetSeconds = 0.9f;
        public const float EnrageHpFraction       = 0.30f;
        public const float EnrageGapMultiplier    = 0.6f;
        /// <summary>Shortest slice of a duel tick; keeps the step loop finite if a state ends early.</summary>
        public const float DuelMinSubstepSeconds  = 0.001f;

        // ── Boss ─────────────────────────────────────────────────────────────
        public const float BossPhaseDamageBonus   = 0.20f;  // per phase transition
        public const float BossPhaseSpeedBonus    = 0.15f;
        public const float AshArmourReduction     = 0.40f;
        /// <summary>Attacks landed in openings, with no clean hit taken in between, that break Ash Armour.</summary>
        public const int   AshArmourHitsToBreak   = 3;
        /// <summary>Health an unblockable strike always leaves the player with.</summary>
        public const float UnblockableSurvivalHp  = 1f;

        // ── Day / Night ──────────────────────────────────────────────────────
        public const float DayNightCycleDurationSeconds = 1200f; // 20 minutes
        /// <summary>Normalised time fractions marking phase boundaries (0–1 over full cycle).</summary>
        public const float DawnEndFraction  = 0.15f;
        public const float DayEndFraction   = 0.50f;
        public const float DuskEndFraction  = 0.70f;

        // ── Death classification ──────────────────────────────────────────────
        public const float DeathCurrencyLossMin      = 0.15f;
        public const float DeathCurrencyLossMax      = 0.25f;
        /// <summary>HP fraction below which the player is considered "fighting at low HP" (Sacrifice death).</summary>
        public const float SacrificeHpThreshold     = 0.25f;
        /// <summary>Max fraction of an enemy's HP the player may have dealt and still qualify as "minor damage".</summary>
        public const float SacrificeMinorDamageMax   = 0.25f;
        /// <summary>Minimum enemy count in the encounter to qualify as a group fight for Sacrifice detection.</summary>
        public const int   SacrificeGroupEnemyMin    = 2;
        /// <summary>Dying this soon after combat starts counts as an ambush (no trait shift).</summary>
        public const float DeathAmbushWindowSeconds  = 5f;
        /// <summary>Prior deaths to the same enemy type at which the next death is a pattern failure.</summary>
        public const int   DeathPatternFailPriorDeaths = 2;
        public const int   DeathRecklessHitsMin      = 3;
        public const float DeathFadeSeconds          = 1.5f;
        public const float DeathHoldSeconds          = 3f;

        // ── Run ──────────────────────────────────────────────────────────────
        public const int   KillsForHuntedRepeat  = 3;
        /// <summary>
        /// A retried fight starts at the health it was entered with, but never below this share of
        /// maximum, which rises with each further death in the same fight. Nothing heals between
        /// attempts, so without it a player who limped into a fight could be held there for good.
        /// </summary>
        public const float RetryMinHealthShare      = 0.35f;
        public const float RetryMinHealthPerDeath   = 0.15f;
        public const int   MaxNameLength         = 24;

        // ── Onboarding (SLICE_DESIGN.md, Onboarding) ─────────────────────────
        // Seconds before impact at which a taught strike is held for the player's answer. Each
        // must sit inside the window that makes that answer work.
        public const float LessonDodgeHoldSeconds = 0.15f;  // inside DodgeInvincibilitySeconds, so either side is safe
        public const float LessonGuardHoldSeconds = 0.50f;
        public const float LessonParryHoldSeconds = 0.20f;  // inside ParryWindowSeconds
        /// <summary>Speed while held. Above zero, so no state the player can get into can stop the fight for good.</summary>
        public const float LessonHoldTimeScale    = 0.02f;
        public const float LessonWindupTimeScale  = 0.60f;
        public const float LessonOpeningTimeScale = 0.35f;
        /// <summary>Death and shrine sequences can be tapped through once this many have been seen in full.</summary>
        public const int   SequencesBeforeSkip    = 2;

        // ── Elemental Resistance ─────────────────────────────────────────────
        public const float ElementalResistanceMod  = -0.25f; // same element
        public const float ElementalWeaknessMod    =  0.25f; // opposite element

        // ── Shrine ───────────────────────────────────────────────────────────
        /// <summary>FitScore at or above this value transitions shrine from Stirring → Active.</summary>
        public const float ShrineActiveFitThreshold   = 0.5f;

        // ── Save ─────────────────────────────────────────────────────────────
        public const string SaveFileName         = "save.json";
        public const string KeychainSlotSeedKey  = "fenrir_slot_seed_{0}"; // {0} = slot index
        /// <summary>Set once when a slot's reroll is spent and never cleared, so deleting the save or the app cannot restore it.</summary>
        public const string KeychainSlotRerollKey = "fenrir_slot_reroll_{0}"; // {0} = slot index
        public const string KeychainFlagSet      = "1";
        /// <summary>Longest the main thread waits for a save to reach disk when the app is backgrounded or quits.</summary>
        public const int    SaveFlushTimeoutMs   = 2000;
    }
}
