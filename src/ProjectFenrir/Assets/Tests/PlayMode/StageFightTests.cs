using System;
using System.Collections;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Text;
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
using UnityEngine.SceneManagement;
using UnityEngine.TestTools;
using Object = UnityEngine.Object;

namespace Fenrir.Tests.PlayMode
{
    /// <summary>
    /// The ravine as a player meets it: an element, the walk, the real duel lost, tried again and won.
    /// The rules are asked directly for what a player would do; the controls have tests of their own.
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
        private const int    MostPictures   = 110;

        // How the scripted player answers.
        private const float DodgeAt = 0.15f, ParryAt = 0.12f, GuardAt = 0.30f, PerfectAt = 0.08f;
        private const int   HeavyEvery = 7;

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
        private int _taken, _answers, _attacks;
        private bool _answered;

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
            if (_view != null) Object.Destroy(_view.gameObject);
            if (_root != null) Object.Destroy(_root);
            if (_target != null) Object.Destroy(_target);
            if (_copy != null) Object.Destroy(_copy);
            ServiceLocator.Clear();
            BehaviorEventBus.Clear();
            foreach (string key in OnboardingProgress.Keys) PlayerPrefs.DeleteKey(KeyPrefix + key);
            foreach (string key in new[] { "fenrir_ravine_tries", "fenrir_ravine_lesson" }) PlayerPrefs.DeleteKey(KeyPrefix + key);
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
            yield return Until(() => _screen.Flow.AnswersOpen, "the elements should be offered");
            _view = Object.FindAnyObjectByType<PlaceView>();
            LookThrough(_view.Eyes.Camera, app.GetComponentInChildren<Canvas>());
            Assert.IsTrue(_view.Duel.Enemy.UsesModel, "the enemy should be the model, not the stand-in");
            Shoot("choosing");

            while (_screen.Flow.Phase != StageDuelPhase.Facing)
            {
                _screen.GoOn();
                yield return Until(() => !_screen.Walker.Walking, "the walk should end");
                yield return null;
            }

            yield return Play("lost", _ => { });
            Assert.AreEqual(StageDuelPhase.Lost, _screen.Flow.Phase, "a player who does nothing should lose");
            yield return Until(() => _screen.Flow.AnswersOpen, "a defeat should be followed by a question");
            for (int i = 0; i < 30; i++) yield return null;
            Shoot("lost question");

            float asked = Time.realtimeSinceStartup;
            Assert.IsTrue(_screen.Flow.Again());
            yield return Play("won", Answer, asked);
            Assert.AreEqual(StageDuelPhase.Won, _screen.Flow.Phase, "a player who answers every blow should win");
            float won = Time.realtimeSinceStartup;
            foreach (float at in new[] { 0.1f, 0.6f, 1.2f, 2.0f, 3.5f })
            {
                yield return Until(() => Time.realtimeSinceStartup - won >= at, "time should pass");
                Shoot($"after the win {at:F1}");
            }

            Assert.IsFalse(OnboardingProgress.Paused);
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

        private IEnumerator Play(string name, Action<DuelEngine> answer, float asked = -1f)
        {
            yield return Until(() => _screen.Fight != null && _screen.Fight.Engine != null, "a fight should begin");
            DuelEngine engine = _screen.Fight.Engine;
            _clock = 0f;
            _heard.Clear();
            _wanted.Clear();
            _pictured.Clear();
            _path.Clear();
            _path.AppendLine("time,clip,clip time,x,y,z,distance,state");
            engine.OnEvent += Hear;
            foreach (float at in new[] { 0.1f, 0.6f }) _wanted.Add((at, $"entrance {at:F1}"));

            Transform tip = _view.Duel.Enemy.Body.BladeTip;
            float began = -1f;
            while (_screen.Flow.Phase == StageDuelPhase.Fighting && _clock < FightLimit)
            {
                if (engine.Outcome == DuelOutcome.Ongoing && engine.Time > 0f)
                {
                    if (began < 0f) began = Time.realtimeSinceStartup;
                    answer(engine);
                }
                yield return null;
                _clock += Frame;
                Vector3 p = tip.position;
                _path.AppendLine(string.Format(CultureInfo.InvariantCulture, "{0:F3},{1},{2:F3},{3:F3},{4:F3},{5:F3},{6:F3},{7}",
                    _clock, _view.Duel.Enemy.Clip, _view.Duel.Enemy.ClipTime, p.x, p.y, p.z, _view.Duel.Enemy.Distance, engine.Front?.State));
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

        private void Hear(DuelEvent e)
        {
            _heard[e.Type] = _heard.TryGetValue(e.Type, out int n) ? n + 1 : 1;
            switch (e.Type)
            {
                case DuelEventType.TelegraphStarted:
                    _answered = false;
                    _answers++;
                    string blow = $"{e.Side}{(e.Flag ? " heavy" : "")}";
                    if (!_pictured.Add(blow)) break;
                    foreach (float before in new[] { 0.30f, 0.12f, 0.02f }) Want(e.Amount - before, $"{blow} {before * 100f:00} before");
                    Want(e.Amount + 0.12f, $"{blow} past");
                    break;
                case DuelEventType.StrikeParried:
                case DuelEventType.StrikeBlocked:
                case DuelEventType.StrikeHitPlayer:
                case DuelEventType.BlowFeinted:
                case DuelEventType.AttackDeflected:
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

        /// <summary>A steady player: a different defence each time, pressing between strings and in openings.</summary>
        private void Answer(DuelEngine rules)
        {
            DuelEnemy enemy = rules.Front;
            if (enemy == null) return;
            if (enemy.State == EnemyState.Telegraph)
            {
                Strike strike = enemy.CurrentStrike;
                float left = enemy.SecondsToImpact;
                if (strike.Feint || _answered) return;
                int kind = strike.Unblockable ? 0 : _answers % 6;
                if (kind == 1 && left <= ParryAt && rules.CanAct) { rules.Slash(DuelRules.ParryFor(strike.Side)); _answered = true; }
                else if (kind == 2 && left <= GuardAt || kind == 3 && left <= PerfectAt) rules.SetBlock(true);
                else if ((kind == 0 || kind > 3) && left <= DodgeAt && rules.CanDodge)
                {
                    foreach (Evasion way in new[] { Evasion.Left, Evasion.Right, Evasion.Duck, Evasion.Back })
                        if (DuelRules.Avoids(way, strike.Side)) { rules.Evade(way); break; }
                    _answered = true;
                }
                return;
            }
            if (rules.IsBlocking) rules.SetBlock(false);
            if (!rules.CanAct) return;
            if (rules.IsCharging) { if (rules.IsChargeReady) rules.AttackRelease(); return; }
            for (int slot = 0; slot < rules.SpellCount; slot++)
                if (enemy.IsOpen && rules.CanCastSpell(slot)) { rules.CastSpell(slot); return; }
            if (!enemy.IsOpen && enemy.Braced) return;
            _attacks++;
            if (enemy.IsOpen && _attacks % HeavyEvery == 0) rules.AttackPress();
            else rules.Slash((SlashDirection)(_attacks % 4));
        }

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
