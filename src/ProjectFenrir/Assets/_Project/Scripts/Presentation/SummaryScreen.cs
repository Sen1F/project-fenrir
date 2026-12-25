using System;
using System.Collections;
using System.Collections.Generic;
using Fenrir.Config;
using Fenrir.Run;
using Fenrir.Save;
using UnityEngine;
using UnityEngine.UI;

namespace Fenrir.Presentation
{
    /// <summary>
    /// The end of a run: what the player became, if anything, and how much of their
    /// element they have found so far. Never says how a form is reached.
    /// </summary>
    public sealed class SummaryScreen : SliceScreen
    {
        private const string ReturnLabel     = "Return";
        private const string BecameText      = "You became";
        private const string UnchangedTitle  = "Unchanged";
        private const string UnchangedLine   = "You walked out of the forest as you walked in. It let you.";
        private const string FirstTimeLine   = "You had never been this before.";
        private const string ClosingLine     = "The ash settles behind you. The forest will still be here.";
        private const string RunHeaderFormat = "The {0} walk is over.";
        private const string FoundNoneFormat = "Of the {0} shapes {1} can take, none has found you yet.";
        private const string FoundOneFormat  = "Of the {0} shapes {1} can take, one has found you.";
        private const string FoundSomeFormat = "Of the {0} shapes {1} can take, {2} have found you.";
        private const string FoundAllFormat  = "Every shape {0} can take has found you.";

        private static readonly string[] Cardinals =
            { "no", "one", "two", "three", "four", "five", "six", "seven", "eight", "nine", "ten", "eleven", "twelve" };
        private static readonly string[] Ordinals =
            { "", "first", "second", "third", "fourth", "fifth", "sixth", "seventh", "eighth", "ninth", "tenth", "eleventh", "twelfth" };

        private const float StartDelay       = 0.6f;
        private const float LineFadeSeconds  = 1.4f;
        private const float LineGapSeconds   = 0.7f;
        private const float NameFadeSeconds  = 1.8f;
        private const float QuietAlpha       = 0.6f;
        private const float LeaveFadeSeconds = 0.9f;

        private Text _header;
        private Text _became;
        private Text _name;
        private Text _journal;
        private Text _firstTime;
        private Text _found;
        private Text _closing;
        private Button _return;
        private CanvasGroup _returnGroup;

        private Action _onDone;
        private bool _hasForm;
        private bool _firstTimeForm;
        private bool _done;

        protected override void Build()
        {
            _header = Ui.Label(Root, "Header", "", Ui.SmallSize, Ui.Faint);
            Ui.Anchor(_header.rectTransform, 0.10f, 0.86f, 0.90f, 0.93f);

            _became = Ui.Label(Root, "Became", BecameText, Ui.SmallSize, Ui.Faint);
            Ui.Anchor(_became.rectTransform, 0.10f, 0.74f, 0.90f, 0.80f);

            _name = Ui.Label(Root, "Name", "", Ui.TitleSize, Ui.Bone);
            Ui.Anchor(_name.rectTransform, 0.08f, 0.58f, 0.92f, 0.74f);

            _journal = Ui.Label(Root, "Journal", "", Ui.BodySize, Ui.Bone);
            _journal.fontStyle = FontStyle.Italic;
            Ui.Anchor(_journal.rectTransform, 0.15f, 0.46f, 0.85f, 0.57f);

            _firstTime = Ui.Label(Root, "FirstTime", FirstTimeLine, Ui.SmallSize, Ui.Bone);
            Ui.Anchor(_firstTime.rectTransform, 0.15f, 0.39f, 0.85f, 0.45f);

            _found = Ui.Label(Root, "Found", "", Ui.SmallSize, Ui.Bone);
            Ui.Anchor(_found.rectTransform, 0.15f, 0.28f, 0.85f, 0.35f);

            _closing = Ui.Label(Root, "Closing", ClosingLine, Ui.SmallSize, Ui.Bone);
            Ui.Anchor(_closing.rectTransform, 0.15f, 0.21f, 0.85f, 0.28f);

            _return = Ui.TextButton(Root, "Return", ReturnLabel, OnReturn);
            Ui.Anchor((RectTransform)_return.transform, 0.40f, 0.05f, 0.60f, 0.05f + Ui.TouchHeight);
            _returnGroup = Ui.Group(_return.gameObject);
        }

        public void Show(string formId, Element element, bool firstTimeForm, RunData run, CodexData codex, Action onDone)
        {
            _onDone = onDone;
            _hasForm = !string.IsNullOrEmpty(formId);
            _firstTimeForm = _hasForm && firstTimeForm;
            _done = false;
            StopAllCoroutines();

            Color colour = ElementPalette.ColourOf(element);
            _header.text = string.Format(RunHeaderFormat, Ordinal(run != null ? run.Number : 0));

            if (_hasForm)
            {
                _name.text = FormLibrary.NameOf(formId);
                _name.color = Ui.WithAlpha(colour, 0f);
                _journal.text = FormLibrary.TryGet(formId, out FormLibrary.Form form) ? form.JournalLine : "";
            }
            else
            {
                _name.text = UnchangedTitle;
                _name.color = Ui.WithAlpha(Ui.Bone, 0f);
                _journal.text = UnchangedLine;
            }

            _found.text = FoundLine(element, codex);

            foreach (Text label in new[] { _header, _became, _journal, _firstTime, _found, _closing })
                label.color = Ui.WithAlpha(label.color, 0f);
            _became.gameObject.SetActive(_hasForm);
            _firstTime.gameObject.SetActive(_firstTimeForm);

            _return.interactable = false;
            _returnGroup.alpha = 0f;

            App.Present(this);
        }

        protected internal override void OnShown() => StartCoroutine(Reveal());

        private IEnumerator Reveal()
        {
            yield return Fx.Wait(StartDelay);
            yield return Fx.Fade(_header, Ui.Faint.a, LineFadeSeconds);
            yield return Fx.Wait(LineGapSeconds);

            if (_hasForm)
            {
                yield return Fx.Fade(_became, Ui.Faint.a, LineFadeSeconds);
            }
            yield return Fx.Fade(_name, 1f, NameFadeSeconds);
            yield return Fx.Wait(LineGapSeconds);
            yield return Fx.Fade(_journal, Ui.Bone.a, LineFadeSeconds);

            if (_firstTimeForm)
            {
                yield return Fx.Wait(LineGapSeconds);
                yield return Fx.Fade(_firstTime, QuietAlpha, LineFadeSeconds);
            }

            yield return Fx.Wait(LineGapSeconds);
            yield return Fx.Fade(_found, QuietAlpha, LineFadeSeconds);
            yield return Fx.Fade(_closing, QuietAlpha, LineFadeSeconds);
            yield return Fx.Wait(LineGapSeconds);

            _return.interactable = true;
            yield return Fx.Fade(_returnGroup, 1f, LineFadeSeconds);
        }

        private void OnReturn()
        {
            if (_done) return;
            _done = true;
            _return.interactable = false;
            StopAllCoroutines();
            StartCoroutine(Leave());
        }

        private IEnumerator Leave()
        {
            yield return Fx.Fade(Group, 0f, LeaveFadeSeconds);
            Group.alpha = 1f;
            Action done = _onDone;
            _onDone = null;
            done?.Invoke();
        }

        private static string FoundLine(Element element, CodexData codex)
        {
            List<string> ids = FormLibrary.IdsFor(element);
            int found = 0;
            if (codex?.Forms != null)
                foreach (string id in ids)
                    if (codex.Forms.Contains(id)) found++;

            string name = element.ToString().ToLowerInvariant();
            string total = Cardinal(ids.Count);
            if (ids.Count > 0 && found >= ids.Count) return string.Format(FoundAllFormat, name);
            if (found == 0) return string.Format(FoundNoneFormat, total, name);
            if (found == 1) return string.Format(FoundOneFormat, total, name);
            return string.Format(FoundSomeFormat, total, name, Cardinal(found));
        }

        private static string Cardinal(int n) => n >= 0 && n < Cardinals.Length ? Cardinals[n] : n.ToString();

        private static string Ordinal(int n)
        {
            if (n > 0 && n < Ordinals.Length) return Ordinals[n];
            if (n <= 0) return Ordinals[1];
            int lastTwo = n % 100;
            string suffix = lastTwo >= 11 && lastTwo <= 13 ? "th"
                          : (n % 10) switch { 1 => "st", 2 => "nd", 3 => "rd", _ => "th" };
            return n + suffix;
        }
    }
}
