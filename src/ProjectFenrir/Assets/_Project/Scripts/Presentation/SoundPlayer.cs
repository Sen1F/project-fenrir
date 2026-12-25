using System;
using System.Collections.Generic;
using System.Text;
using Fenrir.Core;
using UnityEngine;

namespace Fenrir.Presentation
{
    /// <summary>
    /// Plays every sound in the game from Resources/Audio: a pool of one-shots, held voices that
    /// can stop early, the enemy's crackle and a crossfading ambience. A missing clip is one
    /// warning and silence. Scripts/Audio belongs to the 3D game (day phases, scene references,
    /// positional sources) and is not used.
    /// </summary>
    public sealed class SoundPlayer : MonoBehaviour, IFeedbackOutput
    {
        private const string Folder = "Audio/";

        private const int   OneShotVoices       = 16;
        private const int   HeldVoices          = 6;       // the charge and a pack's wind-ups
        private const float RepeatGuardSeconds  = 0.03f;   // the same cue twice at once is only louder
        private const float PitchJitter         = 0.04f;   // so repeated blows do not sound stamped out

        private const float HeldFadeIn          = 0.03f;   // a short wind-up starts part-way into its clip
        private const float HeldFadeOut         = 0.06f;
        private const float CrackleFade         = 0.5f;
        private const float AmbienceFade        = 2.5f;
        private const float SilenceFade         = 0.12f;

        /// <summary>A source whose volume glides toward a target; it stops once it has faded out.</summary>
        private sealed class Fader
        {
            public AudioSource Source;
            public float Target;
            public float Seconds;
            public float Pitch = 1f;
            public bool  Paused;

            public void FadeTo(float target, float seconds)
            {
                Target  = target;
                Seconds = seconds;
            }

            public void Tick(float dt)
            {
                if (Paused) return;
                Source.volume = Seconds <= 0f ? Target : Mathf.MoveTowards(Source.volume, Target, dt / Seconds);
                if (Target <= 0f && Source.volume <= 0f && Source.isPlaying) Source.Stop();
            }
        }

        private readonly Dictionary<SoundCue, AudioClip> _clips = new();
        private readonly Dictionary<SoundCue, float> _lastPlayed = new();
        private readonly AudioSource[] _shots     = new AudioSource[OneShotVoices];
        private readonly SoundCue[]    _shotCues  = new SoundCue[OneShotVoices];
        private readonly float[]       _shotStart = new float[OneShotVoices];
        private readonly Fader[]       _held      = new Fader[HeldVoices];
        private readonly Fader[]       _beds      = new Fader[2];
        private readonly List<AudioSource> _all   = new();
        private Fader    _crackle;
        private int      _bed;
        private SoundCue _bedCue = SoundCue.None;
        private bool     _soundOn = true;
        private float    _heldRate = 1f;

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

            for (int i = 0; i < _shots.Length; i++) _shots[i] = NewSource(false);
            for (int i = 0; i < _held.Length; i++)  _held[i]  = new Fader { Source = NewSource(false) };
            for (int i = 0; i < _beds.Length; i++)  _beds[i]  = new Fader { Source = NewSource(true) };
            _crackle = new Fader { Source = NewSource(true) };

            // Loaded up front: the first parry of a run must not wait for the disk.
            foreach (SoundCue cue in Enum.GetValues(typeof(SoundCue))) ClipOf(cue);
            ApplyMute();
        }

        private void OnDestroy()
        {
            if (ServiceLocator.TryGet(out SoundPlayer current) && ReferenceEquals(current, this))
                ServiceLocator.Unregister<SoundPlayer>();
        }

        private AudioSource NewSource(bool loop)
        {
            var source = gameObject.AddComponent<AudioSource>();
            source.playOnAwake  = false;
            source.loop         = loop;
            source.spatialBlend = 0f;      // flat: sides are panned, nothing has a position
            source.volume       = 0f;
            _all.Add(source);
            return source;
        }

        private AudioClip ClipOf(SoundCue cue)
        {
            if (cue == SoundCue.None) return null;
            if (_clips.TryGetValue(cue, out AudioClip clip)) return clip;

            string file = FileName(cue);
            clip = Resources.Load<AudioClip>(Folder + file);
            if (clip == null) Debug.LogWarning($"[SoundPlayer] Missing sound '{file}' in Resources/{Folder}");
            _clips[cue] = clip;
            return clip;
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
            AudioClip clip = ClipOf(cue);
            if (clip == null) return;

            float now = Time.unscaledTime;
            if (_lastPlayed.TryGetValue(cue, out float last) && now - last < RepeatGuardSeconds) return;
            _lastPlayed[cue] = now;

            int index = FreeShot();
            AudioSource source = _shots[index];
            source.Stop();
            _shotCues[index]  = cue;
            _shotStart[index] = now;
            source.clip      = clip;
            source.panStereo = pan;
            source.pitch     = Repeats(cue) ? pitch * UnityEngine.Random.Range(1f - PitchJitter, 1f + PitchJitter) : pitch;
            source.volume    = volume;
            if (delay > 0f) source.PlayDelayed(delay);
            else            source.Play();
        }

        public void Cancel(SoundCue cue)
        {
            for (int i = 0; i < _shots.Length; i++)
                if (_shotCues[i] == cue) _shots[i].Stop();
        }

        /// <summary>An idle source, or the one that has been playing longest.</summary>
        private int FreeShot()
        {
            int oldest = 0;
            for (int i = 0; i < _shots.Length; i++)
            {
                if (!_shots[i].isPlaying) return i;
                if (_shotStart[i] < _shotStart[oldest]) oldest = i;
            }
            return oldest;
        }

        private static bool Repeats(SoundCue cue)
            => cue == SoundCue.Jab || cue == SoundCue.Slash || cue == SoundCue.Deflect || cue == SoundCue.Block
            || cue == SoundCue.Dodge || cue == SoundCue.StrikeMiss;

        // ── Held voices ───────────────────────────────────────────────────────

        public void Hold(int voice, SoundCue cue, float pan, float pitch, float seconds)
        {
            if (voice < 0 || voice >= _held.Length) return;
            Fader held = _held[voice];
            held.Paused = false;
            held.Source.Stop();

            AudioClip clip = ClipOf(cue);
            if (clip == null) return;

            float startAt = 0f, fitted = pitch;
            if (seconds > 0f) SoundTiming.Fit(clip.length, seconds, pitch, out startAt, out fitted);

            AudioSource source = held.Source;
            source.clip      = clip;
            source.loop      = seconds <= 0f;
            source.panStereo = pan;
            source.pitch     = fitted * _heldRate;
            held.Pitch       = fitted;
            source.volume    = 0f;
            source.timeSamples = Mathf.Clamp(Mathf.RoundToInt(startAt * clip.frequency), 0, clip.samples - 1);
            source.Play();
            held.FadeTo(1f, HeldFadeIn);
        }

        public void Release(int voice)
        {
            if (voice >= 0 && voice < _held.Length) Release(_held[voice]);
        }

        public void ReleaseAll()
        {
            foreach (Fader held in _held) Release(held);
        }

        private static void Release(Fader held)
        {
            Resume(held);
            held.FadeTo(0f, HeldFadeOut);
        }

        public void SetHeldRate(float rate)
        {
            _heldRate = rate > 0f ? rate : 1f;     // the speed a frozen voice wakes at
            foreach (Fader held in _held)
            {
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
                _beds[_bed].Source.Stop();
                _beds[_bed].Source.volume = 0f;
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

        // ── The fight ─────────────────────────────────────────────────────────

        public void BeginFight()
        {
            Haptics.Prepare();
            RaiseAmbience();
        }

        public void Silence()
        {
            foreach (AudioSource shot in _shots) shot.Stop();
            ReleaseAll();
            _crackle.FadeTo(0f, SilenceFade);
            foreach (Fader bed in _beds) bed.FadeTo(0f, SilenceFade);
        }

        public void Feel(HapticCue cue) => Haptics.Play(cue);

        // ── Frame ─────────────────────────────────────────────────────────────

        private void Update()
        {
            if (FeedbackSettings.SoundOn != _soundOn) ApplyMute();

            float dt = Time.unscaledDeltaTime;
            foreach (Fader held in _held) held.Tick(dt);
            foreach (Fader bed in _beds) bed.Tick(dt);
            _crackle.Tick(dt);
        }

        // Muted rather than stopped, so switching sound back on finds the ambience still running.
        private void ApplyMute()
        {
            _soundOn = FeedbackSettings.SoundOn;
            foreach (AudioSource source in _all) source.mute = !_soundOn;
        }
    }
}
