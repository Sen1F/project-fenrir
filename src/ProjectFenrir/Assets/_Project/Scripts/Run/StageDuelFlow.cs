using System;
using Fenrir.Config;

namespace Fenrir.Run
{
    public enum StageDuelPhase
    {
        Away,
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
    /// Everything around the duel in the ravine: the walk, the fight, and what
    /// follows a win or a defeat. Decides only what may happen and when; the screen shows it and
    /// supplies the fight.
    /// </summary>
    public sealed class StageDuelFlow
    {
        // Each moment is deaf at first: keys meant for the last one are still being pressed.
        public const float LostSeconds       = 1.0f;    // the fall is seen before anything is asked
        public const float WonSeconds        = 5.8f;    // it falls to the end, half in slow motion, before a word appears
        public const float FacingSeconds     = 0.5f;
        // A blow frozen a moment before it lands must not land the instant the pause closes.
        public const float ResumeSeconds     = 0.6f;

        /// <summary>The element that answers. Fixed here until the awakening gives the player theirs; there is never a choice.</summary>
        public const Element Locked = Element.Fire;

        private readonly IStageDuelRecord _record;
        private readonly Action<Element, bool, Action<bool>> _begin;
        private readonly Action _abandon;
        private float _inPhase, _faced, _resumeIn;
        private int _fight;     // tells a late or second call from an old fight apart from this one's

        public StageDuelPhase Phase { get; private set; } = StageDuelPhase.Away;
        public Element Element      => Locked;
        /// <summary>The number of the fight under way or just ended, counted since the last win.</summary>
        public int     Tries        { get; private set; }
        /// <summary>How long that fight has lasted, pauses left out.</summary>
        public float   FightSeconds { get; private set; }
        public bool    Paused       { get; private set; }
        /// <summary>The walk is behind the player: from here every fight starts where the enemy stands.</summary>
        public bool    AtEnemy      { get; private set; }

        /// <summary>The fight is for practice: it is not counted, and only ends by being left.</summary>
        public bool    Practising   { get; private set; }

        public bool Resuming => _resumeIn > 0f;

        /// <summary>The question on screen may be answered.</summary>
        public bool AnswersOpen => Phase switch
        {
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
            Go(StageDuelPhase.Walking);
        }

        /// <summary>Straight to where the enemy stands, to practise against it.</summary>
        public void EnterPractice()
        {
            Leave();
            Practising = AtEnemy = true;
            Go(StageDuelPhase.Facing);
        }

        /// <summary>From practice, at any moment, to the fight itself.</summary>
        public void FightForReal()
        {
            if (!Practising || Phase == StageDuelPhase.Away) return;
            Leave();
            Go(StageDuelPhase.Facing);
        }

        public void Arrive()
        {
            if (Phase != StageDuelPhase.Walking) return;
            AtEnemy = true;
            Go(StageDuelPhase.Facing);
        }

        public bool Again()
        {
            if (Phase != StageDuelPhase.Lost && Phase != StageDuelPhase.Won || !AnswersOpen) return false;
            Go(StageDuelPhase.Facing);
            return true;
        }

        public void Leave()
        {
            bool fighting = Phase == StageDuelPhase.Fighting;
            _fight++;
            Practising = false;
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

        /// <param name="ready">The enemy stands there afresh, ready to be fought.</param>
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
            bool lesson = !Practising && !_record.LessonGiven;
            if (lesson) _record.LessonGiven = true;
            if (!Practising)
            {
                Tries = _record.Tries + 1;
                _record.Tries = Tries;      // now, not at the end: closing the game does not undo a try
            }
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

        /// <param name="lesson">What the defeat teaches; may be empty.</param>
        public string LostLine(string lesson)
            => !string.IsNullOrEmpty(lesson) ? lesson : Tries == 1 ? "The first try. It is waiting." : $"Try {Tries}. It is waiting.";

        /// <param name="tally">How it was fought; may be empty.</param>
        public string WonLine(string tally)
        {
            string how = (Tries == 1 ? "At the first try" : $"In {Tries} tries") + ", the last blow after " + Clock(FightSeconds) + ".";
            return string.IsNullOrEmpty(tally) ? how : how + "  " + tally;
        }

        private static string Clock(float seconds)
        {
            int whole = (int)seconds;
            return $"{whole / 60}:{whole % 60:00}";
        }
    }
}
