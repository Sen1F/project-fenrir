using Fenrir.Presentation;

namespace Fenrir.Stage
{
    /// <summary>
    /// Passes a duel on to the stage and lets it be heard as well. Only for the written exchange: the
    /// real duel has its own sounds, chosen by its rules.
    /// </summary>
    public sealed class HeardStage : IDuelStage
    {
        private readonly IDuelStage _seen;

        public HeardStage(IDuelStage seen) => _seen = seen;

        public float Advance(float seconds) => _seen.Advance(seconds);

        public void BlowStarted(Blow blow, float untilContact, bool canBeGuarded)
        {
            Feedback.Play(!canBeGuarded ? SoundCue.WindupUnblockable : blow == Blow.Overhead ? SoundCue.WindupOverhead : SoundCue.WindupSide);
            _seen.BlowStarted(blow, untilContact, canBeGuarded);
        }

        public void BlowEnded(BlowEnd end)
        {
            if (end == BlowEnd.Hit) Feedback.Play(SoundCue.HitTaken, HapticCue.TripleTap);
            else if (end == BlowEnd.Guarded) Feedback.Play(SoundCue.Block);
            _seen.BlowEnded(end);
        }

        public void KnockedAside(Blow blow)
        {
            Feedback.Play(SoundCue.Parry);
            _seen.KnockedAside(blow);
        }

        public void Approaches() => _seen.Approaches();
        public void Taunts()     => _seen.Taunts();

        public void GuardWorn(Fighter whose, float left)
        {
            if (whose == Fighter.Enemy) Feedback.Play(SoundCue.Deflect);
            _seen.GuardWorn(whose, left);
        }

        public void GuardBroken(Fighter whose)
        {
            Feedback.Play(SoundCue.ArmourBreak);
            _seen.GuardBroken(whose);
        }

        public void Opened(float seconds)
        {
            Feedback.Play(SoundCue.Opening);
            _seen.Opened(seconds);
        }

        public void OpeningClosed() => _seen.OpeningClosed();

        public void PlayerSteps(Step step, float seconds)
        {
            Feedback.Play(SoundCue.Dodge);
            _seen.PlayerSteps(step, seconds);
        }

        public void PlayerGuards(bool up) => _seen.PlayerGuards(up);

        public void SlashLanded(Slash slash, bool heavy)
        {
            Feedback.Play(heavy ? SoundCue.Heavy : SoundCue.Slash);
            _seen.SlashLanded(slash, heavy);
        }

        public void SlashMissed(Slash slash)
        {
            Feedback.Play(SoundCue.StrikeMiss);
            _seen.SlashMissed(slash);
        }

        public void Finisher(Slash slash)
        {
            Feedback.Play(SoundCue.Cleave);
            _seen.Finisher(slash);
        }

        public void EnemyDies()
        {
            Feedback.Play(SoundCue.EnemyDeath);
            _seen.EnemyDies();
        }

        public void PlayerDies()
        {
            Feedback.Play(SoundCue.PlayerDeath);
            _seen.PlayerDies();
        }
    }
}
