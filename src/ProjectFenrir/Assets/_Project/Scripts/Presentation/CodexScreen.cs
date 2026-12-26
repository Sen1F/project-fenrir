using System;
using System.Collections;
using System.Collections.Generic;
using Fenrir.Config;
using Fenrir.Run;
using Fenrir.Save;
using Fenrir.Stage;
using UnityEngine;
using UnityEngine.UI;

namespace Fenrir.Presentation
{
    /// <summary>
    /// The three forms the player's element can take. A form reached at least once shows its
    /// name and the line the character wrote about it; the rest stay dark, with nothing said
    /// about how to reach them.
    /// </summary>
    public sealed class CodexScreen : SliceScreen
    {
        private const string HeadingText      = "Forms";
        private const string SublineFormat    = "What the {0} has made of you, and what it has not.";
        private const string NoElementLine    = "Nothing has answered you yet.";
        private const string UnknownName      = "Unknown";
        private const string UnknownLine      = "Not yet.";
        private const string BackCaption      = "Back";

        private const string NeverCompleted   = "You have not yet reached the end of the path.";
        private const string CompletedFormat  = "You have reached the end of the path {0}.";
        private const string UnevolvedFormat  = "{0} you left it unchanged.";
        private const string NeverUnevolved   = "You have never left it unchanged.";

        private const int   CardCount         = 3;
        private const float BackdropDim       = 0.6f;
        private const float DimSeconds        = 0.8f;

        private const float HeadingYMin       = 0.80f;
        private const float HeadingYMax       = 0.90f;
        private const float SublineYMin       = 0.74f;
        private const float SublineYMax       = 0.80f;
        private const float TextXMin          = 0.10f;
        private const float TextXMax          = 0.90f;

        private const float CardsXMin         = 0.08f;
        private const float CardsXMax         = 0.92f;
        private const float CardsYMin         = 0.30f;
        private const float CardsYMax         = 0.70f;
        private const float CardGap           = 0.025f;
        private const float CardPanelAlpha    = 0.45f;
        private const float CardRuleHeight    = 0.006f;
        private const float CardRuleInset     = 0.3f;
        private const float CardHaloYMin      = 0.45f;
        private const float CardHaloYMax      = 1.05f;
        private const float CardHaloAlpha     = 0.18f;
        private const float CardNameYMin      = 0.62f;
        private const float CardNameYMax      = 0.82f;
        private const float CardLineXMin      = 0.1f;
        private const float CardLineXMax      = 0.9f;
        private const float CardLineYMin      = 0.10f;
        private const float CardLineYMax      = 0.56f;
        private const float KnownRuleAlpha    = 0.7f;
        private const float UnknownRuleAlpha  = 0.15f;

        private const float StatsYMin         = 0.17f;
        private const float StatsYMax         = 0.26f;

        private const float FirstDelay        = 0.15f;
        private const float Stagger           = 0.22f;
        private const float FadeSeconds       = 0.8f;
        private const float RisePixels        = 16f;

        private sealed class Card
        {
            public CanvasGroup Group;
            public Image Halo;
            public Image Rule;
            public Text Name;
            public Text Line;
        }

        private Text _subline, _stats;
        private Button _back;
        private readonly List<Card> _cards = new();
        private readonly List<CanvasGroup> _order = new();
        private Action _onBack;
        private bool _done;

        protected override void Build()
        {
            RectTransform heading = Ui.Rect(Root, "Heading");
            Ui.Anchor(heading, TextXMin, HeadingYMin, TextXMax, HeadingYMax);
            Ui.Label(heading, "Text", HeadingText, Ui.HeadingSize, Ui.Bone);

            RectTransform subline = Ui.Rect(Root, "Subline");
            Ui.Anchor(subline, TextXMin, SublineYMin, TextXMax, SublineYMax);
            _subline = Ui.Label(subline, "Text", string.Empty, Ui.SmallSize, Ui.Faint);
            _subline.fontStyle = FontStyle.Italic;

            _order.Add(Ui.Group(heading.gameObject));
            _order.Add(Ui.Group(subline.gameObject));

            float width = (CardsXMax - CardsXMin - CardGap * (CardCount - 1)) / CardCount;
            for (int i = 0; i < CardCount; i++)
            {
                float xMin = CardsXMin + i * (width + CardGap);
                _cards.Add(BuildCard(i, xMin, xMin + width));
            }

            RectTransform stats = Ui.Rect(Root, "Stats");
            Ui.Anchor(stats, TextXMin, StatsYMin, TextXMax, StatsYMax);
            _stats = Ui.Label(stats, "Text", string.Empty, Ui.SmallSize, Ui.Faint);
            _order.Add(Ui.Group(stats.gameObject));

            _back = Ui.TextButton(Root, "Back", BackCaption, OnBack);
            Ui.PlaceBack(_back);
            _focus.Add(_back);
            _order.Add(Ui.Group(_back.gameObject));
        }

        private Card BuildCard(int index, float xMin, float xMax)
        {
            RectTransform rect = Ui.Rect(Root, "Card" + index);
            Ui.Anchor(rect, xMin, CardsYMin, xMax, CardsYMax);

            var card = new Card { Group = Ui.Group(rect.gameObject) };
            Ui.Solid(rect, "Panel", Ui.WithAlpha(Ui.Ink, CardPanelAlpha));

            card.Halo = Ui.Picture(rect, "Halo", Art.Get("glow_soft"), Ui.Clear);
            card.Halo.preserveAspect = false;
            Ui.Anchor(card.Halo.rectTransform, 0f, CardHaloYMin, 1f, CardHaloYMax);

            card.Rule = Ui.Solid(rect, "Rule", Ui.Clear);
            Ui.Anchor(card.Rule.rectTransform, CardRuleInset, 1f - CardRuleHeight, 1f - CardRuleInset, 1f);

            card.Name = Ui.Label(rect, "Name", string.Empty, Ui.BodySize, Ui.Bone);
            Ui.Anchor(card.Name.rectTransform, 0f, CardNameYMin, 1f, CardNameYMax);

            card.Line = Ui.Label(rect, "Line", string.Empty, Ui.SmallSize, Ui.Faint, TextAnchor.UpperCenter);
            card.Line.fontStyle = FontStyle.Italic;
            Ui.Anchor(card.Line.rectTransform, CardLineXMin, CardLineYMin, CardLineXMax, CardLineYMax);

            _order.Add(card.Group);
            return card;
        }

        public void Show(CodexData codex, Element element, Action onBack)
        {
            _onBack = onBack;
            _done   = false;

            Color accent = ElementPalette.ColourOf(element);
            _subline.text = element == Element.None ? NoElementLine
                          : string.Format(SublineFormat, element.ToString().ToLowerInvariant());

            List<string> ids = FormLibrary.IdsFor(element);
            for (int i = 0; i < _cards.Count; i++)
            {
                Card card = _cards[i];
                bool present = i < ids.Count;
                card.Group.gameObject.SetActive(present);
                if (!present) continue;

                bool known = codex != null && codex.Forms != null && codex.Forms.Contains(ids[i])
                             && FormLibrary.TryGet(ids[i], out _);
                if (known)
                {
                    FormLibrary.TryGet(ids[i], out FormLibrary.Form form);
                    card.Name.text  = form.Name;
                    card.Name.color = accent;
                    card.Line.text  = form.JournalLine;
                    card.Halo.color = Ui.WithAlpha(accent, CardHaloAlpha);
                    card.Rule.color = Ui.WithAlpha(accent, KnownRuleAlpha);
                }
                else
                {
                    card.Name.text  = UnknownName;
                    card.Name.color = Ui.Ash;
                    card.Line.text  = UnknownLine;
                    card.Halo.color = Ui.Clear;
                    card.Rule.color = Ui.WithAlpha(Ui.Bone, UnknownRuleAlpha);
                }
            }

            _stats.text = StatsText(codex);

            foreach (CanvasGroup group in _order)
            {
                group.alpha = 0f;
                ((RectTransform)group.transform).anchoredPosition = new Vector2(0f, -RisePixels);
            }

            App.Present(this);
        }

        protected internal override void OnShown()
        {
            if (App.Backdrop != null) App.Backdrop.SetDim(BackdropDim, DimSeconds);

            float delay = FirstDelay;
            foreach (CanvasGroup group in _order)
            {
                if (!group.gameObject.activeSelf) continue;
                StartCoroutine(Reveal(group, delay));
                delay += Stagger;
            }
        }

        private static string StatsText(CodexData codex)
        {
            int completed = codex?.RunsCompleted ?? 0;
            int unevolved = codex?.RunsUnevolved ?? 0;
            if (completed <= 0) return NeverCompleted;

            string first = string.Format(CompletedFormat, Times(completed));
            string second = unevolved > 0 ? string.Format(UnevolvedFormat, Capitalise(Times(unevolved))) : NeverUnevolved;
            return first + "\n" + second;
        }

        private static string Times(int count) => count switch
        {
            1 => "once",
            2 => "twice",
            _ => count + " times",
        };

        private static string Capitalise(string text)
            => string.IsNullOrEmpty(text) ? text : char.ToUpperInvariant(text[0]) + text.Substring(1);

        private readonly StageDuelFlowFocus _focus = new(padOnly: true);

        private void Update()
        {
            _focus.Read();
            if (PadInUse.GoesBack) OnBack();
        }

        private void OnBack()
        {
            if (_done) return;
            _done = true;
            _onBack?.Invoke();
        }

        private IEnumerator Reveal(CanvasGroup group, float delay)
        {
            yield return Fx.Wait(delay);
            StartCoroutine(Fx.Move((RectTransform)group.transform, Vector2.zero, FadeSeconds));
            yield return Fx.Fade(group, 1f, FadeSeconds);
        }
    }
}
