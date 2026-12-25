#if DEVELOPMENT_BUILD || UNITY_EDITOR
using System;
using System.Collections.Generic;
using System.Text;
using Fenrir.Casting;
using Fenrir.Config;
using Fenrir.Duel;

namespace Fenrir.Stage
{
    using CastingHand = Fenrir.Casting.Hand;

    /// <summary>What ended a drawing of energy.</summary>
    public enum PlayDrawEnd
    {
        Enough,       // let go of, no blow on its way
        ForABlow,     // let go of while a blow was on its way
        Hit, Evasion, Guard, Cast,
        FightOver,
        Unexplained,  // it stopped, and nothing seen says why
    }

    public sealed class PlayDraw
    {
        public float Begun, Seconds, Gained;     // energy 0..1
        public PlayDrawEnd End;
        public bool Broken => End != PlayDrawEnd.Enough && End != PlayDrawEnd.ForABlow && End != PlayDrawEnd.FightOver;
    }

    /// <summary>Energy over a run, what each hand did with it, and every time it was drawn back in.</summary>
    public sealed class StagePlayerEnergy
    {
        private const float SampleEvery = 0.5f;
        private const float Least       = 0.01f;     // of a hundred

        private readonly List<StringBuilder> _rows = new();
        public readonly List<PlayDraw> Draws = new();
        /// <summary>Energy that came back in a fight without being drawn, in full bars. The rules allow none.</summary>
        public float Stray { get; private set; }
        /// <summary>What was paid, in full bars.</summary>
        public float Spent { get; private set; }
        /// <summary>By hand (left, right, both): free light casts, paid ones and cuts with the weapon.</summary>
        public readonly int[] Light = new int[3], Paid = new int[3], Cuts = new int[3];
        public int Conjured { get; private set; }
        public int Shattered { get; private set; }
        public int RanOut { get; private set; }

        /// <summary>How often the element's heat reached each stage from below, and how often the highest one burnt out.</summary>
        public readonly int[] Heat = new int[4];
        public int FlaredOut { get; private set; }

        private float _began, _nextSample, _last, _gained;
        private PlayDraw _draw;
        private bool _ended, _hit, _evaded;

        public int Fights => _rows.Count;
        /// <summary>One fight's energy as a row of figures from 0 to 9, one for each half second.</summary>
        public string Row(int fight) => _rows[fight].ToString();

        public void FightBegins(float now, float energy)
        {
            _rows.Add(new StringBuilder());
            _began  = _nextSample = now;
            _last   = energy;
            _gained = 0f;
            _draw   = null;
            _ended  = _hit = _evaded = false;
        }

        public void Hear(DuelEvent e, float now)
        {
            int hand = (int)StagePlayerLedger.HandOf(e.Side);
            switch (e.Type)
            {
                case DuelEventType.CastReleased:
                    if (e.Detail == (int)CastShape.Weapon) Cuts[hand]++;
                    else if (e.Detail == (int)CastShape.Great) { if (hand == (int)CastingHand.Both) Paid[hand]++; else Cuts[hand]++; }
                    else if (e.Detail != (int)CastShape.Burst) Light[hand]++;
                    break;
                case DuelEventType.SpellCast:      Paid[hand]++; break;
                case DuelEventType.WeaponConjured: Conjured++; break;
                case DuelEventType.WeaponDropped:
                    if (e.Flag) Shattered++;
                    else if (e.Detail == 1) RanOut++;
                    break;
                case DuelEventType.TemperChanged:
                    if (e.Detail > e.Count) Heat[Math.Min(e.Detail, Heat.Length - 1)]++;
                    if (e.Flag) FlaredOut++;
                    break;
                case DuelEventType.StrikeHitPlayer: _hit = true; break;
                case DuelEventType.PlayerDodged:    _evaded = true; break;
                case DuelEventType.ChannelStarted:
                    _draw = new PlayDraw { Begun = now - _began };
                    break;
                case DuelEventType.ChannelStep:
                    _gained += e.Amount;
                    if (_draw != null) _draw.Gained += e.Amount / GameConfig.EnergyMax;
                    break;
                case DuelEventType.ChannelEnded:
                    _ended = _draw != null;
                    break;
            }
        }

        /// <summary>After the rules have moved: what ended a drawing shows only once everything of that frame is known.</summary>
        /// <param name="held">The player still holds the key.</param>
        public void Look(DuelEngine engine, float now, bool held)
        {
            float change = engine.Energy - _last - _gained;
            if (change > Least) Stray += change / GameConfig.EnergyMax;
            else if (change < 0f) Spent -= change / GameConfig.EnergyMax;
            _last   = engine.Energy;
            _gained = 0f;

            if (_ended)
            {
                Close(now, engine.Outcome != DuelOutcome.Ongoing ? PlayDrawEnd.FightOver
                         : _hit     ? PlayDrawEnd.Hit
                         : _evaded  ? PlayDrawEnd.Evasion
                         : engine.IsBlocking ? PlayDrawEnd.Guard
                         : !held    ? (engine.Front?.State == EnemyState.Telegraph ? PlayDrawEnd.ForABlow : PlayDrawEnd.Enough)
                         : engine.Hands != null && engine.Hands.Casting ? PlayDrawEnd.Cast
                         :            PlayDrawEnd.Unexplained);
            }
            _hit = _evaded = false;

            if (now < _nextSample) return;
            _nextSample += SampleEvery;
            _rows[_rows.Count - 1].Append((char)('0' + Math.Clamp((int)(engine.Energy / GameConfig.EnergyMax * 9.999f), 0, 9)));
        }

        public void FightEnds(float now)
        {
            if (_draw != null) Close(now, PlayDrawEnd.FightOver);
        }

        private void Close(float now, PlayDrawEnd why)
        {
            _draw.Seconds = now - _began - _draw.Begun;
            _draw.End     = why;
            Draws.Add(_draw);
            _draw  = null;
            _ended = false;
        }

        public int Count(Predicate<PlayDraw> which) => Draws.FindAll(which).Count;
    }
}
#endif
