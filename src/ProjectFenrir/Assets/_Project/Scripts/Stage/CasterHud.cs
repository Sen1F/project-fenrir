using Fenrir.Casting;
using Fenrir.Duel;
using Fenrir.Presentation;
using UnityEngine;
using UnityEngine.UI;
using CastingHand = Fenrir.Casting.Hand;

namespace Fenrir.Stage
{
    /// <summary>
    /// The little a caster needs written: which spell each hand holds, on its own side of the energy,
    /// and for a moment at the start what the keys do. Everything else is seen in the hands.
    /// </summary>
    internal sealed class CasterHud
    {
        private const string Keys = "Tap or flick  cast      Hold  pour      Space  guard      A D  sidestep      S  back      C  duck      R  draw energy";

        private const string Pad  = "L2 R2  cast, hold to pour      Right stick  flick      L1  guard      Circle  step, with the left stick      Cross  duck      Square  draw energy";

        private const int   TextSize = 22;
        private const float RowBottom = 0.050f, RowTop = 0.085f, NameWidth = 0.15f, Gap = 0.012f;
        private const float HintBottom = 0.012f, HintTop = 0.042f, HintSide = 0.05f;
        private const float HintSeconds = 6f, HintFades = 1.5f, HintAlpha = 0.65f;
        private const float ReadyAlpha = 0.85f, SpentAlpha = 0.35f;

        /// <summary>Where the energy lies: low between the hands, where it is seen without looking.</summary>
        public static readonly Rect Energy = new Rect(0.41f, 0.0635f, 0.18f, 0.008f);

        /// <summary>How long the enemy stays open, just above it.</summary>
        public static readonly Rect Opening = new Rect(0.41f, 0.098f, 0.18f, 0.006f);

        private readonly Text[] _names = new Text[2];
        private readonly int[]  _shown = { -1, -1 };
        private readonly Text _hint;
        private float _age;
        private bool  _padNamed;
        private static bool _padTold;       // since the game was opened

        public CasterHud(Transform parent)
        {
            for (int i = 0; i < _names.Length; i++)
            {
                _names[i] = Ui.Label(parent, i == 0 ? "LeftSpell" : "RightSpell", "", TextSize, Ui.Bone, i == 0 ? TextAnchor.MiddleRight : TextAnchor.MiddleLeft);
                float from = i == 0 ? Energy.xMin - Gap - NameWidth : Energy.xMax + Gap;
                Ui.Anchor(_names[i].rectTransform, from, RowBottom, from + NameWidth, RowTop);
            }
            _hint = Ui.Label(parent, "Keys", Application.isMobilePlatform ? "" : Keys, TextSize, Ui.Faint);
            Ui.Anchor(_hint.rectTransform, HintSide, HintBottom, 1f - HintSide, HintTop);
        }

        /// <summary>A fight begins. What the keys do is written only in somebody's first.</summary>
        public void Begin(bool first) => _age = first ? 0f : HintSeconds;

        public void Draw(DuelEngine engine, float seconds)
        {
            for (int i = 0; i < _names.Length; i++)
            {
                int slot = engine.Hands.ChoiceOf((CastingHand)i);
                SpellDefinition spell = engine.SpellAt(slot);
                if (_shown[i] != slot)
                {
                    _shown[i] = slot;
                    _names[i].text = spell != null ? spell.Name : "";
                }
                if (spell == null) continue;
                // A pour needs only its first step.
                float needs = spell.Delivery == CastDelivery.Pour ? spell.Cost / Mathf.Max(1, engine.Hands.Kit.Stream.Count) : spell.Cost;
                _names[i].color = Ui.WithAlpha(Ui.Bone, engine.Energy >= needs ? ReadyAlpha : SpentAlpha);
            }
            _age += seconds;
            if (_padNamed != PadInUse.Last)
            {
                _padNamed = PadInUse.Last;
                _hint.text = _padNamed ? Pad : Application.isMobilePlatform ? "" : Keys;
                // Somebody who knows the keys has still to learn the pad.
                if (_padNamed && !_padTold) (_padTold, _age) = (true, 0f);
            }
            _hint.color = Ui.WithAlpha(Ui.Faint, HintAlpha * Mathf.Clamp01((HintSeconds - _age) / HintFades));
        }
    }
}
