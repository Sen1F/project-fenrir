using Fenrir.Run;
using UnityEngine;
using UnityEngine.UI;

namespace Fenrir.Presentation
{
    /// <summary>
    /// The animated forest behind every screen: sky, horizon glow, three tree-line layers,
    /// rising embers and a vignette, plus dim and flash overlays. Zone moods cross-fade;
    /// motion runs on unscaled time so hit-stops and pauses do not freeze the world.
    /// Draw order, bottom to top: sky, glow, moon rim, far, mid, embers, near, vignette, dim, flash.
    /// </summary>
    public sealed class Backdrop : MonoBehaviour
    {
        // ── Timing ────────────────────────────────────────────────────────────
        private const float ZoneFadeSeconds   = 1.1f;
        private const float AccentFadeRate    = 2.5f;   // per second, exponential
        private const float PulsePeriod       = 7.5f;
        private const float PulseDepth        = 0.18f;

        // ── Layer geometry, in reference pixels ───────────────────────────────
        // Overscan must exceed drift plus full nudge so no edge shows; holds at 19.5:9 because
        // layers stretch with the parent and the pad is added on top.
        private const float LayerPadX = 260f;
        private const float LayerPadY = 70f;
        private const float VignettePad = 40f;

        private const float FarDriftAmp  = 28f, MidDriftAmp  = 46f, NearDriftAmp  = 70f;
        private const float FarDriftSecs = 95f, MidDriftSecs = 71f, NearDriftSecs = 53f;
        private const float FarNudgeX    = 22f, MidNudgeX    = 55f, NearNudgeX    = 120f;
        private const float FarNudgeY    = 8f,  MidNudgeY    = 22f, NearNudgeY    = 45f;
        private const float NudgeAttackRate = 18f;   // how fast layers reach the kick
        private const float NudgeReleaseRate = 3.5f; // how fast the kick dies away

        private const float GlowHalfWidth  = 0.85f;  // fraction of parent, either side of centre
        private const float GlowHalfHeight = 0.42f;
        private const float RimBottom = 0.55f, RimTop = 1.35f, RimOverhang = 0.2f;

        // ── Embers ────────────────────────────────────────────────────────────
        private const int   EmberPool        = 56;
        private const float EmberRiseSpeed   = 95f;   // px/s at speed 1
        private const float EmberSpeedJitter = 0.35f;
        private const float EmberLifeMin     = 3.5f, EmberLifeMax = 7f;
        private const float EmberSizeMin     = 9f,   EmberSizeMax = 26f;
        private const float EmberWanderAmp   = 38f;   // px/s sideways
        private const float EmberWanderFreqMin = 0.6f, EmberWanderFreqMax = 1.6f;
        private const float EmberFlickerFreqMin = 5f,  EmberFlickerFreqMax = 13f;
        private const float EmberFlickerDepth = 0.35f;
        private const float EmberFadeInPart  = 0.15f;
        private const float EmberFadeOutPart = 0.45f;
        private const float EmberBrightMin   = 0.55f;
        private const float EmberSpawnBelow  = 20f;
        private const float EmberMaxBacklog  = 3f;    // caps catch-up bursts after a stall

        // ── Accent and night ──────────────────────────────────────────────────
        private const float AccentGlowBlend  = 0.35f;
        private const float AccentEmberBlend = 0.45f;
        private const float NightSkyScale    = 0.45f;
        private const float NightLayerScale  = 0.6f;
        private const float NightSkyCool     = 0.35f;
        private const float NightLayerCool   = 0.2f;
        private const float NightGlowScale   = 0.5f;
        private const float NightRimAlpha    = 0.16f;
        private const float NightEmberRate   = 0.4f;
        private const float NightEmberBright = 1.35f;
        private const float NightVignetteAdd = 0.1f;
        private static readonly Color NightCool = new Color(0.05f, 0.07f, 0.15f, 1f);
        private static readonly Color MoonRim   = new Color(0.60f, 0.70f, 0.90f, 1f);

        private const float Hidden = 0.002f;          // alpha below which an overlay stops drawing
        private const int   SkyGradientSteps = 64;
        private const float SkyGradientCurve = 1.3f;
        private const float TwoPi = Mathf.PI * 2f;

        private const string FarImage = "bg_far", MidImage = "bg_mid", NearImage = "bg_near";
        private const string GlowImage = "glow_soft", EmberImage = "ember", VignetteImage = "vignette";

        // ── Zone palettes ─────────────────────────────────────────────────────
        private struct Look
        {
            public string Zone;
            public Color SkyTop, SkyLow, Glow;
            public float GlowStrength, GlowY;
            public Color Far, Mid, Near, Ember;
            public float EmberRate;       // spawns per second
            public float EmberSpeed;      // multiple of EmberRiseSpeed
            public float EmberSpread;     // fraction of width embers rise from, centred
            public float EmberBright;
            public float Rim;
            public float Vignette;
        }

        private static readonly Look Neutral = new Look
        {
            Zone = "", SkyTop = C(0.030f, 0.028f, 0.034f), SkyLow = C(0.085f, 0.075f, 0.080f),
            Glow = C(0.60f, 0.35f, 0.20f), GlowStrength = 0.10f, GlowY = 0.30f,
            Far = C(0.100f, 0.095f, 0.100f), Mid = C(0.060f, 0.055f, 0.060f), Near = C(0.020f, 0.018f, 0.020f),
            Ember = C(1.00f, 0.50f, 0.20f), EmberRate = 1f, EmberSpeed = 0.7f, EmberSpread = 1f,
            EmberBright = 0.8f, Rim = 0f, Vignette = 0.90f,
        };

        /// <summary>Not a part of the forest a run goes through: the night the ravine lies in, behind the title.</summary>
        public const string ZoneTitle = "title";

        private static readonly Look[] Zones =
        {
            new Look // Cold, dark blue, with a last glow behind the ground.
            {
                Zone = ZoneTitle, SkyTop = C(0.022f, 0.032f, 0.058f), SkyLow = C(0.110f, 0.160f, 0.240f),
                Glow = C(1.00f, 0.40f, 0.12f), GlowStrength = 0.30f, GlowY = 0.05f,
                Far = C(0.062f, 0.088f, 0.135f), Mid = C(0.026f, 0.034f, 0.050f), Near = C(0.012f, 0.014f, 0.020f),
                Ember = C(1.00f, 0.50f, 0.18f), EmberRate = 3f, EmberSpeed = 0.8f, EmberSpread = 1f,
                EmberBright = 1f, Rim = 0f, Vignette = 0.85f,
            },
            new Look // Edge of the forest at dusk: grey-violet, a thin ember line low down.
            {
                Zone = RunPath.ZoneThreshold, SkyTop = C(0.10f, 0.09f, 0.15f), SkyLow = C(0.30f, 0.22f, 0.30f),
                Glow = C(0.95f, 0.45f, 0.20f), GlowStrength = 0.35f, GlowY = 0.30f,
                Far = C(0.22f, 0.19f, 0.25f), Mid = C(0.11f, 0.10f, 0.13f), Near = C(0.030f, 0.025f, 0.035f),
                Ember = C(1.00f, 0.55f, 0.25f), EmberRate = 3f, EmberSpeed = 0.8f, EmberSpread = 1f,
                EmberBright = 0.9f, Rim = 0f, Vignette = 0.85f,
            },
            new Look // Grey ash, low light, few embers.
            {
                Zone = RunPath.ZoneAshwood, SkyTop = C(0.09f, 0.09f, 0.09f), SkyLow = C(0.22f, 0.21f, 0.20f),
                Glow = C(0.75f, 0.40f, 0.22f), GlowStrength = 0.22f, GlowY = 0.28f,
                Far = C(0.26f, 0.25f, 0.24f), Mid = C(0.13f, 0.125f, 0.12f), Near = C(0.035f, 0.033f, 0.032f),
                Ember = C(1.00f, 0.50f, 0.20f), EmberRate = 2f, EmberSpeed = 0.7f, EmberSpread = 1f,
                EmberBright = 0.8f, Rim = 0f, Vignette = 0.88f,
            },
            new Look // Open ground lit orange from below, embers everywhere.
            {
                Zone = RunPath.ZoneEmberFields, SkyTop = C(0.12f, 0.06f, 0.05f), SkyLow = C(0.55f, 0.22f, 0.08f),
                Glow = C(1.00f, 0.50f, 0.15f), GlowStrength = 0.75f, GlowY = 0.22f,
                Far = C(0.30f, 0.14f, 0.08f), Mid = C(0.14f, 0.06f, 0.04f), Near = C(0.040f, 0.020f, 0.015f),
                Ember = C(1.00f, 0.55f, 0.18f), EmberRate = 14f, EmberSpeed = 1.0f, EmberSpread = 1f,
                EmberBright = 1f, Rim = 0f, Vignette = 0.80f,
            },
            new Look // Narrow and deep: red-black, glow rising from the floor.
            {
                Zone = RunPath.ZoneRavine, SkyTop = C(0.04f, 0.015f, 0.02f), SkyLow = C(0.30f, 0.05f, 0.04f),
                Glow = C(0.90f, 0.15f, 0.06f), GlowStrength = 0.60f, GlowY = 0.05f,
                Far = C(0.20f, 0.05f, 0.05f), Mid = C(0.09f, 0.02f, 0.02f), Near = C(0.025f, 0.005f, 0.008f),
                Ember = C(1.00f, 0.32f, 0.12f), EmberRate = 7f, EmberSpeed = 1.2f, EmberSpread = 0.55f,
                EmberBright = 1f, Rim = 0f, Vignette = 0.95f,
            },
            new Look // The hot core: brightest glow, embers streaming upward.
            {
                Zone = RunPath.ZoneSanctum, SkyTop = C(0.15f, 0.04f, 0.02f), SkyLow = C(0.85f, 0.35f, 0.08f),
                Glow = C(1.00f, 0.62f, 0.22f), GlowStrength = 1.00f, GlowY = 0.15f,
                Far = C(0.38f, 0.13f, 0.05f), Mid = C(0.18f, 0.05f, 0.02f), Near = C(0.050f, 0.015f, 0.010f),
                Ember = C(1.00f, 0.70f, 0.30f), EmberRate = 22f, EmberSpeed = 2.0f, EmberSpread = 0.9f,
                EmberBright = 1.1f, Rim = 0f, Vignette = 0.78f,
            },
        };

        private static Color C(float r, float g, float b) => new Color(r, g, b, 1f);
        private static Sprite _skyGradient;

        // ── State ─────────────────────────────────────────────────────────────
        private RectTransform _root, _far, _mid, _near, _glowRect, _emberRect;
        private Image _sky, _skyTop, _glow, _rim, _farImage, _midImage, _nearImage, _vignette, _dim, _flash;

        private Look _from, _to, _current;
        private float _fadeT = 1f;
        private bool _hasZone;
        private string _zone;
        private bool _night;

        private Color _accent = new Color(1f, 1f, 1f, 0f);   // alpha is blend weight
        private Color _accentTarget = new Color(1f, 1f, 1f, 0f);

        private float _dimFrom, _dimTo, _dimT = 1f, _dimSeconds;
        private Color _flashColour;
        private float _flashT = 1f, _flashSeconds;

        private Vector2 _kick, _nudge;
        private float _clock;
        private float _drift0, _drift1, _drift2;

        private readonly Image[] _emberImages = new Image[EmberPool];
        private readonly RectTransform[] _emberRects = new RectTransform[EmberPool];
        private readonly bool[] _alive = new bool[EmberPool];
        private readonly float[] _age = new float[EmberPool], _life = new float[EmberPool];
        private readonly float[] _x = new float[EmberPool], _y = new float[EmberPool], _vy = new float[EmberPool];
        private readonly float[] _wanderPhase = new float[EmberPool], _wanderFreq = new float[EmberPool];
        private readonly float[] _flickerPhase = new float[EmberPool], _flickerFreq = new float[EmberPool];
        private readonly float[] _bright = new float[EmberPool];
        private float _spawnDebt;
        private int _cursor;

        // ── API ───────────────────────────────────────────────────────────────

        public static Backdrop Create(RectTransform parent)
        {
            RectTransform root = Ui.Rect(parent, "Backdrop");
            root.SetAsFirstSibling();
            var backdrop = root.gameObject.AddComponent<Backdrop>();
            backdrop.Build(root);
            return backdrop;
        }

        public void SetZone(string zone, bool night)
        {
            if (_hasZone && _zone == zone && _night == night) return;
            _hasZone = true;
            _zone = zone;
            _night = night;

            Look look = Neutral;
            for (int i = 0; i < Zones.Length; i++)
                if (Zones[i].Zone == zone) { look = Zones[i]; break; }

            _from = _current;
            _to = night ? Night(look) : look;
            _fadeT = 0f;
        }

        public void SetDim(float amount, float seconds)
        {
            _dimFrom = _dim.color.a;
            _dimTo = Mathf.Clamp01(amount);
            _dimSeconds = Mathf.Max(0f, seconds);
            _dimT = 0f;
            if (_dimSeconds <= 0f) { _dimT = 1f; SetAlpha(_dim, _dimTo); }
        }

        public void Nudge(Vector2 offset)
        {
            _kick.x = Mathf.Clamp(_kick.x + offset.x, -1f, 1f);
            _kick.y = Mathf.Clamp(_kick.y + offset.y, -1f, 1f);
        }

        public void Flash(Color colour, float seconds)
        {
            _flashColour = colour;
            _flashSeconds = Mathf.Max(0f, seconds);
            _flashT = 0f;
            _flash.color = colour;
            _flash.enabled = colour.a > Hidden && _flashSeconds > 0f;
        }

        public void SetAccent(Color colour)
        {
            _accentTarget = new Color(colour.r, colour.g, colour.b, 1f);
            // First accent takes the colour at once and only fades in its weight.
            if (_accent.a <= 0f) _accent = new Color(colour.r, colour.g, colour.b, 0f);
        }

        // ── Build ─────────────────────────────────────────────────────────────

        private void Build(RectTransform root)
        {
            _root = root;
            Sprite glowSprite = Art.Get(GlowImage);

            _sky = Ui.Solid(root, "Sky", Neutral.SkyLow);
            _skyTop = Ui.Solid(root, "SkyTop", Neutral.SkyTop);
            _skyTop.sprite = SkyGradient();

            _glow = Ui.Solid(root, "HorizonGlow", Ui.Clear);
            _glow.sprite = glowSprite;
            _glowRect = _glow.rectTransform;

            _rim = Ui.Solid(root, "MoonRim", Ui.Clear);
            _rim.sprite = glowSprite;
            Ui.Anchor(_rim.rectTransform, -RimOverhang, RimBottom, 1f + RimOverhang, RimTop);
            _rim.enabled = false;

            _farImage = Layer(root, "Far", FarImage, out _far);
            _midImage = Layer(root, "Mid", MidImage, out _mid);

            _emberRect = Ui.Rect(root, "Embers");
            Sprite emberSprite = Art.Get(EmberImage);
            for (int i = 0; i < EmberPool; i++)
            {
                Image image = Ui.Solid(_emberRect, "Ember", Ui.Clear);
                image.sprite = emberSprite;
                image.enabled = false;
                RectTransform rect = image.rectTransform;
                rect.anchorMin = rect.anchorMax = Vector2.zero;
                rect.pivot = new Vector2(0.5f, 0.5f);
                _emberImages[i] = image;
                _emberRects[i] = rect;
            }

            _nearImage = Layer(root, "Near", NearImage, out _near);

            _vignette = Ui.Solid(root, "Vignette", Color.black);
            _vignette.sprite = Art.Get(VignetteImage);
            RectTransform vignetteRect = _vignette.rectTransform;
            vignetteRect.offsetMin = new Vector2(-VignettePad, -VignettePad);
            vignetteRect.offsetMax = new Vector2(VignettePad, VignettePad);

            _dim = Ui.Solid(root, "Dim", Ui.Clear);
            _dim.enabled = false;
            _flash = Ui.Solid(root, "Flash", Ui.Clear);
            _flash.enabled = false;

            _drift0 = Random.value * TwoPi;
            _drift1 = Random.value * TwoPi;
            _drift2 = Random.value * TwoPi;

            _from = _to = _current = Neutral;
            ApplyLook();
        }

        private static Image Layer(RectTransform root, string name, string art, out RectTransform rect)
        {
            Image image = Ui.Solid(root, name, Color.black);
            image.sprite = Art.Get(art);
            image.preserveAspect = false;
            rect = image.rectTransform;
            rect.offsetMin = new Vector2(-LayerPadX, -LayerPadY);
            rect.offsetMax = new Vector2(LayerPadX, LayerPadY);
            return image;
        }

        /// <summary>Vertical white ramp, transparent at the bottom; tinted with the sky's top colour.</summary>
        private static Sprite SkyGradient()
        {
            if (_skyGradient != null) return _skyGradient;
            var texture = new Texture2D(1, SkyGradientSteps, TextureFormat.RGBA32, false)
            {
                wrapMode = TextureWrapMode.Clamp,
                filterMode = FilterMode.Bilinear,
                hideFlags = HideFlags.HideAndDontSave,
            };
            for (int y = 0; y < SkyGradientSteps; y++)
            {
                float t = y / (float)(SkyGradientSteps - 1);
                texture.SetPixel(0, y, new Color(1f, 1f, 1f, Mathf.Pow(t, SkyGradientCurve)));
            }
            texture.Apply();
            _skyGradient = Sprite.Create(texture, new Rect(0f, 0f, 1f, SkyGradientSteps), new Vector2(0.5f, 0.5f), 1f);
            return _skyGradient;
        }

        // ── Frame ─────────────────────────────────────────────────────────────

        private void Update()
        {
            if (_root == null) return;
            float dt = Time.unscaledDeltaTime;
            _clock += dt;

            if (_fadeT < 1f)
            {
                _fadeT = Mathf.Min(1f, _fadeT + dt / ZoneFadeSeconds);
                _current = Lerp(_from, _to, Fx.EaseInOut(_fadeT));
            }

            float accentStep = 1f - Mathf.Exp(-AccentFadeRate * dt);
            _accent = Color.Lerp(_accent, _accentTarget, accentStep);

            ApplyLook();
            UpdateLayers(dt);
            UpdateEmbers(dt);
            UpdateOverlays(dt);
        }

        private void ApplyLook()
        {
            _sky.color = _current.SkyLow;
            _skyTop.color = _current.SkyTop;

            float pulse = 1f + PulseDepth * Mathf.Sin(_clock * TwoPi / PulsePeriod);
            Color glow = Color.Lerp(_current.Glow, Opaque(_accent), AccentGlowBlend * _accent.a);
            glow.a = Mathf.Clamp01(_current.GlowStrength * pulse);
            _glow.color = glow;
            _glowRect.anchorMin = new Vector2(0.5f - GlowHalfWidth, _current.GlowY - GlowHalfHeight);
            _glowRect.anchorMax = new Vector2(0.5f + GlowHalfWidth, _current.GlowY + GlowHalfHeight);

            _rim.enabled = _current.Rim > Hidden;
            if (_rim.enabled) _rim.color = Ui.WithAlpha(MoonRim, _current.Rim);

            _farImage.color = _current.Far;
            _midImage.color = _current.Mid;
            _nearImage.color = _current.Near;
            _vignette.color = Ui.WithAlpha(Color.black, _current.Vignette);
        }

        private void UpdateLayers(float dt)
        {
            _nudge = Vector2.Lerp(_nudge, _kick, 1f - Mathf.Exp(-NudgeAttackRate * dt));
            _kick *= Mathf.Exp(-NudgeReleaseRate * dt);

            _far.anchoredPosition = new Vector2(
                Mathf.Sin(_clock * TwoPi / FarDriftSecs + _drift0) * FarDriftAmp + _nudge.x * FarNudgeX,
                _nudge.y * FarNudgeY);
            _mid.anchoredPosition = new Vector2(
                Mathf.Sin(_clock * TwoPi / MidDriftSecs + _drift1) * MidDriftAmp + _nudge.x * MidNudgeX,
                _nudge.y * MidNudgeY);
            _near.anchoredPosition = new Vector2(
                Mathf.Sin(_clock * TwoPi / NearDriftSecs + _drift2) * NearDriftAmp + _nudge.x * NearNudgeX,
                _nudge.y * NearNudgeY);
        }

        private void UpdateEmbers(float dt)
        {
            Rect area = _emberRect.rect;
            float width = area.width, height = area.height;

            _spawnDebt = Mathf.Min(_spawnDebt + _current.EmberRate * dt, EmberMaxBacklog);
            while (_spawnDebt >= 1f)
            {
                _spawnDebt -= 1f;
                Spawn(width);
            }

            Color tint = Color.Lerp(_current.Ember, Opaque(_accent), AccentEmberBlend * _accent.a);
            for (int i = 0; i < EmberPool; i++)
            {
                if (!_alive[i]) continue;
                _age[i] += dt;
                float t = _age[i] / _life[i];
                if (t >= 1f || _y[i] > height + EmberSizeMax)
                {
                    _alive[i] = false;
                    _emberImages[i].enabled = false;
                    continue;
                }

                _y[i] += _vy[i] * dt;
                _x[i] += Mathf.Sin(_wanderPhase[i] + _age[i] * _wanderFreq[i]) * EmberWanderAmp * dt;
                _emberRects[i].anchoredPosition = new Vector2(_x[i], _y[i]);

                float envelope = Mathf.Min(Mathf.Clamp01(t / EmberFadeInPart), Mathf.Clamp01((1f - t) / EmberFadeOutPart));
                float flicker = 1f - EmberFlickerDepth * (0.5f + 0.5f * Mathf.Sin(_flickerPhase[i] + _age[i] * _flickerFreq[i]));
                tint.a = Mathf.Clamp01(envelope * flicker * _bright[i] * _current.EmberBright);
                _emberImages[i].color = tint;
            }
        }

        private void Spawn(float width)
        {
            int slot = -1;
            for (int n = 0; n < EmberPool; n++)
            {
                int i = (_cursor + n) % EmberPool;
                if (!_alive[i]) { slot = i; break; }
            }
            if (slot < 0) return;
            _cursor = (slot + 1) % EmberPool;

            float spread = _current.EmberSpread * width;
            _x[slot] = (width - spread) * 0.5f + Random.value * spread;
            _y[slot] = -EmberSpawnBelow;
            _vy[slot] = EmberRiseSpeed * _current.EmberSpeed * (1f + Random.Range(-EmberSpeedJitter, EmberSpeedJitter));
            _age[slot] = 0f;
            _life[slot] = Random.Range(EmberLifeMin, EmberLifeMax);
            _wanderPhase[slot] = Random.value * TwoPi;
            _wanderFreq[slot] = Random.Range(EmberWanderFreqMin, EmberWanderFreqMax);
            _flickerPhase[slot] = Random.value * TwoPi;
            _flickerFreq[slot] = Random.Range(EmberFlickerFreqMin, EmberFlickerFreqMax);
            _bright[slot] = Random.Range(EmberBrightMin, 1f);

            float size = Random.Range(EmberSizeMin, EmberSizeMax);
            _emberRects[slot].sizeDelta = new Vector2(size, size);
            _emberRects[slot].anchoredPosition = new Vector2(_x[slot], _y[slot]);
            _emberImages[slot].color = Ui.Clear;
            _emberImages[slot].enabled = true;
            _alive[slot] = true;
        }

        private void UpdateOverlays(float dt)
        {
            if (_dimT < 1f)
            {
                _dimT = Mathf.Min(1f, _dimT + dt / _dimSeconds);
                SetAlpha(_dim, Mathf.Lerp(_dimFrom, _dimTo, Fx.EaseInOut(_dimT)));
            }

            if (_flashT < 1f)
            {
                _flashT = Mathf.Min(1f, _flashT + dt / _flashSeconds);
                float a = _flashColour.a * (1f - Fx.EaseOut(_flashT));
                _flash.color = Ui.WithAlpha(_flashColour, a);
                _flash.enabled = a > Hidden;
            }
        }

        // ── Helpers ───────────────────────────────────────────────────────────

        private static void SetAlpha(Image image, float alpha)
        {
            image.color = Ui.WithAlpha(Color.black, alpha);
            image.enabled = alpha > Hidden;
        }

        private static Color Opaque(Color c) => new Color(c.r, c.g, c.b, 1f);

        private static Look Night(Look day)
        {
            Look n = day;
            n.SkyTop = Color.Lerp(day.SkyTop * NightSkyScale, NightCool, NightSkyCool);
            n.SkyLow = Color.Lerp(day.SkyLow * NightSkyScale, NightCool, NightSkyCool);
            n.Far    = Color.Lerp(day.Far * NightLayerScale, NightCool, NightLayerCool);
            n.Mid    = Color.Lerp(day.Mid * NightLayerScale, NightCool, NightLayerCool);
            n.Near   = day.Near * NightLayerScale;
            n.SkyTop.a = n.SkyLow.a = n.Far.a = n.Mid.a = n.Near.a = 1f;
            n.GlowStrength = day.GlowStrength * NightGlowScale;
            n.Rim = NightRimAlpha;
            n.EmberRate = day.EmberRate * NightEmberRate;
            n.EmberBright = day.EmberBright * NightEmberBright;
            n.Vignette = Mathf.Clamp01(day.Vignette + NightVignetteAdd);
            return n;
        }

        private static Look Lerp(Look a, Look b, float t)
        {
            Look l = b;
            l.SkyTop = Color.Lerp(a.SkyTop, b.SkyTop, t);
            l.SkyLow = Color.Lerp(a.SkyLow, b.SkyLow, t);
            l.Glow = Color.Lerp(a.Glow, b.Glow, t);
            l.GlowStrength = Mathf.Lerp(a.GlowStrength, b.GlowStrength, t);
            l.GlowY = Mathf.Lerp(a.GlowY, b.GlowY, t);
            l.Far = Color.Lerp(a.Far, b.Far, t);
            l.Mid = Color.Lerp(a.Mid, b.Mid, t);
            l.Near = Color.Lerp(a.Near, b.Near, t);
            l.Ember = Color.Lerp(a.Ember, b.Ember, t);
            l.EmberRate = Mathf.Lerp(a.EmberRate, b.EmberRate, t);
            l.EmberSpeed = Mathf.Lerp(a.EmberSpeed, b.EmberSpeed, t);
            l.EmberSpread = Mathf.Lerp(a.EmberSpread, b.EmberSpread, t);
            l.EmberBright = Mathf.Lerp(a.EmberBright, b.EmberBright, t);
            l.Rim = Mathf.Lerp(a.Rim, b.Rim, t);
            l.Vignette = Mathf.Lerp(a.Vignette, b.Vignette, t);
            return l;
        }
    }
}
