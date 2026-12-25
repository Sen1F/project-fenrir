using System;
using Fenrir.Duel;

namespace Fenrir.Stage
{
    /// <summary>
    /// Someone at the controls of a real duel when nobody is: sees a blow, needs a moment, and answers
    /// with one defence after the other so that all of them are seen; presses when it is let. Asks the
    /// rules only for what a player can ask. The one that loses is slow, greedy and soon falls apart.
    /// </summary>
    public sealed class WatchedPlayer : IDisposable
    {
        private enum Answer { SideLeft, Guard, SideRight, Parry, Duck, PerfectGuard, Back }
        private enum Mistake { None, Freezes, StepsWrong, KeepsHitting }

        private readonly Answer[] _deck =
        {
            Answer.SideLeft, Answer.Parry, Answer.Duck, Answer.Guard, Answer.SideRight, Answer.PerfectGuard, Answer.Back,
        };

        // Seconds. A blow is not answered sooner after it begins than a person could see it.
        private const float SeesAfter    = 0.24f, SeesSpread = 0.09f;
        private const float EvadesAt     = 0.17f, EvadeSpread = 0.04f;    // before contact
        private const float ParriesAt    = 0.14f, ParrySpread = 0.04f;
        private const float PerfectAt    = 0.10f, PerfectSpread = 0.03f;
        private const float GuardsAt     = 0.42f, GuardSpread = 0.10f;
        private const float GuardLowered = 0.16f;                         // after contact
        private const float StrikePause  = 0.34f, StrikeSpread = 0.14f;
        private const float BreathAfter  = 0.45f;                         // after a blow, before striking back
        private const int   HeavyEvery   = 6;

        // How often it errs. The winner grows careful as it is hurt; the loser gets worse until it falls.
        private const float WinnerErrs   = 0.10f, CarefulBelow = 0.6f, ShyOfGuardBelow = 0.5f;
        private const float LoserErrs    = 0.05f, LoserTires = 0.032f;    // per second
        private const float LoserFailsAt = 0.55f;                         // of the enemy's health: from here it gets nothing right

        private readonly DuelEngine _rules;
        private readonly Random _chance;
        private readonly bool _loses;
        private float _clock, _began, _seenAt, _actAt, _nextStrike, _lowerAt = -1f;
        private bool _blow, _done;
        private Answer _answer;
        private Mistake _mistake;
        private int _next, _strikes;

        public WatchedPlayer(DuelEngine rules, bool loses, int seed)
        {
            _rules  = rules;
            _loses  = loses;
            _chance = new Random(seed);
            _nextStrike = StrikePause;
            _rules.OnEvent += Hear;
        }

        public void Dispose() => _rules.OnEvent -= Hear;

        private float Around(float middle, float spread) => middle + ((float)_chance.NextDouble() * 2f - 1f) * spread;

        private float Errs => _loses
            ? _rules.Front != null && _rules.Front.HpFraction < LoserFailsAt ? 1f : LoserErrs + LoserTires * _clock
            : _rules.PlayerHp < _rules.PlayerMaxHp * CarefulBelow ? 0f : WinnerErrs;

        // ── What it sees ──────────────────────────────────────────────────────

        private void Hear(DuelEvent e)
        {
            switch (e.Type)
            {
                case DuelEventType.TelegraphStarted:
                    See(e.Side, cannotBeGuarded: e.Flag);
                    break;
                case DuelEventType.BlowFeinted:
                    _blow = false;
                    break;
                case DuelEventType.StrikeDodged:
                case DuelEventType.StrikeBlocked:
                case DuelEventType.StrikePerfectBlocked:
                case DuelEventType.StrikeParried:
                case DuelEventType.StrikeReflected:
                case DuelEventType.StrikeHitPlayer:
                case DuelEventType.StrikeInterrupted:
                    _blow       = false;
                    _lowerAt    = _clock + GuardLowered;
                    _nextStrike = Math.Max(_nextStrike, _clock + BreathAfter);
                    break;
                case DuelEventType.GuardBroken:
                    _nextStrike = Math.Min(_nextStrike, _clock + StrikePause);
                    break;
            }
        }

        private void See(StrikeSide side, bool cannotBeGuarded)
        {
            _blow    = true;
            _done    = false;
            _began   = _clock;
            _seenAt  = Around(SeesAfter, SeesSpread);
            _mistake = _chance.NextDouble() >= Errs ? Mistake.None : (Mistake)(1 + _chance.Next(3));
            _answer  = Fitting(side, cannotBeGuarded);
            _actAt   = _answer switch
            {
                Answer.Guard        => Around(GuardsAt, GuardSpread),
                Answer.PerfectGuard => Around(PerfectAt, PerfectSpread),
                Answer.Parry        => Around(ParriesAt, ParrySpread),
                _                   => Around(EvadesAt, EvadeSpread),
            };
        }

        // The next defence in turn that meets this blow; one that does not keeps its turn.
        private Answer Fitting(StrikeSide side, bool cannotBeGuarded)
        {
            for (int i = 0; i < _deck.Length; i++)
            {
                int at = (_next + i) % _deck.Length;
                Answer answer = _deck[at];
                bool fits = Evades(answer, out Evasion way)
                    ? DuelRules.Avoids(way, side)
                    : !cannotBeGuarded && (answer != Answer.Guard || _rules.PlayerHp > _rules.PlayerMaxHp * ShyOfGuardBelow);
                if (!fits) continue;
                // Its place in the order is taken by the one it went ahead of.
                (_deck[at], _deck[_next]) = (_deck[_next], answer);
                _next = (_next + 1) % _deck.Length;
                return answer;
            }
            return Evading(DuelRules.EvasionFor(side));
        }

        private static bool Evades(Answer answer, out Evasion way)
        {
            way = answer switch
            {
                Answer.SideLeft  => Evasion.Left,
                Answer.SideRight => Evasion.Right,
                Answer.Duck      => Evasion.Duck,
                _                => Evasion.Back,
            };
            return answer != Answer.Guard && answer != Answer.PerfectGuard && answer != Answer.Parry;
        }

        private static Answer Evading(Evasion way) => way switch
        {
            Evasion.Left  => Answer.SideLeft,
            Evasion.Right => Answer.SideRight,
            Evasion.Duck  => Answer.Duck,
            _             => Answer.Back,
        };

        // ── What it does ──────────────────────────────────────────────────────

        public void Advance(float seconds)
        {
            _clock += seconds;
            DuelEnemy enemy = _rules.Front;
            if (enemy == null || _rules.Outcome != DuelOutcome.Ongoing) return;
            if (_rules.IsBlocking && _lowerAt >= 0f && _clock >= _lowerAt && !(_blow && _done)) _rules.SetBlock(false);

            if (_blow && _mistake != Mistake.KeepsHitting) { Defend(enemy); return; }
            if (_clock >= _nextStrike) Press(enemy);
        }

        private void Defend(DuelEnemy enemy)
        {
            if (_done || enemy.State != EnemyState.Telegraph) return;
            Strike strike = enemy.CurrentStrike;
            if (strike.Feint || _clock - _began < _seenAt || enemy.SecondsToImpact > _actAt) return;

            if (_mistake == Mistake.Freezes) { _done = true; return; }
            if (_mistake == Mistake.StepsWrong)
            {
                foreach (Evasion way in new[] { Evasion.Left, Evasion.Right, Evasion.Duck, Evasion.Back })
                    if (!DuelRules.Avoids(way, strike.Side) && _rules.CanDodge) { _rules.Evade(way); break; }
                _done = true;
                return;
            }

            if (Evades(_answer, out Evasion evasion))
            {
                if (!_rules.CanDodge) return;
                _rules.Evade(evasion);
            }
            else if (_answer == Answer.Parry)
            {
                if (!_rules.CanAct) return;
                _rules.Slash(DuelRules.ParryFor(strike.Side));
            }
            else
            {
                _rules.SetBlock(true);
                _lowerAt = -1f;
            }
            _done = true;
        }

        private void Press(DuelEnemy enemy)
        {
            if (_rules.IsCharging)
            {
                if (!_rules.IsChargeReady) return;
                _rules.AttackRelease();
                Rest();
                return;
            }
            if (!_rules.CanAct || !enemy.IsOpen && enemy.Braced) return;
            if (enemy.IsOpen)
                for (int slot = 0; slot < _rules.SpellCount; slot++)
                    if (_rules.CanCastSpell(slot)) { _rules.CastSpell(slot); Rest(); return; }

            _strikes++;
            if (enemy.IsOpen && _strikes % HeavyEvery == 0) { _rules.AttackPress(); return; }
            _rules.Slash((SlashDirection)_chance.Next(4));
            Rest();
        }

        private void Rest() => _nextStrike = _clock + Around(StrikePause, StrikeSpread);
    }
}
