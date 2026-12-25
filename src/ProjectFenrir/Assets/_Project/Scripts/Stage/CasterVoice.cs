using Fenrir.Casting;
using Fenrir.Duel;
using Fenrir.Presentation;

namespace Fenrir.Stage
{
    /// <summary>Makes the player's casts heard with the sounds there are, until they have their own.</summary>
    internal sealed class CasterVoice
    {
        private const float HandPan = 0.35f;
        private const float BoltPitch = 1.6f, BoltVolume = 0.30f, SweepPitch = 1.4f, SweepVolume = 0.38f, GreatPitch = 0.8f;
        private const float HurtVolume = 0.6f, CaughtPitch = 0.9f, CaughtVolume = 0.35f, PourPitch = 0.75f, PourVolume = 0.5f;
        private const float DrawPitch = 0.8f, DrawPitchStep = 0.12f, DrawVolume = 0.35f;      // each step sounds a little higher than the last

        private readonly IFeedbackOutput _out;
        private int _drawn;

        public CasterVoice(IFeedbackOutput output) => _out = output;

        public void Handle(DuelEvent e)
        {
            float pan = e.Side == StrikeSide.Left ? -HandPan : e.Side == StrikeSide.Right ? HandPan : 0f;
            switch (e.Type)
            {
                case DuelEventType.CastReleased:
                    switch ((CastShape)e.Detail)
                    {
                        case CastShape.Bolt:   _out.Play(SoundCue.SpellFire, pan, BoltPitch, BoltVolume); break;
                        case CastShape.Sweep:  _out.Play(SoundCue.SpellFire, pan, SweepPitch, SweepVolume); break;
                        case CastShape.Great:  _out.Play(SoundCue.SpellFire, pan, GreatPitch); break;
                        case CastShape.Weapon: _out.Play(SoundCue.Slash, pan); break;
                    }
                    break;
                case DuelEventType.CastLanded:
                    if ((CastShape)e.Detail == CastShape.Great) _out.Play(SoundCue.Heavy);
                    else if (e.Flag) _out.Play(SoundCue.Jab, volume: HurtVolume);
                    else _out.Play(SoundCue.Deflect, pitch: CaughtPitch, volume: CaughtVolume);
                    break;
                case DuelEventType.SpellLanded:
                    _out.Play(SoundCue.Jab, pitch: PourPitch, volume: PourVolume);
                    break;
                case DuelEventType.CastEnded:
                    if ((CastEnd)e.Count == CastEnd.Fizzled) _out.Play(SoundCue.SpellDenied, pan);
                    break;
                case DuelEventType.WeaponConjured:
                    _out.Play(SoundCue.ChargeReady, pan);
                    break;
                case DuelEventType.WeaponDropped:
                    if (e.Flag) _out.Play(SoundCue.ArmourBreak);
                    break;
                case DuelEventType.ChannelStarted:
                    _drawn = 0;
                    break;
                case DuelEventType.ChannelStep:
                    _out.Play(SoundCue.ChargeReady, 0f, DrawPitch + DrawPitchStep * _drawn++, DrawVolume);
                    break;
            }
        }
    }
}
