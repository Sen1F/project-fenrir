#if DEVELOPMENT_BUILD || UNITY_EDITOR
using System;
using System.Globalization;
using Fenrir.Casting;
using Fenrir.Duel;

namespace Fenrir.Stage
{
    /// <summary>
    /// Tells a fight in words, a line for each thing that happened: which string and blow, how it was
    /// answered, what was cast, what did how much damage, and how both stood afterwards.
    /// </summary>
    public static class StagePlayerStory
    {
        private const float Tiny = 0.05f;

        /// <summary>What an event means, or null for one that says nothing a reader needs.</summary>
        public static string Of(DuelEvent e, DuelEngine engine)
        {
            string hand = StagePlayerLedger.HandOf(e.Side).ToString().ToLowerInvariant();
            DuelEnemy enemy = e.Enemy >= 0 && e.Enemy < engine.Enemies.Count ? engine.Enemies[e.Enemy] : engine.Front;
            switch (e.Type)
            {
                case DuelEventType.GuardWorn:    return $"guard worn by {Lower((GuardWear)e.Detail)}";
                case DuelEventType.HandsChanged:
                case DuelEventType.ChannelStep when e.Amount < Tiny:
                    return null;

                case DuelEventType.StringStarted:
                    return $"STRING {StringOf(enemy)}, {e.Count} blows{(e.Detail != 0 ? ", " + Lower((StringUse)e.Detail) : "")}{(e.Flag ? ", other ending" : "")}";
                case DuelEventType.StringEnded:       return e.Flag ? "string over, off balance" : "string over";
                case DuelEventType.TelegraphStarted:
                    return $"BLOW {e.Detail + 1} of {e.Count}, {Blow(e.Side)}{(e.Flag ? ", RED" : "")}{(enemy != null && enemy.CurrentStrike.Feint ? ", a fake" : "")}, of {StringOf(enemy)}, lands in {N(e.Amount)} s";
                case DuelEventType.BlowFeinted:          return $"the {Blow(e.Side)} was a fake";
                case DuelEventType.StrikeHitPlayer:      return $"HIT by the {Blow(e.Side)}: {N(e.Amount)} damage to the player";
                case DuelEventType.StrikeBlocked:        return $"answer: guard against the {Blow(e.Side)}, {N(e.Amount)} damage came through";
                case DuelEventType.StrikePerfectBlocked: return $"answer: perfect guard against the {Blow(e.Side)}";
                case DuelEventType.StrikeParried:        return $"answer: parry of the {Blow(e.Side)}";
                case DuelEventType.StrikeDodged:         return $"answer: {(e.Flag ? "a spell carried the player past" : Lower((Evasion)e.Detail) + " step past")} the {Blow(e.Side)}";
                case DuelEventType.StrikeInterrupted:    return "its blow was broken off";
                case DuelEventType.PlayerDodged:         return $"the player steps {Lower((Evasion)e.Detail)}";

                case DuelEventType.CastReleased:  return $"cast {Lower((CastShape)e.Detail)}{Way(e.Count)}, {hand} hand, lands in {N(e.Amount)} s";
                case DuelEventType.CastLanded:    return $"cast {Lower((CastShape)e.Detail)} lands{(e.Amount > 0f ? $": {N(e.Amount)} damage" : " on its guard")}{(e.Flag ? ", in an opening" : "")}";
                case DuelEventType.CastEnded:     return $"cast {Lower((CastShape)e.Detail)} lost: {Lower((CastEnd)e.Count)}";
                case DuelEventType.StreamStarted: return $"pour begins, {hand} hand";
                case DuelEventType.StreamEnded:   return $"pour ends{(e.Count >= 0 ? ": " + Lower((CastEnd)e.Count) : "")}";
                case DuelEventType.SpellCast:     return $"paid spell {Spell(engine, e.Detail)}, {hand} hand";
                case DuelEventType.SpellLanded:   return $"spell {Spell(engine, e.Detail)} lands";
                case DuelEventType.SpellChosen:   return $"{hand} hand now holds {Spell(engine, e.Detail)}";
                case DuelEventType.ChannelStarted: return "drawing begins";
                case DuelEventType.ChannelStep:    return $"drew {N(e.Amount)} energy";
                case DuelEventType.ChannelEnded:   return $"drawing ends with {N(e.Amount)} energy{(e.Flag ? ", broken by a blow" : "")}";

                // The damage, each with what did it.
                case DuelEventType.PlayerJabHit:   return $"{N(e.Amount)} damage by a bolt";
                case DuelEventType.PlayerSlashHit: return $"{N(e.Amount)} damage by a sweep or cut";
                case DuelEventType.PlayerHeavyHit: return $"{N(e.Amount)} damage by a great cast";
                case DuelEventType.CounterHit:     return e.Amount > 0f ? $"{N(e.Amount)} damage by the parry's counter" : null;
                case DuelEventType.PlayerSpellHit: return $"{N(e.Amount)} damage by {Spell(engine, e.Detail)}";
                case DuelEventType.StatusHurt:     return $"{N(e.Amount)} damage by {Lower((StatusKind)e.Detail)}";
                case DuelEventType.StatusSpent:    return $"{e.Count} {Lower((StatusKind)e.Detail)} spent{(e.Amount > 0f ? $", {N(e.Amount)} {(e.Flag ? "health back" : "damage")}" : "")}";
                case DuelEventType.StatusChanged:  return $"marks on {(e.Enemy < 0 ? "the player" : "it")}: {e.Count} {Lower((StatusKind)e.Detail)}";
                case DuelEventType.Finisher:       return $"FINISHER, {N(e.Amount)} damage";
                case DuelEventType.PlayerHealed:   return $"{N(e.Amount)} health back";

                case DuelEventType.AttackDeflected: return "its guard caught the attack";
                case DuelEventType.AttackSlipped:   return "it stepped out of a repeated attack";
                case DuelEventType.AttackParried:   return "it knocked the attack away and strikes back";
                case DuelEventType.GuardBroken:     return "GUARD BROKEN";
                case DuelEventType.OpeningStarted:  return $"open for {N(e.Amount)} s";
                case DuelEventType.OpeningEnded:    return "opening over";
                case DuelEventType.PunishAnswered:  return "it had seen that punish before and got away";
                case DuelEventType.EnemyChanged:    return "IT CHANGES at half health";
                case DuelEventType.RangeChanged:    return $"it is {Lower((EnemyMovement)e.Detail)}";
                case DuelEventType.TemperChanged:   return $"heat {e.Count} to {e.Detail}{(e.Flag ? ", flared out" : "")}";
                case DuelEventType.WeaponConjured:  return "weapon conjured";
                case DuelEventType.WeaponDropped:   return e.Flag ? "weapon shattered" : e.Detail == 1 ? "weapon ran out" : "weapon let go";
                default: return e.Type.ToString();
            }
        }

        /// <summary>How both stand, for the end of a line.</summary>
        public static string Standing(DuelEngine engine)
        {
            DuelEnemy enemy = engine.Front ?? (engine.Enemies.Count > 0 ? engine.Enemies[0] : null);
            return $"player {Percent(engine.PlayerHp / engine.PlayerMaxHp)} health {Percent(engine.Energy / Config.GameConfig.EnergyMax)} energy"
                 + (enemy == null ? "" : $", enemy {Percent(enemy.HpFraction)} health {Percent(enemy.GuardFraction)} guard");
        }

        /// <summary>A string by the name both its endings share.</summary>
        public static string StringOf(DuelEnemy enemy)
            => enemy?.Pattern == null ? "?" : enemy.Pattern.Base != null ? enemy.Pattern.Base.Name + "/" + enemy.Pattern.Name : enemy.Pattern.Name;

        public static string BaseOf(DuelEnemy enemy) => enemy?.Pattern == null ? "" : (enemy.Pattern.Base ?? enemy.Pattern).Name;

        public static string Blow(StrikeSide side) => side == StrikeSide.Overhead ? "overhead" : side.ToString().ToLowerInvariant();

        private static string Spell(DuelEngine engine, int slot)
            => slot >= 0 && slot < engine.SpellCount ? engine.SpellAt(slot).Id : slot < 0 ? "ultimate" : "spell " + slot;

        private static string Way(int way) => way < 0 ? "" : " " + Lower((CastWay)way);
        private static string Lower<T>(T value) where T : Enum => value.ToString().ToLowerInvariant();
        private static string N(float value) => value.ToString("0.##", CultureInfo.InvariantCulture);
        private static string Percent(float share) => (share * 100f).ToString("0", CultureInfo.InvariantCulture) + "%";
    }
}
#endif
