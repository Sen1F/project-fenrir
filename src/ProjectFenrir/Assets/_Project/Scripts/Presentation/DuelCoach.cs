using System.Collections.Generic;
using Fenrir.Duel;
using UnityEngine;
using UnityEngine.UI;

namespace Fenrir.Presentation
{
    /// <summary>
    /// The one line of help a duel may show, low over the enemy's feet where it covers neither the
    /// wind-up nor the strike cues: the first fight's lesson, or a spell just gained. The lesson
    /// decides what is taught; this class only words it, and offers the way out of it.
    /// </summary>
    internal sealed class DuelCoach
    {
        // ── Layout ────────────────────────────────────────────────────────────
        private static readonly Vector2 SkipSize = new Vector2(200f, 128f);
        private const float SkipFromRight = 182f;    // clear of the pause button
        private const float SkipFromTop   = 4f;
        private const float LineLeft = 0.18f, LineRight = 0.82f, LineBottom = 0.285f, LineTop = 0.345f;
        private const float BandLeft = 0.10f, BandRight = 0.90f, BandBottom = 0.235f, BandTop = 0.395f;

        // ── Look ──────────────────────────────────────────────────────────────
        private const float BandAlpha   = 0.75f;
        private const float FadeRate    = 4f;     // alpha per second
        private const float NewsSeconds = 5f;
        private const float NoteSeconds = 2.5f;

        // ── Copy ──────────────────────────────────────────────────────────────
        private const string SkipCaption   = "Skip";
        private const string RestartedLine = "That one did not count. Again.";
        private const string SpellFormat   = "{0} is yours now. Fill your energy, then tap it.";
        private const string SpellKeyFormat = "{0} is yours now. Fill your energy, then press its number.";

        private readonly Image  _band;
        private readonly Text   _line;
        private readonly Button _skip;
        private readonly Queue<string> _news = new();

        private DuelEngine _engine;
        private DuelLesson _lesson;
        private int    _storedSteps;
        private bool   _newsGathered;
        private string _note = "";
        private float  _noteLeft;
        private string _shown = "";
        private float  _alpha;

        /// <summary>Whether the lines name gestures (thumbs) or keys and the mouse. Set by the screen as the player's device changes.</summary>
        public bool Touch { get; set; } = Application.isMobilePlatform;

        /// <summary>The first fight's lesson is still being taught.</summary>
        public bool Teaching => _lesson != null && _lesson.Active;

        public DuelCoach(Transform parent)
        {
            _band = Ui.Solid(parent, "CoachBand", Ui.Clear);
            _band.sprite = Art.Get("glow_soft");
            Ui.Anchor(_band.rectTransform, BandLeft, BandBottom, BandRight, BandTop);

            _line = Ui.Label(parent, "CoachLine", "", Ui.BodySize, Ui.Clear);
            Ui.Anchor(_line.rectTransform, LineLeft, LineBottom, LineRight, LineTop);

            _skip = Ui.TextButton(parent, "SkipLesson", SkipCaption, OnSkip);
            Ui.Pin((RectTransform)_skip.transform, Vector2.one, SkipSize, new Vector2(-SkipFromRight, -SkipFromTop));
            _skip.gameObject.SetActive(false);
        }

        /// <param name="lesson">Null once the player has finished or skipped it.</param>
        /// <param name="restarted">The last attempt at this fight was lost during the lesson and forgiven.</param>
        public void Begin(DuelEngine engine, DuelLesson lesson, bool restarted)
        {
            _engine = engine;
            _lesson = lesson;
            _storedSteps  = lesson?.DoneSteps ?? 0;
            _newsGathered = false;
            _news.Clear();
            _shown = "";
            _alpha = 0f;
            _note     = restarted ? RestartedLine : "";
            _noteLeft = restarted ? NoteSeconds : 0f;
            _line.color = _band.color = Ui.Clear;
            _skip.gameObject.SetActive(lesson != null);
        }

        /// <summary>How fast the fight should run this frame. Call once per frame, before ticking.</summary>
        public float TimeScale() => _lesson?.TimeScale(_engine) ?? 1f;

        public void On(DuelEvent e)
        {
            if (_lesson == null) return;
            _lesson.On(e);
            StoreProgress();
        }

        private void OnSkip()
        {
            _lesson?.Skip();
            StoreProgress();
        }

        private void StoreProgress()
        {
            if (_lesson.DoneSteps == _storedSteps) return;
            _storedSteps = _lesson.DoneSteps;
            OnboardingProgress.Store(_lesson);
            if (!_lesson.Active) _skip.gameObject.SetActive(false);
        }

        // ── Drawing ───────────────────────────────────────────────────────────

        public void Draw(float frame)
        {
            string wanted = "";
            bool urgent = false;

            if (_engine.Outcome != DuelOutcome.Ongoing) { }
            else if (_noteLeft > 0f)
            {
                _noteLeft -= frame;
                wanted = _note;
            }
            else if (_lesson != null && _lesson.Active)
            {
                wanted = LineFor(_lesson.Cue, _lesson.HeldSide);
                urgent = _lesson.Cue is LessonCue.DodgeNow or LessonCue.GuardNow or LessonCue.ParryNow;
            }
            else
            {
                wanted = NextNews();
            }

            // A held strike is waiting on the line, so it appears at once; anything else cross-fades.
            if (wanted != _shown && (urgent || _alpha <= 0f))
            {
                _shown = wanted;
                _line.text = wanted;
                _alpha = urgent ? 1f : 0f;
            }
            bool showing = wanted.Length > 0 && wanted == _shown;
            _alpha = Mathf.MoveTowards(_alpha, showing ? 1f : 0f, FadeRate * frame);
            _line.color = Ui.WithAlpha(Ui.Bone, _alpha);
            _band.color = Ui.WithAlpha(Ui.Ink, BandAlpha * _alpha);
        }

        /// <summary>Spells wait until nothing else is being taught, then are named once each.</summary>
        private string NextNews()
        {
            if (!_newsGathered)
            {
                _newsGathered = true;
                foreach (SpellDefinition spell in DuelLesson.NewSpells(_engine, OnboardingProgress.SpellsToldLevel))
                    _news.Enqueue(string.Format(Touch ? SpellFormat : SpellKeyFormat, spell.Name));
                if (_news.Count > 0) OnboardingProgress.SpellsToldLevel = _engine.PlayerLevel;
            }
            if (_news.Count == 0) return "";

            _note     = _news.Dequeue();
            _noteLeft = NewsSeconds;
            return _note;
        }

        private string LineFor(LessonCue cue, StrikeSide side)
        {
            switch (cue)
            {
                case LessonCue.Flick:  return Touch ? "Flick at it while it attacks. Each flick that lands then cracks its guard and lights a mark."
                                                    : "Flick the mouse, or press an arrow, while it attacks. Each flick that lands then cracks its guard and lights a mark.";
                case LessonCue.Pour:   return Touch ? "Its guard is broken. Hold to pour your fire into it, and let go as it rises."
                                                    : "Its guard is broken. Hold the mouse button, or J or L, to pour your fire into it, and let go as it rises.";
                case LessonCue.Draw:   return Touch ? "Pouring costs energy. Stand still and draw it back while its guard is down."
                                                    : "Pouring costs energy. Hold R, standing still, to draw it back while its guard is down.";
                case LessonCue.Watch:  return "Watch it. How it draws back shows where the blow will come from.";
                case LessonCue.Strike: return Touch ? "Tap it to strike. You may strike at any moment."
                                                    : "Click it, or press J, to strike. You may strike at any moment.";
                case LessonCue.Slash:  return Touch ? "Swipe across it to cut. Its guard wears down, and when it breaks it is open."
                                                    : "Flick the mouse across it, or press an arrow, to cut. Its guard wears down, and when it breaks it is open.";
                case LessonCue.Guard:  return Touch ? "Hold Guard to take the worst out of a blow. A heavy blow goes through it."
                                                    : "Hold Space to guard and take the worst out of a blow. A heavy blow goes through it.";
                case LessonCue.GuardNow: return Touch ? "Hold Guard, now." : "Hold Space, now.";
                case LessonCue.Parry:  return Touch ? "Swipe against a blow, just before it lands, to knock it aside. Nothing wears its guard faster."
                                                    : "Flick or press an arrow against a blow, just before it lands, to knock it aside. Nothing wears its guard faster.";
                case LessonCue.Heavy:  return Touch ? "Press and hold on it, then let go, for a heavy blow."
                                                    : "Hold the mouse button or K, then let go, for a heavy blow.";
                case LessonCue.DodgeNow:
                    return side switch
                    {
                        StrikeSide.Left   => Touch ? "From the left. Step right, out of it." : "From the left. Press D to step right.",
                        StrikeSide.Right  => Touch ? "From the right. Step left, out of it." : "From the right. Press A to step left.",
                        StrikeSide.Low    => Touch ? "At your legs. Step back." : (_engine != null && _engine.IsCaster ? "At your legs. Press S to step back." : "At your legs. Press W to step back."),
                        StrikeSide.Thrust => Touch ? "Straight at you. Step to either side." : "Straight at you. Press A or D to step aside.",
                        _                 => Touch ? "From above. Step to either side." : "From above. Press A or D to step aside.",
                    };
                case LessonCue.ParryNow:
                    return side switch
                    {
                        StrikeSide.Left   => Touch ? "From the left. Swipe left, into it." : "From the left. Flick left, or press the left arrow.",
                        StrikeSide.Right  => Touch ? "From the right. Swipe right, into it." : "From the right. Flick right, or press the right arrow.",
                        StrikeSide.Low    => Touch ? "At your legs. Swipe down, onto it." : "At your legs. Flick down, or press the down arrow.",
                        StrikeSide.Thrust => Touch ? "Straight at you. Swipe sideways to turn it." : "Straight at you. Flick sideways, or press a side arrow.",
                        _                 => Touch ? "From above. Swipe up, into it." : "From above. Flick up, or press the up arrow.",
                    };
                default: return "";
            }
        }
    }
}
