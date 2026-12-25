using System;
using System.Collections.Generic;
using System.Text;
using Fenrir.Presentation;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.UI;

namespace Fenrir.Tests.PlayMode
{
    /// <summary>Something on screen that a tap would reach right now.</summary>
    internal readonly struct Target
    {
        public readonly GameObject Object;
        public readonly string     Name;
        public readonly string     Caption;
        public readonly Vector2    Point;

        public Target(GameObject target, string caption, Vector2 point)
        {
            Object  = target;
            Name    = target.name;
            Caption = caption;
            Point   = point;
        }

        /// <summary>Whether any of the words is in the object's name or in what is written on it, as whole words.</summary>
        public bool Says(params string[] words)
        {
            string text = Words(Name) + Words(Caption);
            foreach (string word in words)
                if (text.IndexOf(" " + word + " ", StringComparison.Ordinal) >= 0) return true;
            return false;
        }

        // "NewRun" and "New run!" both become " new run ".
        private static string Words(string text)
        {
            var words = new StringBuilder(" ");
            for (int i = 0; i < text.Length; i++)
            {
                char c = text[i];
                bool boundary = char.IsUpper(c) && i > 0 && char.IsLower(text[i - 1]);
                if ((boundary || !char.IsLetterOrDigit(c)) && words[words.Length - 1] != ' ') words.Append(' ');
                if (char.IsLetterOrDigit(c)) words.Append(char.ToLowerInvariant(c));
            }
            return words.Append(' ').ToString();
        }

        public override string ToString() => Caption.Length > 0 ? $"{Name} \"{Caption}\"" : Name;
    }

    /// <summary>
    /// Works out what can be tapped from what is on screen: anything that takes a click, is
    /// enabled, is visible enough to be meant, and is not covered by something else. Knows no
    /// screen by name, so it copes with screens added later.
    /// </summary>
    internal sealed class Reader
    {
        private const float VisibleAlpha = 0.9f;     // part-faded controls are left to finish arriving

        // Where on a control a finger might land. The centre first; the rest find a full-screen
        // catcher whose centre is under something else.
        private static readonly Vector2[] Spots =
        {
            new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.25f), new Vector2(0.5f, 0.75f),
            new Vector2(0.25f, 0.5f), new Vector2(0.75f, 0.5f), new Vector2(0.1f, 0.9f),
        };

        private readonly Eye _eye;
        public Reader(Eye eye) => _eye = eye;

        public List<Target> Targets(SliceApp app)
        {
            var found = new List<Target>();
            foreach (MonoBehaviour behaviour in app.GetComponentsInChildren<MonoBehaviour>(false))
            {
                if (!(behaviour is IPointerClickHandler) || !behaviour.isActiveAndEnabled) continue;
                if (behaviour is Selectable selectable && !selectable.IsInteractable()) continue;
                if (!(behaviour.transform is RectTransform rect) || AlphaOf(rect) < VisibleAlpha) continue;
                if (!TryReach(rect, out Vector2 point)) continue;
                found.Add(new Target(behaviour.gameObject, CaptionOf(rect), point));
            }
            return found;
        }

        /// <summary>A point of the control that nothing else covers.</summary>
        public bool TryReach(RectTransform rect, out Vector2 point)
        {
            foreach (Vector2 spot in Spots)
            {
                point = _eye.PointIn(rect, spot.x, spot.y);
                if (point.x < 0f || point.y < 0f || point.x > Eye.Width || point.y > Eye.Height) continue;
                GameObject under = Finger.Under(point);
                if (under != null && ExecuteEvents.GetEventHandler<IPointerClickHandler>(under) == rect.gameObject) return true;
            }
            point = default;
            return false;
        }

        private static float AlphaOf(Transform transform)
        {
            float alpha = 1f;
            for (Transform t = transform; t != null; t = t.parent)
                if (t.TryGetComponent(out CanvasGroup group))
                {
                    alpha *= group.alpha;
                    if (group.ignoreParentGroups) break;
                }
            return alpha;
        }

        private static string CaptionOf(Transform transform)
        {
            var words = new StringBuilder();
            foreach (Text text in transform.GetComponentsInChildren<Text>(false))
            {
                if (string.IsNullOrEmpty(text.text)) continue;
                if (words.Length > 0) words.Append(" / ");
                words.Append(text.text);
            }
            return words.ToString();
        }

        /// <summary>A fingerprint of the screen, for telling whether a tap did anything.</summary>
        public static string Describe(SliceScreen screen, List<Target> targets)
        {
            var text = new StringBuilder(screen != null ? screen.GetType().Name : "no screen");
            foreach (Target target in targets) text.Append(" | ").Append(target);
            return text.ToString();
        }
    }
}
