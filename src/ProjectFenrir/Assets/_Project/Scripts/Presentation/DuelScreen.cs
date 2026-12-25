using System;
using System.Collections;
using System.Collections.Generic;
using System.Text;
using Fenrir.Config;
using Fenrir.Core;
using Fenrir.Duel;
using Fenrir.Run;
using Fenrir.Stage;
using Fenrir.Traits;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.UI;

namespace Fenrir.Presentation
{
    /// <summary>
    /// The face-off duel. Feeds touch and key input to <see cref="DuelEngine"/>, ticks it, and
    /// draws its state. Every rule lives in the engine; this class only decides how things look.
    ///
    /// Input (COMBAT_MODEL.md §2): over the enemy, tap = jab, swipe = slash (and parry), press,
    /// hold and release = heavy; buttons for dodge, guard, spells and the ultimate.
    ///
    /// The enemy and every blow are drawn here in 2D, unless the fight is begun on a 3D stage: then
    /// <see cref="StageDuel"/> shows them, and only the bars, the controls and the words are drawn here.
    /// </summary>
    public sealed class DuelScreen : SliceScreen
    {
        // ── Timing ────────────────────────────────────────────────────────────
        private const float MaxTickSeconds     = 1f / 30f;   // a hitch must not swallow a telegraph
        private const float WinBeatSeconds     = 0.85f;
        private const float LossFreezeSeconds  = 0.18f;
        private const float HitStopLight       = 0f;
        private const float HitStopHeavy       = 0.06f;
        private const float HitStopSpell       = 0.08f;
        private const float HitStopUltimate    = 0.14f;
        private const float HitStopParry       = 0.07f;
        private const float HitStopPattern     = 0.05f;
        private const float HitStopFinisher    = 0.09f;
        private const float HitStopGuardBreak  = 0.12f;
        private const float HitStopKill        = 0.30f;   // the killing blow hangs for a moment of its own
        private const float HitStopParried     = 0.05f;
        private const float HitStopPhase       = 0.12f;

        // ── Touch ─────────────────────────────────────────────────────────────
        // A release this soon after touch-down is a tap (jab). Longer, and the finger was starting
        // a heavy: letting go before the charge is ready does nothing.
        private const float TapMaxSeconds      = 0.22f;

        // ── Shake and lean ────────────────────────────────────────────────────
        private const float ShakeHitPlayer   = 34f;    // reference pixels
        private const float ShakeBlocked     = 10f;
        private const float ShakeHeavy       = 16f;
        private const float ShakeSpell       = 22f;
        private const float ShakePhase       = 40f;
        private const float ShakeSmall       = 8f;
        private const float ShakeDeflect     = 6f;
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
        private const float FlashSpellSeconds   = 0.3f;
        private const float FlashUltimateSeconds = 0.6f;
        private const float FlashPhaseSeconds   = 0.6f;
        private const float FlashWarnSeconds    = 0.5f;
        private const float WarnFlashAlpha      = 0.45f;
        // Never solid: the enemy has to stay readable through every one of them.
        private const float StrongFlashAlpha    = 0.35f;
        private const float UltimateFlashAlpha  = 0.6f;
        private const float DrainAlpha          = 0.75f;   // death: grey laid over the frozen frame
        private const float HurtEdgeDecay       = 3.5f;
        private const float HitWeightJab        = 0.3f;
        private const float HitWeightSlash      = 0.5f;
        private const float HitWeightHeavy      = 1f;
        private const float HitWeightCounter    = 1.1f;
        private const float HitWeightSpell      = 1.3f;
        private const float HitWeightRend       = 1.2f;
        private const float HitWeightRead       = 0.3f;
        private const float ClankGuard          = 0.8f;
        private const float ClankWindup         = 0.35f;   // a slash into a wind-up is a parry attempt; keep it quiet
        private const float ClankHeavy          = 1f;

        // ── Guard and charge ──────────────────────────────────────────────────
        private const float GuardAlpha        = 0.32f;
        private const float GuardRate         = 18f;
        private const float GuardFlashDecay   = 6f;
        private const float GuardBlockedFlash = 0.45f;
        private const float ChargeBaseScale   = 0.35f;
        private const float ChargeAlpha       = 0.55f;
        private const float ChargeReadyPulseRate = 12f;
        private const float ChargeReadyPulse  = 0.12f;

        // ── HUD ───────────────────────────────────────────────────────────────
        private const float GhostDelaySeconds = 0.35f;
        private const float GhostDrainRate    = 0.6f;    // fraction of the bar per second
        private const float BarTrackAlpha     = 0.18f;
        private const float HealthFillAlpha   = 0.8f;
        private const float GuardBarAlpha     = 0.7f;
        private const float GuardBarFlashDecay = 6f;
        private const float BracedPulseRate   = 12f;
        private const float HitWeightFinisher = 1.6f;
        private const float SlipStreakAlpha   = 0.35f;
        private const float ParriedHurt       = 0.5f;
        private const float KillFlashSeconds  = 0.35f;
        private const float RingBreakScale    = 1.8f;
        private const float DuckNudge         = 0.6f;    // of a sidestep's nudge, downward
        // The tell for a blow the creature's own frames cannot show: a sweep at the legs is a low
        // bar under it, a thrust a bright point on its chest. Both grow until contact.
        private static readonly Rect TellLowAnchors    = new Rect(0.30f, 0.20f, 0.40f, 0.05f);
        private static readonly Rect TellThrustAnchors = new Rect(0.46f, 0.43f, 0.08f, 0.14f);
        private const float TellStartScale = 0.35f;
        private const float TellAlpha      = 0.9f;
        private static readonly Rect EnemyGuardAnchors = new Rect(0.40f, 0.864f, 0.20f, 0.007f);
        private const float EnergyIdleAlpha   = 0.55f;
        private const float EnergyFlashDecay  = 3f;
        private const float HealGlowDecay     = 4f;
        private const float CostMarkWidth     = 3f;
        private const float CostMarkAlpha     = 0.6f;
        private const float ArmourFlashDecay  = 3f;
        private const int   MaxPhaseMarks     = 4;
        private const float PhaseMarkWidth    = 4f;
        private const float PhaseMarkOverhang = 0.6f;    // marks stand proud of the bar, as a fraction of its height
        private const float ArmourFrameAlpha  = 0.6f;

        // HUD anchors (fractions of the screen). Player top left, enemy top centre, opening bar under the enemy.
        private static readonly Rect HealthAnchors  = new Rect(0.03f, 0.935f, 0.24f, 0.016f);
        private static readonly Rect EnergyAnchors  = new Rect(0.03f, 0.912f, 0.24f, 0.012f);
        private static readonly Rect LevelAnchors   = new Rect(0.03f, 0.955f, 0.2f, 0.04f);
        private static readonly Rect StatusAnchors  = new Rect(0.03f, 0.855f, 0.3f, 0.05f);
        private static readonly Rect OpeningAnchors = new Rect(0.34f, 0.262f, 0.32f, 0.014f);
        private static readonly Rect ChargeBarAnchors = new Rect(0.45f, 0.232f, 0.1f, 0.008f);

        // ── Opening bar ───────────────────────────────────────────────────────
        private const float OpeningWarnFraction = DuelFeedback.OpeningWarnFraction;  // last part of the opening drawn in ember: about to close
        private const float OpeningFlashDecay   = 4f;
        private const float OpeningTrackAlpha   = 0.25f;
        private const float OpeningFadeRate     = 10f;

        // ── Effects ───────────────────────────────────────────────────────────
        private const int   SparkCount        = 48;
        private const int   StreakCount       = 12;
        private const int   RingCount         = 6;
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
        private const float JabStreakScale    = 0.45f;
        private const float JabLeanDegrees    = 20f;     // a jab is a near-vertical thrust, leaning a little
        private const float DodgeStreakLife   = 0.28f;
        private const float DodgeStreakTravel = 520f;
        private const float ClawStreakScale   = 1.3f;
        private const float RingLife          = 0.4f;
        private const float RingStartSize     = 120f;
        private const float RingEndSize       = 900f;
        private const float SideX             = 0.24f;   // fraction from the screen edge where side strikes land
        private const float StrikeY           = 0.5f;
        private const float GuardSparkY       = 0.24f;
        private const float PlayerY           = 0.12f;   // where spells leave from: the player's hands
        private const float DodgeStreakAlpha  = 0.7f;
        private const float CounterStreakScale = 1.1f;
        private const float VerticalDegrees   = 90f;
        private const float StreakDrop        = 0.5f;    // player slashes fall as they cross
        private const float StreakThinning    = 0.6f;
        private const float SparkShrink       = 0.5f;
        private const float EmberSpread       = 4f;      // multiples of SparkSize
        private const float EmberLift         = 0.3f;    // starting share of EmberRise
        private const int   SparksBlocked     = 8;
        private const int   SparksDeflect     = 7;
        private const int   SparksParry       = 18;
        private const int   SparksCounter     = 14;
        private const int   SparksHitBase     = 6;
        private const int   SparksHitPerWeight = 10;
        private const int   SparksDeath       = 10;
        private const int   SparksArmour      = 18;
        private const int   SparksFeint       = 10;
        private const int   EmbersDeath       = 18;
        private const int   EmbersPhase       = 14;
        private const int   EmbersSpell       = 10;
        private const float BurstBlocked      = 0.6f;
        private const float BurstDeflect      = 0.4f;
        private const float BurstParry        = 1.2f;
        private const float BurstDeath        = 1.3f;
        private const float BurstArmour       = 1.4f;
        private const float BurstFeint        = 0.5f;
        private const float RingUltimateScale = 1.8f;
        private const float ViewSeedSpacing   = Mathf.PI * 0.5f;   // pack members breathe out of step

        private static readonly Color DullSpark = new Color(0.62f, 0.58f, 0.55f, 1f);
        private static readonly Color HotWhite  = new Color(1f, 0.96f, 0.88f, 1f);

        private const string LevelFormat = "Lv {0}";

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

        /// <summary>An expanding soft ring: a parry, a perfect block, a spell leaving the hands.</summary>
        private sealed class Ring
        {
            public Image Image;
            public RectTransform Rect;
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
        private readonly Ring[]   _rings   = new Ring[RingCount];
        private int _nextSpark, _nextStreak, _nextRing;

        private Image _guard;
        private Image _chargeGlow;
        private Image _chargeFill;
        private readonly Image[] _hurtEdges = new Image[3];
        private readonly float[] _hurt = new float[3];

        private Image _health, _healthGhost, _energy;
        private readonly Image[] _costMarks = new Image[DuelControls.SpellSlots + 1];
        private Text  _level;
        private Text  _status;
        private Text  _enemyName;
        private Image _enemyHealth, _enemyGhost;
        private RectTransform _enemyBar;
        private Image _armourFrame;
        private Text  _armourLabel;
        private readonly Image[] _phaseMarks = new Image[MaxPhaseMarks];
        private Image _openingTrack, _openingFill;
        private Image _enemyGuard, _tell;
        private float _enemyGuardFlash;
        private int   _tellEnemy = -1;
        private float _tellTotal;
        private DuelGesturePad _pad;
        private DuelControls _controls;
        private DuelCoach _coach;
        private DuelPause _pause;
        private DuelFeedback _feedback;
        private Image _drain;

        // ── Fight state ───────────────────────────────────────────────────────
        private DuelEngine _engine;
        private DuelEngine _subscribed;
        private Action<DuelEvent> _onEvent;
        private Action<DuelResult> _onFinished;
        private Action _onQuit;
        private bool  _deciding;      // outcome reached, finish pending
        private bool  _fired;
        private bool  _frozen;
        private bool  _blockSent;
        private bool  _touchCharged;  // this touch has already started a charge
        private float _clock;
        private float _hitStop;
        private float _shake;
        private Vector2 _kick;
        private float _lean, _leanImpulse;
        private float _guardLevel, _guardFlash;
        private float _ghostHp, _ghostHold;
        private float _enemyGhostFraction, _enemyGhostHold;
        private float _energyFlash, _healGlow;
        private float _armourFlash;
        private float _openingTotal, _openingFlash, _openingAlpha;
        private int   _shownFront = -1;
        private bool  _armourShown;
        private int   _shownStatus = -1;
        private SlashDirection _lastSlash;
        private bool  _rendPending, _readPending;
        private readonly StringBuilder _statusText = new();

        // ── On a 3D stage ─────────────────────────────────────────────────────
        private StageDuel _onStage;       // null in the 2D game
        private IDuelView _seen;
        private Action<bool> _onDecided;
        private bool _still;
        private Color _stageAccent;
        private RectTransform _controlsLayer;
        private DuelCasterInput _casterInput = new();
        private CasterHud _casterHud;
        private float _entrance;          // seconds until the two are face to face and it begins

        private Color Accent => _onStage != null ? _stageAccent : App.Accent;

        /// <summary>The fight on screen; read by the automated playthrough to time its touches.</summary>
        internal DuelEngine Engine => _engine;

        // ── Public entry ──────────────────────────────────────────────────────

        /// <param name="lesson">What is left to teach, or null.</param>
        /// <param name="restarted">The last attempt was lost during the lesson and is being forgiven.</param>
        /// <param name="onQuit">The player left for the title from the pause panel.</param>
        public void Begin(RunNode node, DuelSetup setup, DuelLesson lesson, bool restarted, Action<BehaviorEvent> emit,
                          Action<DuelResult> onFinished, Action onQuit)
        {
            Unsubscribe();
            _engine     = new DuelEngine(setup, emit);
            _onFinished = onFinished;
            _onQuit     = onQuit;
            ResetFight();
            _coach.Begin(_engine, lesson, restarted);
            _pause.Close();
            App.Present(this);
        }

        /// <summary>
        /// A fight in a 3D place, laid over the screen that shows it. Not one of the app's screens in turn:
        /// it shows itself, and is taken away by <see cref="LeaveStage"/>. Pausing belongs to that screen too.
        /// </summary>
        /// <param name="entrance">Seconds the enemy takes to come up; nothing can be done until then.</param>
        /// <param name="first">The player has not fought here before.</param>
        /// <param name="onDecided">Told at the deciding blow whether it was won.</param>
        internal void BeginOnStage(DuelSetup setup, DuelLesson lesson, IDuelView seen, Color accent, float entrance, bool first, Action<bool> onDecided, DuelCasterInput early = null)
        {
            Unsubscribe();
            _engine      = new DuelEngine(setup, _ => { });
            _seen        = seen;
            _onStage     = new StageDuel(seen.Stage, _engine);
            _stageAccent = accent;
            _entrance    = entrance;
            _onDecided   = onDecided;
            _stage.gameObject.SetActive(false);
            Place((RectTransform)_energy.transform.parent, CasterHud.Energy);
            Place(_openingTrack.rectTransform, CasterHud.Opening);
            // The touch controls speak of the sword; the caster has the hands, the keys and very few words.
            _controlsLayer.gameObject.SetActive(false);
            _pad.gameObject.SetActive(false);
            _level.gameObject.SetActive(false);
            _casterHud ??= new CasterHud(Root);
            _casterHud.Begin(first);
            ResetFight();
            foreach (Image mark in _costMarks) mark.gameObject.SetActive(false);
            if (early != null) _casterInput = early;
            _coach.Begin(_engine, lesson, false);
            _pause.Remove();
            gameObject.SetActive(true);
            OnShown();
        }

        internal void LeaveStage()
        {
            OnHidden();
            gameObject.SetActive(false);
        }

        /// <summary>Stops where it is: nothing moves, sounds or is held down.</summary>
        internal void HoldStill(bool still)
        {
            if (_onStage == null || _still == still) return;
            _still = still;
            if (!still) return;
            ReleaseInput();
            _feedback.Frame(0f);
        }

        // ── Screen lifecycle ──────────────────────────────────────────────────

        protected override void Build()
        {
            _onEvent = HandleEvent;
            _feedback = new DuelFeedback(ServiceLocator.Get<SoundPlayer>(), ServiceLocator.Get<SoundPlayer>().Stage);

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

            _guard = Ui.Solid(Root, "GuardGlow", Ui.Clear);
            _guard.sprite = Art.Get("glow_soft");
            Ui.Anchor(_guard.rectTransform, 0.08f, -0.38f, 0.92f, 0.32f);

            for (int i = 0; i < RingCount; i++)
            {
                Image image = Ui.Picture(_fxLayer, "Ring", Art.Get("glow_soft"), Ui.Clear);
                image.rectTransform.anchorMin = image.rectTransform.anchorMax = new Vector2(0.5f, 0.5f);
                image.gameObject.SetActive(false);
                _rings[i] = new Ring { Image = image, Rect = image.rectTransform };
            }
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

            // Under the buttons, so uGUI routes a touch on a button to the button.
            _pad = DuelGesturePad.Create(Root);
            _pad.Pressed  += OnPadPressed;
            _pad.Swiped   += OnPadSwiped;
            _pad.Released += OnPadReleased;

            _controlsLayer = Ui.Rect(Root, "Controls");
            _controls = new DuelControls(_controlsLayer);
            _controls.DodgeLeft  += () => { if (InputLive) _engine.Evade(Evasion.Left); };
            _controls.DodgeRight += () => { if (InputLive) _engine.Evade(Evasion.Right); };
            _controls.Duck       += () => { if (InputLive) _engine.Evade(Evasion.Duck); };
            _controls.StepBack   += () => { if (InputLive) _engine.Evade(Evasion.Back); };
            _controls.Spell      += slot => { if (InputLive) TrySpell(slot); };
            _controls.Ultimate   += () => { if (InputLive) TrySpell(DuelEngine.UltimateSlot); };

            _drain = Ui.Solid(Root, "Drain", Ui.Clear);
            _coach = new DuelCoach(Root);
            _pause = new DuelPause(Root);
            _pause.Requested += Pause;
            _pause.Left      += Quit;
            SetScheme(Application.isMobilePlatform ? DuelInputScheme.Touch : DuelInputScheme.Keys);
        }

        /// <summary>
        /// One set of intents, two ways to give them. The platform picks the first; after that the
        /// device last used decides, so thumbs can be tried in the Editor and a keyboard on a tablet.
        /// </summary>
        internal void SetScheme(DuelInputScheme scheme)
        {
            if (_controls.Scheme == scheme && _coach.Touch == (scheme == DuelInputScheme.Touch)) return;
            _controls.SetScheme(scheme);
            _coach.Touch = scheme == DuelInputScheme.Touch;
        }

        private void WatchDevices()
        {
            Touchscreen touch = Touchscreen.current;
            if (touch != null && touch.primaryTouch.press.wasPressedThisFrame) { SetScheme(DuelInputScheme.Touch); return; }

            Keyboard keys = Keyboard.current;
            Mouse mouse = Mouse.current;
            if ((keys != null && keys.anyKey.wasPressedThisFrame) || (mouse != null && mouse.leftButton.wasPressedThisFrame))
                SetScheme(DuelInputScheme.Keys);
        }

        private void BuildHud()
        {
            _healthGhost = Bar(Root, "Health", HealthAnchors, Ui.Blood, out _health);
            _health.color = Ui.WithAlpha(Ui.Bone, HealthFillAlpha);
            Transform energyTrack = Bar(Root, "Energy", EnergyAnchors, Ui.Clear, out _energy).transform.parent;
            for (int i = 0; i < _costMarks.Length; i++)
            {
                _costMarks[i] = Ui.Solid(energyTrack, "CostMark", Ui.Clear);
                _costMarks[i].gameObject.SetActive(false);
            }

            _level = Ui.Label(Root, "Level", "", Ui.SmallSize, Ui.Faint, TextAnchor.MiddleLeft);
            Place(_level.rectTransform, LevelAnchors);
            _status = Ui.Label(Root, "Status", "", Ui.SmallSize, Ui.Faint, TextAnchor.UpperLeft);
            Place(_status.rectTransform, StatusAnchors);

            _enemyName = Ui.Label(Root, "EnemyName", "", Ui.SmallSize, Ui.Faint);
            Ui.Anchor(_enemyName.rectTransform, 0.3f, 0.9f, 0.7f, 0.945f);

            _armourFrame = Ui.Solid(Root, "ArmourFrame", Ui.Clear);
            Ui.Anchor(_armourFrame.rectTransform, 0.375f, 0.874f, 0.625f, 0.894f);

            _enemyGhost = Bar(Root, "EnemyHealth", new Rect(0.38f, 0.879f, 0.24f, 0.01f), Ui.Blood, out _enemyHealth);
            _enemyHealth.color = Ui.WithAlpha(Ui.Ember, HealthFillAlpha);
            _enemyBar = (RectTransform)_enemyGhost.transform.parent;

            // Its guard, under its health: worn by good defence and by pressing, and the way to win.
            Bar(Root, "EnemyGuard", EnemyGuardAnchors, Ui.Clear, out _enemyGuard);
            _enemyGuard.color = Ui.WithAlpha(Ui.Bone, GuardBarAlpha);

            _tell = Ui.Picture(_cueLayer, "Tell", Art.Get("glow_soft"), Ui.Clear);
            _tell.preserveAspect = false;
            _tell.raycastTarget = false;

            for (int i = 0; i < MaxPhaseMarks; i++)
            {
                _phaseMarks[i] = Ui.Solid(_enemyBar, "PhaseMark", Ui.Bone);
                _phaseMarks[i].gameObject.SetActive(false);
            }

            _armourLabel = Ui.Label(Root, "ArmourLabel", "Ash Armour", Ui.SmallSize, Ui.Ash);
            Ui.Anchor(_armourLabel.rectTransform, 0.3f, 0.835f, 0.7f, 0.872f);

            // The opening timer: a pale bar under the enemy that shrinks toward its centre.
            _openingTrack = Ui.Solid(Root, "OpeningTrack", Ui.Clear);
            Place(_openingTrack.rectTransform, OpeningAnchors);
            _openingFill = Ui.Solid(_openingTrack.transform, "OpeningFill", Ui.Clear);

            _chargeGlow = Ui.Picture(Root, "Charge", Art.Get("glow_soft"), Ui.Clear);
            Ui.Anchor(_chargeGlow.rectTransform, 0.42f, 0.24f, 0.58f, 0.48f);
            Bar(Root, "ChargeBar", ChargeBarAnchors, Ui.Clear, out _chargeFill);
            _chargeFill.color = Ui.Clear;
        }

        /// <summary>A track with a ghost and a fill, both filled horizontally. Returns the ghost.</summary>
        private static Image Bar(Transform parent, string name, Rect anchors, Color ghostColour, out Image fill)
        {
            Image track = Ui.Solid(parent, name, Ui.WithAlpha(Ui.Ash, BarTrackAlpha));
            Place(track.rectTransform, anchors);
            Image ghost = Filled(track.transform, "Ghost", ghostColour);
            fill = Filled(track.transform, "Fill", Ui.Bone);
            return ghost;
        }

        private static void Place(RectTransform rect, Rect anchors)
            => Ui.Anchor(rect, anchors.xMin, anchors.yMin, anchors.xMax, anchors.yMax);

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
                _feedback.Begin(_engine);
            }
        }

        protected internal override void OnHidden()
        {
            ReleaseInput();
            Unsubscribe();
            _feedback.End();
        }

        private void Unsubscribe()
        {
            if (_subscribed != null) _subscribed.OnEvent -= _onEvent;
            _subscribed = null;
        }

        /// <summary>Drops every held input so nothing carries into the next fight or screen.</summary>
        private void ReleaseInput()
        {
            if (_onStage != null) _casterInput.ReleaseAll(_engine);
            else if (_engine != null)
            {
                _engine.SetBlock(false);
                _engine.AttackCancel();
            }
            _blockSent = false;
            _touchCharged = false;
            _pad.ResetGesture();
            _controls.ReleaseAll();
        }

        private void ResetFight()
        {
            _deciding = _fired = _frozen = false;
            _clock = _hitStop = _shake = 0f;
            _enemyGuardFlash = 0f;
            HideTell();
            _kick = Vector2.zero;
            _lean = _leanImpulse = 0f;
            _guardLevel = _guardFlash = 0f;
            _energyFlash = _healGlow = _armourFlash = 0f;
            _openingTotal = _openingFlash = _openingAlpha = 0f;
            _rendPending = _readPending = false;
            _drain.color = Ui.WithAlpha(Ui.Ash, 0f);
            _ghostHp = _engine.PlayerHp;
            _ghostHold = 0f;
            for (int i = 0; i < _hurt.Length; i++) _hurt[i] = 0f;
            ReleaseInput();

            _stage.anchoredPosition = Vector2.zero;
            _enemyLayer.anchoredPosition = Vector2.zero;
            _enemyLayer.localEulerAngles = Vector3.zero;

            foreach (Spark spark in _sparks) { spark.Live = false; spark.Image.gameObject.SetActive(false); }
            foreach (Streak streak in _streaks) { streak.Live = false; streak.Image.gameObject.SetActive(false); }
            foreach (Ring ring in _rings) { ring.Live = false; ring.Image.gameObject.SetActive(false); }

            IReadOnlyList<DuelEnemy> enemies = _engine.Enemies;
            int drawn = _onStage != null ? 0 : enemies.Count;
            while (_views.Count < drawn) _views.Add(new DuelEnemyView(_enemyLayer, _cueLayer, _views.Count));

            Vector2 size = LayerSize();
            int back = 1;
            for (int i = 0; i < _views.Count; i++)
            {
                if (i >= drawn) { _views[i].Unbind(); continue; }
                int rank = i == _engine.FrontIndex ? 0 : back++;
                _views[i].Bind(enemies[i], rank, i * ViewSeedSpacing, size.x, size.y);
            }
            OrderViews();

            _controls.Bind(_engine);
            PlaceCostMarks();
            _level.text = string.Format(LevelFormat, _engine.PlayerLevel);
            _shownStatus = -1;
            _status.text = "";

            _shownFront = -1;
            RefreshFrontHud();
        }

        /// <summary>A tick on the energy bar at each unlocked spell's cost, so the player sees what is near.</summary>
        private void PlaceCostMarks()
        {
            int mark = 0;
            for (int i = 0; i < DuelControls.SpellSlots && mark < _costMarks.Length; i++)
                if (_engine.IsSpellUnlocked(i)) SetCostMark(mark++, _engine.SpellAt(i).Cost);
            if (_engine.HasUltimate && mark < _costMarks.Length) SetCostMark(mark++, _engine.Ultimate.Cost);
            for (; mark < _costMarks.Length; mark++) _costMarks[mark].gameObject.SetActive(false);
        }

        private void SetCostMark(int index, float cost)
        {
            float x = DuelControls.CostMark(cost);
            Image image = _costMarks[index];
            RectTransform rect = image.rectTransform;
            rect.anchorMin = new Vector2(x, 0f);
            rect.anchorMax = new Vector2(x, 1f);
            rect.pivot = new Vector2(0.5f, 0.5f);
            rect.sizeDelta = new Vector2(CostMarkWidth, 0f);
            rect.anchoredPosition = Vector2.zero;
            image.color = Ui.WithAlpha(Ui.Bone, CostMarkAlpha);
            image.gameObject.SetActive(true);
        }

        // ── Frame ─────────────────────────────────────────────────────────────

        private void Update()
        {
            if (_engine == null) return;

            float frame = Time.deltaTime;
            if (_onStage != null)
            {
                if (!_still) StageFrame(frame);
                return;
            }
            if (_pause.Holds(frame))
            {
                _feedback.Frame(0f);
                return;
            }

            float speed = 1f;
            if (_engine.Outcome == DuelOutcome.Ongoing)
            {
                WatchDevices();
                ReadKeys();
                ReadHold();
                if (_hitStop > 0f) _hitStop -= frame;
                else
                {
                    speed = _coach.TimeScale();
                    _engine.Tick(Mathf.Min(frame, MaxTickSeconds) * speed);
                }
            }

            _feedback.Frame(_hitStop > 0f ? 0f : speed);
            if (_engine.Outcome != DuelOutcome.Ongoing && !_deciding) Decide();

            float animDt = _frozen || _hitStop > 0f ? 0f : frame;
            _clock += animDt;
            Draw(frame, animDt);
        }

        /// <summary>The stage says how much time passed: a hit-stop holds the rules and the picture alike.</summary>
        private void StageFrame(float frame)
        {
            float step = Mathf.Min(frame, MaxTickSeconds);
            if (_entrance > 0f)
            {
                if (!HandsOff) _casterInput.Wait();
                _entrance -= _seen.Advance(step);
            }
            else
            {
                if (InputLive && !HandsOff) _casterInput.Update(_engine);
                float played = _seen.Advance(step);
                _engine.Tick(played);
                _onStage.AfterTick();
                _feedback.Frame(step > 0f ? played / step : 0f);
            }
            _clock += frame;
            Draw(frame, frame);
            if (_engine.Outcome == DuelOutcome.Ongoing || _deciding) return;
            _deciding = true;
            _onDecided?.Invoke(_engine.Outcome == DuelOutcome.Won);
        }

        // ── Pause ─────────────────────────────────────────────────────────────

        private void Pause()
        {
            if (!InputLive || _onStage != null) return;
            ReleaseInput();
            _pause.Open();
        }

        private void Quit()
        {
            if (_fired) return;
            _fired = true;
            _onQuit?.Invoke();
        }

        // A batch-mode player never has focus, and would sit in the pause panel for good.
        private void OnApplicationFocus(bool focused) { if (!focused && !Application.isBatchMode) Pause(); }
        private void OnApplicationPause(bool paused)  { if (paused) Pause(); }

        private void Decide()
        {
            _deciding = true;
            ReleaseInput();

            if (_engine.Outcome == DuelOutcome.Won)
            {
                StartCoroutine(FinishAfter(WinBeatSeconds));
            }
            else
            {
                _frozen = true;
                StartCoroutine(Fx.Fade(_drain, DrainAlpha, LossFreezeSeconds));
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

        internal bool HandsOff { private get; set; }
        private bool InputLive => _engine != null && _entrance <= 0f && !_deciding && _engine.Outcome == DuelOutcome.Ongoing;

        private void ReadKeys()
        {
            Keyboard keys = Keyboard.current;
            bool keyBlock = false;
            if (keys != null)
            {
                if (keys.jKey.wasPressedThisFrame)          _engine.Jab();
                if (keys.leftArrowKey.wasPressedThisFrame)  SendSlash(SlashDirection.Left);
                if (keys.rightArrowKey.wasPressedThisFrame) SendSlash(SlashDirection.Right);
                if (keys.upArrowKey.wasPressedThisFrame)    SendSlash(SlashDirection.Up);
                if (keys.downArrowKey.wasPressedThisFrame)  SendSlash(SlashDirection.Down);
                if (keys.kKey.wasPressedThisFrame)          _engine.AttackPress();
                if (keys.kKey.wasReleasedThisFrame)         _engine.AttackRelease();
                if (keys.aKey.wasPressedThisFrame)          _engine.Evade(Evasion.Left);
                if (keys.dKey.wasPressedThisFrame)          _engine.Evade(Evasion.Right);
                if (keys.sKey.wasPressedThisFrame)          _engine.Evade(Evasion.Duck);
                if (keys.wKey.wasPressedThisFrame)          _engine.Evade(Evasion.Back);
                if (keys.digit1Key.wasPressedThisFrame)     TrySpell(0);
                if (keys.digit2Key.wasPressedThisFrame)     TrySpell(1);
                if (keys.digit3Key.wasPressedThisFrame)     TrySpell(2);
                if (keys.digit4Key.wasPressedThisFrame)     TrySpell(DuelEngine.UltimateSlot);
                keyBlock = keys.spaceKey.isPressed;
            }

            bool block = keyBlock || _controls.GuardHeld;
            if (block != _blockSent)
            {
                _blockSent = block;
                _engine.SetBlock(block);
            }
        }

        /// <summary>
        /// A finger that went down while the player was busy (recovering, blocking) starts its charge
        /// as soon as the player is free, once it has been down too long to be a tap.
        /// </summary>
        private void ReadHold()
        {
            if (_touchCharged || !_pad.IsHolding || _pad.HeldSeconds < TapMaxSeconds || !_engine.CanAct) return;
            _engine.AttackPress();
            _touchCharged = _engine.IsCharging;
        }

        private void SendSlash(SlashDirection direction)
        {
            _lastSlash = direction;
            _engine.Slash(direction);
        }

        private void TrySpell(int slot)
        {
            bool cast = slot == DuelEngine.UltimateSlot ? _engine.CastUltimate() : _engine.CastSpell(slot);
            if (cast) return;
            _controls.Deny(slot);
            _feedback.SpellDenied();
        }

        // ── Touch ─────────────────────────────────────────────────────────────

        // The charge starts on touch-down so a held press is a full charge from the first frame;
        // a tap or a swipe drops it before it can matter.
        private void OnPadPressed()
        {
            // A finger sent straight to the event system has no device behind it to be watched.
            if (_pad.LastPressWasTouch && (Mouse.current == null || !Mouse.current.leftButton.isPressed))
                SetScheme(DuelInputScheme.Touch);
            _touchCharged = false;
            if (!InputLive || !_engine.CanAct) return;
            _engine.AttackPress();
            _touchCharged = _engine.IsCharging;
        }

        private void OnPadSwiped(SlashDirection direction)
        {
            if (!InputLive) return;
            _engine.AttackCancel();
            SendSlash(direction);
        }

        private void OnPadReleased(float heldSeconds)
        {
            if (!InputLive) return;
            if (_engine.IsChargeReady) { _engine.AttackRelease(); return; }

            _engine.AttackCancel();
            if (heldSeconds <= TapMaxSeconds) _engine.Jab();
        }

        // ── Events ────────────────────────────────────────────────────────────

        private void HandleEvent(DuelEvent e)
        {
            _feedback.Handle(e);
            DuelEnemyView view = e.Enemy >= 0 && e.Enemy < _views.Count ? _views[e.Enemy] : null;
            DuelEnemy enemy = e.Enemy >= 0 && e.Enemy < _engine.Enemies.Count ? _engine.Enemies[e.Enemy] : null;
            Color accent = Accent;
            _coach.On(e);
            if (_onStage != null)
            {
                _onStage.Handle(e);
                ShowOnBars(e);
                return;
            }

            switch (e.Type)
            {
                case DuelEventType.TelegraphStarted:
                    view?.OnTelegraph(e.Side, e.Flag, enemy != null && enemy.CurrentStrike.Projectile);
                    if (e.Flag) BackdropFlash(Ui.WithAlpha(Ui.Blood, WarnFlashAlpha), FlashWarnSeconds);
                    if (e.Enemy == _engine.FrontIndex) ShowTell(e);
                    break;

                case DuelEventType.BlowFeinted:
                    // The fake: it pulls the blow and the real one follows at once.
                    view?.Interrupted();
                    if (e.Enemy == _tellEnemy) HideTell();
                    break;

                case DuelEventType.GuardWorn:
                    if (e.Enemy == _engine.FrontIndex) _enemyGuardFlash = 1f;
                    break;

                case DuelEventType.GuardBroken:
                    view?.GuardBroken();
                    _enemyGuardFlash = 1f;
                    _hitStop = Mathf.Max(_hitStop, HitStopGuardBreak);
                    BackdropFlash(Ui.WithAlpha(HotWhite, StrongFlashAlpha), FlashParrySeconds);
                    Shake(ShakeHeavy, StrikeSide.Center);
                    if (view != null)
                    {
                        Vector2 c = EnemyCentre(view);
                        SpawnRing(c, HotWhite, RingBreakScale);
                        Burst(c, HotWhite, SparksArmour, BurstArmour);
                    }
                    break;

                case DuelEventType.AttackSlipped:
                    // It leans out of a repeated attack: the cut passes through where it was.
                    if (view == null) break;
                    view.Slip((_nextStreak & 1) == 0 ? 1f : -1f);
                    if ((PlayerAttack)e.Detail == PlayerAttack.Slash)
                        SpawnSlash(EnemyCentre(view), _lastSlash, HitWeightRead, Ui.WithAlpha(Ui.Bone, SlipStreakAlpha));
                    break;

                case DuelEventType.AttackParried:
                    // Greed answered: it knocks the player's blade away and comes straight back.
                    view?.Clank(1f);
                    view?.Lunge();
                    _hitStop = Mathf.Max(_hitStop, HitStopParried);
                    Shake(ShakeBlocked, StrikeSide.Center);
                    _hurt[HurtEdge(StrikeSide.Center)] = ParriedHurt;
                    if (view != null) Burst(EnemyCentre(view), HotWhite, SparksParry, BurstParry);
                    break;

                case DuelEventType.Finisher:
                {
                    // The last cut of an opening throws it back and ends the exchange.
                    // A heavy finisher has no direction of its own: it drives straight through.
                    var cut = e.Detail >= 0 ? (SlashDirection)e.Detail : SlashDirection.Down;
                    view?.Reel(cut, HitWeightFinisher, finisher: true);
                    _hitStop = Mathf.Max(_hitStop, HitStopFinisher);
                    Shake(ShakeHeavy, StrikeSide.Center);
                    if (view != null)
                    {
                        Vector2 c = EnemyCentre(view);
                        SpawnSlash(c, Mirror(cut), HitWeightFinisher, HotWhite);
                        SpawnRing(c, accent, 1f);
                    }
                    break;
                }

                case DuelEventType.KillingBlow:
                    _hitStop = Mathf.Max(_hitStop, HitStopKill);
                    BackdropFlash(Ui.WithAlpha(HotWhite, StrongFlashAlpha), KillFlashSeconds);
                    if (view != null) SpawnRing(EnemyCentre(view), HotWhite, RingBreakScale);
                    break;

                case DuelEventType.StrikeDodged:
                {
                    StrikeFrame(view, enemy, e.Side);
                    // The blow cuts through the space the player just left.
                    Vector2 at = SidePoint(e.Side);
                    float dir = e.Side == StrikeSide.Right ? -1f : 1f;
                    SpawnStreak(at - new Vector2(dir * DodgeStreakTravel * StreakDrop, 0f),
                                at + new Vector2(dir * DodgeStreakTravel * StreakDrop, 0f),
                                dir * StreakTiltDegrees, 1f, Ui.WithAlpha(Ui.Ember, DodgeStreakAlpha), DodgeStreakLife);
                    break;
                }

                case DuelEventType.StrikeBlocked:
                    StrikeFrame(view, enemy, e.Side);
                    _guardFlash = Mathf.Max(_guardFlash, GuardBlockedFlash);
                    Shake(ShakeBlocked, e.Side);
                    Burst(GuardPoint(e.Side), DullSpark, SparksBlocked, BurstBlocked);
                    _ghostHold = GhostDelaySeconds;
                    break;

                case DuelEventType.StrikePerfectBlocked:
                    // Guard surges white and rings out; the enemy reels into its stagger frame.
                    StrikeFrame(view, enemy, e.Side);
                    view?.Recoil();
                    _guardFlash = 1f;
                    _hitStop = Mathf.Max(_hitStop, HitStopParry);
                    BackdropFlash(Ui.WithAlpha(HotWhite, WarnFlashAlpha), FlashParrySeconds);
                    Shake(ShakeSmall, e.Side);
                    SpawnRing(GuardPoint(e.Side), HotWhite, 1f);
                    Burst(GuardPoint(e.Side), HotWhite, SparksParry, BurstParry);
                    break;

                case DuelEventType.StrikeParried:
                {
                    // The player's blade meets the blow where it comes from; the counter follows.
                    StrikeFrame(view, enemy, e.Side);
                    view?.KnockedAside(e.Side);
                    _hitStop = Mathf.Max(_hitStop, HitStopParry);
                    BackdropFlash(Ui.WithAlpha(accent, StrongFlashAlpha), FlashParrySeconds);
                    Shake(ShakeSmall, e.Side);
                    Vector2 at = SidePoint(e.Side);
                    SpawnRing(at, accent, 1f);
                    Burst(at, HotWhite, SparksParry, BurstParry);
                    break;
                }

                case DuelEventType.CounterHit:
                    if (view != null)
                    {
                        Vector2 c = EnemyCentre(view);
                        SpawnStreak(c + new Vector2(0f, -StreakTravel), c + new Vector2(0f, StreakTravel),
                                    VerticalDegrees, CounterStreakScale, accent, StreakLife);
                        Burst(c, accent, SparksCounter, CounterStreakScale);
                        view.Flinch(HitWeightCounter, 1f);
                        _enemyGhostHold = GhostDelaySeconds;
                    }
                    break;

                case DuelEventType.StrikeReflected:
                    StrikeFrame(view, enemy, e.Side);
                    SpawnRing(GuardPoint(e.Side), accent, 1f);
                    if (view != null)
                    {
                        Vector2 from = GuardPoint(e.Side), to = EnemyCentre(view);
                        SpawnStreak(from, to, Mathf.Atan2(to.y - from.y, to.x - from.x) * Mathf.Rad2Deg,
                                    CounterStreakScale, accent, StreakLife);
                        view.Flinch(HitWeightSpell, 1f);
                        _enemyGhostHold = GhostDelaySeconds;
                    }
                    Shake(ShakeSmall, e.Side);
                    break;

                case DuelEventType.StrikeHitPlayer:
                {
                    // A claw mark across the screen from the side the blow came from.
                    StrikeFrame(view, enemy, e.Side);
                    BackdropFlash(Ui.WithAlpha(Ui.Blood, StrongFlashAlpha), FlashHitSeconds);
                    Shake(ShakeHitPlayer, e.Side);
                    _hurt[HurtEdge(e.Side)] = 1f;
                    _ghostHold = GhostDelaySeconds;
                    Vector2 at = SidePoint(e.Side);
                    float dir = e.Side == StrikeSide.Right ? -1f : e.Side == StrikeSide.Left ? 1f : 0f;
                    if (e.Side == StrikeSide.Low)
                        SpawnStreak(at - new Vector2(StreakTravel, 0f), at + new Vector2(StreakTravel, 0f),
                                    0f, ClawStreakScale, Ui.Blood, StreakLife);
                    else if (dir == 0f)
                        SpawnStreak(at + new Vector2(0f, StreakTravel), at - new Vector2(0f, StreakTravel),
                                    VerticalDegrees, ClawStreakScale, Ui.Blood, StreakLife);
                    else
                        SpawnStreak(at - new Vector2(dir * StreakTravel, -StreakTravel * StreakDrop),
                                    at + new Vector2(dir * StreakTravel, -StreakTravel * StreakDrop),
                                    -dir * StreakTiltDegrees, ClawStreakScale, Ui.Blood, StreakLife);
                    break;
                }

                case DuelEventType.StrikeInterrupted:
                    view?.Interrupted();
                    break;

                case DuelEventType.PlayerJabHit:
                    PlayerHit(view, HitWeightJab, Ui.Bone, 0f, HitStopLight, null);
                    break;

                case DuelEventType.PlayerSlashHit:
                {
                    var direction = (SlashDirection)e.Detail;
                    if (_rendPending)
                    {
                        // The third slash of the rhythm tears through: a crossing cut and white-hot sparks.
                        PlayerHit(view, HitWeightRend, HotWhite, ShakeHeavy, HitStopPattern, direction);
                        if (view != null) SpawnSlash(EnemyCentre(view), Mirror(direction), HitWeightRend, HotWhite);
                    }
                    else if (_readPending)
                    {
                        // A repeated slash the enemy saw coming: a dull, glancing cut.
                        PlayerHit(view, HitWeightRead, DullSpark, 0f, HitStopLight, direction);
                    }
                    else
                    {
                        PlayerHit(view, HitWeightSlash, Ui.Bone, 0f, HitStopLight, direction);
                    }
                    _rendPending = _readPending = false;
                    break;
                }

                case DuelEventType.PlayerHeavyHit:
                    PlayerHit(view, HitWeightHeavy, Ui.Bone, ShakeHeavy, HitStopHeavy, null);
                    if (view != null)
                    {
                        Vector2 c = EnemyCentre(view);
                        SpawnSlash(c, SlashDirection.Right, HitWeightHeavy, Ui.Bone);
                        SpawnSlash(c, SlashDirection.Left, HitWeightHeavy, Ui.Bone);
                    }
                    break;

                case DuelEventType.AttackDeflected:
                {
                    // The guard holds: dull sparks, the enemy braces, no flinch. During a wind-up a
                    // slash is usually a parry attempt, so the clank stays small.
                    if (view == null) break;
                    var kind = (PlayerAttack)e.Detail;
                    bool windup = enemy != null && enemy.State == EnemyState.Telegraph;
                    float weight = kind == PlayerAttack.Heavy ? ClankHeavy : windup ? ClankWindup : ClankGuard;
                    Vector2 c = EnemyCentre(view);
                    view.Clank(weight);
                    if (kind == PlayerAttack.Slash)
                        SpawnSlash(c, _lastSlash, HitWeightRead, Ui.WithAlpha(DullSpark, weight));
                    Burst(c, DullSpark, Mathf.RoundToInt(SparksDeflect * weight), BurstDeflect);
                    if (!windup) Shake(ShakeDeflect * weight, StrikeSide.Center);
                    break;
                }

                case DuelEventType.PatternTriggered:
                    ShowPattern((ComboPattern)e.Detail, view);
                    break;

                case DuelEventType.SpellCast:
                {
                    bool ultimate = e.Flag;
                    _controls.Cast(e.Detail);
                    Vector2 hands = PlayerPoint();
                    SpawnRing(hands, accent, ultimate ? RingUltimateScale : 1f);
                    Embers(hands, accent, EmbersSpell);
                    BackdropFlash(Ui.WithAlpha(accent, ultimate ? UltimateFlashAlpha : StrongFlashAlpha),
                                  ultimate ? FlashUltimateSeconds : FlashSpellSeconds);
                    if (ultimate)
                    {
                        _hitStop = Mathf.Max(_hitStop, HitStopUltimate);
                        Shake(ShakePhase, StrikeSide.Center);
                    }
                    break;
                }

                case DuelEventType.PlayerSpellHit:
                    PlayerHit(view, HitWeightSpell, accent, ShakeSpell, HitStopSpell, null);
                    if (view != null) SpawnRing(EnemyCentre(view), accent, 1f);
                    break;

                case DuelEventType.PlayerHealed:
                    _healGlow = 1f;
                    break;

                case DuelEventType.PlayerDodged:
                {
                    // The world moves against the body: sideways for a sidestep, up for a duck, away for a step back.
                    var evasion = (Evasion)e.Detail;
                    float away = evasion == Evasion.Left ? 1f : evasion == Evasion.Right ? -1f : 0f;
                    _leanImpulse = away;
                    float lift = evasion == Evasion.Duck ? DuckNudge : evasion == Evasion.Back ? -DuckNudge : 0f;
                    App.Backdrop?.Nudge(new Vector2(away * NudgeAmount, lift * NudgeAmount));
                    _kick += new Vector2(0f, lift * ShakeHeavy);
                    break;
                }

                case DuelEventType.OpeningStarted:
                    view?.OpenFlare();
                    if (e.Enemy == _engine.FrontIndex)
                    {
                        _openingTotal = e.Amount;
                        _openingFlash = 1f;
                    }
                    break;

                case DuelEventType.OpeningEnded:
                    if (e.Enemy == _engine.FrontIndex) _rendPending = _readPending = false;
                    break;

                case DuelEventType.EnemyStaggered:
                    Shake(ShakeSmall, StrikeSide.Center);
                    break;

                case DuelEventType.EnemyStunned:
                    view?.Flash(HitWeightSlash);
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
                    BackdropFlash(Ui.WithAlpha(Ui.Ember, StrongFlashAlpha), FlashPhaseSeconds);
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

        /// <summary>What the bars and buttons make of an event when the stage shows the rest.</summary>
        private void ShowOnBars(DuelEvent e)
        {
            switch (e.Type)
            {
                case DuelEventType.GuardWorn:
                case DuelEventType.GuardBroken:
                    _enemyGuardFlash = 1f;
                    break;

                case DuelEventType.StrikeHitPlayer:
                case DuelEventType.StrikeBlocked:
                    _ghostHold = GhostDelaySeconds;
                    break;

                case DuelEventType.PlayerJabHit:
                case DuelEventType.PlayerSlashHit:
                case DuelEventType.PlayerHeavyHit:
                case DuelEventType.PlayerSpellHit:
                case DuelEventType.CounterHit:
                case DuelEventType.StrikeReflected:
                case DuelEventType.CastLanded:
                case DuelEventType.SpellLanded:
                case DuelEventType.StatusHurt:
                    _enemyGhostHold = GhostDelaySeconds;
                    break;

                case DuelEventType.SpellCast:    _controls.Cast(e.Detail); break;
                case DuelEventType.PlayerHealed: _healGlow = 1f; break;
                case DuelEventType.ArmourBroken: _armourFlash = 1f; break;
                case DuelEventType.FrontChanged: RefreshFrontHud(); break;

                case DuelEventType.OpeningStarted:
                    _openingTotal = e.Amount;
                    _openingFlash = 1f;
                    break;

                case DuelEventType.PatternTriggered:
                    if ((ComboPattern)e.Detail == ComboPattern.Feint) _energyFlash = 1f;
                    else if ((ComboPattern)e.Detail == ComboPattern.Cleave) _openingFlash = 1f;
                    break;
            }
        }

        /// <summary>
        /// A pattern shows only its effect, never a name. Rend and Read change the hit that follows
        /// this event; Feint feeds the energy bar; Cleave holds the opening bar open.
        /// </summary>
        private void ShowPattern(ComboPattern pattern, DuelEnemyView view)
        {
            switch (pattern)
            {
                case ComboPattern.Rend:
                    _rendPending = true;
                    _hitStop = Mathf.Max(_hitStop, HitStopPattern);
                    break;

                case ComboPattern.Read:
                    _readPending = true;
                    break;

                case ComboPattern.Feint:
                    _energyFlash = 1f;
                    Burst(EnergyPoint(), App.Accent, SparksFeint, BurstFeint);
                    break;

                case ComboPattern.Cleave:
                    _openingFlash = 1f;
                    view?.OpenFlare();
                    if (view != null)
                    {
                        Vector2 c = EnemyCentre(view);
                        SpawnStreak(c + new Vector2(0f, StreakTravel * 2f), c - new Vector2(0f, StreakTravel * 2f),
                                    VerticalDegrees, CounterStreakScale, HotWhite, StreakLife);
                    }
                    break;
            }
        }

        private void StrikeFrame(DuelEnemyView view, DuelEnemy enemy, StrikeSide side)
        {
            view?.StrikeLanded(side, enemy?.CurrentAttackId);
            if (enemy != null && _tellEnemy >= 0 && _engine.Enemies[_tellEnemy] == enemy) HideTell();
        }

        /// <summary>Left edge, bottom, right edge: where a blow from this side is felt.</summary>
        private static int HurtEdge(StrikeSide side) => side == StrikeSide.Left ? 0 : side == StrikeSide.Right ? 2 : 1;

        private void ShowTell(DuelEvent e)
        {
            if (e.Side != StrikeSide.Low && e.Side != StrikeSide.Thrust) { HideTell(); return; }
            Place(_tell.rectTransform, e.Side == StrikeSide.Low ? TellLowAnchors : TellThrustAnchors);
            _tellEnemy = e.Enemy;
            _tellTotal = Mathf.Max(e.Amount, GameConfig.MinTellSeconds);
            _tell.color = Ui.Clear;
        }

        private void HideTell()
        {
            _tellEnemy = -1;
            if (_tell != null) _tell.color = Ui.Clear;
        }

        private void DrawTell()
        {
            if (_tellEnemy < 0) return;
            DuelEnemy enemy = _tellEnemy < _engine.Enemies.Count ? _engine.Enemies[_tellEnemy] : null;
            if (enemy == null || enemy.State != EnemyState.Telegraph) { HideTell(); return; }

            float progress = 1f - Mathf.Clamp01(enemy.SecondsToImpact / _tellTotal);
            float scale = Mathf.Lerp(TellStartScale, 1f, progress);
            _tell.rectTransform.localScale = new Vector3(scale, scale, 1f);
            _tell.color = Ui.WithAlpha(enemy.CurrentStrike.Unblockable ? Ui.Blood : Ui.Ember, TellAlpha * progress);
        }

        private void PlayerHit(DuelEnemyView view, float weight, Color colour, float shake, float hitStop,
                               SlashDirection? direction)
        {
            if (view == null) return;

            Vector2 c = EnemyCentre(view);
            if (direction.HasValue)
            {
                SpawnSlash(c, direction.Value, weight, colour);
                view.Flinch(weight, SlashSign(direction.Value));
            }
            else
            {
                // Jabs, heavies and spells: a short thrust, leaning alternately so repeats do not look identical.
                float dir = (_nextStreak & 1) == 0 ? 1f : -1f;
                view.Flinch(weight, dir);
                float degrees = VerticalDegrees + dir * JabLeanDegrees;
                float radians = degrees * Mathf.Deg2Rad;
                Vector2 travel = new Vector2(Mathf.Cos(radians), Mathf.Sin(radians)) * (StreakTravel * JabStreakScale);
                SpawnStreak(c - travel, c + travel, degrees, Mathf.Max(JabStreakScale, weight), colour, StreakLife);
            }
            Burst(c, colour, SparksHitBase + Mathf.RoundToInt(SparksHitPerWeight * weight), Mathf.Max(weight, HitWeightSlash));
            if (shake > 0f) Shake(shake, StrikeSide.Center);
            _hitStop = Mathf.Max(_hitStop, hitStop);
            _enemyGhostHold = GhostDelaySeconds;
        }

        /// <summary>A cut through <paramref name="at"/> travelling the way the finger moved.</summary>
        private void SpawnSlash(Vector2 at, SlashDirection direction, float scale, Color colour)
        {
            switch (direction)
            {
                case SlashDirection.Left:
                case SlashDirection.Right:
                {
                    float dir = direction == SlashDirection.Right ? 1f : -1f;
                    Vector2 travel = new Vector2(StreakTravel * dir, -StreakTravel * StreakDrop);
                    SpawnStreak(at - travel, at + travel, -dir * StreakTiltDegrees, scale, colour, StreakLife);
                    break;
                }
                case SlashDirection.Up:
                    SpawnStreak(at - new Vector2(0f, StreakTravel), at + new Vector2(0f, StreakTravel),
                                VerticalDegrees, scale, colour, StreakLife);
                    break;
                default:
                    SpawnStreak(at + new Vector2(0f, StreakTravel), at - new Vector2(0f, StreakTravel),
                                VerticalDegrees, scale, colour, StreakLife);
                    break;
            }
        }

        private static SlashDirection Mirror(SlashDirection direction) => direction switch
        {
            SlashDirection.Left  => SlashDirection.Right,
            SlashDirection.Right => SlashDirection.Left,
            SlashDirection.Up    => SlashDirection.Down,
            _                    => SlashDirection.Up,
        };

        private static float SlashSign(SlashDirection direction)
            => direction == SlashDirection.Left ? -1f : direction == SlashDirection.Right ? 1f : 0f;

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
            DrawOpening(frame);
            DrawTell();
            DrawHud(frame);
            if (_onStage != null) _casterHud.Draw(_engine, frame);
            else _controls.Draw(_engine, _clock, frame, Accent, UnblockableWindup(), _coach.Teaching);
        }

        private bool UnblockableWindup()
        {
            foreach (DuelEnemy enemy in _engine.Enemies)
                if (enemy.State == EnemyState.Telegraph && enemy.CurrentStrike.Unblockable) return true;
            return false;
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
            Color accent = Accent;

            float guardTarget = _engine.IsBlocking && _onStage == null ? 1f : 0f;
            _guardLevel += (guardTarget - _guardLevel) * (1f - Mathf.Exp(-GuardRate * frame));
            _guardFlash *= Mathf.Exp(-GuardFlashDecay * frame);
            _guard.color = Ui.WithAlpha(Color.Lerp(accent, HotWhite, _guardFlash),
                                        Mathf.Clamp01(_guardLevel * GuardAlpha + _guardFlash * _guardLevel));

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
                if (_onStage == null) _chargeGlow.color = ready ? Ui.WithAlpha(accent, 1f) : Ui.WithAlpha(Ui.Bone, ChargeAlpha * p);
                _chargeFill.fillAmount = p;
                _chargeFill.color = ready ? accent : Ui.WithAlpha(Ui.Bone, ChargeAlpha);
            }
            else if (_chargeFill.color.a > 0f)
            {
                _chargeGlow.color = Ui.Clear;
                _chargeFill.color = Ui.Clear;
            }
        }

        /// <summary>
        /// While the front enemy is open, a pale bar under it shrinks toward its centre as the
        /// opening runs out, turning ember near the end. Hidden while it guards.
        /// </summary>
        private void DrawOpening(float frame)
        {
            DuelEnemy front = _engine.Front;
            bool open = front != null && front.IsOpen;
            float left = open ? front.OpeningTimeLeft : 0f;
            if (left > _openingTotal) _openingTotal = left;   // a pattern can lengthen it without a new event
            float fraction = open && _openingTotal > 0f ? Mathf.Clamp01(left / _openingTotal) : 0f;

            _openingAlpha = Mathf.MoveTowards(_openingAlpha, open ? 1f : 0f, OpeningFadeRate * frame);
            _openingFlash *= Mathf.Exp(-OpeningFlashDecay * frame);

            Color fill = fraction > OpeningWarnFraction ? Ui.Bone : Ui.Ember;
            fill = Color.Lerp(fill, HotWhite, _openingFlash);
            _openingFill.rectTransform.localScale = new Vector3(fraction, 1f, 1f);
            _openingFill.color = Ui.WithAlpha(fill, _openingAlpha);
            _openingTrack.color = Ui.WithAlpha(Ui.Ash, OpeningTrackAlpha * _openingAlpha);
        }

        private void DrawHud(float frame)
        {
            Color accent = Accent;

            float hp = _engine.PlayerHp / _engine.PlayerMaxHp;
            _health.fillAmount = hp;
            _healGlow *= Mathf.Exp(-HealGlowDecay * frame);
            _health.color = Color.Lerp(Ui.WithAlpha(Ui.Bone, HealthFillAlpha), HotWhite, _healGlow);
            _ghostHold -= frame;
            if (_ghostHold <= 0f) _ghostHp = Mathf.MoveTowards(_ghostHp, _engine.PlayerHp, GhostDrainRate * _engine.PlayerMaxHp * frame);
            if (_ghostHp < _engine.PlayerHp) _ghostHp = _engine.PlayerHp;
            _healthGhost.fillAmount = _ghostHp / _engine.PlayerMaxHp;

            _energy.fillAmount = _engine.Energy / GameConfig.EnergyMax;
            _energyFlash *= Mathf.Exp(-EnergyFlashDecay * frame);
            Color energy = AnySpellReady() ? accent : Ui.WithAlpha(Ui.Bone, EnergyIdleAlpha);
            _energy.color = Color.Lerp(energy, HotWhite, _energyFlash);

            DrawStatus();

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

                // Its guard: flashes when worn, pulses when it will knock the next attack away, empty when broken.
                _enemyGuardFlash *= Mathf.Exp(-GuardBarFlashDecay * frame);
                _enemyGuard.fillAmount = front.Broken ? 0f : front.GuardFraction;
                Color guard = front.Braced
                    ? Color.Lerp(Ui.Bone, Ui.Ember, 0.5f + 0.5f * Mathf.Sin(_clock * BracedPulseRate))
                    : Ui.WithAlpha(Ui.Bone, GuardBarAlpha);
                _enemyGuard.color = Color.Lerp(guard, HotWhite, _enemyGuardFlash);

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

            _coach.Draw(frame);
        }

        private bool AnySpellReady()
        {
            for (int i = 0; i < DuelControls.SpellSlots; i++)
                if (_engine.CanCastSpell(i)) return true;
            return _engine.CanCastUltimate;
        }

        /// <summary>Lasting spell effects in a short line under the energy bar; rebuilt only when they change.</summary>
        private void DrawStatus()
        {
            int shield  = Mathf.Min(_engine.ShieldHitsLeft, 9);
            int reflect = Mathf.Min(_engine.ReflectHitsLeft, 9);
            int empower = Mathf.Min(_engine.EmpoweredSlashesLeft, 9);
            int key = shield + reflect * 10 + empower * 100
                    + (_engine.IsHasted ? 1000 : 0) + (_engine.IsEvading ? 2000 : 0)
                    + (_engine.NextOpeningExtended ? 4000 : 0);
            if (key == _shownStatus) return;
            _shownStatus = key;

            _statusText.Clear();
            if (shield  > 0) Status("Shielded ×").Append(shield);
            if (reflect > 0) Status("Reflecting ×").Append(reflect);
            if (empower > 0) Status("Empowered ×").Append(empower);
            if (_engine.IsHasted)            Status("Quickened");
            if (_engine.IsEvading)           Status("Evading");
            if (_engine.NextOpeningExtended) Status("Next opening longer");
            _status.text = _statusText.ToString();
        }

        private StringBuilder Status(string text)
        {
            if (_statusText.Length > 0) _statusText.Append("  ·  ");
            return _statusText.Append(text);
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
            _openingTotal = front.OpeningTimeLeft;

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
                s.Image.color = Ui.WithAlpha(s.Colour, s.Colour.a * (1f - t));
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

            for (int i = 0; i < _rings.Length; i++)
            {
                Ring r = _rings[i];
                if (!r.Live) continue;
                r.Age += frame;
                if (r.Age >= r.Life) { r.Live = false; r.Image.gameObject.SetActive(false); continue; }

                float t = r.Age / r.Life;
                float size = Mathf.Lerp(RingStartSize, RingEndSize, Fx.EaseOut(t)) * r.Scale;
                r.Rect.sizeDelta = new Vector2(size, size);
                r.Image.color = Ui.WithAlpha(r.Colour, r.Colour.a * (1f - Fx.EaseIn(t)));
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

        private void SpawnRing(Vector2 at, Color colour, float scale)
        {
            Ring r = _rings[_nextRing];
            _nextRing = (_nextRing + 1) % _rings.Length;
            r.Age = 0f; r.Life = RingLife; r.Scale = scale; r.Colour = colour; r.Live = true;
            r.Rect.anchoredPosition = at;
            r.Rect.sizeDelta = new Vector2(RingStartSize * scale, RingStartSize * scale);
            r.Image.color = colour;
            r.Image.gameObject.SetActive(true);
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

        /// <summary>Slow rising embers: an enemy dissolving, a boss flaring, a spell leaving the hands.</summary>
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
            UnityEngine.Rect rect = _stage.rect;
            return new Vector2(rect.width, rect.height);
        }

        private Vector2 ScreenPoint(float x, float y)
        {
            Vector2 size = LayerSize();
            return new Vector2((x - 0.5f) * size.x, (y - 0.5f) * size.y);
        }

        private Vector2 EnemyCentre(DuelEnemyView view)
            => view.Centre(LayerSize().y) + _enemyLayer.anchoredPosition;

        private Vector2 SidePoint(StrikeSide side)
            => ScreenPoint(side == StrikeSide.Left ? SideX : side == StrikeSide.Right ? 1f - SideX : 0.5f, StrikeY);

        private Vector2 GuardPoint(StrikeSide side)
        {
            Vector2 point = SidePoint(side);
            point.y = ScreenPoint(0.5f, GuardSparkY).y;
            return point;
        }

        private Vector2 PlayerPoint() => ScreenPoint(0.5f, PlayerY);

        private Vector2 EnergyPoint() => ScreenPoint(EnergyAnchors.center.x, EnergyAnchors.center.y);
    }
}
