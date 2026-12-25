using System;
using System.Collections;
using UnityEngine;
using UnityEngine.UI;

namespace Fenrir.Presentation
{
    /// <summary>Small coroutine tweens. Start them with StartCoroutine on the screen that owns the target.</summary>
    public static class Fx
    {
        public static float EaseOut(float t)   => 1f - (1f - t) * (1f - t);
        public static float EaseIn(float t)    => t * t;
        public static float EaseInOut(float t) => t * t * (3f - 2f * t);

        /// <summary>Runs <paramref name="step"/> with 0→1 over the duration; always ends on exactly 1.</summary>
        public static IEnumerator Over(float seconds, Action<float> step)
        {
            if (seconds > 0f)
            {
                for (float t = 0f; t < seconds; t += Time.deltaTime)
                {
                    step(t / seconds);
                    yield return null;
                }
            }
            step(1f);
        }

        public static IEnumerator Wait(float seconds)
        {
            for (float t = 0f; t < seconds; t += Time.deltaTime) yield return null;
        }

        public static IEnumerator Fade(CanvasGroup group, float to, float seconds)
        {
            float from = group.alpha;
            return Over(seconds, t => group.alpha = Mathf.Lerp(from, to, EaseInOut(t)));
        }

        public static IEnumerator Fade(Graphic graphic, float to, float seconds)
        {
            float from = graphic.color.a;
            return Over(seconds, t => graphic.color = Ui.WithAlpha(graphic.color, Mathf.Lerp(from, to, EaseInOut(t))));
        }

        public static IEnumerator Tint(Graphic graphic, Color to, float seconds)
        {
            Color from = graphic.color;
            return Over(seconds, t => graphic.color = Color.Lerp(from, to, EaseInOut(t)));
        }

        public static IEnumerator Move(RectTransform rect, Vector2 to, float seconds)
        {
            Vector2 from = rect.anchoredPosition;
            return Over(seconds, t => rect.anchoredPosition = Vector2.LerpUnclamped(from, to, EaseOut(t)));
        }

        public static IEnumerator Scale(RectTransform rect, float to, float seconds)
        {
            Vector3 from = rect.localScale;
            Vector3 target = new Vector3(to, to, 1f);
            return Over(seconds, t => rect.localScale = Vector3.LerpUnclamped(from, target, EaseOut(t)));
        }

        /// <summary>Decaying random shake around the rect's position at the moment of the call.</summary>
        public static IEnumerator Shake(RectTransform rect, float amplitude, float seconds)
        {
            Vector2 origin = rect.anchoredPosition;
            for (float t = 0f; t < seconds; t += Time.deltaTime)
            {
                float falloff = 1f - t / seconds;
                rect.anchoredPosition = origin + UnityEngine.Random.insideUnitCircle * (amplitude * falloff);
                yield return null;
            }
            rect.anchoredPosition = origin;
        }
    }
}
