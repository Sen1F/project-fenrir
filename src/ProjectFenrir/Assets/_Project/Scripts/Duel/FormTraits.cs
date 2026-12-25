using System.Collections.Generic;
using Fenrir.Config;

namespace Fenrir.Duel
{
    /// <summary>
    /// What each form adds in a fight (COMBAT_MODEL.md §9): one always-on passive per form, as
    /// numbers DuelEngine reads. A field left at its default changes nothing, so an unevolved
    /// character uses <see cref="None"/>. The form's changed spell is in Spells.json.
    /// </summary>
    public sealed class FormTraits
    {
        // Slash damage, as a share added on top.
        /// <summary>For every slash after the second in one opening.</summary>
        public float LateSlashBonus    { get; private set; }
        /// <summary>At a full energy bar; falls evenly to nothing at an empty one.</summary>
        public float FullEnergySlashBonus { get; private set; }
        /// <summary>Until the first clean hit taken in the fight.</summary>
        public float UnhurtSlashBonus  { get; private set; }

        // Health restored, as a share of maximum health.
        /// <summary>Per jab, slash or counter hit landed in an opening while health is low.</summary>
        public float LowHealthHitHeal  { get; private set; }
        /// <summary>The same, for a heavy.</summary>
        public float LowHealthHeavyHeal { get; private set; }
        /// <summary>Per strike dodged, perfectly blocked or parried.</summary>
        public float AnsweredStrikeHeal { get; private set; }

        /// <summary>Energy each time a Rend, Cleave or Feint fires.</summary>
        public float PatternEnergy     { get; private set; }
        /// <summary>Share added to the front enemy's wind-ups while its guard has not been struck since it was last open.</summary>
        public float PatienceSlow      { get; private set; }
        /// <summary>Damage a perfect block throws back, in slashes.</summary>
        public float PerfectBlockThrow { get; private set; }
        /// <summary>Share a block or perfect block adds to the enemy's next opening.</summary>
        public float BlockedOpeningBonus { get; private set; }
        /// <summary>Damage added to the slashes that follow a guard broken by a heavy, and how many of them.</summary>
        public float StaggerEmpower    { get; private set; }
        public int   StaggerEmpowerHits { get; private set; }

        // Changed defences and counters.
        public bool  DodgeGivesNoEnergy { get; private set; }
        public bool  LosesAirDodgeWindow { get; private set; }
        public float DodgeCooldownSeconds { get; private set; } = GameConfig.DodgeCooldownSeconds;
        /// <summary>Replaces the block's damage reduction; null keeps the element's. Projectiles keep their own.</summary>
        public float? BlockReduction   { get; private set; }
        /// <summary>How long an enemy whose guard breaks stays open.</summary>
        public float GuardBreakSeconds { get; private set; } = GameConfig.GuardBreakSeconds;

        public static readonly FormTraits None = new();

        private static readonly Dictionary<string, FormTraits> ByForm = new()
        {
            ["inferno"]         = new() { LateSlashBonus = GameConfig.InfernoLateSlashBonus },
            ["phoenix_flame"]   = new() { LowHealthHitHeal = GameConfig.PhoenixHitHeal, LowHealthHeavyHeal = GameConfig.PhoenixHeavyHeal },
            ["plasma"]          = new() { PatternEnergy = GameConfig.PlasmaPatternEnergy },

            ["abyssal_current"] = new() { PatienceSlow = GameConfig.AbyssalPatienceSlow },
            ["tidal_wrath"]     = new() { FullEnergySlashBonus = GameConfig.TidalFullEnergySlashBonus },
            ["mirror_surface"]  = new() { PerfectBlockThrow = GameConfig.MirrorPerfectBlockThrow },

            ["bedrock"]         = new() { BlockedOpeningBonus = GameConfig.BedrockBlockedOpeningBonus, DodgeGivesNoEnergy = true },
            ["verdant_growth"]  = new() { AnsweredStrikeHeal = GameConfig.VerdantAnsweredStrikeHeal },
            ["seismic"]         = new() { StaggerEmpower = GameConfig.SeismicAftershockBonus, StaggerEmpowerHits = GameConfig.SeismicAftershockHits },

            ["galeform"]        = new() { DodgeCooldownSeconds = GameConfig.GaleformDodgeCooldownSeconds, BlockReduction = GameConfig.GaleformBlockReduction },
            ["tempest"]         = new() { GuardBreakSeconds = GameConfig.TempestGuardBreakSeconds, LosesAirDodgeWindow = true },
            ["whisper"]         = new() { UnhurtSlashBonus = GameConfig.WhisperUnhurtSlashBonus },
        };

        public static IEnumerable<string> FormIds => ByForm.Keys;

        public static bool IsForm(string id) => id != null && ByForm.ContainsKey(id);

        /// <summary>The form's traits; <see cref="None"/> for "" or an id with no row.</summary>
        public static FormTraits For(string form)
            => form != null && ByForm.TryGetValue(form, out FormTraits traits) ? traits : None;
    }
}
