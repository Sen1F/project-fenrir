using System;
using System.Collections;
using Fenrir.Config;
using Fenrir.Entities.Player;
using Fenrir.UI;
using UnityEngine;
using UnityEngine.UI;

namespace Fenrir.Presentation
{
    /// <summary>
    /// Death is not an ending: the world goes dark, two quiet lines, and the player wakes
    /// to face the same fight again.
    /// </summary>
    public sealed class DeathScreen : SliceScreen
    {
        private const float BodyFadeSeconds    = 1.4f;
        private const float VerdictDelay       = 1.1f;
        private const float VerdictFadeSeconds = 1.2f;
        private const float VerdictAlpha       = 0.7f;
        private const float TextOutSeconds     = 1f;
        private const float WakeSeconds        = 1.4f;

        private Image _black;
        private Text _body;
        private Text _verdict;
        private Button _catcher;

        private Action _onWake;
        private bool _linesShown;
        private bool _skipHold;
        private bool _woken;
        private bool _dimmed;

        protected override void Build()
        {
            _black = Ui.Solid(Root, "Black", Ui.WithAlpha(Ui.Ink, 0f));

            _body = Ui.Label(Root, "Body", "", Ui.BodySize, Ui.Bone);
            Ui.Anchor(_body.rectTransform, 0.18f, 0.50f, 0.82f, 0.64f);

            _verdict = Ui.Label(Root, "Verdict", "", Ui.SmallSize, Ui.Bone);
            _verdict.fontStyle = FontStyle.Italic;
            Ui.Anchor(_verdict.rectTransform, 0.25f, 0.38f, 0.75f, 0.46f);

            Image catcherImage = Ui.Solid(Root, "Catcher", Ui.Clear);
            catcherImage.raycastTarget = true;
            _catcher = catcherImage.gameObject.AddComponent<Button>();
            _catcher.transition = Selectable.Transition.None;
            _catcher.navigation = new Navigation { mode = Navigation.Mode.None };
            _catcher.onClick.AddListener(OnTap);
        }

        public void Show(PlayerDeathType deathType, Action onWake)
        {
            _onWake = onWake;
            StopAllCoroutines();
            _linesShown = _skipHold = _woken = _dimmed = false;

            DeathMessageProvider.DeathMessage message = DeathMessageProvider.Get(deathType);
            _body.text    = message.Body ?? "";
            _verdict.text = message.Verdict ?? "";
            _body.color    = Ui.WithAlpha(Ui.Bone, 0f);
            _verdict.color = Ui.WithAlpha(Ui.Bone, 0f);
            _black.color   = Ui.WithAlpha(Ui.Ink, 0f);

            App.Present(this);
        }

        protected internal override void OnShown() => StartCoroutine(Sequence());

        protected internal override void OnHidden()
        {
            if (_dimmed) App.Backdrop.SetDim(0f, 0f);
            _dimmed = false;
        }

        private IEnumerator Sequence()
        {
            _dimmed = true;
            App.Backdrop.SetDim(1f, GameConfig.DeathFadeSeconds);
            yield return Fx.Fade(_black, 1f, GameConfig.DeathFadeSeconds);

            StartCoroutine(Fx.Fade(_body, Ui.Bone.a, BodyFadeSeconds));
            yield return Fx.Wait(VerdictDelay);
            yield return Fx.Fade(_verdict, VerdictAlpha, VerdictFadeSeconds);
            _linesShown = true;

            for (float t = 0f; t < GameConfig.DeathHoldSeconds && !_skipHold; t += Time.deltaTime)
                yield return null;

            StartCoroutine(Fx.Fade(_verdict, 0f, TextOutSeconds));
            yield return Fx.Fade(_body, 0f, TextOutSeconds);

            App.Backdrop.SetDim(0f, WakeSeconds);
            yield return Fx.Fade(_black, 0f, WakeSeconds);
            _dimmed = false;

            if (_woken) yield break;
            _woken = true;
            Action wake = _onWake;
            _onWake = null;
            wake?.Invoke();
        }

        private void OnTap()
        {
            // The lines are the point; a tap may only shorten the silence after them.
            if (_linesShown) _skipHold = true;
        }
    }
}
