using Fenrir.Config;

namespace Fenrir.Duel
{
    /// <summary>What is practised, in order. The first six are taught; Free is everything after.</summary>
    public enum PracticeStep { Evade, Guard, Parry, Break, Pour, Draw, Free }

    /// <summary>
    /// Practice against an enemy that is slower and cannot kill: one thing at a time, each done when it has been
    /// done often enough, or passed over. Fed by the fight's events and changes nothing in it; what is said, and
    /// in which words, is for the screen.
    /// </summary>
    public sealed class PracticeLesson
    {
        private readonly DuelEngine _engine;
        private bool  _poured;      // into the opening under way
        private float _hitLeft;

        public PracticeLesson(DuelEngine engine)
        {
            _engine = engine;
            engine.OnEvent += On;
        }

        public PracticeStep Step { get; private set; }
        /// <summary>How often the step under way has been done.</summary>
        public int Done   { get; private set; }
        public int Needed => Step == PracticeStep.Free ? 0 : GameConfig.PracticeTimes[(int)Step];

        /// <summary>The enemy stands open: the moment to pour.</summary>
        public bool IsOpen     => _engine.Front != null && _engine.Front.IsOpen;
        /// <summary>There is too little energy to pour with.</summary>
        public bool NeedsEnergy => _engine.Energy < GameConfig.PracticePourEnergy;

        /// <summary>A blow was taken a moment ago and is to be spoken of: this one.</summary>
        public bool       WasHit     => _hitLeft > 0f;
        public StrikeSide HitFrom    { get; private set; }
        public bool       HitHeavy   { get; private set; }
        /// <summary>In the real fight it would have been the last.</summary>
        public bool       HitWasLast { get; private set; }

        /// <summary>Passes over the step under way.</summary>
        public void Skip()
        {
            if (Step != PracticeStep.Free) Next();
        }

        /// <summary>Call as the fight's own time passes.</summary>
        public void Tick(float seconds)
        {
            if (_hitLeft > 0f) _hitLeft -= seconds;
        }

        private void On(DuelEvent e)
        {
            switch (e.Type)
            {
                case DuelEventType.StrikeDodged when !e.Flag:       // Flag: a spell avoided it, not the player
                    Count(PracticeStep.Evade);
                    break;
                case DuelEventType.StrikeBlocked:
                case DuelEventType.StrikePerfectBlocked:
                    Count(PracticeStep.Guard);
                    break;
                case DuelEventType.StrikeParried:
                    Count(PracticeStep.Parry);
                    break;
                case DuelEventType.GuardBroken:
                    _poured = false;
                    Count(PracticeStep.Break);
                    break;
                case DuelEventType.SpellLanded when e.Flag:         // Flag: into an opening
                    _poured = true;
                    break;
                case DuelEventType.Finisher:
                    if (_poured) Count(PracticeStep.Pour);
                    _poured = false;
                    break;
                case DuelEventType.OpeningEnded:
                    _poured = false;
                    break;
                case DuelEventType.ChannelEnded when e.Amount > 0f:
                    Count(PracticeStep.Draw);
                    break;
                case DuelEventType.StrikeHitPlayer:
                    HitFrom    = e.Side;
                    HitHeavy   = e.Enemy >= 0 && e.Enemy < _engine.Enemies.Count && _engine.Enemies[e.Enemy].CurrentStrike.Unblockable;
                    HitWasLast = false;
                    _hitLeft   = GameConfig.PracticeHitLineSeconds;
                    break;
                case DuelEventType.Spared when e.Enemy < 0:
                    HitWasLast = true;
                    break;
            }
        }

        // Only what is being taught counts: the line about it has to have been there to be read.
        private void Count(PracticeStep step)
        {
            if (step == Step && ++Done >= Needed) Next();
        }

        private void Next()
        {
            Step++;
            Done = 0;
        }
    }
}
