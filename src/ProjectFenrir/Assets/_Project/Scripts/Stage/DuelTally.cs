using System.Collections.Generic;
using Fenrir.Duel;

namespace Fenrir.Stage
{
    /// <summary>What a fight has to say for itself once it is over: one line after a defeat, one after a win.</summary>
    public sealed class DuelTally
    {
        private readonly DuelEngine _engine;
        private readonly Dictionary<(StrikeSide side, bool heavy), float> _hurt = new();

        public int PerfectAnswers { get; private set; }
        public int BestCombo      { get; private set; }
        public int HitsTaken      { get; private set; }

        public DuelTally(DuelEngine engine)
        {
            _engine = engine;
            engine.OnEvent += Hear;
        }

        private void Hear(DuelEvent e)
        {
            switch (e.Type)
            {
                case DuelEventType.StrikeParried:
                case DuelEventType.StrikePerfectBlocked:
                    PerfectAnswers++;
                    break;
                case DuelEventType.StrikeHitPlayer:
                {
                    HitsTaken++;
                    bool heavy = e.Enemy >= 0 && e.Enemy < _engine.Enemies.Count && _engine.Enemies[e.Enemy].CurrentStrike.Unblockable;
                    _hurt.TryGetValue((e.Side, heavy), out float before);
                    _hurt[(e.Side, heavy)] = before + e.Amount;
                    break;
                }
                case DuelEventType.CastLanded:
                case DuelEventType.SpellLanded:
                    if (_engine.Front != null && _engine.Front.Combo > BestCombo) BestCombo = _engine.Front.Combo;
                    break;
            }
        }

        /// <summary>The kind of blow that took the most health, and what beats it.</summary>
        public string Lesson
        {
            get
            {
                (StrikeSide side, bool heavy) worst = default;
                float most = 0f;
                foreach (KeyValuePair<(StrikeSide side, bool heavy), float> pair in _hurt)
                    if (pair.Value > most) (worst, most) = (pair.Key, pair.Value);
                return most <= 0f ? "" : $"{NameOf(worst.side, worst.heavy)} hurt you most. {AnswerTo(worst.side, worst.heavy)}";
            }
        }

        public string Summary => $"Perfect answers {PerfectAnswers}, best combo {BestCombo}, hits taken {HitsTaken}.";

        /// <summary>What a blow is called, to begin a sentence with.</summary>
        public static string NameOf(StrikeSide side, bool heavy) => heavy ? "The blow that cannot be guarded" : side switch
        {
            StrikeSide.Left   => "The cut from the left",
            StrikeSide.Right  => "The cut from the right",
            StrikeSide.Low    => "The low sweep",
            StrikeSide.Thrust => "The thrust",
            _                 => "The blow from above",
        };

        private static string AnswerTo(StrikeSide side, bool heavy)
        {
            string way = DuelRules.EvasionFor(side) switch
            {
                Evasion.Left  => "Step left",
                Evasion.Right => "Step right",
                Evasion.Duck  => "Duck",
                _             => "Step back",
            };
            return heavy ? way + "." : way + ", or flick against it as it lands.";
        }
    }
}
