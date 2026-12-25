using System;
using System.Collections;
using System.Collections.Generic;
using System.IO;
using Fenrir.Stage;
using NUnit.Framework;
using UnityEngine;
using UnityEngine.TestTools;
using Object = UnityEngine.Object;

namespace Fenrir.Tests.PlayMode
{
    /// <summary>
    /// Pictures of the enemy alone, from where the player stands, in the moments its look matters most:
    /// at ease, at the top of each blow and in a hit. They go to stage-look/ in the verify folder.
    /// </summary>
    public sealed class CreatureLookTests
    {
        private const string OutputVariable = "FENRIR_VERIFY_OUT";
        private const string PlaceId        = "char_ravine";
        private const float  Frame          = 1f / 60f;
        private const int    TimeoutMs      = 10 * 60 * 1000;
        private const int    Width = 2560, Height = 1600;
        private const float  Tell           = 0.9f, BeforeContact = 0.12f, AfterHit = 0.16f, Ease = 1.5f, OutOfReach = 1.2f;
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
        public IEnumerator The_enemy_can_be_looked_at()
        {
            _view = PlaceView.Create(null, PlaceId, StageQuality.Mac, Accent);
            _target = new RenderTexture(Width, Height, 24, RenderTextureFormat.ARGB32, RenderTextureReadWrite.sRGB);
            _copy = new Texture2D(Width, Height, TextureFormat.RGB24, false);
            _view.Eyes.Camera.targetTexture = _target;
            _view.Walker.Stand("duel");
            for (float t = 0f; t < Ease; t += Frame) _view.Advance(Frame);
            yield return null;

            Assert.IsTrue(_view.Duel.Enemy.UsesModel, "the enemy's model should be the one that is looked at");
            _view.Duel.Enemy.gameObject.SetActive(false);
            yield return Look(_view.Duel.Creature, _view.Duel.Creature);
            CollectionAssert.IsEmpty(_errors);
        }

        private IEnumerator Look(string creature, string prefix)
        {
            PlacePoint point = _view.Scene.Place.Points.Find(p => p.HasEnemy);
            DuelActor actor  = DuelActor.Create(_view.Scene.transform, creature, _view.Scene.Materials, _view.Scene.Terrain.OnGround(point.EnemyAt));

            void Go(float seconds) { for (float t = 0f; t < seconds; t += Frame) actor.Advance(Frame, _view.Eyes.Position); }

            actor.Wait(OutOfReach, onGuard: false);
            Go(Ease);
            yield return null;     // the skin follows the joints once a frame of the engine
            Shoot($"{prefix}_idle");
            foreach (Blow blow in (Blow[])Enum.GetValues(typeof(Blow)))
            {
                actor.Wait(0f, onGuard: true);
                Go(Ease);
                actor.Strike(blow, Tell, blow != Blow.Heavy);
                Go(Tell - BeforeContact);
                yield return null;
                Shoot($"{prefix}_blow_{blow}");
            }
            foreach (Slash way in (Slash[])Enum.GetValues(typeof(Slash)))
            {
                actor.Wait(0f, onGuard: true);
                Go(Ease);
                actor.Reel(way, ActorClips.Open, 1f);
                Go(AfterHit);
                yield return null;
                Shoot($"{prefix}_hit_{way}");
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
