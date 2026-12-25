using System;
using Fenrir.Config;

namespace Fenrir.Run
{
    public enum StageDuelPhase
    {
        Away,
        Choosing,   // which element answers
        Walking,
        Facing,     // before the enemy, a breath before the fight
        Fighting,
        Lost,
        Won,
    }

    /// <summary>The little that is remembered between visits. Never part of the run's save.</summary>
    public interface IStageDuelRecord
    {
        /// <summary>Fights begun since the last win.</summary>
        int  Tries       { get; set; }
        bool LessonGiven { get; set; }
    }

    /// <summary>
    /// Everything around the duel in the ravine: choosing an element, the walk, the fight, and what
    /// follows a win or a defeat. Decides only what may happen and when; the screen shows it and
    /// supplies the fight.
    /// </summary>
    public sealed class StageDuelFlow
    {
        // Each moment is deaf at first: keys meant for the last one are still being pressed.
        public const float ChoiceDeafSeconds = 0.35f;
        public const float LostSeconds       = 1.0f;    // the fall is seen before anything is asked
        public const float WonSeconds        = 2.6f;
        public const float FacingSeconds     = 0.5f;
        // A blow frozen a moment before it lands must not land the instant the pause closes.
        public const float ResumeSeconds     = 0.6f;

        public static readonly Element[] Elements = { Element.Fire, Element.Water, Element.Earth, Element.Air };

        private readonly IStageDuelRecord _record;
        private readonly Action<Element, bool, Action<bool>> _begin;
        private readonly Action _abandon;
        private float _inPhase, _faced, _resumeIn;
        private int _fight;     // tells a late or second call from an old fight apart from this one's

        public StageDuelPhase Phase { get; private set; } = StageDuelPhase.Away;
        public Element Element      { get; private set; } = Element.Fire;
        /// <summary>The number of the fight under way or just ended, counted since the last win.</summary>
        public int     Tries        { get; private set; }
        /// <summary>How long that fight has lasted, pauses left out.</summary>
        public float   FightSeconds { get; private set; }
        public bool    Paused       { get; private set; }
        /// <summary>The walk is behind the player: from here every fight starts where the enemy stands.</summary>
        public bool    AtEnemy      { get; private set; }

        public bool Resuming => _resumeIn > 0f;

        /// <summary>The question on screen may be answered.</summary>
        public bool AnswersOpen => Phase switch
        {
            StageDuelPhase.Choosing => _inPhase >= ChoiceDeafSeconds,
            StageDuelPhase.Lost     => _inPhase >= LostSeconds,
            StageDuelPhase.Won      => _inPhase >= WonSeconds,
            _                       => false,
        };

        /// <param name="begin">Starts a fight with this element, with or without the lesson, and is told how it ended.</param>
        /// <param name="abandon">Drops the fight under way.</param>
        public StageDuelFlow(IStageDuelRecord record, Action<Element, bool, Action<bool>> begin, Action abandon)
        {
            _record  = record;
            _begin   = begin;
            _abandon = abandon;
        }

        // ── What the player asks for ──────────────────────────────────────────

        public void Enter()
        {
            Leave();
            AtEnemy = false;
            Element = Elements[0];
            Go(StageDuelPhase.Choosing);
        }

        public bool Choose(Element element)
        {
            if (Phase != StageDuelPhase.Choosing || !AnswersOpen || Array.IndexOf(Elements, element) < 0) return false;
            Element = element;
            Go(AtEnemy ? StageDuelPhase.Facing : StageDuelPhase.Walking);
            return true;
        }

        public void Arrive()
        {
            if (Phase != StageDuelPhase.Walking) return;
            AtEnemy = true;
            Go(StageDuelPhase.Facing);
        }

        public bool Again() => AfterAFight(StageDuelPhase.Facing);

        public bool ChooseAnother() => AfterAFight(StageDuelPhase.Choosing);

        private bool AfterAFight(StageDuelPhase next)
        {
            if (Phase != StageDuelPhase.Lost && Phase != StageDuelPhase.Won || !AnswersOpen) return false;
            Go(next);
            return true;
        }

        public void Leave()
        {
            bool fighting = Phase == StageDuelPhase.Fighting;
            _fight++;
            Go(StageDuelPhase.Away);
            if (fighting) _abandon();
        }

        // ── Pausing ───────────────────────────────────────────────────────────

        public void Pause()
        {
            if (Phase != StageDuelPhase.Walking && Phase != StageDuelPhase.Facing && Phase != StageDuelPhase.Fighting) return;
            Paused    = true;
            _resumeIn = 0f;
        }

        /// <summary>The player turned to something else. Nothing on the walk can hurt them, so only a fight stops for it.</summary>
        public void LoseFocus()
        {
            if (Phase == StageDuelPhase.Facing || Phase == StageDuelPhase.Fighting) Pause();
        }

        public void Resume()
        {
            if (Paused && !Resuming) _resumeIn = ResumeSeconds;
        }

        // ── Time ──────────────────────────────────────────────────────────────

        /// <param name="ready">The enemy stands there afresh, in the light of the chosen element.</param>
        public void Advance(float seconds, bool ready)
        {
            if (Paused)
            {
                if (Resuming && (_resumeIn -= seconds) <= 0f)
                {
                    _resumeIn = 0f;
                    Paused = false;
                }
                return;
            }

            _inPhase += seconds;
            if (Phase == StageDuelPhase.Fighting) FightSeconds += seconds;
            if (Phase != StageDuelPhase.Facing || !ready) return;
            _faced += seconds;
            if (_faced >= FacingSeconds) StartFight();
        }

        private void Go(StageDuelPhase phase)
        {
            Phase     = phase;
            Paused    = false;
            _inPhase  = _faced = _resumeIn = 0f;
        }

        // ── The fight ─────────────────────────────────────────────────────────

        private void StartFight()
        {
            bool lesson = !_record.LessonGiven;
            if (lesson) _record.LessonGiven = true;
            Tries = _record.Tries + 1;
            _record.Tries = Tries;      // now, not at the end: closing the game does not undo a try
            FightSeconds = 0f;
            Go(StageDuelPhase.Fighting);

            int fight = ++_fight;
            _begin(Element, lesson, won => Ended(fight, won));
        }

        private void Ended(int fight, bool won)
        {
            if (fight != _fight || Phase != StageDuelPhase.Fighting) return;
            if (won) _record.Tries = 0;
            Go(won ? StageDuelPhase.Won : StageDuelPhase.Lost);
        }

        // ── What is said of it ────────────────────────────────────────────────

        public string LostLine => Tries == 1 ? "The first try. It is waiting." : $"Try {Tries}. It is waiting.";

        public string WonLine => (Tries == 1 ? "At the first try" : $"In {Tries} tries") + ", the last blow after " + Clock(FightSeconds) + ".";

        private static string Clock(float seconds)
        {
            int whole = (int)seconds;
            return $"{whole / 60}:{whole % 60:00}";
        }
    }
}
