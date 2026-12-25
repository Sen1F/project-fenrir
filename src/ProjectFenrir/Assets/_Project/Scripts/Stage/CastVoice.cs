using Fenrir.Presentation;

namespace Fenrir.Stage
{
    /// <summary>What a duel sounds like when fire is thrown in it and no blade is swung: the cuts speak with the fire's voice.</summary>
    internal sealed class CastVoice : IFeedbackOutput
    {
        private const float LightPitch = 1.35f, LightVolume = 0.55f;
        private const float GreatPitch = 0.85f, GreatVolume = 0.9f;

        private readonly IFeedbackOutput _out;
        public CastVoice(IFeedbackOutput to) => _out = to;

        public void Play(SoundCue cue, float pan = 0f, float pitch = 1f, float volume = 1f, float delay = 0f)
        {
            switch (cue)
            {
                case SoundCue.Jab:
                case SoundCue.Slash:
                case SoundCue.Read:
                case SoundCue.Rend:
                case SoundCue.Counter:
                    _out.Play(SoundCue.SpellFire, pan, pitch * LightPitch, volume * LightVolume, delay);
                    break;
                case SoundCue.Heavy:
                case SoundCue.Cleave:
                    _out.Play(SoundCue.SpellFire, pan, pitch * GreatPitch, volume * GreatVolume, delay);
                    break;
                default:
                    _out.Play(cue, pan, pitch, volume, delay);
                    break;
            }
        }
    }
}
