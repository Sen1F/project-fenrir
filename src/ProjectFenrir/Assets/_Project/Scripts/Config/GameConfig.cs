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
        /// <summary>
        /// From the start of one evasion to the earliest start of the next. Shorter than
        /// MinTellSeconds, so every blow of the fastest string can be stepped out of.
        /// </summary>
        public const float DodgeRepeatSeconds    = 0.3f;
        public const float HeavyAttackChargeSeconds = 0.5f;
        public const float BaseBlockDamageReduction = 0.70f;
        /// <summary>An evasion that takes the player out of a blow's path protects for this long from its start.</summary>
        public const float DodgeDurationSeconds  = 0.4f;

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
        /// <summary>The long opening when an enemy's guard breaks.</summary>
        public const float GuardBreakSeconds     = 2.4f;
        public const float OpeningAfterCleanChainSeconds = 1.4f;
        public const float OpeningAfterHitChainSeconds   = 0.4f;

        // ── Element passives (COMBAT_SYSTEM.md, Element × Combat) ────────────
        public const float FireLightDamageBonus   = 0.10f;   // jabs and slashes
        public const float FireDamageTakenPenalty = 0.10f;
        public const float WaterDodgeEnergyGain   = 10f;
        public const float EarthBlockReduction    = 0.80f;
        /// <summary>Air: an evasion protects this much longer.</summary>
        public const float AirDodgeExtraSeconds   = 0.1f;

        // ── Duel: player attacks (COMBAT_MODEL.md §4, multiples of a slash) ──
        public const float PlayerMaxHp            = 100f;   // at level 1
        public const float BaseSlashDamage        = 15f;    // at level 1
        public const float JabDamageMultiplier    = 0.55f;
        public const float HeavyDamageMultiplier  = 2.3f;
        public const float CounterDamageMultiplier = 0.2f;  // small on purpose: from about 0.3 up, parries alone win fights
        public const float ProjectileBlockReduction = 0.80f;
        public const float JabRecoverSeconds      = 0.20f;
        public const float SlashRecoverSeconds    = 0.30f;
        public const float HeavyRecoverSeconds    = 0.60f;
        /// <summary>Recovery of a jab or slash the enemy caught on its guard.</summary>
        public const float DeflectRecoverSeconds  = 0.35f;
        /// <summary>Recovery of an attack the enemy stepped out of.</summary>
        public const float WhiffRecoverSeconds    = 0.45f;
        /// <summary>A cast cannot be cut short: casting or healing in front of a blow is paid for.</summary>
        public const float SpellCastSeconds       = 0.40f;
        public const float PlayerHitStunSeconds   = 0.20f;

        // ── Duel: input (COMBAT_MODEL.md §2) ─────────────────────────────────
        /// <summary>An input made while the player cannot act is kept this long and happens at the first possible instant.</summary>
        public const float InputBufferSeconds     = 0.30f;
        /// <summary>The start of an attack's recovery that neither an evasion nor the guard can cut short.</summary>
        public const float AttackCommitSeconds    = 0.15f;

        // ── Casting (SPELLCASTING.md); an element's own numbers are in Casting.json ──
        /// <summary>A press on a hand held this long is a hold, not a tap: a stream, or with both hands the great cast. No flick is read after it.</summary>
        /// <summary>
        /// A caster's evasions have weight: a drop that does not yet protect, a protected middle, and
        /// a rise in which neither another evasion nor the guard is to be had. Seconds from the
        /// press, in the order of <c>Evasion</c>: left, right, duck, back.
        /// </summary>
        public static readonly float[] EvasionProtectFrom = { 0.03f, 0.03f, 0.05f, 0.03f };
        public static readonly float[] EvasionProtectTo   = { 0.35f, 0.35f, 0.37f, 0.39f };
        /// <summary>The rise when nothing was evaded: the price of dodging air or a feint.</summary>
        public static readonly float[] EvasionRiseSeconds = { 0.14f, 0.14f, 0.22f, 0.18f };
        /// <summary>The rise after a blow was evaded, counted from the blow, however early the evasion began.</summary>
        public const float EvasionRiseAfterBlowSeconds = 0.12f;
        /// <summary>A flick this soon after the last one, from either hand, still attacks but does not parry.</summary>
        public const float FlickParryRearmSeconds = 0.4f;
        public const float StreamAfterSeconds     = 0.22f;
        /// <summary>A stream will not start on less energy than this.</summary>
        public const float StreamMinEnergy        = 10f;
        /// <summary>The hand is useless this long after a cast that found no energy.</summary>
        public const float CastFizzleRecoverSeconds = 0.3f;
        /// <summary>Each landing of a stream on a standing guard brings the enemy's next string this much nearer.</summary>
        public const float StreamProvokeSeconds   = 0.08f;
        /// <summary>A stream's landing is this share of a slash, before the kit's own factor.</summary>
        public const float StreamDamageFraction   = 0.3f;
        /// <summary>A paid cast that meets a standing guard does this share of its damage and spends no marks.</summary>
        public const float PaidCastGuardedFraction = 0.3f;
        /// <summary>A pour let go this close to the end of an opening throws a burst worth a share of what was poured.</summary>
        public const float PourBurstWindowSeconds = 0.4f;
        public const float PourBurstFraction      = 0.5f;
        /// <summary>Cuts a conjured weapon lasts unless its data says otherwise, and how many before the end the caster is warned.</summary>
        public const int   WeaponUses             = 10;
        public const int   WeaponWarnUses         = 2;
        /// <summary>Seconds an enemy takes to close the distance when it comes in with a string.</summary>
        public const float CloseInSeconds         = 0.4f;
        /// <summary>How often a string forks to its other ending, and how often a stalking enemy throws instead of closing.</summary>
        public const float StringForkChance       = 0.5f;
        public const float ThrownChance           = 0.2f;
        /// <summary>A broken guard punished the same way this many times running is answered the next time.</summary>
        public const int   PunishesBeforeAnswer   = 2;
        /// <summary>A wary enemy gets away this long after the punish it expected begins: a beat the player can see.</summary>
        public const float PunishAnswerBeatSeconds = 0.25f;
        /// <summary>A pointer that moves this share of the screen's height while pressed has flicked.</summary>
        public const float FlickScreenFraction    = 0.035f;
        /// <summary>A trigger of a pad counts as down from here and as up again only below the second, so that a finger resting between the two does not chatter.</summary>
        public const float PadTriggerPress        = 0.35f;
        public const float PadTriggerRelease      = 0.2f;
        /// <summary>A stick pushed this far has been flicked, once; it must come back inside the second before it can be again.</summary>
        public const float PadStickFlick          = 0.6f;
        public const float PadStickRearm          = 0.3f;
        /// <summary>The left stick must lean this far to give an evasion its way. At rest it is a step back.</summary>
        public const float PadStickLean           = 0.35f;
        /// <summary>
        /// Drawing energy in (channelling): a step every half second, each larger than the last up
        /// to the largest. What was drawn is kept.
        /// </summary>
        public const float ChannelStartSeconds    = 0f;
        public const float ChannelStepSeconds     = 0.5f;
        public const float ChannelStepEnergy      = 5f;
        /// <summary>A hand's gathered spell, held ready and not let go, fades after this long. Nothing was paid.</summary>
        public const float HeldSpellFadeSeconds   = 1.5f;
        /// <summary>Marks an enemy can carry, and how many a clean hit on the player puts out.</summary>
        public const int   MarksLostOnHit         = 1;
        /// <summary>An enemy that sees the player channel begins its answer within this long.</summary>
        public const float ChannelNoticeSeconds   = 0.5f;
        /// <summary>Strings of other kinds an enemy throws between two rushes. In between, drawing still brings it on at once, with any of them.</summary>
        public const int   StringsBetweenRushes   = 2;
        /// <summary>A spell cast by both hands together: its numbers are multiplied by this, and it is paid for twice.</summary>
        public const float TogetherSpellFactor    = 1.5f;
        /// <summary>
        /// The hidden traits' full-energy signal, now that energy only comes back by channelling: a
        /// paid cast made with at least this share still held.
        /// </summary>
        public const float CasterHighEnergyFraction = 0.7f;
        /// <summary>An enemy with strings stalks at a distance for no longer than this before it comes.</summary>
        public const float StalkMaxSeconds        = 3f;
        /// <summary>At or below this distance (0 in reach, 1 stalking) an enemy counts as near: cuts reach it and casts fly their short flight.</summary>
        public const float NearDistance           = 0.5f;
        /// <summary>Rounding allowed on it: a cast kept through a hit is let go on the very instant the enemy crosses that distance.</summary>
        public const float NearTolerance          = 0.01f;
        /// <summary>How long an enemy takes to draw off to its stalking distance after an exchange.</summary>
        public const float DrawOffSeconds         = 0.6f;

        // ── Duel: the enemy's guard (COMBAT_MODEL.md §4) ─────────────────────
        public const float EnemyGuardMax          = 100f;
        public const float GuardWearParry         = 25f;
        public const float GuardWearPerfectGuard  = 15f;
        public const float GuardWearEvade         = 6f;
        public const float GuardWearSlash         = 8f;     // a slash it caught on its guard
        public const float GuardWearJab           = 5f;
        public const float GuardWearHeavy         = 30f;
        public const float GuardWearTrade         = 4f;     // a hit landed while it winds up
        /// <summary>With no wear for this long, the guard starts to come back.</summary>
        public const float GuardRecoverDelaySeconds = 1.5f;
        public const float GuardRecoverPerSecond  = 12f;
        /// <summary>Share of the recovery rate left at no health; a hurt enemy recovers its guard more slowly.</summary>
        public const float GuardRecoverMinShare   = 0.4f;
        /// <summary>Guard an enemy regains when its blow lands clean: a mistake gives ground back.</summary>
        public const float GuardReturnOnHit       = 15f;
        /// <summary>Guard the enemy regains when the player steps back from it.</summary>
        public const float StepBackGuardReturn    = 6f;

        // ── Duel: pressing a guarding enemy (COMBAT_MODEL.md §5) ─────────────
        /// <summary>Attacks an enemy catches on its guard before it knocks the next one away.</summary>
        public const int   PressLimit             = 2;
        /// <summary>How long the player reels when the enemy parries them.</summary>
        public const float PlayerParriedSeconds   = 0.5f;
        /// <summary>After parrying the player, the enemy starts its next string within this time.</summary>
        public const float RiposteDelaySeconds    = 0.1f;
        /// <summary>Share of an attack's damage that lands while the enemy winds up a blow.</summary>
        public const float TradeDamageFraction    = 0.35f;

        // ── Duel: strings of blows (COMBAT_MODEL.md §3) ──────────────────────
        /// <summary>No blow gives less than this to react, whatever the rating; fakes are exempt.</summary>
        public const float MinTellSeconds         = 0.35f;
        /// <summary>A blow that starts while the player reels lands no sooner than this after they are free, so it can be answered.</summary>
        public const float FreeBeforeBlowSeconds  = 0.1f;
        /// <summary>Pause between the strings of an enemy that fights with strings, at wind-up scale 1.</summary>
        public const float StringGapSeconds       = 0.6f;
        /// <summary>How long an enemy is off balance when its string's last blow missed or was knocked aside.</summary>
        public const float StringRecoverSeconds   = 0.7f;
        /// <summary>The same answer this many blows running is a habit the enemy answers.</summary>
        public const int   HabitAnswers           = 3;

        // ── Duel: finishing an opening (COMBAT_MODEL.md §6) ──────────────────
        /// <summary>A slash or heavy landed this close to the opening's end is the finisher.</summary>
        public const float FinisherWindowSeconds  = 0.4f;
        /// <summary>Attacks that must already have landed in the opening.</summary>
        public const int   FinisherMinCombo       = 2;
        public const float FinisherDamageMultiplier = 1.5f;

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
        public const float GaleformDodgeRepeatSeconds = 0.2f;
        public const float GaleformBlockReduction = 0.60f;
        public const float TempestGuardBreakSeconds = 3.1f;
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

        // ── Difficulty: the three dials (COMBAT_MODEL.md §9) ─────────────────
        // One difficulty for now. Each multiplies what the rating table gives, for every enemy.
        /// <summary>On every enemy blow's damage.</summary>
        public const float DifficultyEnemyDamage  = 1.5f;
        /// <summary>On every wind-up; below 1 gives less time to read a blow (never under MinTellSeconds).</summary>
        public const float DifficultyTellLength   = 1f;
        /// <summary>On the player's maximum health.</summary>
        public const float DifficultyPlayerHealth = 1f;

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

        // ── Practice in the ravine ───────────────────────────────────────────
        // Nothing here touches the real fight.
        /// <summary>On every warning and pause of the enemy practised against.</summary>
        public const float PracticeSlowness       = 1.5f;
        /// <summary>Times each thing is done before the next is taught: evade, guard, parry, break its guard, pour and finish, draw. A broken guard takes many blows, so twice will do.</summary>
        public static readonly int[] PracticeTimes = { 3, 3, 3, 2, 2, 3 };
        /// <summary>How long the line about a blow taken stays.</summary>
        public const float PracticeHitLineSeconds = 4f;
        /// <summary>Below this there is too little energy to pour, and the line says how to get more.</summary>
        public const float PracticePourEnergy     = 25f;

        // ── Onboarding (SLICE_DESIGN.md, Onboarding) ─────────────────────────
        // Seconds before impact at which a taught strike is held for the player's answer. Each
        // must sit inside the window that makes that answer work.
        public const float LessonDodgeHoldSeconds = 0.15f;  // inside DodgeDurationSeconds
        /// <summary>Blows held for one answer before the lesson moves on without it; the lesson is short.</summary>
        public const int   LessonHoldsPerStep     = 2;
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
