using Fenrir.Duel;
using Fenrir.Presentation;
using UnityEngine;
using UnityEngine.UI;

namespace Fenrir.Stage
{
    /// <summary>
    /// What to do, low over the enemy's feet, with a smaller note under it. What just hit the player stands above
    /// it, not in its place: whoever is hit again and again needs the line most.
    /// </summary>
    internal sealed class PracticeHud
    {
        private const float Side = 0.12f, LineBottom = 0.215f, LineTop = 0.285f, NoteBottom = 0.175f, NoteTop = 0.212f;
        private const float HitBottom = 0.285f, HitTop = 0.345f;
        private const float BandSide = 0.02f, BandBottom = 0.12f, BandTop = 0.40f, BandAlpha = 0.8f;
        private const float FadeRate = 6f;      // per second
        private const int   LineSize = 34, HitSize = 30, NoteSize = 24;

        private readonly Image _band;
        private readonly Text _note;
        private readonly Line _line, _hit;

        public PracticeHud(Transform parent)
        {
            _band = Ui.Picture(parent, "PracticeBand", Art.Get("glow_soft"), Ui.Clear);
            _band.preserveAspect = false;
            Ui.Anchor(_band.rectTransform, BandSide, BandBottom, 1f - BandSide, BandTop);
            _hit  = new Line(parent, "PracticeHit", HitSize, HitBottom, HitTop, Ui.Ember);
            _line = new Line(parent, "PracticeLine", LineSize, LineBottom, LineTop, Ui.Bone);
            _note = Ui.Label(parent, "PracticeNote", "", NoteSize, Ui.Clear);
            Ui.Anchor(_note.rectTransform, Side, NoteBottom, 1f - Side, NoteTop);
        }

        public void Draw(PracticeLesson lesson, float seconds)
        {
            bool pad = PadInUse.Last;
            _line.Draw(PracticeWords.LineFor(lesson, pad), seconds);
            _hit.Draw(PracticeWords.HitLineFor(lesson, pad), seconds);
            _band.color = Ui.WithAlpha(Ui.Ink, BandAlpha * Mathf.Max(_line.Alpha, _hit.Alpha));
            _note.text  = PracticeWords.NoteFor(lesson, pad);
            _note.color = Ui.Faint;
        }

        /// <summary>A line of which the old words go before the new ones come.</summary>
        private sealed class Line
        {
            private readonly Text  _text;
            private readonly Color _color;
            private string _shown = "";

            public Line(Transform parent, string name, int size, float bottom, float top, Color color)
            {
                _color = color;
                _text  = Ui.Label(parent, name, "", size, Ui.Clear);
                Ui.Anchor(_text.rectTransform, Side, bottom, 1f - Side, top);
            }

            public float Alpha { get; private set; }

            public void Draw(string wanted, float seconds)
            {
                Alpha = Mathf.MoveTowards(Alpha, wanted == _shown && wanted.Length > 0 ? 1f : 0f, FadeRate * seconds);
                if (wanted != _shown && Alpha <= 0f) _text.text = _shown = wanted;
                _text.color = Ui.WithAlpha(_color, Alpha);
            }
        }
    }
}
