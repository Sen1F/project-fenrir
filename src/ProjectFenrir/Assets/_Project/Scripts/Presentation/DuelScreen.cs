using System;
using System.Collections;
using System.Collections.Generic;
using Fenrir.Config;
using Fenrir.Duel;
using Fenrir.Run;
using Fenrir.Traits;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.InputSystem;
using UnityEngine.UI;

namespace Fenrir.Presentation
{
    /// <summary>
    /// The face-off duel. Feeds touch and key input to <see cref="DuelEngine"/>, ticks it, and
    /// draws its state. Every rule lives in the engine; this class only decides how things look.
    /// </summary>
    public sealed class DuelScreen : SliceScreen
    {
        // ── Timing ────────────────────────────────────────────────────────────
        private const float MaxTickSeconds     = 1f / 30f;   // a hitch must not swallow a telegraph
        private const float WinBeatSeconds     = 0.85f;
        private const float LossFreezeSeconds  = 0.18f;
        private const float HintSeconds        = 6f;
        private const float HintFadeSeconds    = 1.2f;
        private const float HitStopLight       = 0f;
        private const float HitStopHeavy       = 0.06f;
        private const float HitStopAbility     = 0.08f;
        private const float HitStopParry       = 0.07f;
        private const float HitStopPhase       = 0.12f;

        // ── Shake and lean ────────────────────────────────────────────────────
        private const float ShakeHitPlayer   = 34f;    // reference pixels
        private const float ShakeBlocked     = 10f;
        private const float ShakeHeavy       = 16f;
        private const float ShakeAbility     = 22f;
        private const float ShakePhase       = 40f;
        private const float ShakeSmall       = 8f;
        private const float ShakeDecay       = 9f;
        private const float ShakeFrequency   = 32f;
        private const float HitKickPixels    = 40f;
        private const float LeanShiftFraction = 0.07f;  // of screen width
        private const float LeanTiltDegrees  = 2f;
        private const float LeanFollowRate   = 22f;
        private const float LeanReturnRate   = 5f;
        private const float NudgeAmount      = 0.6f;

        // ── Flashes ───────────────────────────────────────────────────────────
        private const float FlashHitSeconds     = 0.35f;
        private const float FlashParrySeconds   = 0.25f;
        private const float FlashAbilitySeconds = 0.3f;
        private const float FlashPhaseSeconds   = 0.6f;
        private const float FlashWarnSeconds    = 0.5f;
        private const float WarnFlashAlpha      = 0.45f;
        private const float HurtEdgeDecay       = 3.5f;
        private const float HitWeightLight      = 0.45f;
        private const float HitWeightHeavy      = 1f;
        private const float HitWeightAbility    = 1.3f;

        // ── Guard, charge and counter ─────────────────────────────────────────
        private const float GuardAlpha        = 0.32f;
        private const float GuardRate         = 18f;
        private const float GuardFlashDecay   = 6f;
        private const float GuardBlockedFlash = 0.45f;
        private const float ChargeBaseScale   = 0.35f;
        private const float ChargeAlpha       = 0.55f;
        private const float ChargeReadyPulseRate = 12f;
        private const float ChargeReadyPulse  = 0.12f;
        private const float CounterDecay      = 1f / GameConfig.ParryWindowSeconds;
        private const float CounterAlpha      = 0.6f;

        // ── HUD ───────────────────────────────────────────────────────────────
        private const float GhostDelaySeconds = 0.35f;
        private const float GhostDrainRate    = 0.6f;    // fraction of the bar per second
        private const float BarTrackAlpha     = 0.18f;
        private const float HealthFillAlpha   = 0.8f;
        private const float EnergyIdleAlpha   = 0.45f;
        private const float AbilityIdleAlpha  = 0.14f;
        private const float AbilityReadyAlpha = 0.75f;
        private const float AbilityPulseRate  = 3f;
        private const float AbilityPulse      = 0.15f;
        private const float AbilityButtonSize = 210f;
        private const float AbilityIconSize   = 80f;
        private const float AbilityDenyDecay  = 8f;
        private const float AbilityDenyShake  = 12f;
        private const float AbilityDenyRate   = 60f;
        private const float ArmourFlashDecay  = 3f;
        private const int   MaxPhaseMarks     = 4;
        private const float PhaseMarkWidth    = 4f;

        // ── Effects ───────────────────────────────────────────────────────────
        private const int   SparkCount        = 40;
        private const int   StreakCount       = 10;
        private const float SparkSize         = 46f;
        private const float SparkLife         = 0.45f;
        private const float SparkSpeed        = 900f;
        private const float SparkDrag         = 3.5f;
        private const float EmberRise         = 260f;
        private const float EmberLife         = 1.1f;
        private const float StreakLength      = 900f;
        private const float StreakThickness   = 150f;
        private const float StreakLife        = 0.22f;
        private const float StreakTravel      = 220f;
        private const float StreakStartWidth  = 0.3f;
        private const float StreakTiltDegrees = 24f;
        private const float DodgeStreakLife   = 0.28f;
        private const float DodgeStreakTravel = 520f;
        private const float SideX             = 0.24f;   // fraction from the screen edge where side strikes land
        private const float StrikeY           = 0.5f;
        private const float GuardSparkY       = 0.24f;
        private const float DodgeStreakAlpha  = 0.7f;
        private const float CounterStreakScale = 1.1f;
        private const float VerticalDegrees   = 90f;
        private const float StreakDrop        = 0.5f;    // player slashes fall as they cross
        private const float StreakThinning    = 0.6f;
        private const float SparkShrink       = 0.5f;
        private const float EmberSpread       = 4f;      // multiples of SparkSize
        private const float EmberLift         = 0.3f;    // starting share of EmberRise
        private const int   SparksBlocked     = 8;
        private const int   SparksParry       = 16;
        private const int   SparksCounter     = 14;
        private const int   SparksHitBase     = 6;
        private const int   SparksHitPerWeight = 10;
        private const int   SparksDeath       = 10;
        private const int   SparksArmour      = 18;
        private const int   EmbersDeath       = 18;
        private const int   EmbersPhase       = 14;
        private const float BurstBlocked      = 0.6f;
        private const float BurstParry        = 1.2f;
        private const float BurstDeath        = 1.3f;
        private const float BurstArmour       = 1.4f;
        private const float ArmourFrameAlpha  = 0.6f;
        private const float AbilityIconIdleAlpha = 0.28f;
        private const float PhaseMarkOverhang = 0.6f;    // marks stand proud of the bar, as a fraction of its height
        private const float ViewSeedSpacing   = Mathf.PI * 0.5f;   // pack members breathe out of step

        private static readonly Color DullSpark = new Color(0.62f, 0.58f, 0.55f, 1f);

        private const string TouchHint = "Tap to strike  ·  hold for heavy  ·  swipe left or right to dodge  ·  swipe up and hold to block  ·  swipe down to counter";
        private const string KeyHint   = "J strike  ·  hold K heavy  ·  A / D dodge  ·  hold W block  ·  S counter  ·  L ability";

        private sealed class Spark
        {
            public Image Image;
            public RectTransform Rect;
            public Vector2 Position, Velocity;
            public float Age, Life, Size, Rise;
            public Color Colour;
            public bool Live;
        }

        private sealed class Streak
        {
            public Image Image;
            public RectTransform Rect;
            public Vector2 From, To;
            public float Age, Life, Scale;
            public Color Colour;
            public bool Live;
        }

        // ── Widgets ───────────────────────────────────────────────────────────
        private RectTransform _stage;
        private RectTransform _enemyLayer;
        private RectTransform _cueLayer;
        private RectTransform _fxLayer;
        private readonly List<DuelEnemyView> _views = new();
        private readonly Spark[]  _sparks  = new Spark[SparkCount];
        private readonly Streak[] _streaks = new Streak[StreakCount];
        private int _nextSpark, _nextStreak;

        private Image _guard;
        private Image _counter;
        private Image _chargeGlow;
        private Image _chargeFill;
        private readonly Image[] _hurtEdges = new Image[3];
        private readonly float[] _hurt = new float[3];

        private Image _health, _healthGhost, _energy;
        private RectTransform _abilityRect;
        private Image _ability, _abilityIcon;
        private Text  _enemyName;
        private Image _enemyHealth, _enemyGhost;
        private RectTransform _enemyBar;
        private Image _armourFrame;
        private Text  _armourLabel;
        private readonly Image[] _phaseMarks = new Image[MaxPhaseMarks];
        private Text  _hint;
        private DuelGesturePad _pad;

        // ── Fight state ───────────────────────────────────────────────────────
        private DuelEngine _engine;
        private DuelEngine _subscribed;
        private Action<DuelEvent> _onEvent;
        private Action<DuelResult> _onFinished;
        private bool  _showHints;
        private bool  _deciding;      // outcome reached, finish pending
        private bool  _fired;
        private bool  _frozen;
        private bool  _blockSent;
        private bool  _touchBlock;
        private float _clock;
        private float _hitStop;
        private float _shake;
        private Vector2 _kick;
        private float _lean, _leanImpulse;
        private float _guardLevel, _guardFlash;
        private float _counterLevel;
        private float _ghostHp, _ghostHold;
        private float _enemyGhostFraction, _enemyGhostHold;
        private float _abilityDeny;
        private float _armourFlash;
        private float _hintAge;
        private int   _shownFront = -1;
        private bool  _armourShown;

        // ── Public entry ──────────────────────────────────────────────────────

        public void Begin(RunNode node, DuelSetup setup, bool showHints, Action<BehaviorEvent> emit,
                          Action<DuelResult> onFinished)
        {
            Unsubscribe();
            _engine     = new DuelEngine(setup, emit);
            _onFinished = onFinished;
            _showHints  = showHints;
            ResetFight();
            App.Present(this);
        }

        // ── Screen lifecycle ──────────────────────────────────────────────────

        protected override void Build()
        {
            _onEvent = HandleEvent;

            _stage      = Ui.Rect(Root, "Stage");
            _enemyLayer = Ui.Rect(_stage, "Enemies");
            _cueLayer   = Ui.Rect(_stage, "Cues");
            _fxLayer    = Ui.Rect(_stage, "Fx");

            for (int i = 0; i < _hurtEdges.Length; i++)
            {
                _hurtEdges[i] = Ui.Solid(Root, "Hurt" + i, Ui.Clear);
                _hurtEdges[i].sprite = Art.Get("glow_soft");
            }
            Ui.Anchor(_hurtEdges[0].rectTransform, -0.15f, -0.05f, 0.15f, 1.05f);
            Ui.Anchor(_hurtEdges[1].rectTransform, 0.15f, -0.3f, 0.85f, 0.25f);
            Ui.Anchor(_hurtEdges[2].rectTransform, 0.85f, -0.05f, 1.15f, 1.05f);

            _guard = Ui.Solid(Root, "Guard", Ui.Clear);
            _guard.sprite = Art.Get("glow_soft");
            Ui.Anchor(_guard.rectTransform, 0.08f, -0.38f, 0.92f, 0.32f);

            _counter = Ui.Solid(Root, "Counter", Ui.Clear);
            _counter.sprite = Art.Get("glow_soft");
            Ui.Anchor(_counter.rectTransform, 0.3f, -0.12f, 0.7f, 0.16f);

            for (int i = 0; i < SparkCount; i++)
            {
                Image image = Ui.Picture(_fxLayer, "Spark", Art.Get("glow_soft"), Ui.Clear);
                image.rectTransform.anchorMin = image.rectTransform.anchorMax = new Vector2(0.5f, 0.5f);
                image.gameObject.SetActive(false);
                _sparks[i] = new Spark { Image = image, Rect = image.rectTransform };
            }
            for (int i = 0; i < StreakCount; i++)
            {
                Image image = Ui.Picture(_fxLayer, "Streak", Art.Get("slash"), Ui.Clear);
                image.preserveAspect = false;
                RectTransform rect = image.rectTransform;
                rect.anchorMin = rect.anchorMax = new Vector2(0.5f, 0.5f);
                rect.sizeDelta = new Vector2(StreakLength, StreakThickness);
                image.gameObject.SetActive(false);
                _streaks[i] = new Streak { Image = image, Rect = rect };
            }

            BuildHud();

            // Behind the ability button so uGUI routes presses on the button to the button.
            _pad = DuelGesturePad.Create(Root);
            _pad.Pressed     += OnPadPressed;
            _pad.Released    += OnPadReleased;
            _pad.SwipedLeft  += OnPadLeft;
            _pad.SwipedRight += OnPadRight;
            _pad.SwipedUp    += OnPadUp;
            _pad.BlockEnded  += OnPadBlockEnded;
            _pad.SwipedDown  += OnPadDown;

            BuildAbilityButton();
        }

        private void BuildHud()
        {
            _healthGhost = Bar(Root, "Health", 0.06f, 0.115f, 0.27f, 0.13f, Ui.Blood, out _health);
            _health.color = Ui.WithAlpha(Ui.Bone, HealthFillAlpha);
            Bar(Root, "Energy", 0.06f, 0.09f, 0.2f, 0.1f, Ui.Clear, out _energy);

            _enemyName = Ui.Label(Root, "EnemyName", "", Ui.SmallSize, Ui.Faint);
            Ui.Anchor(_enemyName.rectTransform, 0.3f, 0.9f, 0.7f, 0.945f);

            _armourFrame = Ui.Solid(Root, "ArmourFrame", Ui.Clear);
            Ui.Anchor(_armourFrame.rectTransform, 0.375f, 0.874f, 0.625f, 0.894f);

            _enemyGhost = Bar(Root, "EnemyHealth", 0.38f, 0.879f, 0.62f, 0.889f, Ui.Blood, out _enemyHealth);
            _enemyHealth.color = Ui.WithAlpha(Ui.Ember, HealthFillAlpha);
            _enemyBar = (RectTransform)_enemyGhost.transform.parent;

            for (int i = 0; i < MaxPhaseMarks; i++)
            {
                _phaseMarks[i] = Ui.Solid(_enemyBar, "PhaseMark", Ui.Bone);
                _phaseMarks[i].gameObject.SetActive(false);
            }

            _armourLabel = Ui.Label(Root, "ArmourLabel", "Ash Armour", Ui.SmallSize, Ui.Ash);
            Ui.Anchor(_armourLabel.rectTransform, 0.3f, 0.835f, 0.7f, 0.872f);

            _hint = Ui.Label(Root, "Hint", "", Ui.SmallSize, Ui.Clear);
            Ui.Anchor(_hint.rectTransform, 0.12f, 0.145f, 0.88f, 0.19f);

            _chargeGlow = Ui.Picture(Root, "Charge", Art.Get("glow_soft"), Ui.Clear);
            Ui.Anchor(_chargeGlow.rectTransform, 0.44f, 0.02f, 0.56f, 0.24f);
            Bar(Root, "ChargeBar", 0.45f, 0.07f, 0.55f, 0.078f, Ui.Clear, out _chargeFill);
        }

        private void BuildAbilityButton()
        {
            _abilityRect = Ui.Rect(Root, "Ability");
            _abilityRect.anchorMin = _abilityRect.anchorMax = new Vector2(0.885f, 0.2f);
            _abilityRect.sizeDelta = new Vector2(AbilityButtonSize, AbilityButtonSize);
            _ability = _abilityRect.gameObject.AddComponent<Image>();
            _ability.sprite = Art.Get("glow_soft");
            _ability.color = Ui.Clear;
            _ability.raycastTarget = true;

            _abilityIcon = Ui.Picture(_abilityRect, "Icon", Art.Get("ember"), Ui.Clear);
            RectTransform icon = _abilityIcon.rectTransform;
            icon.anchorMin = icon.anchorMax = new Vector2(0.5f, 0.5f);
            icon.sizeDelta = new Vector2(AbilityIconSize, AbilityIconSize);

            // Fires on touch-down: waiting for release would make the ability feel late.
            var trigger = _abilityRect.gameObject.AddComponent<EventTrigger>();
            var entry = new EventTrigger.Entry { eventID = EventTriggerType.PointerDown };
            entry.callback.AddListener(_ => OnAbilityPressed());
            trigger.triggers.Add(entry);
        }

        /// <summary>A track with a ghost and a fill, both filled horizontally. Returns the ghost.</summary>
        private static Image Bar(Transform parent, string name, float xMin, float yMin, float xMax, float yMax,
                                 Color ghostColour, out Image fill)
        {
            Image track = Ui.Solid(parent, name, Ui.WithAlpha(Ui.Ash, BarTrackAlpha));
            Ui.Anchor(track.rectTransform, xMin, yMin, xMax, yMax);
            Image ghost = Filled(track.transform, "Ghost", ghostColour);
            fill = Filled(track.transform, "Fill", Ui.Bone);
            return ghost;
        }

        private static Image Filled(Transform parent, string name, Color colour)
        {
            Image image = Ui.Solid(parent, name, colour);
            image.sprite = Art.White;
            image.type = Image.Type.Filled;
            image.fillMethod = Image.FillMethod.Horizontal;
            image.fillOrigin = (int)Image.OriginHorizontal.Left;
            image.fillAmount = 1f;
            return image;
        }

        protected internal override void OnShown()
        {
            if (_engine != null && _subscribed != _engine)
            {
                _engine.OnEvent += _onEvent;
                _subscribed = _engine;
            }
        }

        protected internal override void OnHidden()
        {
            if (_engine != null)
            {
                _engine.SetBlock(false);
                _engine.AttackCancel();
            }
            _blockSent  = false;
            _touchBlock = false;
            _pad.ResetGesture();
            Unsubscribe();
        }

        private void Unsubscribe()
        {
            if (_subscribed != null) _subscribed.OnEvent -= _onEvent;
            _subscribed = null;
        }

        private void ResetFight()
        {
            _deciding = _fired = _frozen = false;
            _blockSent = _touchBlock = false;
            _clock = _hitStop = _shake = 0f;
            _kick = Vector2.zero;
            _lean = _leanImpulse = 0f;
            _guardLevel = _guardFlash = _counterLevel = 0f;
            _abilityDeny = _armourFlash = 0f;
            _hintAge = 0f;
            _ghostHp = _engine.PlayerHp;
            _ghostHold = 0f;
            for (int i = 0; i < _hurt.Length; i++) _hurt[i] = 0f;
            _pad.ResetGesture();

            _stage.anchoredPosition = Vector2.zero;
            _enemyLayer.anchoredPosition = Vector2.zero;
            _enemyLayer.localEulerAngles = Vector3.zero;

            foreach (Spark spark in _sparks) { spark.Live = false; spark.Image.gameObject.SetActive(false); }
            foreach (Streak streak in _streaks) { streak.Live = false; streak.Image.gameObject.SetActive(false); }

            IReadOnlyList<DuelEnemy> enemies = _engine.Enemies;
            while (_views.Count < enemies.Count) _views.Add(new DuelEnemyView(_enemyLayer, _cueLayer, _views.Count));

            Vector2 size = LayerSize();
            int back = 1;
            for (int i = 0; i < _views.Count; i++)
            {
                if (i >= enemies.Count) { _views[i].Unbind(); continue; }
                int rank = i == _engine.FrontIndex ? 0 : back++;
                _views[i].Bind(enemies[i], rank, i * ViewSeedSpacing, size.x, size.y);
            }
            OrderViews();

            _hint.text = Application.isMobilePlatform ? TouchHint : KeyHint;
            _hint.color = Ui.Clear;
            _shownFront = -1;
            RefreshFrontHud();
        }

        // ── Frame ─────────────────────────────────────────────────────────────

        private void Update()
        {
            if (_engine == null) return;

            float frame = Time.deltaTime;
            if (_engine.Outcome == DuelOutcome.Ongoing)
            {
                ReadKeys();
                if (_hitStop > 0f) _hitStop -= frame;
                else               _engine.Tick(Mathf.Min(frame, MaxTickSeconds));
            }

            if (_engine.Outcome != DuelOutcome.Ongoing && !_deciding) Decide();

            float animDt = _frozen || _hitStop > 0f ? 0f : frame;
            _clock += animDt;
            Draw(frame, animDt);
        }

        private void Decide()
        {
            _deciding = true;
            _engine.SetBlock(false);
            _engine.AttackCancel();
            _pad.ResetGesture();
            _touchBlock = _blockSent = false;

            if (_engine.Outcome == DuelOutcome.Won)
            {
                StartCoroutine(FinishAfter(WinBeatSeconds));
            }
            else
            {
                _frozen = true;
                StartCoroutine(FinishAfter(LossFreezeSeconds));
            }
        }

        private IEnumerator FinishAfter(float seconds)
        {
            yield return Fx.Wait(seconds);
            if (_fired) yield break;
            _fired = true;
            _onFinished?.Invoke(_engine.Result);
        }

        private bool InputLive => _engine != null && !_deciding && _engine.Outcome == DuelOutcome.Ongoing;

        private void ReadKeys()
        {
            Keyboard keys = Keyboard.current;
            bool keyBlock = false;
            if (keys != null)
            {
                if (keys.jKey.wasPressedThisFrame)  _engine.Jab();
                if (keys.kKey.wasPressedThisFrame)  _engine.AttackPress();
                if (keys.kKey.wasReleasedThisFrame) _engine.AttackRelease();
                if (keys.aKey.wasPressedThisFrame)  _engine.Dodge(StrikeSide.Left);
                if (keys.dKey.wasPressedThisFrame)  _engine.Dodge(StrikeSide.Right);
                if (keys.sKey.wasPressedThisFrame)  _engine.Slash(SlashDirection.Up);
                if (keys.lKey.wasPressedThisFrame)  TryAbility();
                keyBlock = keys.wKey.isPressed;
            }

            bool block = keyBlock || _touchBlock;
            if (block != _blockSent)
            {
                _blockSent = block;
                _engine.SetBlock(block);
            }
        }

        // ── Touch ─────────────────────────────────────────────────────────────

        private void OnPadPressed()  { if (InputLive) _engine.AttackPress(); }
        // Interim mapping until the screen is rebuilt for the new input: a short press is a jab.
        private void OnPadReleased()
        {
            if (!InputLive) return;
            if (_engine.IsChargeReady) { _engine.AttackRelease(); return; }
            _engine.AttackCancel();
            _engine.Jab();
        }
        private void OnPadLeft()     { if (CancelForSwipe()) _engine.Dodge(StrikeSide.Left); }
        private void OnPadRight()    { if (CancelForSwipe()) _engine.Dodge(StrikeSide.Right); }
        private void OnPadDown()     { if (CancelForSwipe()) _engine.Slash(SlashDirection.Up); }
        private void OnPadUp()       { if (CancelForSwipe()) _touchBlock = true; }
        private void OnPadBlockEnded() => _touchBlock = false;

        /// <summary>A swipe began as a press; drop the charge it started.</summary>
        private bool CancelForSwipe()
        {
            if (!InputLive) return false;
            _engine.AttackCancel();
            return true;
        }

        private void OnAbilityPressed()
        {
            if (InputLive) TryAbility();
        }

        private void TryAbility()
        {
            if (!_engine.CastSpell(0)) _abilityDeny = 1f;
        }

        // ── Events ────────────────────────────────────────────────────────────

        private void HandleEvent(DuelEvent e)
        {
            DuelEnemyView view = e.Enemy >= 0 && e.Enemy < _views.Count ? _views[e.Enemy] : null;
            Color accent = App.Accent;

            switch (e.Type)
            {
                case DuelEventType.TelegraphStarted:
                    view?.OnTelegraph(e.Side, e.Flag, _engine.Enemies[e.Enemy].CurrentStrike.Projectile);
                    if (e.Flag) BackdropFlash(Ui.WithAlpha(Ui.Blood, WarnFlashAlpha), FlashWarnSeconds);
                    break;

                case DuelEventType.StrikeDodged:
                {
                    view?.Lunge();
                    // The blow cuts through the space the player just left.
                    Vector2 at = SidePoint(e.Side);
                    float dir = e.Side == StrikeSide.Right ? -1f : 1f;
                    SpawnStreak(at - new Vector2(dir * DodgeStreakTravel * StreakDrop, 0f),
                                at + new Vector2(dir * DodgeStreakTravel * StreakDrop, 0f),
                                dir * StreakTiltDegrees, 1f, Ui.WithAlpha(Ui.Ember, DodgeStreakAlpha), DodgeStreakLife);
                    break;
                }

                case DuelEventType.StrikeBlocked:
                    view?.Lunge();
                    _guardFlash = Mathf.Max(_guardFlash, GuardBlockedFlash);
                    Shake(ShakeBlocked, e.Side);
                    Burst(GuardPoint(e.Side), DullSpark, SparksBlocked, BurstBlocked);
                    _ghostHold = GhostDelaySeconds;
                    break;

                case DuelEventType.StrikePerfectBlocked:
                    view?.Recoil();
                    _guardFlash = 1f;
                    _hitStop = Mathf.Max(_hitStop, HitStopParry);
                    BackdropFlash(accent, FlashParrySeconds);
                    Shake(ShakeSmall, e.Side);
                    Burst(GuardPoint(e.Side), accent, SparksParry, BurstParry);
                    break;

                case DuelEventType.StrikeParried:
                    view?.Recoil();
                    _counterLevel = 1f;
                    _hitStop = Mathf.Max(_hitStop, HitStopParry);
                    BackdropFlash(accent, FlashParrySeconds);
                    Shake(ShakeSmall, e.Side);
                    if (view != null)
                    {
                        Vector2 c = EnemyCentre(view);
                        SpawnStreak(c + new Vector2(0f, -StreakTravel), c + new Vector2(0f, StreakTravel),
                                    VerticalDegrees, CounterStreakScale, accent, StreakLife);
                        Burst(c, accent, SparksCounter, CounterStreakScale);
                    }
                    break;

                case DuelEventType.StrikeHitPlayer:
                {
                    view?.Lunge();
                    BackdropFlash(Ui.Blood, FlashHitSeconds);
                    Shake(ShakeHitPlayer, e.Side);
                    _hurt[(int)e.Side] = 1f;
                    _ghostHold = GhostDelaySeconds;
                    break;
                }

                case DuelEventType.PlayerJabHit:
                case DuelEventType.PlayerSlashHit:
                    PlayerHit(view, HitWeightLight, Ui.Bone, 0f, HitStopLight);
                    break;
                case DuelEventType.PlayerHeavyHit:
                    PlayerHit(view, HitWeightHeavy, Ui.Bone, ShakeHeavy, HitStopHeavy);
                    break;
                case DuelEventType.PlayerSpellHit:
                    PlayerHit(view, HitWeightAbility, accent, ShakeAbility, HitStopAbility);
                    BackdropFlash(accent, FlashAbilitySeconds);
                    break;

                case DuelEventType.PlayerDodged:
                {
                    float away = -DuelEnemyView.SideSign(e.Side);
                    _leanImpulse = away;
                    App.Backdrop?.Nudge(new Vector2(away * NudgeAmount, 0f));
                    break;
                }

                case DuelEventType.EnemyStaggered:
                    Shake(ShakeSmall, StrikeSide.Center);
                    break;

                case DuelEventType.EnemyStunned:
                    view?.Flash(HitWeightLight);
                    break;

                case DuelEventType.EnemyDied:
                    if (view != null)
                    {
                        view.Die();
                        Vector2 c = EnemyCentre(view);
                        Embers(c, Ui.Ember, EmbersDeath);
                        Burst(c, Ui.Ember, SparksDeath, BurstDeath);
                    }
                    Shake(ShakeHeavy, StrikeSide.Center);
                    break;

                case DuelEventType.FrontChanged:
                    RefreshFrontHud();
                    break;

                case DuelEventType.PhaseChanged:
                    view?.Pulse();
                    _hitStop = Mathf.Max(_hitStop, HitStopPhase);
                    BackdropFlash(Ui.Ember, FlashPhaseSeconds);
                    Shake(ShakePhase, StrikeSide.Center);
                    if (view != null) Embers(EnemyCentre(view), Ui.Ember, EmbersPhase);
                    break;

                case DuelEventType.ArmourBroken:
                    view?.Flash(1f);
                    _armourFlash = 1f;
                    Shake(ShakeHeavy, StrikeSide.Center);
                    if (view != null) Burst(EnemyCentre(view), DullSpark, SparksArmour, BurstArmour);
                    break;

                // ChargeStarted is drawn from IsCharging; PlayerDied and Won through Outcome.
            }
        }

        private void PlayerHit(DuelEnemyView view, float weight, Color colour, float shake, float hitStop)
        {
            if (view == null) return;

            // Alternate slash direction so repeated strikes do not look identical.
            float dir = (_nextStreak & 1) == 0 ? 1f : -1f;
            view.Flinch(weight, dir);
            Vector2 c = EnemyCentre(view);
            Vector2 travel = new Vector2(StreakTravel * dir, -StreakTravel * StreakDrop);
            SpawnStreak(c - travel, c + travel, -dir * StreakTiltDegrees, weight, colour, StreakLife);
            if (weight > HitWeightHeavy)
                SpawnStreak(c - new Vector2(-travel.x, travel.y), c + new Vector2(-travel.x, travel.y),
                            dir * StreakTiltDegrees, weight, colour, StreakLife);
            Burst(c, colour, SparksHitBase + Mathf.RoundToInt(SparksHitPerWeight * weight), weight);
            if (shake > 0f) Shake(shake, StrikeSide.Center);
            _hitStop = Mathf.Max(_hitStop, hitStop);
            _enemyGhostHold = GhostDelaySeconds;
        }

        private void BackdropFlash(Color colour, float seconds) => App.Backdrop?.Flash(colour, seconds);

        // ── Drawing ───────────────────────────────────────────────────────────

        private void Draw(float frame, float animDt)
        {
            Vector2 size = LayerSize();

            // Lean: shift the world opposite the dodge, then ease back.
            _lean += (_leanImpulse - _lean) * (1f - Mathf.Exp(-LeanFollowRate * animDt));
            _leanImpulse *= Mathf.Exp(-LeanReturnRate * animDt);
            _enemyLayer.anchoredPosition = new Vector2(_lean * LeanShiftFraction * size.x, 0f);
            _enemyLayer.localEulerAngles = new Vector3(0f, 0f, -_lean * LeanTiltDegrees);

            UpdateRanks();
            for (int i = 0; i < _views.Count; i++)
                if (_views[i].Bound) _views[i].Draw(animDt, _clock, size.x, size.y);

            // Shake keeps running through a hit-stop so the impact still reads.
            _shake *= Mathf.Exp(-ShakeDecay * frame);
            _kick  *= Mathf.Exp(-ShakeDecay * frame);
            float t = Time.unscaledTime * ShakeFrequency;
            Vector2 jitter = new Vector2(Mathf.PerlinNoise(t, 0f) - 0.5f, Mathf.PerlinNoise(0f, t) - 0.5f) * (2f * _shake);
            _stage.anchoredPosition = jitter + _kick;

            DrawFx(frame);
            DrawPlayerFeedback(frame);
            DrawHud(frame);
        }

        private void UpdateRanks()
        {
            int front = _engine.FrontIndex;
            int back = 1;
            bool changed = false;
            IReadOnlyList<DuelEnemy> enemies = _engine.Enemies;
            for (int i = 0; i < enemies.Count && i < _views.Count; i++)
            {
                int rank;
                if (i == front)              rank = 0;
                else if (enemies[i].IsDead)  rank = _views[i].Rank;   // fades where it stood
                else                         rank = back++;
                if (rank != _views[i].Rank) { _views[i].SetRank(rank); changed = true; }
            }
            if (changed) OrderViews();
        }

        /// <summary>Front drawn last, so it overlaps the pack behind it.</summary>
        private void OrderViews()
        {
            int deepest = 0;
            for (int i = 0; i < _views.Count; i++)
                if (_views[i].Bound && _views[i].Rank > deepest) deepest = _views[i].Rank;

            for (int rank = deepest; rank >= 0; rank--)
                for (int i = 0; i < _views.Count; i++)
                    if (_views[i].Bound && _views[i].Rank == rank) _views[i].Root.SetAsLastSibling();
        }

        private void DrawPlayerFeedback(float frame)
        {
            Color accent = App.Accent;

            float guardTarget = _engine.IsBlocking ? 1f : 0f;
            _guardLevel += (guardTarget - _guardLevel) * (1f - Mathf.Exp(-GuardRate * frame));
            _guardFlash *= Mathf.Exp(-GuardFlashDecay * frame);
            _guard.color = Ui.WithAlpha(accent, Mathf.Clamp01(_guardLevel * GuardAlpha + _guardFlash * _guardLevel));

            _counterLevel = Mathf.Max(0f, _counterLevel - CounterDecay * frame);
            _counter.color = Ui.WithAlpha(accent, _counterLevel * CounterAlpha);

            for (int i = 0; i < _hurtEdges.Length; i++)
            {
                _hurt[i] *= Mathf.Exp(-HurtEdgeDecay * frame);
                _hurtEdges[i].color = Ui.WithAlpha(Ui.Blood, _hurt[i]);
            }

            if (_engine.IsCharging)
            {
                float p = _engine.ChargeProgress;
                bool ready = _engine.IsChargeReady;
                float scale = Mathf.Lerp(ChargeBaseScale, 1f, p);
                if (ready) scale *= 1f + ChargeReadyPulse * Mathf.Sin(_clock * ChargeReadyPulseRate);
                _chargeGlow.rectTransform.localScale = new Vector3(scale, scale, 1f);
                _chargeGlow.color = ready ? Ui.WithAlpha(accent, 1f) : Ui.WithAlpha(Ui.Bone, ChargeAlpha * p);
                _chargeFill.fillAmount = p;
                _chargeFill.color = ready ? accent : Ui.WithAlpha(Ui.Bone, ChargeAlpha);
            }
            else if (_chargeGlow.color.a > 0f)
            {
                _chargeGlow.color = Ui.Clear;
                _chargeFill.color = Ui.Clear;
            }
        }

        private void DrawHud(float frame)
        {
            Color accent = App.Accent;

            float hp = _engine.PlayerHp / _engine.PlayerMaxHp;
            _health.fillAmount = hp;
            _ghostHold -= frame;
            if (_ghostHold <= 0f) _ghostHp = Mathf.MoveTowards(_ghostHp, _engine.PlayerHp, GhostDrainRate * _engine.PlayerMaxHp * frame);
            if (_ghostHp < _engine.PlayerHp) _ghostHp = _engine.PlayerHp;
            _healthGhost.fillAmount = _ghostHp / _engine.PlayerMaxHp;

            bool ready = _engine.CanCastSpell(0);
            _energy.fillAmount = _engine.Energy / GameConfig.EnergyMax;
            _energy.color = ready ? accent : Ui.WithAlpha(Ui.Bone, EnergyIdleAlpha);

            float pulse = ready ? 1f - AbilityPulse + AbilityPulse * Mathf.Sin(_clock * AbilityPulseRate) : 1f;
            _ability.color = ready ? Ui.WithAlpha(accent, AbilityReadyAlpha * pulse) : Ui.WithAlpha(Ui.Ash, AbilityIdleAlpha);
            _abilityIcon.color = ready ? Ui.WithAlpha(Ui.Bone, pulse) : Ui.WithAlpha(Ui.Ash, AbilityIconIdleAlpha);
            _abilityDeny *= Mathf.Exp(-AbilityDenyDecay * frame);
            _abilityRect.anchoredPosition = new Vector2(Mathf.Sin(_clock * AbilityDenyRate) * AbilityDenyShake * _abilityDeny, 0f);

            DuelEnemy front = _engine.Front;
            if (front != null)
            {
                if (_engine.FrontIndex != _shownFront) RefreshFrontHud();
                float fraction = Mathf.Clamp01(front.HpFraction);
                _enemyHealth.fillAmount = fraction;
                _enemyGhostHold -= frame;
                if (_enemyGhostHold <= 0f) _enemyGhostFraction = Mathf.MoveTowards(_enemyGhostFraction, fraction, GhostDrainRate * frame);
                if (_enemyGhostFraction < fraction) _enemyGhostFraction = fraction;
                _enemyGhost.fillAmount = _enemyGhostFraction;

                bool armour = front.ArmourActive;
                if (armour != _armourShown)
                {
                    _armourShown = armour;
                    _armourLabel.gameObject.SetActive(armour);
                }
                _armourFlash *= Mathf.Exp(-ArmourFlashDecay * frame);
                Color frame0 = armour ? Ui.WithAlpha(Ui.Ash, ArmourFrameAlpha) : Ui.Clear;
                _armourFrame.color = Color.Lerp(frame0, Ui.Bone, _armourFlash);
            }

            if (_showHints && _hintAge < HintSeconds + HintFadeSeconds)
            {
                _hintAge += frame;
                float fade = _hintAge < HintSeconds ? 1f : 1f - (_hintAge - HintSeconds) / HintFadeSeconds;
                _hint.color = Ui.WithAlpha(Ui.Faint, Ui.Faint.a * Mathf.Clamp01(fade));
            }
        }

        private void RefreshFrontHud()
        {
            DuelEnemy front = _engine.Front;
            _shownFront = _engine.FrontIndex;
            if (front == null) return;

            _enemyName.text = front.Definition.DisplayName;
            _enemyGhostFraction = Mathf.Clamp01(front.HpFraction);
            _enemyGhostHold = 0f;
            _armourShown = front.ArmourActive;
            _armourLabel.gameObject.SetActive(_armourShown);

            EnemyPhase[] phases = front.Definition.Phases;
            int mark = 0;
            for (int i = 0; i < phases.Length && mark < MaxPhaseMarks; i++)
            {
                if (phases[i].HealthThreshold >= 1f) continue;
                Image image = _phaseMarks[mark++];
                RectTransform rect = image.rectTransform;
                rect.anchorMin = new Vector2(phases[i].HealthThreshold, -PhaseMarkOverhang);
                rect.anchorMax = new Vector2(phases[i].HealthThreshold, 1f + PhaseMarkOverhang);
                rect.sizeDelta = new Vector2(PhaseMarkWidth, 0f);
                rect.anchoredPosition = Vector2.zero;
                image.color = Ui.Faint;
                image.gameObject.SetActive(true);
            }
            for (; mark < MaxPhaseMarks; mark++) _phaseMarks[mark].gameObject.SetActive(false);
        }

        // ── Effects ───────────────────────────────────────────────────────────

        private void DrawFx(float frame)
        {
            for (int i = 0; i < _sparks.Length; i++)
            {
                Spark s = _sparks[i];
                if (!s.Live) continue;
                s.Age += frame;
                if (s.Age >= s.Life) { s.Live = false; s.Image.gameObject.SetActive(false); continue; }

                float t = s.Age / s.Life;
                s.Velocity *= Mathf.Exp(-SparkDrag * frame);
                s.Velocity.y += s.Rise * frame;
                s.Position += s.Velocity * frame;
                s.Rect.anchoredPosition = s.Position;
                float size = s.Size * (1f - t * SparkShrink);
                s.Rect.sizeDelta = new Vector2(size, size);
                s.Image.color = Ui.WithAlpha(s.Colour, 1f - t);
            }

            for (int i = 0; i < _streaks.Length; i++)
            {
                Streak s = _streaks[i];
                if (!s.Live) continue;
                s.Age += frame;
                if (s.Age >= s.Life) { s.Live = false; s.Image.gameObject.SetActive(false); continue; }

                float t = s.Age / s.Life;
                s.Rect.anchoredPosition = Vector2.LerpUnclamped(s.From, s.To, Fx.EaseOut(t));
                float width = Mathf.Lerp(StreakStartWidth, 1f, Fx.EaseOut(Mathf.Clamp01(t * 2f)));
                s.Rect.localScale = new Vector3(width * s.Scale, s.Scale * (1f - t * StreakThinning), 1f);
                s.Image.color = Ui.WithAlpha(s.Colour, s.Colour.a * (1f - Fx.EaseIn(t)));
            }
        }

        private void SpawnStreak(Vector2 from, Vector2 to, float degrees, float scale, Color colour, float life)
        {
            Streak s = _streaks[_nextStreak];
            _nextStreak = (_nextStreak + 1) % _streaks.Length;
            s.From = from; s.To = to; s.Age = 0f; s.Life = life; s.Scale = scale; s.Colour = colour; s.Live = true;
            s.Rect.localEulerAngles = new Vector3(0f, 0f, degrees);
            s.Rect.anchoredPosition = from;
            s.Image.gameObject.SetActive(true);
            s.Rect.SetAsLastSibling();
        }

        private void Burst(Vector2 at, Color colour, int count, float strength)
        {
            for (int i = 0; i < count; i++)
            {
                Vector2 dir = UnityEngine.Random.insideUnitCircle.normalized;
                float speed = SparkSpeed * strength * UnityEngine.Random.Range(0.35f, 1f);
                EmitSpark(at, dir * speed, colour, SparkLife * UnityEngine.Random.Range(0.6f, 1f),
                          SparkSize * UnityEngine.Random.Range(0.5f, 1f), 0f);
            }
        }

        /// <summary>Slow rising embers: an enemy dissolving or a boss flaring.</summary>
        private void Embers(Vector2 at, Color colour, int count)
        {
            for (int i = 0; i < count; i++)
            {
                Vector2 offset = UnityEngine.Random.insideUnitCircle * (SparkSize * EmberSpread);
                Vector2 drift = new Vector2(UnityEngine.Random.Range(-1f, 1f) * SparkSize, EmberRise * EmberLift);
                EmitSpark(at + offset, drift, colour, EmberLife * UnityEngine.Random.Range(0.6f, 1f),
                          SparkSize * UnityEngine.Random.Range(0.4f, 0.9f), EmberRise);
            }
        }

        private void EmitSpark(Vector2 at, Vector2 velocity, Color colour, float life, float size, float rise)
        {
            Spark s = _sparks[_nextSpark];
            _nextSpark = (_nextSpark + 1) % _sparks.Length;
            s.Position = at; s.Velocity = velocity; s.Colour = colour; s.Life = life; s.Size = size;
            s.Rise = rise; s.Age = 0f; s.Live = true;
            s.Rect.anchoredPosition = at;
            s.Rect.sizeDelta = new Vector2(size, size);
            s.Image.color = colour;
            s.Image.gameObject.SetActive(true);
        }

        private void Shake(float amount, StrikeSide from)
        {
            _shake = Mathf.Max(_shake, amount);
            // A blow from one side knocks the view toward the other.
            _kick += new Vector2(-DuelEnemyView.SideSign(from) * HitKickPixels * amount / ShakeHitPlayer, 0f);
        }

        // ── Geometry, in fx-layer coordinates (origin at screen centre) ───────

        private Vector2 LayerSize()
        {
            Rect rect = _stage.rect;
            return new Vector2(rect.width, rect.height);
        }

        private Vector2 EnemyCentre(DuelEnemyView view)
            => view.Centre(LayerSize().y) + _enemyLayer.anchoredPosition;

        private Vector2 SidePoint(StrikeSide side)
        {
            Vector2 size = LayerSize();
            float x = side == StrikeSide.Left ? SideX : side == StrikeSide.Right ? 1f - SideX : 0.5f;
            return new Vector2((x - 0.5f) * size.x, (StrikeY - 0.5f) * size.y);
        }

        private Vector2 GuardPoint(StrikeSide side)
        {
            Vector2 point = SidePoint(side);
            point.y = (GuardSparkY - 0.5f) * LayerSize().y;
            return point;
        }
    }
}
