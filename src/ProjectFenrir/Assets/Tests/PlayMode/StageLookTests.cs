using System;
using System.Collections;
using System.Collections.Generic;
using System.IO;
using Fenrir.Config;
using Fenrir.Stage;
using NUnit.Framework;
using UnityEngine;
using UnityEngine.TestTools;
using Object = UnityEngine.Object;

namespace Fenrir.Tests.PlayMode
{
    /// <summary>
    /// Pictures of single moments from where the player stands. The enemy alone, where its look matters most:
    /// at ease, at the top of each blow and in a hit; and strikes and evasions, frame by frame, as the
    /// two see each other. They go to stage-look/ in the verify folder.
    /// </summary>
    public sealed class StageLookTests
    {
        private const string OutputVariable = "FENRIR_VERIFY_OUT";
        private const string PlaceId        = "char_ravine";
        private const float  Frame          = 1f / 60f;
        private const int    TimeoutMs      = 10 * 60 * 1000;
        private const int    Width = 2560, Height = 1600;
        private const float  EarlyWarning   = 0.35f;
        private const float  Tell           = 0.9f, BeforeContact = 0.12f, AfterHit = 0.16f, Ease = 1.5f;
        private const float  EarlyInThrow   = 0.20f;
        private const int    CheckedPictures = 6;
        private const float  Near           = 0.5f, Flight = 0.15f, AfterStrike = 0.25f, StepsBefore = 0.20f;
        private const int    EvasionEvery   = 2;
        private const int    ParryFrames    = 5, PourCounts = 4;
        private const float  StopsBefore    = 0.03f;     // seconds before a count
        private const float  MostLate       = 0.050f;    // seconds: later than that, two things no longer meet
        private static readonly Color Accent = new Color(1f, 0.45f, 0.12f);

        private readonly List<string> _errors = new();
        private string _folder;
        private PlaceView _view;
        private RenderTexture _target;
        private Texture2D _copy;

        [SetUp]
        public void SetUp()
        {
            string root = Environment.GetEnvironmentVariable(OutputVariable);
            if (string.IsNullOrEmpty(root)) root = Path.Combine(Application.temporaryCachePath, "verify");
            _folder = Path.Combine(root, "stage-look");
            Directory.CreateDirectory(_folder);
            _errors.Clear();
            Application.logMessageReceived += Listen;
#if UNITY_EDITOR
            UnityEditor.ShaderUtil.allowAsyncCompilation = false;   // a photo must not catch a stand-in shader
#endif
        }

        [TearDown]
        public void TearDown()
        {
            Application.logMessageReceived -= Listen;
            if (_view != null) Object.Destroy(_view.gameObject);
            if (_target != null) Object.Destroy(_target);
            if (_copy != null) Object.Destroy(_copy);
        }

        private void Listen(string message, string stack, LogType type)
        {
            if (type == LogType.Error || type == LogType.Exception || type == LogType.Assert) _errors.Add(message);
        }

        [UnityTest, Timeout(TimeoutMs)]
        public IEnumerator Strikes_and_evasions_can_be_looked_at()
        {
            yield return Open();
            DuelStage duel = _view.Duel;
            duel.Restore(Accent);
            duel.Begin(Near);
            yield return Go(Ease);

            yield return Go(0f, "stance");
            // Out of the first stance the left hand is the one in front.
            yield return Cast("jab", Hand.Left);
            yield return Cast("straight", Hand.Right);
            yield return Go(Ease);

            duel.BlowStarted(Blow.Left, Tell, canBeGuarded: true);
            yield return Go(Tell - StepsBefore, null);
            yield return Go(0f, "evasion_warning");
            duel.PlayerSteps(Step.Right, GameConfig.DodgeDurationSeconds);
            yield return Go(StepsBefore, "evasion", EvasionEvery);
            duel.BlowEnded(BlowEnd.Missed);
            yield return Go(GameConfig.EvasionRiseAfterBlowSeconds, "evasion_past", EvasionEvery);
            duel.PlayerRises();
            yield return Go(GameConfig.EvasionRiseSeconds[0] * 2f, "evasion_rise", EvasionEvery);

            // Every blow has to be read past the hands, whichever of them is in front.
            foreach (Hand front in new[] { Hand.Left, Hand.Right })
                foreach (Blow blow in (Blow[])Enum.GetValues(typeof(Blow)))
                {
                    yield return Go(Ease);
                    if (front == Hand.Right) { duel.CastThrown(Hand.Right, CastLook.Bolt, Slash.Up, Flight, null); yield return Go(Flight + AfterStrike); }
                    duel.BlowStarted(blow, Tell, blow != Blow.Heavy);
                    yield return Go(Tell - StepsBefore);
                    yield return Go(0f, $"warning_{front}_{blow}");
                    duel.BlowPulled();
                }
            CollectionAssert.IsEmpty(_errors);

            IEnumerator Cast(string name, Hand hand)
            {
                duel.CastThrown(hand, CastLook.Bolt, Slash.Up, Flight, null);
                yield return Go(Flight, name);
                duel.CastLanded(CastLook.Bolt, Slash.Up, open: false, staggers: true);
                yield return Go(AfterStrike, $"{name}_landed");
            }

            IEnumerator Go(float seconds, string name = null, int every = 1)
            {
                int frames = Mathf.Max(1, Mathf.RoundToInt(seconds / Frame));
                for (int i = 0; i < frames; i++)
                {
                    _view.Advance(Frame);
                    if (name == null || i % every != 0) continue;
                    yield return null;
                    Shoot($"{name}_{i:00}");
                }
            }
        }

        /// <summary>
        /// The hands where they meet the enemy's time: a claw is on the blade while the two stand still, a cast right
        /// after it lands when the rules say, and a pour flows before its first step counts.
        /// </summary>
        [UnityTest, Timeout(TimeoutMs)]
        public IEnumerator Parries_pours_and_winding_up_can_be_looked_at()
        {
            yield return Open();
            DuelStage duel = _view.Duel;
            duel.Restore(Accent);
            duel.Begin(Near);
            yield return Go(Ease);
            var notes = new List<string>();

            foreach (Blow blow in (Blow[])Enum.GetValues(typeof(Blow)))
            {
                Hand hand = blow == Blow.Left ? Hand.Left : Hand.Right;
                duel.BlowStarted(blow, Tell, blow != Blow.Heavy);
                yield return Go(Tell);
                duel.KnockedAside(blow);
                float until = 0f, landed = 0f;
                for (int i = 1; i <= ParryFrames; i++)
                {
                    _view.Advance(Frame);
                    if (until <= 0f && duel.Hands.Read(hand).Part == HandMotion.Stands) until = i * Frame;
                    if (i == 1 || i == 2 || i == ParryFrames) { yield return null; Shoot($"parry_{blow}_{i:00}"); }
                }
                Assert.That(until, Is.InRange(Frame * 0.5f, MostLate), $"the claw on the blade after {blow}, in seconds");

                int before = duel.Hands.Landed;
                duel.CastThrown(hand, CastLook.Bolt, Slash.Up, Flight, null);
                while (duel.Hands.Landed == before && landed < Flight * 3f) landed += _view.Advance(Frame);
                Assert.AreEqual(Flight, landed, Frame * 1.5f, $"a cast right after the parry of {blow} lands when the rules say");
                notes.Add(FormattableString.Invariant($"parry {blow}: on the blade after {until * 1000f:F0} ms, the answer lands after {landed * 1000f:F0} of {Flight * 1000f:F0} ms"));
                yield return Go(Ease);
            }

            float step = Casting.CastingBook.Parse(File.ReadAllText(Path.Combine(Application.streamingAssetsPath, "Config", "Casting.json"))).KitFor(Element.Fire).Stream.Interval;
            foreach (Hand hand in new[] { Hand.Left, Hand.Right })
            {
                // As the other hand's strike lands and stops the picture, which is as late as it gets.
                duel.CastLanded(CastLook.Bolt, Slash.Up, open: false, staggers: true);
                duel.Pours(hand, true);
                float flows = 0f;
                int frame = 0;
                while (duel.Hands.Read(hand).Part == HandMotion.Drives || frame == 0)
                {
                    flows += _view.Advance(Frame);
                    if (++frame % 2 == 0) { yield return null; Shoot($"pour_{hand}_{frame:00}"); }
                }
                Assert.Less(flows, step * 0.5f, "a pour is on its way long before its first step");
                notes.Add(FormattableString.Invariant($"pour {hand}: flows after {flows * 1000f:F0} ms, the first step is at {step * 1000f:F0}"));
                duel.Pours(hand, false);
                yield return Go(Ease);

                // The whole of it, by the clock of the rules. The other hand's strike stops the picture just before each count.
                duel.PourStep = step;
                duel.Pours(hand, true);
                float rules = 0f, furthest = 0f;
                for (int count = 1; count <= PourCounts; count++)
                {
                    bool struck = false;
                    while (rules < count * step)
                    {
                        if (!struck && rules >= count * step - StopsBefore) { duel.CastLanded(CastLook.Bolt, Slash.Up, open: false, staggers: true); struck = true; }
                        rules += _view.Advance(Frame);
                    }
                    CasterHands.Reading read = duel.Hands.Read(hand);
                    furthest = Mathf.Max(furthest, Mathf.Abs(read.Poured - rules));
                    Assert.Less(Mathf.Abs(read.Poured - rules), Frame, $"the hand is with the rules at count {count}");
                    duel.CastLanded(CastLook.Pour, Slash.Up, open: true, staggers: true);
                    Assert.AreEqual(count, duel.Hands.Read(hand).Counted, "every count is shown once, as it counts");
                    if (count == PourCounts) duel.Pours(hand, false);
                    yield return Go(0f, $"pour_{hand}_count{count}");
                    rules += Frame;
                }
                notes.Add(FormattableString.Invariant($"pour {hand}: at most {furthest * 1000f:F0} ms from the rules at a count"));
                yield return Go(Ease);
            }

            // Whatever the hands were at, a blow being wound up has to be seen past them.
            duel.CasterIs(0.4f, 1, float.PositiveInfinity);
            foreach ((string name, Action begin, Action end) in new (string, Action, Action)[]
            {
                ("jab",     () => duel.CastThrown(Hand.Left,  CastLook.Bolt, Slash.Up,    Flight, null), null),
                ("hook",    () => duel.CastThrown(Hand.Right, CastLook.Lash, Slash.Left,  Flight, null), null),
                ("wing",    () => duel.CastThrown(Hand.Right, CastLook.Lash, Slash.Right, Flight, null), null),
                ("rising",  () => duel.CastThrown(Hand.Left,  CastLook.Lash, Slash.Up,    Flight, null), null),
                ("coals",   () => duel.CastThrown(Hand.Right, CastLook.Lash, Slash.Down,  Flight, null), null),
                ("drawing", () => duel.Draws(true),              () => duel.Draws(false)),
                ("pouring", () => duel.Pours(Hand.Right, true),  () => duel.Pours(Hand.Right, false)),
            })
            {
                begin();
                yield return Go(Flight);
                duel.BlowStarted(Blow.Low, Tell, canBeGuarded: true);
                float fastest = 0f;
                Vector3 left = duel.Hands.Read(Hand.Left).Wrist, right = duel.Hands.Read(Hand.Right).Wrist;
                for (float t = 0f; t < Tell - StepsBefore; t += Frame)
                {
                    _view.Advance(Frame);
                    Vector3 l = duel.Hands.Read(Hand.Left).Wrist, r = duel.Hands.Read(Hand.Right).Wrist;
                    fastest = Mathf.Max(fastest, (l - left).magnitude, (r - right).magnitude);
                    (left, right) = (l, r);
                }
                yield return Go(0f, $"windup_after_{name}");
                notes.Add(FormattableString.Invariant($"wind-up after {name}: wrists at {left} and {right}, at most {fastest * 100f:F1} cm a frame"));
                end?.Invoke();
                duel.BlowPulled();
                yield return Go(Ease);
            }
            File.WriteAllLines(Path.Combine(_folder, "hands.txt"), notes);
            CollectionAssert.IsEmpty(_errors);

            IEnumerator Go(float seconds, string name = null)
            {
                for (int frames = Mathf.Max(1, Mathf.RoundToInt(seconds / Frame)); frames > 0; frames--) _view.Advance(Frame);
                if (name == null) yield break;
                yield return null;
                Shoot(name);
            }
        }

        /// <summary>A throw is told by its hand from the first moment on; a blade that meets a perfect guard goes back.</summary>
        [UnityTest, Timeout(TimeoutMs)]
        public IEnumerator What_tells_a_throw_and_a_perfect_guard_can_be_looked_at()
        {
            yield return Open();
            DuelStage duel = _view.Duel;
            Material blade = duel.Enemy.Body.Skin.Blade;
            foreach (float metres in new[] { StageDuel.StalkMetres, 0f })
            {
                duel.Restore(Accent);
                duel.Begin(metres);
                yield return Go(Ease);
                float lit = blade.GetFloat(StageMaterials.Id.Veins);
                duel.EnemyThrows(Tell + Ease * 0.5f);
                yield return Go(EarlyInThrow, $"throw_{metres:F0}_begins");
                Assert.IsTrue(duel.Enemy.Throwing, "it should be throwing");
                Assert.IsTrue(Array.Exists(duel.GetComponentsInChildren<FireBolt>(), b => !b.Flying && b.transform.GetChild(0).gameObject.activeSelf), "the fire should be in its hand");
                Assert.Less(blade.GetFloat(StageMaterials.Id.Veins), lit * 0.5f, "its blade should have gone dark");
                yield return Go(Ease * 0.4f, $"throw_{metres:F0}_later");
            }
            duel.BlowPulled();
            yield return Go(Frame);
            Assert.IsNull(duel.ThrownArrivesIn, "nothing should come of a throw that was broken off");

            foreach (Blow blow in new[] { Blow.Left, Blow.Right })
            {
                duel.Restore(Accent);
                duel.Begin(0f);
                yield return Go(Ease);
                duel.PlayerGuards(true);
                duel.BlowStarted(blow, Tell, true);
                yield return Go(Tell);
                duel.BlowEnded(BlowEnd.GuardedPerfectly);
                StringAssert.StartsWith(ActorClips.Aside(blow), duel.Enemy.Clip);
                for (int i = 0; i < CheckedPictures; i++) yield return Go(AfterHit * 0.5f, $"checked_{blow}_{i}");
                yield return Go(Ease * 0.5f);
                Assert.AreEqual(ActorClips.Guard, duel.Enemy.Clip, "it should have its sword in hand again");
            }

            // An ordinary block of every blow, and before it the warning as it is seen past the shield.
            foreach (Blow blow in (Blow[])Enum.GetValues(typeof(Blow)))
            {
                if (blow == Blow.Heavy) continue;       // it goes through a guard
                duel.Restore(Accent);
                duel.Begin(0f);
                yield return Go(Ease);
                duel.PlayerGuards(true);
                duel.BlowStarted(blow, Tell, true);
                yield return Go(Tell - EarlyWarning, $"warded_{blow}");
                yield return Go(EarlyWarning);
                duel.BlowEnded(BlowEnd.Guarded);
                yield return Go(Frame, $"blocked_{blow}_0");
                yield return Go(AfterHit * 0.5f, $"blocked_{blow}_1");
            }
            CollectionAssert.IsEmpty(_errors);

            IEnumerator Go(float seconds, string name = null)
            {
                for (int frames = Mathf.Max(1, Mathf.RoundToInt(seconds / Frame)); frames > 0; frames--) _view.Advance(Frame);
                yield return null;
                if (name != null) Shoot(name);
            }
        }

        [UnityTest, Timeout(TimeoutMs)]
        public IEnumerator The_enemy_can_be_looked_at()
        {
            yield return Open();
            Assert.IsTrue(_view.Duel.Enemy.UsesModel, "the enemy's model should be the one that is looked at");
            _view.Duel.Enemy.gameObject.SetActive(false);
            yield return Look(_view.Duel.Creature);
            CollectionAssert.IsEmpty(_errors);
        }

        private IEnumerator Open()
        {
            _view = PlaceView.Create(null, PlaceId, StageQuality.Mac, Accent);
            _target = new RenderTexture(Width, Height, 24, RenderTextureFormat.ARGB32, RenderTextureReadWrite.sRGB);
            _copy = new Texture2D(Width, Height, TextureFormat.RGB24, false);
            _view.Eyes.Camera.targetTexture = _target;
            _view.Walker.Stand("duel");
            for (float t = 0f; t < Ease; t += Frame) _view.Advance(Frame);
            yield return null;
        }

        private IEnumerator Look(string creature)
        {
            PlacePoint point = _view.Scene.Place.Points.Find(p => p.HasEnemy);
            DuelActor actor  = DuelActor.Create(_view.Scene.transform, creature, _view.Scene.Materials, _view.Scene.Terrain.OnGround(point.EnemyAt));

            void Go(float seconds) { for (float t = 0f; t < seconds; t += Frame) actor.Advance(Frame, _view.Eyes.Position); }

            actor.Wait(StageDuel.StalkMetres, onGuard: false);
            Go(Ease);
            yield return null;     // the skin follows the joints once a frame of the engine
            Shoot($"{creature}_stalking");
            // The warning has to be seen while it is still coming.
            foreach (Blow blow in (Blow[])Enum.GetValues(typeof(Blow)))
            {
                actor.Wait(StageDuel.StalkMetres, onGuard: false);
                Go(Ease);
                actor.Strike(blow, Tell, blow != Blow.Heavy);
                Go(Tell - EarlyWarning);
                yield return null;
                Shoot($"{creature}_far_{blow}");
            }
            actor.Wait(0f, onGuard: true);
            Go(Ease);
            yield return null;
            Shoot($"{creature}_near");
            foreach (Blow blow in (Blow[])Enum.GetValues(typeof(Blow)))
            {
                actor.Wait(0f, onGuard: true);
                Go(Ease);
                actor.Strike(blow, Tell, blow != Blow.Heavy);
                Go(Tell - BeforeContact);
                yield return null;
                Shoot($"{creature}_blow_{blow}");
            }
            foreach (Slash way in (Slash[])Enum.GetValues(typeof(Slash)))
            {
                actor.Wait(0f, onGuard: true);
                Go(Ease);
                actor.Reel(way, ActorClips.Open, 1f);
                Go(AfterHit);
                yield return null;
                Shoot($"{creature}_hit_{way}");
            }
            Object.DestroyImmediate(actor.gameObject);
        }

        private void Shoot(string name)
        {
            _view.Eyes.Camera.Render();
            RenderTexture before = RenderTexture.active;
            RenderTexture.active = _target;
            _copy.ReadPixels(new Rect(0f, 0f, Width, Height), 0, 0);
            _copy.Apply();
            RenderTexture.active = before;
            File.WriteAllBytes(Path.Combine(_folder, $"{name.ToLowerInvariant()}.png"), _copy.EncodeToPNG());
        }
    }
}
