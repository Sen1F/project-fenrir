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
        private const float  Tell           = 0.9f, BeforeContact = 0.12f, AfterHit = 0.16f, Ease = 1.5f;
        private const float  Near           = 0.5f, Flight = 0.15f, AfterStrike = 0.25f, StepsBefore = 0.20f;
        private const int    EvasionEvery   = 2;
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
