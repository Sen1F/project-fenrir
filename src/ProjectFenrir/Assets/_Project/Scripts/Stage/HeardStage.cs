using Fenrir.Core;
using Fenrir.Presentation;

namespace Fenrir.Stage
{
    /// <summary>
    /// Passes a duel on to the stage and lets it be heard as well. Only for the written exchange: the
    /// real duel has its own sounds, chosen by its rules. The sounds themselves remember what is under
    /// way, so this may be made anew at any time.
    /// </summary>
    public sealed class HeardStage : IDuelStage
    {
        private const float LightWeight = 0.45f;

        private readonly IDuelStage _seen;
        private readonly StageSounds _heard;     // null when nothing can be played

        public HeardStage(IDuelStage seen)
        {
            _seen  = seen;
            _heard = ServiceLocator.TryGet(out SoundPlayer player) && player != null ? player.Stage : null;
        }

        public float Advance(float seconds) => _seen.Advance(seconds);

        public void BlowStarted(Blow blow, float untilContact, bool canBeGuarded)
        {
            _heard?.BlowStarted(canBeGuarded ? blow : Blow.Heavy, untilContact);
            _seen.BlowStarted(blow, untilContact, canBeGuarded);
        }

        public void BlowEnded(BlowEnd end)
        {
            if (end == BlowEnd.Hit)
            {
                _heard?.BlowHit();
                Haptics.Play(HapticCue.Heavy);
            }
            else if (end == BlowEnd.Guarded) _heard?.BlowGuarded(perfect: false);
            else                             _heard?.BlowMissed();
            _seen.BlowEnded(end);
        }

        public void KnockedAside(Blow blow)
        {
            _heard?.Deflect(HandSide.Both);
            _seen.KnockedAside(blow);
        }

        public void Approaches()
        {
            _heard?.Approaches();
            _seen.Approaches();
        }

        public void Taunts()
        {
            _heard?.Taunts();
            _seen.Taunts();
        }

        public void GuardWorn(Fighter whose, float left)
        {
            _heard?.GuardWorn(whose, left);
            _seen.GuardWorn(whose, left);
        }

        public void GuardBroken(Fighter whose)
        {
            _heard?.GuardBroken(whose);
            _seen.GuardBroken(whose);
        }

        public void Opened(float seconds)
        {
            _heard?.Opened();
            _seen.Opened(seconds);
        }

        public void OpeningClosed()
        {
            _heard?.OpeningClosed();
            _seen.OpeningClosed();
        }

        public void PlayerSteps(Step step, float seconds)
        {
            _heard?.Steps(step);
            _seen.PlayerSteps(step, seconds);
        }

        public void PlayerRises() => _seen.PlayerRises();

        public void PlayerGuards(bool up)
        {
            _heard?.Ward(up);
            _seen.PlayerGuards(up);
        }

        public void SlashLanded(Slash slash, bool heavy)
        {
            if (heavy) _heard?.Great(HandSide.Both);
            else       _heard?.Shape(HandOf(slash), slash);
            _heard?.Landed(heavy ? 1f : LightWeight, onGuard: false);
            _seen.SlashLanded(slash, heavy);
        }

        public void SlashMissed(Slash slash)
        {
            _heard?.Shape(HandOf(slash), slash);
            _heard?.Landed(LightWeight, onGuard: true);
            _seen.SlashMissed(slash);
        }

        public void Finisher(Slash slash)
        {
            _heard?.Finisher();
            _seen.Finisher(slash);
        }

        public void EnemyDies()
        {
            _heard?.EnemyDies();
            _seen.EnemyDies();
        }

        public void PlayerDies()
        {
            _heard?.PlayerDies();
            _seen.PlayerDies();
        }

        /// <summary>A backfist to the left is the right hand's, and the other way round.</summary>
        private static HandSide HandOf(Slash slash) => slash == Slash.Left ? HandSide.Right : HandSide.Left;
    }
}
