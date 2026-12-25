using System;
using System.Collections.Generic;
using Fenrir.Config;
using Fenrir.Duel;
using Fenrir.Presentation;
using UnityEngine;
using UnityEngine.EventSystems;

namespace Fenrir.Tests.PlayMode
{
    /// <summary>
    /// Fights with two thumbs on the real controls: the pad over the enemy for jabs, slashes, parries
    /// and heavies, and the on-screen buttons for moving, guarding and spells. Reads the engine only
    /// to time its touches and to see what a player sees (which blow is coming, whether the enemy
    /// has braced); it never calls it. Answers each blow with a move that beats it, mixes every
    /// defence and attack so each control is used, presses the enemy's guard between its strings,
    /// and falls back to plain evade-and-slash in a fight it has already lost.
    /// </summary>
    internal sealed class DuelBot
    {
        // Seconds before impact at which each answer begins. A swipe takes two frames to register.
        private const float DodgeAt        = 0.14f;
        private const float ParryAt        = 0.17f;
        private const float PerfectGuardAt = 0.12f;
        private const float GuardAt        = 0.60f;
        private const float LastChanceAt   = 0.08f;

        private const float SafeMargin     = 0.15f;    // free again this long before the next strike lands
        private const float SwipeFraction  = 0.28f;    // of the screen height, well past the swipe threshold
        private const int   HeavyEvery     = 6;
        private const int   JabEvery       = 5;

        // The engine waiting this long, with the fight not over, means something wants a particular input.
        private const float StalledSeconds   = 1.5f;
        private const float ExperimentPeriod = 0.6f;
        private const float LongHoldSeconds  = 0.9f;

        private enum Answer { Dodge, Parry, PerfectGuard, Guard }
        private static readonly Answer[] Mixed = { Answer.Dodge, Answer.Parry, Answer.PerfectGuard, Answer.Dodge, Answer.Guard };
        private static readonly SlashDirection[] Slashes =
            { SlashDirection.Up, SlashDirection.Down, SlashDirection.Left, SlashDirection.Right };

        private sealed class Read { public Answer Answer; public bool Done; }

        private readonly Eye _eye;
        private readonly DuelScreen _screen;
        private readonly DuelEngine _engine;
        private readonly bool _careful;

        private readonly Finger _left  = new Finger(1);
        private readonly Finger _right = new Finger(2);
        private readonly Queue<Action> _rightMoves = new();
        private readonly Dictionary<int, Read> _reads = new();
        private readonly DuelGesturePad _pad;
        private readonly Dictionary<string, DuelButton> _buttons = new();
        private static readonly Evasion[] Evasions = { Evasion.Left, Evasion.Right, Evasion.Duck, Evasion.Back };
        private readonly List<Evasion> _ways = new();
        private int _evasions;

        private bool  _guarding;
        private bool  _tapping;
        private bool  _charging;
        private int   _answers, _attacks, _experiments;
        private float _lastEngineTime = -1f, _stalledFor, _nextExperiment;
        private float _holdUntil;

        /// <summary>Inputs that landed on their control, by name, for the report.</summary>
        public readonly Dictionary<string, int> Used = new();

        /// <summary>Set when a control the bot reached for was covered by something else.</summary>
        public string Covered { get; private set; } = "";
        public bool IsStalled => _stalledFor > StalledSeconds;

        public DuelBot(Eye eye, DuelScreen screen, bool careful)
        {
            _eye     = eye;
            _screen  = screen;
            _engine  = screen.Engine;
            _careful = careful;
            // Thumbs, whatever the machine: on a desktop the screen would otherwise show no buttons.
            screen.SetScheme(DuelInputScheme.Touch);
            _pad     = screen.GetComponentInChildren<DuelGesturePad>(false);
            foreach (DuelButton button in screen.GetComponentsInChildren<DuelButton>(true)) _buttons[button.name] = button;
            _engine.OnEvent += OnEvent;
        }

        public void Leave()
        {
            _engine.OnEvent -= OnEvent;
            _rightMoves.Clear();
            _left.Up();
            _right.Up();
        }

        /// <summary>The scene has gone; there is nothing left to let go of.</summary>
        public void Drop()
        {
            _engine.OnEvent -= OnEvent;
            _left.Drop();
            _right.Drop();
        }

        private void OnEvent(DuelEvent e)
        {
            if (e.Type != DuelEventType.TelegraphStarted) return;
            // Only a dodge answers an unblockable strike.
            Answer answer = _careful || e.Flag ? Answer.Dodge : Mixed[_answers++ % Mixed.Length];
            _reads[e.Enemy] = new Read { Answer = answer };
        }

        /// <summary>Call once a frame, after the game has updated.</summary>
        public void Step()
        {
            WatchForStall();
            FinishTap();
            if (_rightMoves.Count > 0) _rightMoves.Dequeue()();
            ReleaseCharge();

            if (_engine.Outcome != DuelOutcome.Ongoing) return;
            if (IsStalled) { Experiment(); return; }

            float soonest = Defend(out bool guard);
            HoldGuard(guard);
            if (!guard) Attack(soonest);
        }

        // ── Defence ───────────────────────────────────────────────────────────

        private float Defend(out bool guard)
        {
            guard = false;
            float soonest = float.PositiveInfinity;
            for (int i = 0; i < _engine.Enemies.Count; i++)
            {
                DuelEnemy enemy = _engine.Enemies[i];
                if (enemy.State != EnemyState.Telegraph || !_reads.TryGetValue(i, out Read read)) continue;

                float left = enemy.SecondsToImpact;
                soonest = Mathf.Min(soonest, left);
                // A fake is pulled before it lands: there is nothing to answer.
                if (read.Done || enemy.CurrentStrike.Feint) continue;

                StrikeSide side = enemy.CurrentStrike.Side;
                switch (read.Answer)
                {
                    case Answer.Dodge:
                        if (left > DodgeAt) break;
                        if (_engine.CanDodge) read.Done = Dodge(side);
                        else guard = true;
                        break;

                    case Answer.Parry:
                        if (left > ParryAt) break;
                        if (_engine.CanAct && !_right.IsDown && _rightMoves.Count == 0)
                        {
                            Swipe(Toward(side), "parry");
                            read.Done = true;
                        }
                        else if (left <= LastChanceAt)
                        {
                            if (_engine.CanDodge) read.Done = Dodge(side);
                            else guard = true;
                        }
                        break;

                    case Answer.PerfectGuard:
                        guard |= left <= PerfectGuardAt;
                        break;

                    case Answer.Guard:
                        guard |= left <= GuardAt;
                        break;
                }
            }
            return soonest;
        }

        private static SlashDirection Toward(StrikeSide side) => DuelRules.ParryFor(side);

        /// <summary>Any move that gets out of this blow, a different one each time so every button is used.</summary>
        private bool Dodge(StrikeSide strike)
        {
            HoldGuard(false);
            _ways.Clear();
            foreach (Evasion way in Evasions)
                if (DuelRules.Avoids(way, strike)) _ways.Add(way);
            if (_ways.Count == 0) return false;
            if (!TapLeft(ButtonFor(_ways[_evasions % _ways.Count]))) return false;
            _evasions++;
            return true;
        }

        private static string ButtonFor(Evasion way)
            => way == Evasion.Left ? "DodgeLeft" : way == Evasion.Right ? "DodgeRight" : way == Evasion.Duck ? "Duck" : "StepBack";

        private void HoldGuard(bool hold)
        {
            if (hold == _guarding) return;
            if (!hold)
            {
                _guarding = false;
                _left.Up();
                return;
            }
            // A finger still charging a heavy cannot guard.
            if (_charging) { _right.Up(); _charging = false; }
            _rightMoves.Clear();
            _right.Up();
            if (_tapping) { _tapping = false; _left.Up(); }
            _guarding = Press(_left, "Guard");
        }

        // ── Attack ────────────────────────────────────────────────────────────

        private void Attack(float soonest)
        {
            if (_charging || _right.IsDown || _rightMoves.Count > 0 || !_engine.CanAct) return;

            if (soonest > GameConfig.SpellCastSeconds + SafeMargin && TryCast()) return;

            DuelEnemy front = _engine.Front;
            if (front == null || soonest <= GameConfig.SlashRecoverSeconds + SafeMargin) return;
            if (!front.IsOpen)
            {
                // Between its strings: cut at its guard to wear it, but not once it has braced.
                if (front.State == EnemyState.Idle && !front.Braced && float.IsPositiveInfinity(soonest))
                    Swipe(Slashes[_attacks++ % Slashes.Length], "slash");
                return;
            }

            _attacks++;
            float heavy = GameConfig.HeavyAttackChargeSeconds + SafeMargin;
            if (!_careful && _attacks % HeavyEvery == 0 && front.OpeningTimeLeft > heavy
                && soonest > heavy + GameConfig.HeavyRecoverSeconds)
            {
                if (PressPad("heavy")) _charging = true;
            }
            else if (!_careful && _attacks % JabEvery == 0)
            {
                if (PressPad("jab")) _rightMoves.Enqueue(_right.Up);
            }
            else Swipe(Slashes[_attacks % Slashes.Length], "slash");
        }

        private bool TryCast()
        {
            if (_engine.CanCastUltimate) return TapRight("Ultimate");
            for (int slot = _engine.SpellCount - 1; slot >= 0; slot--)
                if (_engine.CanCastSpell(slot)) return TapRight("Spell" + (slot + 1));
            return false;
        }

        private void ReleaseCharge()
        {
            if (!_charging) return;
            if (_engine.IsCharging && !_engine.IsChargeReady) return;
            _charging = false;
            _right.Up();
        }

        // ── Fingers ───────────────────────────────────────────────────────────

        private Vector2 PadPoint => new Vector2(Eye.Width * 0.5f, Eye.Height * 0.55f);

        private bool PressPad(string use)
        {
            Vector2 point = PadPoint;
            GameObject under = Finger.Under(point);
            if (_pad == null || under != _pad.gameObject)
            {
                Covered = $"the gesture pad is under {(under != null ? under.name : "nothing")}";
                return false;
            }
            _right.Down(point);
            Count(use);
            return true;
        }

        private void Swipe(SlashDirection direction, string use)
        {
            if (!PressPad(use)) return;
            float reach = Eye.Height * SwipeFraction;
            Vector2 to = PadPoint + reach * (direction == SlashDirection.Left  ? Vector2.left
                                           : direction == SlashDirection.Right ? Vector2.right
                                           : direction == SlashDirection.Up    ? Vector2.up
                                           :                                     Vector2.down);
            _rightMoves.Enqueue(() => _right.Move(to));
            _rightMoves.Enqueue(_right.Up);
        }

        private bool TapLeft(string button)
        {
            if (!Press(_left, button)) return false;
            _tapping = true;
            return true;
        }

        private bool TapRight(string button)
        {
            if (!Press(_right, button)) return false;
            _rightMoves.Enqueue(_right.Up);
            return true;
        }

        private void FinishTap()
        {
            if (!_tapping) return;
            _tapping = false;
            _left.Up();
        }

        private bool Press(Finger finger, string name)
        {
            if (!_buttons.TryGetValue(name, out DuelButton button) || !button.isActiveAndEnabled)
            {
                Covered = $"there is no {name} button";
                return false;
            }

            Vector2 point = _eye.CentreOf(button.Rect);
            GameObject under = Finger.Under(point);
            if (under == null || ExecuteEvents.GetEventHandler<IPointerDownHandler>(under) != button.gameObject)
            {
                Covered = $"{name} is under {(under != null ? under.name : "nothing")}";
                return false;
            }
            finger.Down(point);
            Count(name);
            return true;
        }

        private void Count(string use) => Used[use] = Used.TryGetValue(use, out int n) ? n + 1 : 1;

        // ── When the fight waits ──────────────────────────────────────────────

        private void WatchForStall()
        {
            if (_engine.Time > _lastEngineTime)
            {
                if (IsStalled) StopExperimenting();
                _lastEngineTime = _engine.Time;
                _stalledFor = 0f;
            }
            else _stalledFor += Pace.Delta;
        }

        private void StopExperimenting()
        {
            _holdUntil = 0f;
            _rightMoves.Clear();
            _right.Up();
            HoldGuard(false);
        }

        /// <summary>A lesson can hold the fight until the player makes one move: try each in turn.</summary>
        private void Experiment()
        {
            // Holds are judged on real time by the pad, which runs slower than the sped-up game.
            if (_holdUntil > 0f)
            {
                if (Time.realtimeSinceStartup < _holdUntil) return;
                StopExperimenting();
            }
            if (Pace.Now < _nextExperiment || _rightMoves.Count > 0) return;
            _nextExperiment = Pace.Now + ExperimentPeriod;

            switch (_experiments++ % 13)
            {
                case 0:  if (PressPad("jab")) _rightMoves.Enqueue(_right.Up); break;
                case 1:  Swipe(SlashDirection.Left, "slash"); break;
                case 2:  Swipe(SlashDirection.Right, "slash"); break;
                case 3:  Swipe(SlashDirection.Up, "slash"); break;
                case 4:  Swipe(SlashDirection.Down, "slash"); break;
                case 5:  TapLeft("DodgeLeft"); break;
                case 6:  TapLeft("DodgeRight"); break;
                case 7:  HoldGuard(true); _holdUntil = Time.realtimeSinceStartup + LongHoldSeconds; break;
                case 8:  if (PressPad("heavy")) _holdUntil = Time.realtimeSinceStartup + LongHoldSeconds; break;
                case 9:  TapRight("Spell1"); break;
                case 10: TapLeft("Duck"); break;
                case 11: TapLeft("StepBack"); break;
                default: TapRight("Spell2"); break;
            }
        }
    }
}
