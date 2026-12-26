using System;
using System.Collections;
using System.Collections.Generic;
using System.IO;
using System.Linq;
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
using UnityEngine.InputSystem.LowLevel;
using UnityEngine.SceneManagement;
using UnityEngine.TestTools;
using UnityEngine.UI;
using Object = UnityEngine.Object;

namespace Fenrir.Tests.PlayMode
{
    /// <summary>
    /// A pad plugged in as a real device: each of its controls is read as what it is, and the game can be gone
    /// through with nothing else, from the title to another try. What the controls do in a fight is tested
    /// without devices in CasterPadTests.
    /// </summary>
    public sealed class PadTests
    {
        private const string KeyPrefix = "pad.";
        private const int    TimeoutMs = 5 * 60 * 1000;
        private const float  Patience  = 40f, FallsWithin = 180f;       // real seconds
        private const float  Frame     = 1f / 60f;
        private const int    Tap = 2;               // frames
        private const float  Pushed = 0.95f;

        private Desk _desk;
        private string _saves;
        private readonly List<string> _errors = new();
        private SliceApp _app;

        [SetUp]
        public void SetUp()
        {
            _saves = Path.Combine(Application.temporaryCachePath, "FenrirPad");
            if (Directory.Exists(_saves)) Directory.Delete(_saves, true);
            Directory.CreateDirectory(_saves);
            SaveManager.FolderOverride = _saves;
            DevicePrefs.Prefix = KeyPrefix;
            Forget();
            LogAssert.ignoreFailingMessages = true;
            Application.logMessageReceived += Listen;
            Application.runInBackground = true;
            _desk = new Desk();
            _desk.PlugPadIn();
        }

        [TearDown]
        public void TearDown()
        {
            _desk.Dispose();
            Application.logMessageReceived -= Listen;
            Time.captureDeltaTime = 0f;
            foreach (PlaceView view in Object.FindObjectsByType<PlaceView>(FindObjectsInactive.Include)) Object.Destroy(view.gameObject);
            foreach (SliceApp app in Object.FindObjectsByType<SliceApp>(FindObjectsInactive.Include)) Object.Destroy(app.gameObject);
            ServiceLocator.Clear();
            BehaviorEventBus.Clear();
            Forget();
            SaveManager.FolderOverride = null;
            DevicePrefs.Prefix = "";
        }

        private static void Forget()
        {
            foreach (string key in OnboardingProgress.Keys) PlayerPrefs.DeleteKey(KeyPrefix + key);
            foreach (string key in StageDuelFlowRecord.Keys) PlayerPrefs.DeleteKey(KeyPrefix + key);
        }

        private void Listen(string message, string stack, LogType type)
        {
            if (type == LogType.Error || type == LogType.Exception || type == LogType.Assert) _errors.Add(message + "\n" + stack);
        }

        private IEnumerator Frames(int count)
        {
            for (int i = 0; i < count; i++)
            {
                _desk.Send();
                yield return null;
                PadInUse.EachFrame();     // as the app does
            }
        }

        private IEnumerator Press(GamepadButton button)
        {
            _desk.Buttons.Add(button);
            yield return Frames(Tap);
            _desk.Buttons.Remove(button);
            yield return Frames(Tap);
        }

        private IEnumerator Push(Vector2 way)
        {
            _desk.LeftStick = way * Pushed;
            yield return Frames(Tap);
            _desk.LeftStick = Vector2.zero;
            yield return Frames(Tap);
        }

        private IEnumerator Until(Func<bool> happened, string otherwise, float patience = Patience)
        {
            float from = Time.realtimeSinceStartup;
            while (!happened())
            {
                Assert.Less(Time.realtimeSinceStartup - from, patience, otherwise);
                yield return Frames(1);
            }
        }

        // ── Reading ───────────────────────────────────────────────────────────

        [UnityTest]
        public IEnumerator Each_control_is_read_by_where_it_lies()
        {
            yield return Frames(2);
            foreach ((GamepadButton button, Func<PadFrame, PadButton> of) in new (GamepadButton, Func<PadFrame, PadButton>)[]
            {
                (GamepadButton.South, f => f.South), (GamepadButton.East, f => f.East), (GamepadButton.West, f => f.West), (GamepadButton.North, f => f.North),
                (GamepadButton.LeftShoulder, f => f.LeftShoulder), (GamepadButton.DpadLeft, f => f.DpadLeft), (GamepadButton.DpadRight, f => f.DpadRight),
            })
            {
                _desk.Buttons.Add(button);
                yield return Frames(1);
                Assert.IsTrue(of(PadInUse.Read()).Pressed, $"{button} pressed");
                yield return Frames(1);
                Assert.IsFalse(of(PadInUse.Read()).Pressed, $"{button} is pressed once");
                Assert.IsTrue(of(PadInUse.Read()).Held, $"{button} held");
                _desk.Buttons.Clear();
                yield return Frames(1);
                Assert.IsFalse(of(PadInUse.Read()).Held, $"{button} up");
            }

            (_desk.LeftStick, _desk.RightStick) = (Vector2.left * Pushed, Vector2.up * Pushed);
            (_desk.LeftTrigger, _desk.RightTrigger) = (0.25f, 1f);
            yield return Frames(2);
            PadFrame read = PadInUse.Read();
            Assert.Less(read.LeftX, -0.8f);
            Assert.Greater(read.RightY, 0.8f);
            Assert.AreEqual(0.25f, read.LeftTrigger, 0.02f);
            Assert.AreEqual(1f, read.RightTrigger, 0.02f);
        }

        [UnityTest]
        public IEnumerator The_hints_follow_whatever_was_used_last()
        {
            yield return Press(GamepadButton.South);
            Assert.IsTrue(PadInUse.Last);
            _desk.Keys.Add(UnityEngine.InputSystem.Key.A);
            yield return Frames(Tap);
            _desk.Keys.Clear();
            yield return Frames(Tap);
            Assert.IsFalse(PadInUse.Last);
            yield return Push(Vector2.right);
            Assert.IsTrue(PadInUse.Last);
            _desk.PullPadOut();
            yield return Frames(1);
            Assert.IsTrue(PadInUse.Pulled);
            Assert.IsFalse(PadInUse.Last);
            yield return Frames(1);
            Assert.IsFalse(PadInUse.Pulled, "told once");
        }

        // ── The ravine, from the title to another try ─────────────────────────

        [UnityTest, Timeout(TimeoutMs)]
        public IEnumerator The_ravine_needs_nothing_but_the_pad()
        {
            yield return Open();
            yield return Press(GamepadButton.South);
            var stage = _app.GetComponentInChildren<StageScreen>(true);
            yield return Until(() => stage.Flow.Phase == StageDuelPhase.Walking, "Cross on the marked choice should lead into the ravine");
            yield return Until(() => stage.Group.blocksRaycasts, "the screen should come up");
            yield return Push(Vector2.up);
            Assert.IsNotNull(stage.Walker.Hovered, "a way should be marked");
            Assert.IsTrue(Shows("Cross"), "and named with its button");

            string first = stage.Walker.At.Id;
            yield return Press(GamepadButton.South);
            yield return Until(() => !stage.Walker.Walking, "the walk should end");
            Assert.AreNotEqual(first, stage.Walker.At.Id);
            yield return Frames(Tap);
            yield return Press(GamepadButton.East);
            yield return Until(() => !stage.Walker.Walking, "the walk back should end");
            Assert.AreEqual(first, stage.Walker.At.Id, "Circle should lead back");

            yield return Press(GamepadButton.Start);
            Assert.IsTrue(stage.Flow.Paused, "Options should pause");
            yield return Press(GamepadButton.East);
            yield return Until(() => !stage.Flow.Paused, "Circle should close the pause");

            while (stage.Flow.Phase == StageDuelPhase.Walking)
            {
                yield return Frames(Tap);
                yield return Press(GamepadButton.South);
                yield return Until(() => !stage.Walker.Walking, "the walk should end");
            }

            // Held from before it begins.
            _desk.Buttons.Add(GamepadButton.LeftShoulder);
            yield return Until(() => stage.Fight?.Engine != null && stage.Fight.Engine.Time > 0.1f, "the fight should begin");
            DuelEngine engine = stage.Fight.Engine;
            Assert.IsTrue(engine.IsBlocking, "the guard should be up from the first instant");
            Assert.IsTrue(Shows("L1"), "the hint should name the pad's buttons");

            _desk.PullPadOut();
            yield return Frames(2);
            Assert.IsTrue(stage.Flow.Paused, "a pad pulled out should pause");
            Assert.IsFalse(engine.IsBlocking, "and leave no guard up");
            _desk.Buttons.Clear();
            _desk.PlugPadIn();
            yield return Frames(Tap);
            yield return Press(GamepadButton.South);
            yield return Until(() => !stage.Flow.Paused, "Cross on Go on should resume");

            // Fallen while still stepping aside: Circle may point at the way out, and must not take it.
            yield return Until(() =>
            {
                if (!_desk.Buttons.Remove(GamepadButton.East) && engine.Outcome == DuelOutcome.Lost) _desk.Buttons.Add(GamepadButton.East);
                return stage.Flow.AnswersOpen;
            }, "a player who does nothing should fall", FallsWithin);
            _desk.Buttons.Clear();
            yield return Frames(20);
            yield return Press(GamepadButton.East);
            Assert.AreEqual(StageDuelPhase.Lost, stage.Flow.Phase);
            yield return Push(Vector2.up);
            yield return Press(GamepadButton.South);
            yield return Until(() => stage.Flow.Phase == StageDuelPhase.Fighting, "Cross on Again should lead to another try");

            yield return Press(GamepadButton.Start);
            yield return Frames(20);
            yield return Push(Vector2.down);
            yield return Press(GamepadButton.South);
            yield return Until(() => stage.Flow.Phase == StageDuelPhase.Away, "Leave should lead back to the title");
            Assert.AreEqual(0, _errors.Count, string.Join("\n", _errors));
        }

        // ── The screens of the run ────────────────────────────────────────────

        [UnityTest, Timeout(TimeoutMs)]
        public IEnumerator The_title_the_path_and_a_node_answer_the_pad()
        {
            yield return Open();
            var title = _app.GetComponentInChildren<TitleScreen>(true);
            foreach (Type screen in new[] { typeof(JournalScreen), typeof(SettingsScreen) })
            {
                yield return Until(() => title.isActiveAndEnabled && title.Group.blocksRaycasts, "the title should be back");
                yield return Frames(90);
                yield return Push(Vector2.down);
                yield return Push(Vector2.down);
                yield return Push(Vector2.left);
                yield return Push(Vector2.left);
                yield return Push(Vector2.right);
                if (screen == typeof(SettingsScreen)) yield return Push(Vector2.right);
                yield return Press(GamepadButton.South);
                var opened = (SliceScreen)_app.GetComponentInChildren(screen, true);
                yield return Until(() => opened.isActiveAndEnabled && opened.Group.blocksRaycasts, $"{screen.Name} should open");
                yield return Press(GamepadButton.East);
            }

            int chosen = -1;
            var path = _app.GetComponentInChildren<PathScreen>(true);
            var fork = new RunStage { Zone = "Here", ForkPrompt = "Which?", Options = new[] { Node(NodeKind.Lore), Node(NodeKind.Lore) } };
            path.Show(fork, 0, 2, option => chosen = option);
            yield return Frames(2);
            yield return Until(() => { if (!_desk.Buttons.Remove(GamepadButton.South)) _desk.Buttons.Add(GamepadButton.South); _desk.LeftStick = Vector2.right * Pushed; return chosen >= 0; }, "a way should be chosen");
            _desk.Buttons.Clear();
            _desk.LeftStick = Vector2.zero;
            Assert.AreEqual(1, chosen, "the stick pushed right marks the right one");

            bool? read = null;
            var node = _app.GetComponentInChildren<NodeScreen>(true);
            node.ShowLore(Node(NodeKind.Lore), r => read = r);
            yield return Frames(2);
            yield return Push(Vector2.right);
            yield return Until(() => { if (!_desk.Buttons.Remove(GamepadButton.South)) _desk.Buttons.Add(GamepadButton.South); return read != null; }, "a choice should be made");
            Assert.IsFalse(read.Value, "the stick pushed right marks the second answer");
            Assert.AreEqual(0, _errors.Count, string.Join("\n", _errors));
        }

        private static RunNode Node(NodeKind kind) => new RunNode { Kind = kind, Title = "A", Prompt = "B", Reveal = "C", AcceptLabel = "Yes", DeclineLabel = "No", Art = "lore_stone", EnemyIds = Array.Empty<string>() };

        private IEnumerator Open()
        {
            ServiceLocator.Clear();
            BehaviorEventBus.Clear();
            Time.captureDeltaTime = Frame;
            SceneManager.LoadScene(SceneRouter.SceneBootstrap);
            yield return Until(() => (_app = Object.FindAnyObjectByType<SliceApp>()) != null && _app.GetComponentInChildren<TitleScreen>() != null, "the app should start");
            yield return Frames(150);       // the buttons come up one after another
        }

        private bool Shows(string words) => _app.GetComponentsInChildren<Text>().Any(text => text.enabled && text.color.a > 0.1f && text.text.Contains(words));
    }
}
