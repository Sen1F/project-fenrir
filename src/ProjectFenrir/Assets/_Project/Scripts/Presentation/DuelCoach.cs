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
        private readonly bool   _touch = Application.isMobilePlatform;

        private DuelEngine _engine;
        private DuelLesson _lesson;
        private int    _storedSteps;
        private bool   _newsGathered;
        private string _note = "";
        private float  _noteLeft;
        private string _shown = "";
        private float  _alpha;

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
                    _news.Enqueue(string.Format(_touch ? SpellFormat : SpellKeyFormat, spell.Name));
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
                case LessonCue.Watch:  return "Watch it. It shows you where the blow will come from.";
                case LessonCue.Strike: return _touch ? "When it glows pale it is open. Tap it to strike."
                                                     : "When it glows pale it is open. Press J to strike.";
                case LessonCue.Slash:  return _touch ? "While it glows pale, swipe across it to slash."
                                                     : "While it glows pale, press an arrow key to slash.";
                case LessonCue.Guard:  return _touch ? "Hold Guard to take the worst out of a blow."
                                                     : "Hold S to guard and take the worst out of a blow.";
                case LessonCue.GuardNow: return _touch ? "Hold Guard, now." : "Hold S, now.";
                case LessonCue.Parry:  return _touch ? "Swipe toward a blow, just before it lands, to turn it aside."
                                                     : "Press the arrow toward a blow, just before it lands, to turn it aside.";
                case LessonCue.Heavy:  return _touch ? "Press and hold on it, then let go. A heavy blow breaks its guard."
                                                     : "Hold K, then let go. A heavy blow breaks its guard.";
                case LessonCue.DodgeNow:
                    return side switch
                    {
                        StrikeSide.Left  => _touch ? "From the left. Dodge right." : "From the left. Press D to dodge right.",
                        StrikeSide.Right => _touch ? "From the right. Dodge left." : "From the right. Press A to dodge left.",
                        _                => _touch ? "From above. Dodge to either side." : "From above. Press A or D to dodge.",
                    };
                case LessonCue.ParryNow:
                    return side switch
                    {
                        StrikeSide.Left  => _touch ? "From the left. Swipe left, into it." : "From the left. Press the left arrow.",
                        StrikeSide.Right => _touch ? "From the right. Swipe right, into it." : "From the right. Press the right arrow.",
                        _                => _touch ? "From above. Swipe up, into it." : "From above. Press the up arrow.",
                    };
                default: return "";
            }
        }
    }
}
