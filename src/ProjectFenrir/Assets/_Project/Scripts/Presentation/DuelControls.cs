using System;
using Fenrir.Config;
using Fenrir.Duel;
using UnityEngine;

namespace Fenrir.Presentation
{
    /// <summary>
    /// The duel's buttons: dodge bottom left and right, guard bottom centre (held), the three
    /// spells up the right edge and the ultimate above them once the player has evolved. Draws
    /// each from engine state; the screen turns their presses into intents.
    /// </summary>
    internal sealed class DuelControls
    {
        public const int SpellSlots = 3;

        // ── Layout, reference pixels from the nearest screen corner or edge ───
        private static readonly Vector2 DodgeSize    = new Vector2(300f, 200f);
        private static readonly Vector2 GuardSize    = new Vector2(420f, 170f);
        private static readonly Vector2 SpellSize    = new Vector2(250f, 140f);
        private const float EdgeMargin   = 36f;
        private const float SpellGap     = 18f;
        private const float SpellsAbove  = 36f;    // gap between the right dodge button and the first spell

        // ── Look ──────────────────────────────────────────────────────────────
        private const float BackgroundAlpha  = 0.35f;
        private const float FrameIdleAlpha   = 0.45f;
        private const float FrameOffAlpha    = 0.18f;
        private const float CaptionOffAlpha  = 0.3f;
        private const float HeldAlpha        = 0.45f;
        private const float ReadyAlpha       = 0.32f;
        private const float ReadyPulse       = 0.35f;
        private const float ReadyPulseRate   = 3f;
        private const float CostFillAlpha    = 0.22f;
        private const float WarnPulseRate    = 14f;
        private const float DenyDecay        = 8f;
        private const float DenyShake        = 12f;
        private const float DenyRate         = 60f;
        private const float CastFlashDecay   = 4f;

        private const string DodgeLeftCaption  = "‹  Dodge";
        private const string DodgeRightCaption = "Dodge  ›";
        private const string GuardCaption      = "Guard";
        private const string HealthCostFormat  = "{0} + {1}% health";
        private const string UltimateCaption   = "Ultimate";
        private const string LockedFormat      = "Lv {0}";

        public event Action DodgeLeft;
        public event Action DodgeRight;
        public event Action<int> Spell;
        public event Action Ultimate;

        public bool GuardHeld => _guard.Held;

        private readonly DuelButton _dodgeLeft, _dodgeRight, _guard, _ultimate;
        private readonly DuelButton[] _spells = new DuelButton[SpellSlots];
        private readonly Vector2[] _spellHome = new Vector2[SpellSlots];
        private readonly float[] _spellDeny = new float[SpellSlots];
        private readonly float[] _spellCast = new float[SpellSlots];
        private readonly int[] _shownLock = new int[SpellSlots];   // -1 not yet shown, 0 locked, 1 unlocked
        private Vector2 _ultimateHome;
        private float _ultimateDeny, _ultimateCast;
        private bool  _ultimateReady;

        public DuelControls(Transform parent)
        {
            _dodgeLeft = DuelButton.Create(parent, "DodgeLeft", DodgeLeftCaption, Ui.BodySize, false);
            Ui.Pin(_dodgeLeft.Rect, new Vector2(0f, 0f), DodgeSize, new Vector2(EdgeMargin, EdgeMargin));
            _dodgeLeft.Down += () => DodgeLeft?.Invoke();

            _dodgeRight = DuelButton.Create(parent, "DodgeRight", DodgeRightCaption, Ui.BodySize, false);
            Ui.Pin(_dodgeRight.Rect, new Vector2(1f, 0f), DodgeSize, new Vector2(-EdgeMargin, EdgeMargin));
            _dodgeRight.Down += () => DodgeRight?.Invoke();

            _guard = DuelButton.Create(parent, "Guard", GuardCaption, Ui.BodySize, false);
            Ui.Pin(_guard.Rect, new Vector2(0.5f, 0f), GuardSize, new Vector2(0f, EdgeMargin));
            // Guard has no edge events: the screen reads GuardHeld every frame.

            float y = EdgeMargin + DodgeSize.y + SpellsAbove;
            for (int i = 0; i < SpellSlots; i++)
            {
                int slot = i;
                _spells[i] = DuelButton.Create(parent, "Spell" + (i + 1), "", Ui.SmallSize, true);
                _spellHome[i] = new Vector2(-EdgeMargin, y);
                Ui.Pin(_spells[i].Rect, new Vector2(1f, 0f), SpellSize, _spellHome[i]);
                _spells[i].Down += () => Spell?.Invoke(slot);
                y += SpellSize.y + SpellGap;
            }

            _ultimate = DuelButton.Create(parent, "Ultimate", UltimateCaption, Ui.SmallSize, true);
            _ultimateHome = new Vector2(-EdgeMargin, y);
            Ui.Pin(_ultimate.Rect, new Vector2(1f, 0f), SpellSize, _ultimateHome);
            _ultimate.Down += () => Ultimate?.Invoke();
        }

        /// <summary>Fills in names and costs for a new fight.</summary>
        public void Bind(DuelEngine engine)
        {
            for (int i = 0; i < SpellSlots; i++)
            {
                SpellDefinition spell = engine.SpellAt(i);
                _spells[i].SetVisible(spell != null);
                _spellDeny[i] = _spellCast[i] = 0f;
                _shownLock[i] = -1;
                if (spell != null) _spells[i].Caption.text = spell.Name;
            }

            SpellDefinition ultimate = engine.Ultimate;
            _ultimate.SetVisible(engine.HasUltimate);
            if (ultimate != null)
            {
                _ultimate.Caption.text = ultimate.Name.Length > 0 ? ultimate.Name : UltimateCaption;
                _ultimate.Detail.text  = Cost(ultimate.Cost);
            }
            _ultimateDeny = _ultimateCast = 0f;
            _ultimateReady = false;
        }

        public void ReleaseAll()
        {
            _guard.ResetPress();
            _dodgeLeft.ResetPress();
            _dodgeRight.ResetPress();
            foreach (DuelButton spell in _spells) spell.ResetPress();
            _ultimate.ResetPress();
        }

        public void Deny(int slot)
        {
            if (slot == DuelEngine.UltimateSlot) _ultimateDeny = 1f;
            else if (slot >= 0 && slot < SpellSlots) _spellDeny[slot] = 1f;
        }

        public void Cast(int slot)
        {
            if (slot == DuelEngine.UltimateSlot) _ultimateCast = 1f;
            else if (slot >= 0 && slot < SpellSlots) _spellCast[slot] = 1f;
        }

        // ── Per frame ─────────────────────────────────────────────────────────

        /// <param name="unblockable">An unblockable wind-up is under way: guard is useless, dodge is the answer.</param>
        public void Draw(DuelEngine engine, float clock, float frame, Color accent, bool unblockable)
        {
            float warn = 0.5f + 0.5f * Mathf.Sin(clock * WarnPulseRate);

            bool canDodge = engine.CanDodge;
            DrawDodge(_dodgeLeft, canDodge, unblockable, warn, accent);
            DrawDodge(_dodgeRight, canDodge, unblockable, warn, accent);

            // Guard: lit while the engine counts the block, half-lit while held but not yet counting.
            if (unblockable)
            {
                _guard.Background.color = Ui.WithAlpha(Ui.Ink, BackgroundAlpha);
                _guard.SetFrameColour(Ui.WithAlpha(Ui.Blood, FrameIdleAlpha));
                _guard.Caption.color = Ui.WithAlpha(Ui.Blood, CaptionOffAlpha + (1f - CaptionOffAlpha) * warn);
            }
            else
            {
                Color fill = engine.IsBlocking ? Ui.WithAlpha(accent, HeldAlpha)
                           : _guard.Held       ? Ui.WithAlpha(Ui.Bone, HeldAlpha * 0.5f)
                           :                     Ui.WithAlpha(Ui.Ink, BackgroundAlpha);
                _guard.Background.color = fill;
                _guard.SetFrameColour(engine.IsBlocking ? accent : Ui.WithAlpha(Ui.Bone, FrameIdleAlpha));
                _guard.Caption.color = Ui.Bone;
            }

            float pulse = 1f - ReadyPulse + ReadyPulse * Mathf.Sin(clock * ReadyPulseRate);
            for (int i = 0; i < SpellSlots; i++)
            {
                SpellDefinition spell = engine.SpellAt(i);
                if (spell == null) continue;

                bool unlocked = engine.IsSpellUnlocked(i);
                int lockState = unlocked ? 1 : 0;
                if (lockState != _shownLock[i])
                {
                    _shownLock[i] = lockState;
                    _spells[i].Detail.text = unlocked ? Cost(spell) : string.Format(LockedFormat, spell.UnlockLevel);
                }

                DrawSpell(_spells[i], unlocked, engine.CanCastSpell(i), engine.Energy / spell.Cost,
                          pulse, accent, ref _spellDeny[i], ref _spellCast[i], _spellHome[i], clock, frame);
            }

            bool hasUltimate = engine.HasUltimate;
            _ultimate.SetVisible(hasUltimate);
            // Flares once when its cost is first met, on the same condition as the chime.
            bool ultimateReady = DuelFeedback.UltimateAffordable(engine);
            if (ultimateReady && !_ultimateReady) _ultimateCast = 1f;
            _ultimateReady = ultimateReady;
            if (hasUltimate)
                DrawSpell(_ultimate, true, engine.CanCastUltimate, engine.Energy / engine.Ultimate.Cost,
                          pulse, accent, ref _ultimateDeny, ref _ultimateCast, _ultimateHome, clock, frame);
        }

        private static void DrawDodge(DuelButton button, bool canDodge, bool unblockable, float warn, Color accent)
        {
            Color frame = !canDodge   ? Ui.WithAlpha(Ui.Bone, FrameOffAlpha)
                        : unblockable ? Color.Lerp(Ui.WithAlpha(Ui.Bone, FrameIdleAlpha), Ui.Blood, warn)
                        :               Ui.WithAlpha(Ui.Bone, FrameIdleAlpha);
            button.SetFrameColour(frame);
            button.Background.color = button.Held && canDodge ? Ui.WithAlpha(accent, HeldAlpha)
                                                              : Ui.WithAlpha(Ui.Ink, BackgroundAlpha);
            button.Caption.color = canDodge ? Ui.Bone : Ui.WithAlpha(Ui.Bone, CaptionOffAlpha);
        }

        private static void DrawSpell(DuelButton button, bool unlocked, bool castable, float saved, float pulse,
                                      Color accent, ref float deny, ref float cast, Vector2 home, float clock, float frame)
        {
            if (!unlocked)
            {
                button.Background.color = Ui.WithAlpha(Ui.Ink, BackgroundAlpha);
                button.SetFrameColour(Ui.WithAlpha(Ui.Bone, FrameOffAlpha));
                button.Caption.color = Ui.WithAlpha(Ui.Bone, CaptionOffAlpha);
                button.Detail.color  = Ui.WithAlpha(Ui.Bone, CaptionOffAlpha);
                button.Fill.fillAmount = 0f;
            }
            else
            {
                // The fill shows how much of the cost is saved; full and pulsing when it can be cast.
                button.Fill.fillAmount = Mathf.Clamp01(saved);
                button.Fill.color = castable ? Ui.WithAlpha(accent, ReadyAlpha * pulse) : Ui.WithAlpha(Ui.Bone, CostFillAlpha);
                button.Background.color = Ui.WithAlpha(Ui.Ink, BackgroundAlpha);
                button.SetFrameColour(castable ? Color.Lerp(accent, Ui.Bone, cast) : Ui.WithAlpha(Ui.Bone, FrameIdleAlpha));
                button.Caption.color = castable ? Ui.Bone : Ui.Faint;
                button.Detail.color  = castable ? Ui.Bone : Ui.Faint;
            }

            if (cast > 0f) button.Background.color = Color.Lerp(button.Background.color, accent, cast);
            cast *= Mathf.Exp(-CastFlashDecay * frame);
            deny *= Mathf.Exp(-DenyDecay * frame);
            button.Rect.anchoredPosition = home + new Vector2(Mathf.Sin(clock * DenyRate) * DenyShake * deny, 0f);
        }

        private static string Cost(float cost) => Mathf.RoundToInt(cost).ToString();
        private static string Cost(SpellDefinition spell) => spell.HealthCost > 0f
            ? string.Format(HealthCostFormat, Cost(spell.Cost), Mathf.RoundToInt(spell.HealthCost * 100f))
            : Cost(spell.Cost);

        /// <summary>Energy fraction at which a cost is met, for marks on the energy bar.</summary>
        public static float CostMark(float cost) => Mathf.Clamp01(cost / GameConfig.EnergyMax);
    }
}
