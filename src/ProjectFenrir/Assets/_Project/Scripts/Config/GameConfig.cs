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

        // ── Awakening ────────────────────────────────────────────────────────
        public const int   MaxCharacterSlots     = 2;
        public const float SupremeWeight         = 0.001f;  // 0.1%
        public const float VeryRareWeight        = 0.009f;  // 0.9%
        public const float RareWeight            = 0.060f;  // 6.0%
        // Common fills remainder ~93%
        public const double CommonBandTop        = 0.930;   // rolls below this are Common

        // ── Combat ───────────────────────────────────────────────────────────
        public const float EnergyMax             = 100f;
        public const float EnergyLowThreshold   = 0.25f;   // bar colour shifts below 25%
        public const float EnergyDecayDelay      = 3f;      // seconds before out-of-combat decay
        public const float EnergyDecayRate       = 5f;      // per second
        public const float CounterWindowSeconds  = 0.3f;
        public const float PerfectBlockWindow    = 0.2f;
        public const float DodgeInvincibilitySeconds = 0.2f;
        public const float DodgeCooldownSeconds  = 0.6f;
        public const float HeavyAttackChargeSeconds = 0.5f;
        public const float BaseBlockDamageReduction = 0.60f;
        public const float DodgeDurationSeconds  = 0.4f;    // travel time; i-frames cover the first DodgeInvincibilitySeconds
        public const float AbilityEnergyCost     = 50f;

        // ── Energy gains (COMBAT_SYSTEM.md, Energy System) ───────────────────
        public const float EnergyGainLightHit     = 8f;
        public const float EnergyGainHeavyHit     = 15f;
        public const float EnergyGainDodge        = 5f;
        public const float EnergyGainBlock        = 10f;
        public const float EnergyGainPerfectBlock = 20f;
        public const float EnergyGainCounter      = 25f;
        public const float EnergyGainDamageTaken  = 3f;

        // ── Hit states (COMBAT_SYSTEM.md, Hit States) ────────────────────────
        public const float StaggerSeconds        = 0.8f;    // heavy attack lands
        public const float StunSeconds           = 1.5f;    // counter landed / perfect block

        // ── Element passives (COMBAT_SYSTEM.md, Element × Combat) ────────────
        public const float FireLightDamageBonus   = 0.10f;
        public const float FireDamageTakenPenalty = 0.10f;
        public const float WaterDodgeEnergyGain   = 10f;
        public const float EarthBlockReduction    = 0.70f;
        public const float AirDodgeInvincibilitySeconds = 0.25f;

        // ── Duel: player ─────────────────────────────────────────────────────
        public const float PlayerMaxHp            = 100f;
        public const float LightAttackDamage      = 15f;
        public const float HeavyAttackDamage      = 35f;
        public const float AbilityDamage          = 50f;
        public const float CounterDamage          = 35f;
        public const float ProjectileBlockReduction = 0.80f;
        // First-pass feel values; not specified by the design docs.
        public const float LightRecoverSeconds    = 0.30f;
        public const float HeavyRecoverSeconds    = 0.50f;
        public const float AbilityRecoverSeconds  = 0.50f;
        public const float CounterWhiffRecoverSeconds = 0.45f;
        public const float PlayerHitStunSeconds   = 0.20f;

        // ── Duel: enemies (first-pass feel values) ───────────────────────────
        /// <summary>Pause between an enemy's attack patterns at the reference move speed.</summary>
        public const float EnemyAttackGapSeconds  = 1.6f;
        /// <summary>MoveSpeed at which the gap above applies; faster enemies attack sooner.</summary>
        public const float EnemyReferenceMoveSpeed = 4.5f;
        public const float EnemyStrikeRecoverSeconds = 0.4f;
        /// <summary>After a stagger ends the enemy cannot be staggered again for this long (prevents stun-lock).</summary>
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
        public const int   AshArmourHitsToBreak   = 3;
        /// <summary>Health an unblockable strike always leaves the player with.</summary>
        public const float UnblockableSurvivalHp  = 1f;

        // ── Day / Night ──────────────────────────────────────────────────────
        public const float DayNightCycleDurationSeconds = 1200f; // 20 minutes
        /// <summary>Normalised time fractions marking phase boundaries (0–1 over full cycle).</summary>
        public const float DawnEndFraction  = 0.15f;
        public const float DayEndFraction   = 0.50f;
        public const float DuskEndFraction  = 0.70f;

        // ── XP ───────────────────────────────────────────────────────────────
        public const float XpMultiplierBossKill      = 5f;
        public const float XpMultiplierSecretArea    = 2f;
        public const float XpMultiplierQuestComplete = 3f;
        public const float XpMultiplierLoreRead      = 0.5f;
        public const float XpMultiplierRareCreature  = 1.5f;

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
        public const int   MaxNameLength         = 24;

        // ── Elemental Resistance ─────────────────────────────────────────────
        public const float ElementalResistanceMod  = -0.25f; // same element
        public const float ElementalWeaknessMod    =  0.25f; // opposite element

        // ── Shrine ───────────────────────────────────────────────────────────
        /// <summary>FitScore at or above this value transitions shrine from Stirring → Active.</summary>
        public const float ShrineActiveFitThreshold   = 0.5f;

        // ── Save ─────────────────────────────────────────────────────────────
        public const string SaveFileName         = "save.json";
        public const string KeychainSlotSeedKey  = "fenrir_slot_seed_{0}"; // {0} = slot index
    }
}
