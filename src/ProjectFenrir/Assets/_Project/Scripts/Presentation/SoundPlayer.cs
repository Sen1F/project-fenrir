using System;
using System.Collections.Generic;
using System.Text;
using Fenrir.Core;
using UnityEngine;

namespace Fenrir.Presentation
{
    /// <summary>
    /// Plays every sound in the game from Resources/Audio: a pool of one-shots, held voices that
    /// can stop early, the enemy's crackle, a crossfading ambience and the duel's layered music.
    /// While a blow is on its way everything but the answers to blows gives way to it (SoundMix).
    /// A missing clip is one warning and silence. Scripts/Audio belongs to the 3D game (day phases, scene references,
    /// positional sources) and is not used.
    /// </summary>
    public sealed class SoundPlayer : MonoBehaviour, IFeedbackOutput
    {
        private const string Folder = "Audio/";

        private const int   OneShotVoices       = 16;
        private const float RepeatGuardSeconds  = 0.03f;   // the same cue twice at once is only louder

        private const float HeldFadeIn          = 0.03f;   // a short wind-up starts part-way into its clip
        private const float HeldFadeOut         = 0.06f;
        private const float CrackleFade         = 0.5f;
        private const float AmbienceFade        = 2.5f;
        private const float SilenceFade         = 0.12f;
        private const float LoopRestFade        = 0.3f;    // loops sink while the fight stands still
        private const float LoopRestLevel       = 0.15f;
        private const float MusicLayerFade      = 1.2f;
        private const float MusicDropFade       = 0.12f;   // it has to be gone when the guard goes
        private const float MusicEndFade        = 0.8f;
        private const double MusicLead          = 0.1;     // seconds of notice, so all layers start on one sample

        /// <summary>A source whose level glides toward a target; it stops once it has faded out.</summary>
        private sealed class Fader
        {
            public AudioSource Source;
            public SoundGroup Group;
            public float Level;
            public float Target;
            public float Seconds;
            public float Pitch = 1f;
            public bool  Paused;
            /// <summary>Ends on a moment of the fight, so it keeps the fight's time; a loop does not.</summary>
            public bool  Timed;
            /// <summary>Goes on in silence: a layer of music must not lose its place.</summary>
            public bool  KeepsRunning;

            public void FadeTo(float target, float seconds)
            {
                Target  = target;
                Seconds = seconds;
            }

            public void Tick(float dt, float gain)
            {
                if (Paused) return;
                Level = Seconds <= 0f ? Target : Mathf.MoveTowards(Level, Target, dt / Seconds);
                Source.volume = Level * gain;
                if (Target <= 0f && Level <= 0f && !KeepsRunning && Source.isPlaying) Source.Stop();
            }

            public void Silence()
            {
                Source.Stop();
                Paused = false;
                Level  = Target = 0f;
            }

            /// <summary>Seconds until a timed sound reaches its moment.</summary>
            public float Left => (Source.clip.samples - Source.timeSamples) / (float)Source.clip.frequency / Mathf.Max(0.01f, Source.pitch);
        }

        /// <summary>Two sources, so a sound that takes over a voice fades in while the last one fades out.</summary>
        private sealed class HeldVoice
        {
            public readonly Fader[] Sides = new Fader[2];
            public int Side;
            public Fader Now => Sides[Side];
        }

        /// <summary>On the listener's object, where Unity hands it the whole mix on its way out.</summary>
        private sealed class Limiter : MonoBehaviour
        {
            private float _gain = 1f;
            private float _rate;

            private void Awake() => _rate = AudioSettings.outputSampleRate;

            // Called on the audio thread, once for each block.
            private void OnAudioFilterRead(float[] data, int channels) => SoundLimit.Process(data, channels, _rate, ref _gain);
        }

        private readonly Dictionary<SoundCue, AudioClip[]> _clips = new();
        private readonly Dictionary<SoundCue, int> _lastTake = new();
        private readonly Dictionary<(SoundCue, int), float> _lastPlayed = new();
        private readonly AudioSource[] _shots      = new AudioSource[OneShotVoices];
        private readonly SoundCue[]    _shotCues   = new SoundCue[OneShotVoices];
        private readonly float[]       _shotLevels = new float[OneShotVoices];
        private readonly VoicePool     _pool       = new VoicePool(OneShotVoices);
        private readonly HeldVoice[]   _held       = new HeldVoice[HeldVoices.Count];
        private readonly Fader[]       _beds       = new Fader[2];
        private readonly Fader[]       _music      = new Fader[SoundMix.MusicLayers];
        private readonly List<AudioSource> _all    = new();
        private Func<int, bool> _shotBusy;
        private GameObject _voices;
        private Fader    _crackle;
        private int      _bed;
        private SoundCue _bedCue = SoundCue.None;
        private bool     _soundOn = true;
        private float    _heldRate = 1f;
        private bool     _still;            // the fight stands still: a hit-stop or a pause
        private float    _loopLevel = 1f;
        private float    _warning;          // 0 to 1: how far the rest has given way to a blow
        private bool     _musicOn, _musicHushed;
        private float    _tension;
        private StageSounds _stage;

        /// <summary>The sounds of the duel on the stage, one call for each thing that happens.</summary>
        public StageSounds Stage => _stage ??= new StageSounds(this);

        // ── Set-up ────────────────────────────────────────────────────────────

        public static SoundPlayer Create(Transform parent)
        {
            var holder = new GameObject("SoundPlayer");
            holder.transform.SetParent(parent, false);
            var player = holder.AddComponent<SoundPlayer>();
            ServiceLocator.Register(player);
            Haptics.Prepare();
            return player;
        }

        private void Awake()
        {
            // The slice builds its own camera when a scene has none, and that one has no listener.
            if (FindAnyObjectByType<AudioListener>() == null) gameObject.AddComponent<AudioListener>();
            Limit();
            // Beside the listener each would claim the limiter for itself, and Unity allows it only one.
            _voices = new GameObject("Voices");
            _voices.transform.SetParent(transform, false);

            for (int i = 0; i < _shots.Length; i++) _shots[i] = NewSource(false);
            for (int i = 0; i < _held.Length; i++)
            {
                _held[i] = new HeldVoice();
                for (int side = 0; side < 2; side++) _held[i].Sides[side] = new Fader { Source = NewSource(false) };
            }
            for (int i = 0; i < _beds.Length; i++)  _beds[i]  = NewLoop(SoundGroup.Place);
            for (int i = 0; i < _music.Length; i++)
            {
                _music[i] = NewLoop(SoundGroup.Music);
                _music[i].KeepsRunning = true;
            }
            _crackle  = NewLoop(SoundGroup.Place);
            _shotBusy = i => _shots[i].isPlaying;

            // Loaded up front: the first parry of a run must not wait for the disk.
            foreach (SoundCue cue in Enum.GetValues(typeof(SoundCue))) TakesOf(cue);
            ApplyMute();
        }

        // Asked again for each fight, since a place may bring a camera and a listener of its own.
        private static void Limit()
        {
            var listener = FindAnyObjectByType<AudioListener>();
            if (listener != null && listener.GetComponent<Limiter>() == null) listener.gameObject.AddComponent<Limiter>();
        }

        private void OnDestroy()
        {
            if (ServiceLocator.TryGet(out SoundPlayer current) && ReferenceEquals(current, this))
                ServiceLocator.Unregister<SoundPlayer>();
        }

        private AudioSource NewSource(bool loop)
        {
            var source = _voices.AddComponent<AudioSource>();
            source.playOnAwake  = false;
            source.loop         = loop;
            source.spatialBlend = 0f;      // flat: sides are panned, nothing has a position
            source.volume       = 0f;
            _all.Add(source);
            return source;
        }

        private Fader NewLoop(SoundGroup group)
        {
            var loop = new Fader { Source = NewSource(true), Group = group };
            loop.Source.priority = PriorityOf(group);
            return loop;
        }

        /// <summary>Unity drops the highest number first when a device runs out of voices.</summary>
        private static int PriorityOf(SoundGroup group) => (int)group * 40;

        /// <summary>Every take of a cue: name, name_2, name_3 and so on until one is missing.</summary>
        private AudioClip[] TakesOf(SoundCue cue)
        {
            if (_clips.TryGetValue(cue, out AudioClip[] takes)) return takes;

            var found = new List<AudioClip>();
            if (cue != SoundCue.None)
            {
                string file = FileName(cue);
                AudioClip clip = Resources.Load<AudioClip>(Folder + file);
                if (clip == null) Debug.LogWarning($"[SoundPlayer] Missing sound '{file}' in Resources/{Folder}");
                while (clip != null)
                {
                    found.Add(clip);
                    clip = Resources.Load<AudioClip>($"{Folder}{file}_{found.Count + 1}");
                }
            }
            return _clips[cue] = found.ToArray();
        }

        private AudioClip ClipOf(SoundCue cue)
        {
            AudioClip[] takes = TakesOf(cue);
            if (takes.Length == 0) return null;
            int last = _lastTake.TryGetValue(cue, out int before) ? before : -1;
            int take = SoundTakes.Next(takes.Length, last, UnityEngine.Random.value);
            _lastTake[cue] = take;
            return takes[take];
        }

        /// <summary>WindupSide → windup_side.</summary>
        private static string FileName(SoundCue cue)
        {
            var name = new StringBuilder();
            foreach (char c in cue.ToString())
            {
                if (char.IsUpper(c) && name.Length > 0) name.Append('_');
                name.Append(char.ToLowerInvariant(c));
            }
            return name.ToString();
        }

        // ── One-shots ─────────────────────────────────────────────────────────

        public void Play(SoundCue cue, float pan = 0f, float pitch = 1f, float volume = 1f, float delay = 0f)
        {
            // Two hands may do the same thing at once; one side of the head may not hear it twice.
            float at = Time.unscaledTime + delay;
            (SoundCue, int) heard = (cue, Math.Sign(pan));
            if (_lastPlayed.TryGetValue(heard, out float last) && Mathf.Abs(at - last) < RepeatGuardSeconds) return;

            AudioClip clip = ClipOf(cue);
            if (clip == null) return;
            _lastPlayed[heard] = at;

            SoundGroup group = SoundMix.GroupOf(cue);
            int index = _pool.Take(group, at, _shotBusy);
            AudioSource source = _shots[index];
            source.Stop();
            bool repeats = Repeats(cue);
            _shotCues[index]   = cue;
            _shotLevels[index] = repeats ? volume * UnityEngine.Random.Range(1f - SoundMix.LevelJitter, 1f) : volume;
            source.clip        = clip;
            source.priority    = PriorityOf(group);
            source.panStereo   = pan;
            source.pitch       = repeats ? pitch * UnityEngine.Random.Range(1f - SoundMix.PitchJitter, 1f + SoundMix.PitchJitter) : pitch;
            source.volume      = _shotLevels[index] * GainOf(group);
            if (delay > 0f) source.PlayDelayed(delay);
            else            source.Play();
        }

        public void Cancel(SoundCue cue)
        {
            for (int i = 0; i < _shots.Length; i++)
                if (_shotCues[i] == cue) _shots[i].Stop();
        }

        /// <summary>What is heard over and over. A sound with a note to be recognised by is left alone.</summary>
        private bool Repeats(SoundCue cue)
            => TakesOf(cue).Length > 1 || cue == SoundCue.Jab || cue == SoundCue.Slash || cue == SoundCue.Deflect || cue == SoundCue.Block
            || cue == SoundCue.Dodge || cue == SoundCue.StrikeMiss;

        // ── Held voices ───────────────────────────────────────────────────────

        public void Hold(int voice, SoundCue cue, float pan, float pitch, float seconds)
        {
            if (voice < 0 || voice >= _held.Length) return;
            Release(voice);
            AudioClip clip = ClipOf(cue);
            if (clip == null) return;

            HeldVoice both = _held[voice];
            both.Side = 1 - both.Side;
            Fader held = both.Now;
            held.Silence();

            float startAt = 0f, fitted = pitch;
            if (seconds > 0f) SoundTiming.Fit(clip.length, seconds, pitch, out startAt, out fitted);

            AudioSource source = held.Source;
            held.Group       = SoundMix.GroupOf(cue);
            held.Timed       = seconds > 0f;
            held.Pitch       = fitted;
            source.clip      = clip;
            source.loop      = !held.Timed;
            source.priority  = PriorityOf(held.Group);
            source.panStereo = pan;
            source.pitch     = held.Timed ? fitted * _heldRate : fitted;
            source.volume    = 0f;
            // The same loop in both hands would sound as one hollow one; the right hand's runs half a turn on.
            int start = !held.Timed && pan > 0f ? clip.samples / 2 : Mathf.RoundToInt(startAt * clip.frequency);
            source.timeSamples = Mathf.Clamp(start, 0, clip.samples - 1);
            source.Play();
            held.FadeTo(1f, HeldFadeIn);
        }

        public void SetHeld(int voice, float level, float pitch)
        {
            if (voice < 0 || voice >= _held.Length) return;
            Fader held = _held[voice].Now;
            if (held.Target <= 0f) return;       // released already
            held.FadeTo(Mathf.Max(level, 0.001f), HeldFadeOut);
            held.Pitch = pitch;
            held.Source.pitch = held.Timed ? pitch * _heldRate : pitch;
        }

        public void Release(int voice)
        {
            if (voice >= 0 && voice < _held.Length) Release(_held[voice].Now);
        }

        public void ReleaseAll()
        {
            for (int i = 0; i < _held.Length; i++) Release(i);
        }

        private static void Release(Fader held)
        {
            Resume(held);
            held.FadeTo(0f, HeldFadeOut);
        }

        public void SetHeldRate(float rate)
        {
            _still    = rate <= 0f;
            _heldRate = rate > 0f ? rate : 1f;     // the speed a frozen voice wakes at
            foreach (HeldVoice both in _held)
            {
                Fader held = both.Now;
                if (!held.Timed) continue;
                if (rate > 0f)
                {
                    Resume(held);
                    held.Source.pitch = held.Pitch * rate;
                }
                // A voice already fading out belongs to a wind-up that is over; let it finish.
                else if (!held.Paused && held.Target > 0f && held.Source.isPlaying)
                {
                    held.Source.Pause();
                    held.Paused = true;
                }
            }
        }

        private static void Resume(Fader held)
        {
            if (!held.Paused) return;
            held.Paused = false;
            held.Source.UnPause();
        }

        // ── Loops ─────────────────────────────────────────────────────────────

        public void SetCrackle(float level)
        {
            if (level > 0f) StartLoop(_crackle.Source, SoundCue.GuardCrackle);
            _crackle.FadeTo(level, CrackleFade);
        }

        public void SetAmbience(SoundCue cue)
        {
            if (cue != _bedCue)
            {
                _beds[_bed].FadeTo(0f, AmbienceFade);
                _bed = 1 - _bed;
                _bedCue = cue;
                _beds[_bed].Silence();
            }
            RaiseAmbience();
        }

        private void RaiseAmbience()
        {
            if (_bedCue == SoundCue.None) return;
            StartLoop(_beds[_bed].Source, _bedCue);
            _beds[_bed].FadeTo(1f, AmbienceFade);
        }

        private void StartLoop(AudioSource source, SoundCue cue)
        {
            if (source.isPlaying) return;
            AudioClip clip = ClipOf(cue);
            if (clip == null) return;
            source.clip = clip;
            source.Play();
        }

        // ── Music ─────────────────────────────────────────────────────────────

        // All layers start on the same sample and run in silence until they are wanted. Their loops
        // are different numbers of whole bars, so they stay on the beat and rarely repeat together.
        public void SetMusic(bool on)
        {
            if (on == _musicOn) return;
            _musicOn = on;
            _musicHushed = false;
            if (on)
            {
                _tension = 0f;
                double start = AudioSettings.dspTime + MusicLead;
                for (int i = 0; i < _music.Length; i++)
                {
                    _music[i].Silence();
                    AudioClip clip = ClipOf(SoundMix.LayerCue(i));
                    if (clip == null) continue;
                    _music[i].KeepsRunning = true;
                    _music[i].Source.clip  = clip;
                    _music[i].Source.PlayScheduled(start);
                }
            }
            LevelMusic(on ? MusicLayerFade : MusicEndFade);
            if (!on) foreach (Fader layer in _music) layer.KeepsRunning = false;
        }

        public void SetTension(float tension)
        {
            tension = Mathf.Clamp01(tension);
            if (Mathf.Approximately(tension, _tension)) return;
            _tension = tension;
            if (!_musicHushed) LevelMusic(MusicLayerFade);
        }

        public void HushMusic(bool hushed)
        {
            if (hushed == _musicHushed) return;
            _musicHushed = hushed;
            LevelMusic(hushed ? MusicDropFade : MusicLayerFade);
        }

        private void LevelMusic(float seconds)
        {
            for (int i = 0; i < _music.Length; i++)
                _music[i].FadeTo(_musicOn && !_musicHushed ? SoundMix.LayerLevel(i, _tension) : 0f, seconds);
        }

        // ── The fight ─────────────────────────────────────────────────────────

        public void BeginFight()
        {
            Haptics.Prepare();
            Limit();
            RaiseAmbience();
        }

        public void Silence()
        {
            foreach (AudioSource shot in _shots) shot.Stop();
            ReleaseAll();
            _crackle.FadeTo(0f, SilenceFade);
            foreach (Fader bed in _beds) bed.FadeTo(0f, SilenceFade);
            SetMusic(false);
            foreach (Fader layer in _music) layer.FadeTo(0f, SilenceFade);
        }

        public void Feel(HapticCue cue) => Haptics.Play(cue);

        // ── Frame ─────────────────────────────────────────────────────────────

        private void Update()
        {
            if (FeedbackSettings.SoundOn != _soundOn) ApplyMute();

            float dt = Time.unscaledDeltaTime;
            bool warned = BlowNear();
            _warning   = Mathf.MoveTowards(_warning, warned ? 1f : 0f, dt / (warned ? SoundMix.GiveWaySeconds : SoundMix.ReturnSeconds));
            _loopLevel = Mathf.MoveTowards(_loopLevel, _still ? LoopRestLevel : 1f, dt / LoopRestFade);

            foreach (HeldVoice both in _held)
                foreach (Fader held in both.Sides) held.Tick(dt, GainOf(held.Group) * (held.Timed ? 1f : _loopLevel));
            foreach (Fader bed in _beds) bed.Tick(dt, GainOf(bed.Group));
            foreach (Fader layer in _music) layer.Tick(dt, GainOf(layer.Group));
            _crackle.Tick(dt, GainOf(_crackle.Group));
            for (int i = 0; i < _shots.Length; i++)
                if (_shots[i].isPlaying) _shots[i].volume = _shotLevels[i] * GainOf(SoundMix.GroupOf(_shotCues[i]));
        }

        private bool BlowNear()
        {
            foreach (HeldVoice both in _held)
            {
                Fader held = both.Now;
                if (held.Timed && held.Group == SoundGroup.Warning && held.Target > 0f && held.Source.isPlaying
                    && held.Left <= SoundMix.WarningSeconds) return true;
            }
            return false;
        }

        /// <summary>The player's own volume for the group, less what it gives up to a blow on its way.</summary>
        private float GainOf(SoundGroup group)
            => (group == SoundGroup.Music ? FeedbackSettings.MusicVolume : FeedbackSettings.EffectsVolume)
             * Mathf.Lerp(1f, SoundMix.UnderWarning(group), _warning);

        // Muted rather than stopped, so switching sound back on finds the ambience still running.
        private void ApplyMute()
        {
            _soundOn = FeedbackSettings.SoundOn;
            foreach (AudioSource source in _all) source.mute = !_soundOn;
        }
    }
}
