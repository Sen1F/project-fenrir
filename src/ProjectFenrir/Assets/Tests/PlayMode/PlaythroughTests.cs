using System;
using System.Collections;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using Fenrir.Config;
using Fenrir.Core;
using Fenrir.Duel;
using Fenrir.Presentation;
using Fenrir.Run;
using Fenrir.Save;
using Fenrir.Traits;
using NUnit.Framework;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.InputSystem.LowLevel;
using UnityEngine.SceneManagement;
using UnityEngine.TestTools;
using UnityEngine.UI;
using Object = UnityEngine.Object;
using TouchPhase = UnityEngine.InputSystem.TouchPhase;

namespace Fenrir.Tests.PlayMode
{
    /// <summary>
    /// Plays the whole game through its own interface, from the Bootstrap scene: awakening, a run that
    /// takes every fight, the summary, and a second run that takes the quiet way. Dies once on purpose
    /// and is shut down once in the middle of a fight. Any error in the console fails it, as does
    /// getting stuck. Saves and slot seeds go to a place of their own.
    /// </summary>
    public sealed class PlaythroughTests
    {
        private const int    TimeoutMs        = 60 * 60 * 1000;
        private const string PlayerName       = "Verity";
        private const string KeyPrefix        = "playthrough.";
        private const string SaveFolderName   = "FenrirPlaythrough";

        // How long nothing may change, in seconds of play and of real time.
        private const float MenuPatience      = 45f;
        private const float DuelPatience      = 90f;
        private const float RealPatience      = 180f;
        private const float FightLimit        = 900f;
        private const int   DeathsPerNode     = 12;

        private const float SettleSeconds     = 0.6f;     // a control is given this long to finish arriving
        private const float RetrySeconds      = 3f;       // a tap that changed nothing is tried again after this
        private const float ReluctantSeconds  = 15f;      // then try controls it would rather leave alone
        private const float ReadSeconds       = 4f;       // a new screen is left up this long before it is answered
        private const float LookSeconds       = 2.5f;     // screens that ask for nothing are photographed this often
        private const float RebuildAfter      = 3f;       // into the fight that is cut short
        private const float TimingStart       = 1.5f;     // into a fight, real-time measuring begins
        private const float TimingSeconds     = 3f;       // real seconds
        private const float WindupPhoto       = 0.7f;     // how far into a wind-up it is photographed
        private const int   OpeningPhotoDelay = 6;        // frames for an opening's glow to come up
        private const float MaxBlankShare     = 0.5f;

        private Report  _report;
        private Eye     _eye;
        private Reader  _reader;
        private Chooser _chooser;
        private SliceApp _app;
        private GameObject _root;
        private string  _saveFolder;
        private string  _doing = "starting";

        private bool _diedOnPurpose, _rebuilt;
        private readonly HashSet<string> _photographed = new();
        private readonly HashSet<NodeKind> _kindsSeen = new();
        private readonly HashSet<string> _enemiesFought = new();
        private readonly HashSet<int> _stagesSeen = new();
        private readonly Dictionary<string, int> _inputs = new();
        private int _fightsWon, _deaths;

        private static ISaveManager Save => ServiceLocator.Get<ISaveManager>();
        private static RunData      Run  => Save.Current.Run;

        // ── Set-up ────────────────────────────────────────────────────────────

        private string   _realSave;
        private DateTime _realSaveWritten;
        private string   _realSeed;

        [SetUp]
        public void SetUp()
        {
            _realSave        = Path.Combine(Application.persistentDataPath, GameConfig.SaveFileName);
            _realSaveWritten = File.Exists(_realSave) ? File.GetLastWriteTimeUtc(_realSave) : default;
            _realSeed        = PlayerPrefs.GetString(SeedKey, "");

            _saveFolder = Path.Combine(Application.temporaryCachePath, SaveFolderName);
            if (Directory.Exists(_saveFolder)) Directory.Delete(_saveFolder, true);
            Directory.CreateDirectory(_saveFolder);
            SaveManager.FolderOverride = _saveFolder;
            DevicePrefs.Prefix = KeyPrefix;
            ForgetPrefs();

            // Errors are judged here, with the stage and a picture to go with them, rather than by the
            // test runner, which only reports them once the test has ended.
            LogAssert.ignoreFailingMessages = true;
            Application.runInBackground = true;
#if UNITY_EDITOR
            UnityEditor.ShaderUtil.allowAsyncCompilation = false;   // a photo must not catch a stand-in shader
#endif
            Pace.Restart();
            _report  = new Report();
            _eye     = new Eye(Path.Combine(_report.Folder, "screenshots"));
            _reader  = new Reader(_eye);
            _chooser = new Chooser();
            _report.Listen();
        }

        [TearDown]
        public void TearDown()
        {
            _report.StopListening();
            _eye.Close();
            if (_root != null) Object.Destroy(_root);
            ServiceLocator.Clear();
            BehaviorEventBus.Clear();

            Time.captureDeltaTime = 0f;
            Time.timeScale = 1f;
            ForgetPrefs();
            SaveManager.FolderOverride = null;
            DevicePrefs.Prefix = "";
#if UNITY_EDITOR
            UnityEditor.ShaderUtil.allowAsyncCompilation = true;
#endif
        }

        private static string SeedKey => string.Format(GameConfig.KeychainSlotSeedKey, 0);

        private static void ForgetPrefs()
        {
            PlayerPrefs.DeleteKey(KeyPrefix + SeedKey);
            PlayerPrefs.DeleteKey(KeyPrefix + string.Format(GameConfig.KeychainSlotRerollKey, 0));
            PlayerPrefs.DeleteKey(KeyPrefix + FeedbackSettings.SoundKey);
            PlayerPrefs.DeleteKey(KeyPrefix + FeedbackSettings.HapticsKey);
            foreach (string key in OnboardingProgress.Keys) PlayerPrefs.DeleteKey(KeyPrefix + key);
            PlayerPrefs.Save();
        }

        // ── Tests ─────────────────────────────────────────────────────────────

        /// <summary>
        /// The playthrough hands its touches to the event system. This proves the step before that:
        /// a touch on the device's screen reaches the interface through the Input System.
        /// </summary>
        [UnityTest, Order(1), Timeout(TimeoutMs)]
        public IEnumerator ATouchOnTheGlassReachesTheInterface()
        {
            _report.Begin("Touch");
            yield return Watched(TouchOnce());
        }

        [UnityTest, Order(2), Timeout(TimeoutMs)]
        public IEnumerator TheGameCanBePlayedFromAwakeningToASecondSummary()
        {
            _report.Begin("Playthrough");
            yield return Watched(PlayEverything());
        }

        private IEnumerator TouchOnce()
        {
            InputSettings settings = InputSystem.settings;
            InputSettings.BackgroundBehavior background = settings.backgroundBehavior;
            settings.backgroundBehavior = InputSettings.BackgroundBehavior.IgnoreFocus;
#if UNITY_EDITOR
            InputSettings.EditorInputBehaviorInPlayMode editorInput = settings.editorInputBehaviorInPlayMode;
            settings.editorInputBehaviorInPlayMode = InputSettings.EditorInputBehaviorInPlayMode.AllDeviceInputAlwaysGoesToGameView;
#endif
            Touchscreen glass = InputSystem.AddDevice<Touchscreen>("PlaythroughGlass");
            try
            {
                yield return Launch();
                yield return WaitForTargets();
                Target aim = Aside(_reader.Targets(_app)) ?? _reader.Targets(_app)[0];
                string before = ScreenName;

                _doing = $"touching {aim} through the Input System";
                InputSystem.QueueStateEvent(glass, new TouchState { touchId = 1, phase = TouchPhase.Began, position = aim.Point });
                for (int i = 0; i < 3; i++) yield return null;
                InputSystem.QueueStateEvent(glass, new TouchState { touchId = 1, phase = TouchPhase.Ended, position = aim.Point });

                float until = Pace.Now + RetrySeconds;
                while (ScreenName == before && Pace.Now < until) yield return null;
                Assert.AreNotEqual(before, ScreenName, $"A device touch on {aim} did nothing, so taps on a phone may not work.");
                _report.Say($"a device touch on {aim} opened {ScreenName}");
            }
            finally
            {
                InputSystem.RemoveDevice(glass);
                settings.backgroundBehavior = background;
#if UNITY_EDITOR
                settings.editorInputBehaviorInPlayMode = editorInput;
#endif
            }
        }

        private IEnumerator PlayEverything()
        {
            yield return Launch();
            yield return WaitForTargets();
            yield return Tour();

            _chooser.Route = Route.Fights;
            yield return PlayRun("run 1, every fight");
            Assert.IsTrue(_diedOnPurpose, "The run ended without the planned defeat.");
            Assert.IsTrue(_rebuilt, "The run ended without the planned restart.");
            Assert.AreEqual(1, Save.Current.Codex.RunsCompleted, "The first run was not counted as completed.");

            _chooser.Route = Route.Quiet;
            yield return PlayRun("run 2, the quiet way");
            Assert.AreEqual(2, Save.Current.Codex.RunsCompleted, "The second run was not counted as completed.");

            foreach (NodeKind kind in new[] { NodeKind.Fight, NodeKind.Creature, NodeKind.Lore, NodeKind.Waystone, NodeKind.Shrine, NodeKind.Boss })
                Assert.Contains(kind, _kindsSeen.ToList(), $"No {kind} was met in two runs.");
            foreach (string input in new[] { "slash", "jab", "parry", "Guard", "DodgeLeft", "DodgeRight", "Duck", "StepBack" })
                Assert.IsTrue(_inputs.ContainsKey(input), $"The {input} control was never used.");
            Assert.Less(_eye.Blank, _eye.Taken * MaxBlankShare, "Most screenshots are empty: the screens are not being drawn.");
            AssertRealSaveUntouched();

            _report.Say("inputs used: " + string.Join(", ", _inputs.OrderByDescending(i => i.Value).Select(i => $"{i.Key} {i.Value}")));
            _report.Say($"{_fightsWon} fights won, {_deaths} defeats; enemies: {string.Join(", ", _enemiesFought.OrderBy(e => e))}");
        }

        private void AssertRealSaveUntouched()
        {
            Assert.IsTrue(File.Exists(Path.Combine(_saveFolder, GameConfig.SaveFileName)), "Nothing was saved.");
            DateTime written = File.Exists(_realSave) ? File.GetLastWriteTimeUtc(_realSave) : default;
            Assert.AreEqual(_realSaveWritten, written, "The playthrough wrote to the real save.");
            Assert.AreEqual(_realSeed, PlayerPrefs.GetString(SeedKey, ""), "The playthrough changed the real slot seed.");
        }

        // ── Starting and stopping the app ─────────────────────────────────────

        private string ScreenName => Current != null ? Current.GetType().Name : "";

        /// <summary>The screen that is up. Only one is active at a time.</summary>
        private SliceScreen Current => _app != null ? _app.GetComponentsInChildren<SliceScreen>(false).LastOrDefault() : null;

        private IEnumerator Launch()
        {
            _doing = "starting the app";
            ServiceLocator.Clear();
            BehaviorEventBus.Clear();
            Pace.Menus();
            SceneManager.LoadScene(SceneRouter.SceneBootstrap);

            var patience = new Patience(MenuPatience, RealPatience);
            while (Current == null)
            {
                yield return null;
                _app = Object.FindAnyObjectByType<SliceApp>();
                patience.Check("", Stuck);
            }

            _root = _app.gameObject;
            _eye.LookAt(_app.GetComponentInChildren<Canvas>());
            Pace.Menus();
            _report.Say($"app started on {ScreenName}");
        }

        /// <summary>Ends the app without warning, as iOS may, and starts it again.</summary>
        private IEnumerator Restart()
        {
            _doing = "restarting the app in the middle of a fight";
            // iOS always pauses an app before ending it.
            _root.SendMessage("OnApplicationPause", true, SendMessageOptions.DontRequireReceiver);
            var patience = new Patience(MenuPatience, RealPatience);
            while (Save.IsDirty)
            {
                yield return null;
                patience.Check("", Stuck);
            }

            Object.Destroy(_root);
            _app = null;
            _root = null;
            yield return null;
            yield return null;
            yield return Launch();
        }

        // ── Moving through screens ────────────────────────────────────────────

        private IEnumerator WaitForTargets()
        {
            var patience = new Patience(MenuPatience, RealPatience);
            while (_reader.Targets(_app).Count == 0)
            {
                yield return null;
                patience.Check("", Stuck);
            }
            yield return Wait(SettleSeconds);
        }

        private static IEnumerator Wait(float seconds)
        {
            for (float until = Pace.Now + seconds; Pace.Now < until;) yield return null;
        }

        private static IEnumerator Tap(Vector2 point)
        {
            var finger = new Finger(1);
            finger.Down(point);
            yield return null;
            finger.Up();
            yield return null;
        }

        private static readonly string[] TourWords = { "forms", "codex", "journal", "settings", "options", "credits" };

        private static Target? Aside(List<Target> targets)
        {
            foreach (Target target in targets)
                if (target.Says(TourWords)) return target;
            return null;
        }

        /// <summary>Opens each side screen the title offers, photographs it and comes back.</summary>
        private IEnumerator Tour()
        {
            Photograph("title");
            var visited = new HashSet<string>();
            while (true)
            {
                Target? next = null;
                foreach (Target target in _reader.Targets(_app))
                    if (target.Says(TourWords) && visited.Add(target.Name)) { next = target; break; }
                if (next == null) yield break;

                _doing = $"visiting {next.Value} from the title";
                yield return Tap(next.Value.Point);
                yield return WaitForTargets();
                yield return Wait(LookSeconds);
                Photograph(next.Value.Name);

                var patience = new Patience(MenuPatience, RealPatience);
                while (!_reader.Targets(_app).Any(t => t.Name == next.Value.Name))
                {
                    foreach (Target target in _reader.Targets(_app))
                        if (target.Says(Chooser.LeaveWords)) { yield return Tap(target.Point); break; }
                    yield return Wait(SettleSeconds);
                    patience.Check("", Stuck);
                }
                _report.Say($"visited {next.Value}");
            }
        }

        // ── A run ─────────────────────────────────────────────────────────────

        private IEnumerator PlayRun(string name)
        {
            _report.Begin(name);
            _stagesSeen.Clear();
            int completed = Save.Current.Codex.RunsCompleted;
            int stages = RunPath.Build().Length;
            bool summarised = false;

            var patience = new Patience(MenuPatience, RealPatience);
            string lastPlace = "", lastTargets = "";
            float arrivedAt = Pace.Now, changedAt = Pace.Now, tappedAt = float.NegativeInfinity, photographedAt = Pace.Now;
            int tries = 0;
            int deathsHere = 0, stageOfDeaths = -1;

            while (true)
            {
                if (Current is DuelScreen duel && duel.Engine != null && duel.Engine.Outcome == DuelOutcome.Ongoing)
                {
                    if (stageOfDeaths != Run.StageIndex) { stageOfDeaths = Run.StageIndex; deathsHere = 0; }
                    int before = _deaths;
                    yield return Fight(duel, deathsHere);
                    deathsHere += _deaths - before;
                    Assert.LessOrEqual(deathsHere, DeathsPerNode, $"Lost {Node?.Id} {deathsHere} times.");
                    lastPlace = "";
                    patience = new Patience(MenuPatience, RealPatience);
                    continue;
                }

                if (Current is SummaryScreen) summarised = true;
                if (summarised && Current is TitleScreen) break;

                NoteStage();
                Type();

                List<Target> targets = _reader.Targets(_app);
                string described = Reader.Describe(Current, targets);
                _doing = $"on {described}";
                patience.Check($"{described} {Run.StageIndex} {Run.PendingNodeId}", Stuck);

                string place = $"{ScreenName} {Run.StageIndex} {Run.PendingNodeId}";
                if (place != lastPlace || described != lastTargets)
                {
                    if (place != lastPlace) arrivedAt = photographedAt = Pace.Now;
                    lastPlace   = place;
                    lastTargets = described;
                    changedAt   = Pace.Now;
                    tappedAt    = float.NegativeInfinity;
                    tries       = 0;
                }

                if (Pace.Now - photographedAt >= LookSeconds)
                {
                    Photograph(PlaceName);
                    photographedAt = Pace.Now;
                }

                bool settled = Pace.Now - changedAt >= SettleSeconds && Pace.Now - arrivedAt >= ReadSeconds;
                if (settled && Pace.Now - tappedAt >= RetrySeconds)
                {
                    bool patient = Pace.Now - changedAt < ReluctantSeconds;
                    Target? choice = _chooser.Choose(targets, Stage, Node, patient, tries);
                    if (choice != null)
                    {
                        Photograph(PlaceName);
                        photographedAt = Pace.Now;
                        _report.Say($"{ScreenName}: tap {choice.Value}");
                        tappedAt = Pace.Now;
                        tries++;
                        yield return Tap(choice.Value.Point);
                        continue;
                    }
                }
                yield return null;
            }

            Assert.AreEqual(completed + 1, Save.Current.Codex.RunsCompleted, "The run reached its summary without being counted.");
            Assert.AreEqual(stages, _stagesSeen.Count, "Some stages were never seen: " + string.Join(", ", _stagesSeen.OrderBy(s => s)));
            _report.Say($"{name}: finished; level {Run.Level}, form '{Save.Current.Character.CurrentEvolution}'");
        }

        private RunStage Stage
        {
            get
            {
                if (!Run.Active) return null;
                RunStage[] stages = RunPath.Build();
                return Run.StageIndex < stages.Length ? stages[Run.StageIndex] : null;
            }
        }

        private RunNode Node => Stage?.Options.FirstOrDefault(option => option.Id == Run.PendingNodeId);

        private string PlaceName
        {
            get
            {
                RunNode node = Node;
                return !Run.Active ? ScreenName : $"{ScreenName}_{Run.StageIndex + 1}_{(node != null ? node.Id : "")}";
            }
        }

        private void NoteStage()
        {
            RunNode node = Node;
            if (node == null) return;
            _kindsSeen.Add(node.Kind);
            if (!_stagesSeen.Add(Run.StageIndex)) return;
            _report.MeasureTextures();
            _report.Say($"stage {Run.StageIndex + 1}: {node.Id} ({node.Kind}), level {Run.Level}, health {Run.PlayerHp:F0}");
        }

        /// <summary>Fills in any empty text field that is ready for typing.</summary>
        private void Type()
        {
            foreach (InputField field in _app.GetComponentsInChildren<InputField>(false))
                if (field.IsInteractable() && string.IsNullOrEmpty(field.text)) field.text = PlayerName;
        }

        private void Photograph(string name) => _eye.Shoot(name);

        // ── A fight ───────────────────────────────────────────────────────────

        private IEnumerator Fight(DuelScreen screen, int deathsHere)
        {
            DuelEngine engine = screen.Engine;
            RunNode node = Node;
            NoteStage();
            foreach (DuelEnemy enemy in engine.Enemies) _enemiesFought.Add(enemy.Definition.Id);

            // The first fight is won, so that losing the next one is met with the ordinary controls known.
            bool throwIt   = !_diedOnPurpose && _fightsWon > 0;
            bool cutShort  = !_rebuilt && _diedOnPurpose && Run.StageIndex >= RunPath.Build().Length / 3;
            string enemies = string.Join("+", engine.Enemies.Select(e => e.Definition.Id));
            string label   = $"{node?.Id} ({enemies})";
            _doing = $"fighting {label}";
            _report.Say($"fight {label}, player level {engine.PlayerLevel}, health {engine.PlayerHp:F0}{(throwIt ? ", to be lost on purpose" : "")}");

            Pace.Duel();
            var bot      = new DuelBot(_eye, screen, careful: deathsHere > 0);
            var patience = new Patience(DuelPatience, RealPatience);
            var frames   = new List<float>();
            float started = Pace.Now, timingEnds = 0f;
            bool timed = false;
            int openFrames = 0;
            string struck = null;

            void OnEvent(DuelEvent e)
            {
                switch (e.Type)
                {
                    case DuelEventType.StrikeHitPlayer:
                    case DuelEventType.StrikeBlocked:
                    case DuelEventType.StrikeDodged:
                    case DuelEventType.StrikePerfectBlocked:
                        if (e.Enemy == engine.FrontIndex) struck = $"{engine.Enemies[e.Enemy].Definition.Id}_strike_{e.Side}";
                        break;
                }
            }
            engine.OnEvent += OnEvent;

            while (Current == screen && screen.Engine == engine && engine.Outcome == DuelOutcome.Ongoing)
            {
                if (!throwIt) bot.Step();
                yield return null;

                // Photographs stay out of the measured stretch: they take longer than the frame does.
                if (timed && timingEnds > 0f)
                {
                    if (Application.isBatchMode) _eye.Render();   // nothing else draws here, and drawing is part of the cost
                    frames.Add(Time.unscaledDeltaTime);
                    if (Time.realtimeSinceStartup >= timingEnds)
                    {
                        timingEnds = 0f;
                        Pace.Duel();
                        _report.Frames(label, frames);
                    }
                }
                else
                {
                    PhotographFight(engine, ref struck, ref openFrames);
                    if (!timed && Pace.Now - started >= TimingStart)
                    {
                        timed = true;
                        Pace.RealTime();
                        timingEnds = Time.realtimeSinceStartup + TimingSeconds;
                        yield return null;   // the frame that changes pace is neither one nor the other
                    }
                }

                if (cutShort && timingEnds <= 0f && Pace.Now - started >= RebuildAfter)
                {
                    engine.OnEvent -= OnEvent;
                    bot.Drop();
                    yield return CutShort();
                    yield break;
                }

                string state = string.Join(" ", engine.Enemies.Select(e => $"{e.Hp:F1}")) + $" {engine.PlayerHp:F1}";
                patience.Check(state, Stuck, bot.Covered);
                if (Pace.Now - started > FightLimit) Stuck($"the fight had lasted {FightLimit:F0} s");

                // Something the bot cannot fight through, such as a lesson to be dismissed.
                if (bot.IsStalled && _reader.Targets(_app).Count > 0) yield return Dismiss();
            }

            engine.OnEvent -= OnEvent;
            bot.Leave();
            foreach (KeyValuePair<string, int> use in bot.Used)
                _inputs[use.Key] = _inputs.TryGetValue(use.Key, out int n) ? n + use.Value : use.Value;
            _report.MeasureTextures();

            int stage = Run.StageIndex;
            bool lost = engine.Outcome == DuelOutcome.Lost;
            Photograph($"{node?.Id}_{engine.Outcome}");
            Pace.Menus();

            var after = new Patience(MenuPatience, RealPatience);
            while (Current == screen && screen.Engine == engine)
            {
                yield return null;
                after.Check("", Stuck);
            }

            _report.Say($"fight {label}: {engine.Outcome} in {engine.Time:F0} s, health {engine.PlayerHp:F0}");
            if (lost && !throwIt && Current is DuelScreen)
            {
                // The first fight's lesson forgives a loss and starts the fight over.
                Assert.AreEqual(0, stage, "A lost fight was started over outside the first stage.");
                _deaths++;
            }
            else if (lost)
            {
                _deaths++;
                Assert.IsInstanceOf<DeathScreen>(Current, "A lost fight did not lead to the death screen.");
                Assert.AreEqual(stage, Run.StageIndex, "A lost fight moved the player along the path.");
                if (throwIt) _diedOnPurpose = true;
            }
            else
            {
                Assert.IsFalse(throwIt, "A player who never moved won the fight.");
                _fightsWon++;
            }
        }

        private void PhotographFight(DuelEngine engine, ref string struck, ref int openFrames)
        {
            if (struck != null)
            {
                PhotographOnce(struck);
                struck = null;
            }

            DuelEnemy front = engine.Front;
            if (front == null) return;
            string id = front.Definition.Id;
            if (front.State == EnemyState.Telegraph && front.TelegraphProgress >= WindupPhoto)
                PhotographOnce($"{id}_windup_{front.CurrentStrike.Side}");

            openFrames = front.IsOpen ? openFrames + 1 : 0;
            if (openFrames == OpeningPhotoDelay) PhotographOnce($"{id}_opening");
        }

        private void PhotographOnce(string name)
        {
            if (_photographed.Add(name)) Photograph(name);
        }

        private IEnumerator Dismiss()
        {
            Target? choice = _chooser.Choose(_reader.Targets(_app), null, null, patient: true, skip: 0);
            if (choice == null) yield break;
            Photograph("fight_waiting");
            _report.Say($"the fight is waiting: tap {choice.Value}");
            yield return Tap(choice.Value.Point);
            yield return Wait(SettleSeconds);
        }

        private IEnumerator CutShort()
        {
            RunData run = Run;
            string node = run.PendingNodeId;
            int stage = run.StageIndex, level = run.Level, number = run.Number, seed = run.Seed, choices = run.Choices.Count;
            Element element = Save.Current.Character.CurrentElement;
            _report.Say($"shutting the app down during {node}");

            yield return Restart();
            _rebuilt = true;

            Assert.IsTrue(Current is TitleScreen, $"The app came back on {ScreenName}, not the title.");
            Assert.IsTrue(Run.Active, "The run was lost when the app was restarted.");
            Assert.AreEqual(element, Save.Current.Character.CurrentElement, "The element changed when the app was restarted.");

            // Back into the run, then compare: the choice made before the restart must stand, uncounted twice.
            _chooser.Route = Route.Fights;
            var patience = new Patience(MenuPatience, RealPatience);
            while (Current is TitleScreen)
            {
                Target? choice = _chooser.Choose(_reader.Targets(_app), null, null, patient: true, skip: 0);
                if (choice != null)
                {
                    Assert.IsTrue(choice.Value.Says("continue", "resume"), $"The title offers {choice.Value}, not a way to continue.");
                    Photograph("title_continue");
                    yield return Tap(choice.Value.Point);
                }
                yield return Wait(SettleSeconds);
                patience.Check("", Stuck);
            }

            Assert.AreEqual(stage,   Run.StageIndex,    "The run resumed on another stage.");
            Assert.AreEqual(node,    Run.PendingNodeId, "The run resumed at another encounter.");
            Assert.AreEqual(level,   Run.Level,         "The level changed when the run was resumed.");
            Assert.AreEqual(number,  Run.Number,        "Continuing started a new run.");
            Assert.AreEqual(seed,    Run.Seed,          "The run's seed changed when it was resumed.");
            Assert.AreEqual(choices, Run.Choices.Count, "Resuming counted a choice twice.");
            _report.Say($"resumed at {node}");
        }

        // ── Watching ──────────────────────────────────────────────────────────

        private void Stuck(string why) => Assert.Fail($"Stuck: {why} while {_doing}.");

        /// <summary>Runs a routine and everything it yields, and stops at the first error logged by the game.</summary>
        private IEnumerator Watched(IEnumerator routine)
        {
            LogAssert.ignoreFailingMessages = true;   // set per phase by the runner, so again for the test itself
            var stack = new Stack<IEnumerator>();
            stack.Push(routine);
            try
            {
                while (stack.Count > 0)
                {
                    bool more;
                    try
                    {
                        string error = _report.FirstError;
                        if (error != null) Assert.Fail($"The game logged an error while {_doing}:\n{error}");
                        more = stack.Peek().MoveNext();
                    }
                    catch (Exception ex)
                    {
                        _report.Say("FAILED  " + ex.Message);
                        TryPhotographFailure();
                        _report.Finish("FAILED while " + _doing, _eye);
                        throw;
                    }

                    if (!more) { stack.Pop(); continue; }
                    if (stack.Peek().Current is IEnumerator inner) { stack.Push(inner); continue; }
                    yield return stack.Peek().Current;
                    Pace.Tick();
                }
            }
            finally
            {
                // Lets each routine put back what it changed, innermost first.
                while (stack.Count > 0) (stack.Pop() as IDisposable)?.Dispose();
            }
            _report.Finish("passed", _eye);
        }

        private void TryPhotographFailure()
        {
            try { _eye.Shoot("FAILURE_" + ScreenName); }
            catch (Exception ex) { _report.Say("no picture of the failure: " + ex.Message); }
        }

        /// <summary>Fails once nothing has changed for too long, by the game's clock or by the wall's.</summary>
        private sealed class Patience
        {
            private readonly float _play, _real;
            private string _last;
            private float _since, _realSince;

            public Patience(float play, float real)
            {
                _play = play;
                _real = real;
                Reset();
            }

            private void Reset()
            {
                _since     = Pace.Now;
                _realSince = Time.realtimeSinceStartup;
            }

            public void Check(string state, Action<string> stuck, string detail = "")
            {
                if (state != _last) { _last = state; Reset(); return; }
                string because = string.IsNullOrEmpty(detail) ? "" : $" ({detail})";
                if (Pace.Now - _since > _play) stuck($"nothing changed for {_play:F0} s of play{because}");
                if (Time.realtimeSinceStartup - _realSince > _real) stuck($"nothing changed for {_real:F0} real seconds{because}");
            }
        }
    }
}
