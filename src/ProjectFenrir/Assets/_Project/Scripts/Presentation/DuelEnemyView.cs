using Fenrir.Duel;
using UnityEngine;
using UnityEngine.UI;

namespace Fenrir.Presentation
{
    /// <summary>
    /// One duel enemy on screen: its silhouette, where it stands in the pack, and the cue that
    /// shows which side its next strike comes from. Reads engine state every frame and layers
    /// short decaying impulses (flinch, recoil, lunge, pulse) on top for hits the state cannot show.
    /// </summary>
    internal sealed class DuelEnemyView
    {
        // ── Placement ─────────────────────────────────────────────────────────
        public  const float AnchorY            = 0.47f;   // silhouette centre, fraction of screen height
        private const float FrontSize          = 860f;    // reference pixels
        private const float BossSize           = 1000f;
        private const float BackOffsetFraction = 0.26f;   // of layer width, per ring behind the front
        private const float BackLiftFraction   = 0.05f;   // further away sits higher, nearer the horizon
        private const float BackScale          = 0.58f;
        private const float BackAlpha          = 0.55f;
        private const float BackGlow           = 0.45f;
        private const float FollowRate         = 7f;      // how fast a pack member slides to its new place

        // ── Idle ──────────────────────────────────────────────────────────────
        private const float BreathRate  = 1.9f;
        private const float BreathScale = 0.018f;
        private const float BreathBob   = 6f;

        // ── Telegraph ─────────────────────────────────────────────────────────
        private const float RearShrink       = 0.07f;
        private const float RearLift         = 38f;
        private const float RearTiltDegrees  = 7f;
        private const float RearShift        = 55f;
        private const float TelegraphGlow    = 1.4f;
        private const float UnblockableGlow  = 2.4f;
        private const float TrembleFrom      = 0.75f;
        private const float TrembleRate      = 70f;
        private const float TrembleAmplitude = 7f;
        private const float AttackPoseFrom   = 0.72f;   // of the wind-up; earlier would give the strike away too soon
        private const float AttackPoseHold   = 0.25f;   // lunge impulse level above which the pose stays
        private const string AttackSuffix    = "_attack";
        private const string BodySuffix      = "_body";

        // ── Hit states ────────────────────────────────────────────────────────
        private const float WobbleRate      = 15f;
        private const float WobbleDegrees   = 6f;
        private const float WobbleShift     = 14f;
        private const float StaggerGlow     = 0.7f;
        private const float SlumpDrop       = 45f;
        private const float SlumpSquash     = 0.93f;
        private const float SlumpTiltDegrees = 4f;
        private const float StunGlow        = 0.35f;
        private const float StunFlickerRate = 22f;

        // ── Impulses (set by events, decay exponentially) ─────────────────────
        private const float FlinchShrink  = 0.06f;
        private const float FlinchShift   = 40f;
        private const float FlinchTilt    = 5f;
        private const float FlinchDecay   = 9f;
        private const float RecoilShrink  = 0.12f;
        private const float RecoilLift    = 35f;
        private const float RecoilDecay   = 5f;
        private const float LungeGrow     = 0.10f;
        private const float LungeDrop     = 30f;
        private const float LungeDecay    = 10f;
        private const float PulseGrow     = 0.09f;
        private const float PulseGlow     = 2.5f;
        private const float PulseDecay    = 3f;
        private const float FlashGlow     = 1.6f;
        private const float FlashDecay    = 12f;

        // ── Death ─────────────────────────────────────────────────────────────
        public  const float DeathSeconds = 0.7f;
        private const float DeathSink    = 120f;
        private const float DeathSwell   = 0.08f;
        private const float DeathFlare   = 2f;

        // ── Strike cue ────────────────────────────────────────────────────────
        private const float CueBaseAlpha       = 0.3f;    // visible from the first frame of the wind-up
        private const float CueFadeRate        = 6f;
        private const float CueHotFrom         = 0.8f;    // last stretch turns white-hot
        private const float StreakLength       = 760f;
        private const float StreakThickness    = 190f;
        private const float StreakStartScale   = 0.45f;
        private const float SideStreakDegrees  = 38f;
        private const float CentreStreakDegrees = 90f;
        private const float SideCueX           = 0.21f;
        private const float CueY               = 0.55f;
        private const float OrbSize            = 150f;
        private const float OrbGrowth          = 1.6f;
        private const float ProjectileStreakAlpha = 0.45f;
        private const float UnblockableCueScale = 1.45f;
        private const float UnblockablePulseRate = 14f;
        private const float UnblockablePulseDepth = 0.2f;
        private const float StunFlickerDepth   = 0.25f;
        private const float WobbleSwayRatio    = 0.5f;
        private const float EdgeOutside        = 0.12f;   // side cue glow sits partly off-screen
        private const float EdgeInside         = 0.13f;
        private const float EdgeMarginY        = 0.02f;
        private const float CentreEdgeInset    = 0.22f;
        private const float CentreEdgeBelow    = 0.22f;
        private const float CentreEdgeAbove    = 0.20f;

        private static readonly Color HotGlow      = new Color(1f, 0.80f, 0.40f, 1f);
        private static readonly Color HotCue       = new Color(1f, 0.93f, 0.78f, 1f);
        private static readonly Color ArmouredBody = Color.Lerp(Ui.Ink, Ui.Ash, 0.35f);
        private static readonly Color HitBody      = Color.Lerp(Ui.Ink, Ui.Ash, 0.8f);

        public RectTransform Root { get; }
        public int  Rank  { get; private set; }
        public bool Bound => _enemy != null;

        private readonly CanvasGroup _group;
        private readonly LayeredArt _art;
        private readonly RectTransform _cue;
        private readonly RectTransform _edgeRect;
        private readonly RectTransform _streakRect;
        private readonly RectTransform _orbRect;
        private readonly Image _edge;
        private readonly Image _streak;
        private readonly Image _orb;

        private DuelEnemy _enemy;
        private string _idleArt;
        private string _attackArt;     // null when this enemy has no attack image
        private bool   _attackPose;
        private float _seed;
        private float _x, _y, _scale = 1f, _presence = 1f;
        private float _flinch, _flinchDir, _recoil, _lunge, _pulse, _flash;
        private float _deathAge = -1f;

        private float _cueAlpha;
        private float _cueProgress;
        private bool  _cueUnblockable;
        private bool  _cueProjectile;
        private StrikeSide _cueSide;

        public DuelEnemyView(Transform enemyLayer, Transform cueLayer, int index)
        {
            Root = Ui.Rect(enemyLayer, "Enemy" + index);
            Root.anchorMin = Root.anchorMax = new Vector2(0.5f, AnchorY);
            _group = Ui.Group(Root.gameObject);
            _group.blocksRaycasts = false;
            _group.interactable = false;
            _art = LayeredArt.Create(Root, "Art");

            _cue = Ui.Rect(cueLayer, "Cue" + index);
            _edge = Ui.Solid(_cue, "Edge", Ui.Clear);
            _edge.sprite = Art.Get("glow_soft");
            _edgeRect = _edge.rectTransform;
            _streak = Ui.Picture(_cue, "Streak", Art.Get("slash"), Ui.Clear);
            _streak.preserveAspect = false;
            _streakRect = _streak.rectTransform;
            _orb = Ui.Picture(_cue, "Orb", Art.Get("glow_soft"), Ui.Clear);
            _orbRect = _orb.rectTransform;
            _cue.gameObject.SetActive(false);
            Root.gameObject.SetActive(false);
        }

        /// <summary>Ties the view to a new fight's enemy and clears everything left from the last one.</summary>
        public void Bind(DuelEnemy enemy, int rank, float seed, float layerWidth, float layerHeight)
        {
            _enemy = enemy;
            _seed  = seed;
            Rank   = rank;

            float size = enemy.Definition.IsBoss ? BossSize : FrontSize;
            Root.sizeDelta = new Vector2(size, size);
            _idleArt    = enemy.Definition.Id;
            _attackArt  = Art.Has(_idleArt + AttackSuffix + BodySuffix) ? _idleArt + AttackSuffix : null;
            _attackPose = false;
            _art.SetArt(_idleArt);
            _art.SetAccent(Ui.Ember);
            _art.SetGlowLevel(1f);
            _art.SetBodyColour(Ui.Ink);

            TargetFor(rank, layerWidth, layerHeight, out _x, out _y, out _scale, out _presence);
            _flinch = _recoil = _lunge = _pulse = _flash = 0f;
            _deathAge = -1f;
            _cueAlpha = 0f;
            _cueProgress = 0f;
            Root.localEulerAngles = Vector3.zero;
            _cue.gameObject.SetActive(false);
            Root.gameObject.SetActive(true);
        }

        public void Unbind()
        {
            _enemy = null;
            _cue.gameObject.SetActive(false);
            Root.gameObject.SetActive(false);
        }

        /// <summary>Centre of the silhouette relative to the screen centre, in reference pixels.</summary>
        public Vector2 Centre(float layerHeight)
            => Root.anchoredPosition + new Vector2(0f, (AnchorY - 0.5f) * layerHeight);

        public float Presence => _presence;

        // ── Event impulses ────────────────────────────────────────────────────

        public void OnTelegraph(StrikeSide side, bool unblockable, bool projectile)
        {
            _cueSide        = side;
            _cueUnblockable = unblockable;
            _cueProjectile  = projectile;
            LayoutCue(side, unblockable);
            _cue.gameObject.SetActive(true);
        }

        public void Flinch(float weight, float direction)
        {
            _flinch    = Mathf.Max(_flinch, weight);
            _flinchDir = direction;
            _flash     = Mathf.Max(_flash, weight);
        }

        public void Recoil()
        {
            _recoil = 1f;
            _flash  = 1f;
        }

        public void Lunge() => _lunge = 1f;
        public void Pulse() => _pulse = 1f;
        public void Flash(float amount) => _flash = Mathf.Max(_flash, amount);
        public void Die()   => _deathAge = 0f;

        // ── Per frame ─────────────────────────────────────────────────────────

        public void SetRank(int rank) => Rank = rank;

        public void Draw(float dt, float clock, float layerWidth, float layerHeight)
        {
            if (_enemy == null) return;

            TargetFor(Rank, layerWidth, layerHeight, out float tx, out float ty, out float ts, out float tp);
            float follow = 1f - Mathf.Exp(-FollowRate * dt);
            _x        += (tx - _x) * follow;
            _y        += (ty - _y) * follow;
            _scale    += (ts - _scale) * follow;
            _presence += (tp - _presence) * follow;

            float breath = Mathf.Sin((clock + _seed) * BreathRate);
            float sx = 1f, sy = 1f + breath * BreathScale;
            float ox = 0f, oy = breath * BreathBob;
            float rot = 0f;
            float glow = 1f;
            Color accent = HeatColour();

            switch (_enemy.State)
            {
                case EnemyState.Telegraph:
                {
                    float p    = _enemy.TelegraphProgress;
                    float rear = Fx.EaseOut(p);
                    float sign = SideSign(_enemy.CurrentStrike.Side);
                    sx  *= 1f - RearShrink * rear;
                    sy  *= 1f - RearShrink * rear;
                    oy  += RearLift * rear;
                    ox  += sign * RearShift * rear;
                    rot += sign * RearTiltDegrees * rear;
                    if (p > TrembleFrom)
                        ox += Mathf.Sin(clock * TrembleRate) * TrembleAmplitude * (p - TrembleFrom) / (1f - TrembleFrom);

                    if (_enemy.CurrentStrike.Unblockable)
                    {
                        glow  += UnblockableGlow * p;
                        accent = Color.Lerp(accent, Ui.Blood, p);
                    }
                    else
                    {
                        glow += TelegraphGlow * p;
                    }
                    break;
                }
                case EnemyState.Staggered:
                    rot  += Mathf.Sin(clock * WobbleRate) * WobbleDegrees;
                    ox   += Mathf.Sin(clock * WobbleRate * WobbleSwayRatio) * WobbleShift;
                    glow *= StaggerGlow;
                    break;

                case EnemyState.Stunned:
                    oy   -= SlumpDrop;
                    sy   *= SlumpSquash;
                    rot  += SlumpTiltDegrees;
                    glow *= StunGlow * (1f - StunFlickerDepth + StunFlickerDepth * Mathf.Sin(clock * StunFlickerRate));
                    break;
            }

            float impulse = 1f - _flinch * FlinchShrink - _recoil * RecoilShrink + _lunge * LungeGrow + _pulse * PulseGrow;
            sx  *= impulse;
            sy  *= impulse;
            ox  += _flinchDir * _flinch * FlinchShift;
            oy  += _recoil * RecoilLift - _lunge * LungeDrop;
            rot += _flinchDir * _flinch * FlinchTilt;
            glow += _flash * FlashGlow + _pulse * PulseGlow;

            float decayFlinch = Mathf.Exp(-FlinchDecay * dt);
            _flinch *= decayFlinch;
            _recoil *= Mathf.Exp(-RecoilDecay * dt);
            _lunge  *= Mathf.Exp(-LungeDecay * dt);
            _pulse  *= Mathf.Exp(-PulseDecay * dt);
            _flash  *= Mathf.Exp(-FlashDecay * dt);

            float alpha = Mathf.Lerp(BackAlpha, 1f, _presence);
            glow *= Mathf.Lerp(BackGlow, 1f, _presence);

            if (_deathAge >= 0f)
            {
                _deathAge += dt;
                float t = Mathf.Clamp01(_deathAge / DeathSeconds);
                alpha *= 1f - Fx.EaseIn(t);
                oy    -= DeathSink * Fx.EaseIn(t);
                sx    *= 1f + DeathSwell * t;
                sy    *= 1f + DeathSwell * t;
                glow  += DeathFlare * (1f - t);
                if (t >= 1f && Root.gameObject.activeSelf) Root.gameObject.SetActive(false);
            }

            Root.anchoredPosition = new Vector2(_x + ox * _scale, _y + oy * _scale);
            Root.localScale       = new Vector3(sx * _scale, sy * _scale, 1f);
            Root.localEulerAngles = new Vector3(0f, 0f, rot);
            _group.alpha = alpha;

            bool attacking = _lunge > AttackPoseHold
                          || (_enemy.State == EnemyState.Telegraph && _enemy.TelegraphProgress >= AttackPoseFrom);
            if (_attackArt != null && attacking != _attackPose)
            {
                _attackPose = attacking;
                _art.SetArt(attacking ? _attackArt : _idleArt);
            }

            Color body = _enemy.ArmourActive ? ArmouredBody : Ui.Ink;
            _art.SetBodyColour(Color.Lerp(body, HitBody, Mathf.Clamp01(_flash)));
            _art.SetAccent(accent);
            _art.SetGlowLevel(glow);

            DrawCue(dt, clock);
        }

        private void DrawCue(float dt, float clock)
        {
            bool telegraph = _enemy.State == EnemyState.Telegraph;
            if (telegraph)
            {
                _cueProgress = _enemy.TelegraphProgress;
                float build  = _cueUnblockable ? _cueProgress : _cueProgress * _cueProgress;
                _cueAlpha    = CueBaseAlpha + (1f - CueBaseAlpha) * build;
                if (_cueUnblockable)
                    _cueAlpha *= 1f - UnblockablePulseDepth + UnblockablePulseDepth * Mathf.Sin(clock * UnblockablePulseRate);
            }
            else
            {
                _cueAlpha -= CueFadeRate * dt;
            }

            if (_cueAlpha <= 0f)
            {
                _cueAlpha = 0f;
                if (_cue.gameObject.activeSelf) _cue.gameObject.SetActive(false);
                return;
            }

            float p = _cueProgress;
            Color colour = _cueUnblockable
                ? Ui.Blood
                : Color.Lerp(Ui.Ember, HotCue, Mathf.Clamp01((p - CueHotFrom) / (1f - CueHotFrom)));
            float size = _cueUnblockable ? UnblockableCueScale : 1f;

            _edge.color = Ui.WithAlpha(colour, _cueAlpha);

            float streakScale = Mathf.Lerp(StreakStartScale, 1f, Fx.EaseIn(p)) * size;
            _streakRect.localScale = new Vector3(streakScale, streakScale, 1f);
            _streak.color = Ui.WithAlpha(colour, _cueAlpha * (_cueProjectile ? ProjectileStreakAlpha : 1f));

            if (_cueProjectile)
            {
                float orb = 1f + OrbGrowth * Fx.EaseIn(p);
                _orbRect.localScale = new Vector3(orb, orb, 1f);
                _orb.color = Ui.WithAlpha(Color.Lerp(colour, HotCue, p), _cueAlpha);
            }
            else if (_orb.color.a > 0f)
            {
                _orb.color = Ui.Clear;
            }
        }

        private void LayoutCue(StrikeSide side, bool unblockable)
        {
            float grow = unblockable ? UnblockableCueScale : 1f;
            switch (side)
            {
                case StrikeSide.Left:
                    Ui.Anchor(_edgeRect, -EdgeOutside * grow, EdgeMarginY, EdgeInside * grow, 1f - EdgeMarginY);
                    PlaceStreak(SideCueX, -SideStreakDegrees);
                    break;
                case StrikeSide.Right:
                    Ui.Anchor(_edgeRect, 1f - EdgeInside * grow, EdgeMarginY, 1f + EdgeOutside * grow, 1f - EdgeMarginY);
                    PlaceStreak(1f - SideCueX, SideStreakDegrees);
                    break;
                default:
                    Ui.Anchor(_edgeRect, CentreEdgeInset, -CentreEdgeBelow * grow, 1f - CentreEdgeInset, CentreEdgeAbove * grow);
                    PlaceStreak(0.5f, CentreStreakDegrees);
                    break;
            }
        }

        private void PlaceStreak(float x, float degrees)
        {
            var anchor = new Vector2(x, CueY);
            _streakRect.anchorMin = _streakRect.anchorMax = anchor;
            _streakRect.pivot = new Vector2(0.5f, 0.5f);
            _streakRect.sizeDelta = new Vector2(StreakLength, StreakThickness);
            _streakRect.anchoredPosition = Vector2.zero;
            _streakRect.localEulerAngles = new Vector3(0f, 0f, degrees);

            _orbRect.anchorMin = _orbRect.anchorMax = anchor;
            _orbRect.pivot = new Vector2(0.5f, 0.5f);
            _orbRect.sizeDelta = new Vector2(OrbSize, OrbSize);
            _orbRect.anchoredPosition = Vector2.zero;
        }

        /// <summary>Boss glow runs hotter with each phase.</summary>
        private Color HeatColour()
        {
            int phases = _enemy.Definition.Phases.Length;
            if (phases < 2) return Ui.Ember;
            return Color.Lerp(Ui.Ember, HotGlow, (float)_enemy.Phase / (phases - 1));
        }

        /// <summary>Front centred; the rest alternate right and left, further back with each ring.</summary>
        private static void TargetFor(int rank, float width, float height,
                                      out float x, out float y, out float scale, out float presence)
        {
            if (rank <= 0)
            {
                x = 0f; y = 0f; scale = 1f; presence = 1f;
                return;
            }

            int   ring = (rank + 1) / 2;
            float side = rank % 2 == 1 ? 1f : -1f;
            x        = side * ring * BackOffsetFraction * width;
            y        = ring * BackLiftFraction * height;
            scale    = Mathf.Pow(BackScale, ring);
            presence = 0f;
        }

        public static float SideSign(StrikeSide side)
            => side == StrikeSide.Left ? -1f : side == StrikeSide.Right ? 1f : 0f;
    }
}
