using System;
using System.Collections;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Text;
using Fenrir.Casting;
using Fenrir.Config;
using Fenrir.Core;
using Fenrir.Duel;
using Fenrir.Presentation;
using Fenrir.Run;
using Fenrir.Save;
using Fenrir.Stage;
using Fenrir.Traits;
using NUnit.Framework;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.SceneManagement;
using UnityEngine.TestTools;
using Object = UnityEngine.Object;

namespace Fenrir.Tests.PlayMode
{
    /// <summary>
    /// The ravine as a player meets it: the walk, the real duel lost, tried again and won.
    /// The rules are asked directly for what a player would do; of the controls only the first press is tried, before the fight is there: the rest have tests of their own.
    /// Pictures, a report and the path of the enemy's sword go to stage-fight/ in the verify folder.
    /// </summary>
    public sealed class StageFightTests
    {
        private const string OutputVariable = "FENRIR_VERIFY_OUT";
        private const string KeyPrefix      = "stagefight.";
        private const int    TimeoutMs      = 15 * 60 * 1000;
        private const float  Frame          = 1f / 60f;
        private const float  Patience       = 60f;       // real seconds
        private const float  FightLimit     = 240f;
        private const float  AgainWithin    = 2.5f;      // real seconds from the answer to the first instant of the rules
        private const int    Width = 1470, Height = 923;
        private const float  CanvasBeyondLens = 0.004f;
        private const int    MostPictures   = 240;
        private const int    PressedFor     = 3;         // frames
        private const float  AtOnce         = 0.1f;

        private const int    PlayerSeed     = 3, MostTries = 3;
        private static readonly string[] Followed = { "hips", "chest", "head", "hand.R", "hand.L", "foot.L", "foot.R" };

        private string _folder, _saves;
        private readonly List<string> _errors = new();
        private readonly List<(float at, string name)> _wanted = new();
        private readonly HashSet<string> _pictured = new();
        private readonly Dictionary<DuelEventType, int> _heard = new();
        private readonly StringBuilder _path = new();
        private GameObject _root;
        private StageScreen _screen;
        private PlaceView _view;
        private RenderTexture _target;
        private Texture2D _copy;
        private float _clock;
        private int _taken;

        [SetUp]
        public void SetUp()
        {
            string root = Environment.GetEnvironmentVariable(OutputVariable);
            if (string.IsNullOrEmpty(root)) root = Path.Combine(Application.temporaryCachePath, "verify");
            _folder = Path.Combine(root, "stage-fight");
            Directory.CreateDirectory(_folder);
            _saves = Path.Combine(Application.temporaryCachePath, "FenrirStageFight");
            if (Directory.Exists(_saves)) Directory.Delete(_saves, true);
            Directory.CreateDirectory(_saves);
            SaveManager.FolderOverride = _saves;
            DevicePrefs.Prefix = KeyPrefix;
            LogAssert.ignoreFailingMessages = true;
            Application.logMessageReceived += Listen;
            Application.runInBackground = true;
#if UNITY_EDITOR
            UnityEditor.ShaderUtil.allowAsyncCompilation = false;
#endif
        }

        [TearDown]
        public void TearDown()
        {
            Application.logMessageReceived -= Listen;
            Time.captureDeltaTime = 0f;
            // Also what a test that broke off left standing: the next one would see two of everything.
            foreach (PlaceView view in Object.FindObjectsByType<PlaceView>(FindObjectsInactive.Include)) Object.Destroy(view.gameObject);
            foreach (SliceApp app in Object.FindObjectsByType<SliceApp>(FindObjectsInactive.Include)) Object.Destroy(app.gameObject);
            if (_target != null) Object.Destroy(_target);
            if (_copy != null) Object.Destroy(_copy);
            ServiceLocator.Clear();
            BehaviorEventBus.Clear();
            foreach (string key in OnboardingProgress.Keys) PlayerPrefs.DeleteKey(KeyPrefix + key);
            foreach (string key in StageDuelFlowRecord.Keys) PlayerPrefs.DeleteKey(KeyPrefix + key);
            SaveManager.FolderOverride = null;
            DevicePrefs.Prefix = "";
        }

        private void Listen(string message, string stack, LogType type)
        {
            if (type == LogType.Error || type == LogType.Exception || type == LogType.Assert) _errors.Add(message + "\n" + stack);
        }

        [UnityTest, Timeout(TimeoutMs)]
        public IEnumerator A_real_duel_is_lost_tried_again_and_won()
        {
            yield return Meet();
            yield return Play("lost", loses: true);
            Assert.AreEqual(StageDuelPhase.Lost, _screen.Flow.Phase, "a slow and greedy player should lose");
            yield return Until(() => _screen.Flow.AnswersOpen, "a defeat should be followed by a question");
            for (int i = 0; i < 30; i++) yield return null;
            Shoot("lost question");

            // The good player is good, not perfect.
            for (int tries = 0; tries < MostTries && _screen.Flow.Phase == StageDuelPhase.Lost; tries++)
            {
                yield return Until(() => _screen.Flow.AnswersOpen, "a defeat should be followed by a question");
                float asked = Time.realtimeSinceStartup;
                Assert.IsTrue(_screen.Flow.Again());
                yield return Play($"try{tries + 1}", loses: false, asked);
            }
            Assert.AreEqual(StageDuelPhase.Won, _screen.Flow.Phase, "a player who answers every blow should win");
            float won = Time.realtimeSinceStartup;
            foreach (float at in new[] { 0.1f, 1.2f, 2.5f, 4.0f, 6.5f })
            {
                yield return Until(() => Time.realtimeSinceStartup - won >= at, "time should pass");
                Shoot($"after the win {at:F1}");
            }

            Assert.IsFalse(OnboardingProgress.Paused);
            Assert.AreEqual(0, _errors.Count, string.Join("\n", _errors));
        }

        /// <summary>From the start of the app to where the two come face to face.</summary>
        private IEnumerator Meet()
        {
            ServiceLocator.Clear();
            BehaviorEventBus.Clear();
            Time.captureDeltaTime = Frame;
            SceneManager.LoadScene(SceneRouter.SceneBootstrap);
            SliceApp app = null;
            yield return Until(() => (app = Object.FindAnyObjectByType<SliceApp>()) != null && app.GetComponentInChildren<TitleScreen>() != null, "the app should start");
            _root = app.gameObject;
            _screen = app.GetComponentInChildren<StageScreen>(true);
            // The lesson slows the fight down until each thing is done; it has tests of its own.
            PlayerPrefs.SetInt(KeyPrefix + "fenrir_ravine_lesson", 1);
            _screen.Show(() => { });
            yield return Until(() => _screen.Flow.Phase == StageDuelPhase.Walking, "entering should lead straight to the walk");
            _view = Object.FindAnyObjectByType<PlaceView>();
            LookThrough(_view.Eyes.Camera, app.GetComponentInChildren<Canvas>());
            Assert.IsTrue(_view.Duel.Enemy.UsesModel, "the enemy should be the model, not the stand-in");
            Shoot("the way in");

            while (_screen.Flow.Phase != StageDuelPhase.Facing)
            {
                _screen.GoOn();
                yield return Until(() => !_screen.Walker.Walking, "the walk should end");
                yield return null;
            }
        }

        [UnityTest, Timeout(TimeoutMs)]
        public IEnumerator What_is_pressed_as_the_two_meet_is_done_first()
        {
            yield return Meet();
            using var desk = new Desk();
            yield return null;
            Assert.AreEqual(StageDuelPhase.Facing, _screen.Flow.Phase, "there should still be time before the fight");
            desk.Keys.Add(Key.D);
            for (int i = 0; i < PressedFor; i++) { desk.Send(); yield return null; }
            desk.Keys.Clear();
            desk.Send();
            Assert.AreEqual(StageDuelPhase.Facing, _screen.Flow.Phase, "the key should be up again before the fight is there");

            yield return Until(() => _screen.Fight != null && _screen.Fight.Engine != null, "a fight should begin");
            DuelEngine engine = _screen.Fight.Engine;
            float dodged = -1f;
            engine.OnEvent += e => { if (e.Type == DuelEventType.PlayerDodged && dodged < 0f) dodged = engine.Time; };
            yield return Until(() => engine.Time > AtOnce, "the rules should start");
            Assert.AreEqual(0f, dodged, Frame, "the sidestep should be the first thing that happens");
            Assert.AreEqual(Evasion.Right, engine.LastEvasion);
            Assert.AreEqual(0, _errors.Count, string.Join("\n", _errors));
        }

        private static IEnumerator Until(Func<bool> happened, string otherwise)
        {
            float from = Time.realtimeSinceStartup;
            while (!happened())
            {
                Assert.Less(Time.realtimeSinceStartup - from, Patience, otherwise);
                yield return null;
            }
        }

        private IEnumerator Play(string name, bool loses, float asked = -1f)
        {
            yield return Until(() => _screen.Fight != null && _screen.Fight.Engine != null, "a fight should begin");
            DuelEngine engine = _screen.Fight.Engine;
            ((StageFight)_screen.Fight).HandsOff = true;
            _clock = 0f;
            _heard.Clear();
            _wanted.Clear();
            _pictured.Clear();
            _path.Clear();
            _path.AppendLine("time,clip,clip time,tip x,tip y,tip z,distance,state,rules,lift L,lift R,landed,does L,does R," + string.Join(",", Array.ConvertAll(Followed, j => $"{j} x,{j} y,{j} z")));
            Transform[] followed = Array.ConvertAll(Followed, n => Array.Find(_view.Duel.Enemy.Body.Joints, j => j.name == n));
            engine.OnEvent += Hear;
            foreach (float at in new[] { 0.1f, 0.6f }) _wanted.Add((at, $"entrance {at:F1}"));

            Transform tip = _view.Duel.Enemy.Body.BladeTip;
            float began = -1f, played = 0f;
            using var player = new StagePlayerBench(engine, loses ? PlayStyle.Poor : PlayStyle.Good, PlayerSeed);
            while (_screen.Flow.Phase == StageDuelPhase.Fighting && _clock < FightLimit)
            {
                if (engine.Outcome == DuelOutcome.Ongoing && engine.Time > 0f)
                {
                    if (began < 0f) began = Time.realtimeSinceStartup;
                    if (engine.Time > played)
                    {
                        player.Look(engine.Time - played);
                        player.Give(engine.Time - played);
                    }
                    played = engine.Time;
                }
                yield return null;
                _clock += Frame;
                Vector3 p = tip.position;
                _path.AppendLine(string.Format(CultureInfo.InvariantCulture, "{0:F3},{1},{2:F3},{3:F4},{4:F4},{5:F4},{6:F3},{7},{8:F4},{10:F4},{11:F4},{12},{13},{14}{9}",
                    _clock, _view.Duel.Enemy.Clip, _view.Duel.Enemy.ClipTime, p.x, p.y, p.z, _view.Duel.Enemy.Distance, engine.Front?.State, engine.Time,
                    string.Concat(Array.ConvertAll(followed, j => string.Format(CultureInfo.InvariantCulture, ",{0:F4},{1:F4},{2:F4}", j.position.x, j.position.y, j.position.z))),
                    _view.Duel.Enemy.FootHeight(0), _view.Duel.Enemy.FootHeight(1), _landed,
                    _view.Duel.Enemy.FootDoing(0), _view.Duel.Enemy.FootDoing(1)));
                _landed = "";
                for (int i = _wanted.Count - 1; i >= 0; i--)
                {
                    if (_clock < _wanted[i].at) continue;
                    Shoot($"{name} {_wanted[i].name}");
                    _wanted.RemoveAt(i);
                }
            }
            engine.OnEvent -= Hear;
            File.WriteAllText(Path.Combine(_folder, $"sword_{name}.csv"), _path.ToString());
            var heard = new StringBuilder();
            foreach (KeyValuePair<DuelEventType, int> pair in _heard) heard.Append($" {pair.Key}×{pair.Value}");
            string again = asked < 0f ? "" : $" fighting {began - asked:F2} s after \"again\";";
            string line = $"{name}: {_clock:F1} s, {engine.Time:F1} s of rules;{again}{heard}";
            Debug.Log("[StageFight] " + line);
            File.AppendAllText(Path.Combine(_folder, "report.txt"), line + "\n");
            if (asked >= 0f) Assert.Less(began - asked, AgainWithin, "another try should not be waited for");
        }

        private string _landed = "";     // the casts that landed since the last row, and from which side

        private void Hear(DuelEvent e)
        {
            if (e.Type is DuelEventType.CastLanded or DuelEventType.SpellLanded) _landed += $"{e.Side} ";
            _heard[e.Type] = _heard.TryGetValue(e.Type, out int n) ? n + 1 : 1;
            switch (e.Type)
            {
                case DuelEventType.TelegraphStarted:
                    string blow = $"{e.Side}{(e.Flag ? " heavy" : "")}";
                    if (!_pictured.Add(blow)) break;
                    foreach (float before in new[] { 0.30f, 0.12f, 0.02f }) Want(e.Amount - before, $"{blow} {before * 100f:00} before");
                    Want(e.Amount + 0.12f, $"{blow} past");
                    break;
                case DuelEventType.CastReleased:
                    string cast = $"cast {(CastShape)e.Detail} {(CastWay)e.Count}";
                    if (!_pictured.Add(cast)) break;
                    Want(e.Amount * 0.5f, $"{cast} flying");
                    Want(e.Amount + 0.04f, $"{cast} there");
                    break;
                case DuelEventType.PlayerDodged:
                    string step = $"evades {(Evasion)e.Detail}";
                    if (_pictured.Add(step)) { Want(0.05f, $"{step} a"); Want(0.133f, $"{step} b"); Want(0.45f, $"{step} c"); }
                    break;
                case DuelEventType.CastLanded:
                    if (_pictured.Add($"landed {e.Flag}")) { Want(0f, $"landed {e.Flag} a"); Want(0.034f, $"landed {e.Flag} b"); Want(0.1f, $"landed {e.Flag} c"); }
                    break;
                case DuelEventType.StreamStarted:
                case DuelEventType.StreamEnded:
                case DuelEventType.ChannelStarted:
                case DuelEventType.ChannelEnded:
                case DuelEventType.StrikePerfectBlocked:
                case DuelEventType.StatusSpent:
                case DuelEventType.EnemyChanged:
                case DuelEventType.PunishAnswered:
                case DuelEventType.StrikeParried:
                case DuelEventType.StrikeBlocked:
                case DuelEventType.StrikeHitPlayer:
                case DuelEventType.BlowFeinted:
                case DuelEventType.AttackSlipped:
                case DuelEventType.AttackParried:
                case DuelEventType.GuardBroken:
                case DuelEventType.PlayerSpellHit:
                case DuelEventType.Finisher:
                case DuelEventType.StringEnded:
                    if (_pictured.Add(e.Type.ToString())) { Want(0.05f, $"{e.Type} a"); Want(0.25f, $"{e.Type} b"); Want(0.7f, $"{e.Type} c"); }
                    break;
            }
        }

        private void Want(float after, string name) => _wanted.Add((_clock + Mathf.Max(0f, after), name));

        // ── Pictures ──────────────────────────────────────────────────────────

        private void LookThrough(Camera lens, Canvas canvas)
        {
            _target = new RenderTexture(Width, Height, 24, RenderTextureFormat.ARGB32, RenderTextureReadWrite.sRGB);
            _target.Create();
            _copy = new Texture2D(Width, Height, TextureFormat.RGB24, false);
            lens.targetTexture = _target;
            canvas.renderMode    = RenderMode.ScreenSpaceCamera;
            canvas.worldCamera   = lens;
            canvas.planeDistance = lens.nearClipPlane + CanvasBeyondLens;
        }

        private void Shoot(string name)
        {
            if (_taken >= MostPictures) return;
            Canvas.ForceUpdateCanvases();
            _view.Eyes.Camera.Render();
            RenderTexture before = RenderTexture.active;
            RenderTexture.active = _target;
            _copy.ReadPixels(new Rect(0f, 0f, Width, Height), 0, 0);
            _copy.Apply();
            RenderTexture.active = before;
            File.WriteAllBytes(Path.Combine(_folder, $"{_taken++:000}_{name.Replace(' ', '_')}.jpg"), _copy.EncodeToJPG(88));
        }
    }
}
