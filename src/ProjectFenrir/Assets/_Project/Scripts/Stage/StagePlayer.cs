#if DEVELOPMENT_BUILD || UNITY_EDITOR
using System;
using System.Collections;
using System.Collections.Generic;
using System.IO;
using System.Threading;
using Fenrir.Duel;
using Fenrir.Presentation;
using Fenrir.Config;
using Fenrir.Run;
using Fenrir.Save;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.Profiling;
using UnityEngine.Rendering;
using UnityEngine.Rendering.Universal;
using UnityEngine.UI;

namespace Fenrir.Stage
{
    using CastingHand = Fenrir.Casting.Hand;

    /// <summary>
    /// For development builds: started with "-stagePlayer folder" the finished app plays itself, from
    /// the title into the ravine and through the duel, by keyboard and mouse events alone. It reads the
    /// rules to decide and to check, and never calls them. Measures what a player would feel, holds the
    /// game against the brief, writes a report and closes with 0 for a pass, 1 for a failure, 2 if it
    /// could not play at all. "-watchDuel" shows the same player to somebody instead: it loses once,
    /// tries again, wins, and leaves the game to them; Escape closes it.
    /// Starts itself, so nothing in the game needs to know of it. tools/stage-play.sh runs it.
    /// </summary>
    [DefaultExecutionOrder(LastOfAll)]
    public sealed class StagePlayer : MonoBehaviour
    {
        private const int    LastOfAll = 10000;         // what a frame came to is read after everyone has moved
        private const int    PassCode = 0, FailCode = 1, UnplayableCode = 2;

        private const string TextName = "report.txt", JsonName = "report.json", StoryName = "story.txt";
        private const string SaveFolder = "save", KeyPrefix = "stageplayer_", WatchFolder = "FenrirWatch";

        private const float ReachSeconds   = 60f;       // from the title, or a defeat, to the next fight
        private const float LookSeconds    = 0.45f;     // a person looks before pressing
        private const float ShowSeconds    = 2.2f;      // and longer when somebody else is looking too
        private const float AnswerSeconds  = 1.5f;      // for a press to show some effect
        private const float NoRulesSeconds = 12f;       // a fight said to be on, without rules behind it
        private const int   MostIgnored    = 4;
        private const float PausedSeconds  = 0.4f;
        private const float LingerSeconds  = 2.2f;
        private const float HangSeconds    = 20f;

        private const int   SkipFrames     = 3;         // a picture holds up the frame it is taken in and the next ones
        private const float PictureApart   = 1.0f;
        private const int   PictureWide    = 1600, PictureQuality = 88;
        private const float PictureDelay   = 0.05f, CastPictureDelay = 0.35f;
        private const int   MostAlike      = 2, MostPictures = 36;
        private const int   MostErrors     = 20;
        private const float HandsEvery     = 0.5f;
        private const double Mb = 1024.0 * 1024.0;

        private const float FightRestX = 0.5f, FightRestY = 0.55f;

        private PlayRequest _request;
        private StagePlayerReport _report;
        private StreamWriter _story;
        private readonly object _writing = new();
        private readonly StagePlayerBody _body = new();
        private readonly StagePicture _pictures = new();
        private StagePlayerFingers _onTheWay;           // between fights
        private StagePlayerDuelist _duelist;
        private StageScreen _screen;
        private PlaceView _view;

        private int   _skip, _presses, _breaks;
        private float _endedAt = float.PositiveInfinity;      // the rules' clock stands still from there
        private const float ThrowLateMost = 0.5f;
        private StagePlayerStrings _strings = new();
        private float _memoryAt, _handsAt, _askedAgain = -1f;
        private bool  _finished, _closing, _throws;
        private readonly Dictionary<FireBolt, Vector3> _flying = new();     // where each was last
        private volatile string _doing = "starting";
        private long  _beat;

        private string _wanted;
        private float  _wantedAt, _lastPicture = float.NegativeInfinity;
        private readonly Dictionary<string, int> _taken = new();
        private static readonly List<RaycastResult> Hits = new();

        // A recording goes in fixed steps, and then a real clock would have the player press too early.
        private static float Now => StageRecord.Wanted ? Time.time : Time.realtimeSinceStartup;
        private static float Passed => StageRecord.Wanted ? Time.deltaTime : Time.unscaledDeltaTime;
        private PlayStyle Style => _request.Style;
        private StageDuelFlow Flow => _screen != null ? _screen.Flow : null;
        private StageDuelPhase Phase => Flow?.Phase ?? StageDuelPhase.Away;
        private StagePlayerFingers Fingers => _duelist?.Fingers ?? _onTheWay;

        // ── Starting ──────────────────────────────────────────────────────────

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.BeforeSceneLoad)]
        private static void StartIfAsked()
        {
            if (Application.isEditor) return;
            PlayRequest request = PlayRequest.Read(Environment.GetCommandLineArgs());
            if (request == null) return;
            try
            {
                KeepApart(request);
                var holder = new GameObject(nameof(StagePlayer));
                DontDestroyOnLoad(holder);
                holder.AddComponent<StagePlayer>().Begin(request);
            }
            catch (Exception ex)
            {
                // Going on would open the owner's own save.
                Console.Error.WriteLine(ex);
                Environment.Exit(UnplayableCode);
            }
        }

        /// <summary>A save, settings and lesson of its own, before the game has read any.</summary>
        private static void KeepApart(PlayRequest request)
        {
            if (request.Folder.Length == 0)
            {
                request.Folder = Path.Combine(Application.temporaryCachePath, WatchFolder);
                if (Directory.Exists(request.Folder)) Directory.Delete(request.Folder, true);
            }
            request.Folder = Path.GetFullPath(request.Folder);
            string save = Path.Combine(request.Folder, SaveFolder);
            Directory.CreateDirectory(save);
            SaveManager.FolderOverride = save;
            DevicePrefs.Prefix = KeyPrefix;
            StageFight.Seed = request.Seed;
            Forget();
            if (request.Style.Taught) _ = new StageDuelFlowRecord { Tries = 0, LessonGiven = true };

            if (!request.Style.ForShow) AudioListener.volume = 0f;
            Application.runInBackground = true;
        }

        private static void Forget()
        {
            foreach (string key in OnboardingProgress.Keys) PlayerPrefs.DeleteKey(DevicePrefs.Key(key));
            PlayerPrefs.DeleteKey(DevicePrefs.Key(FeedbackSettings.SoundKey));
            PlayerPrefs.DeleteKey(DevicePrefs.Key(FeedbackSettings.HapticsKey));
            StageDuelFlowRecord.Forget();
        }

        private void Begin(PlayRequest request)
        {
            _request = request;
            _report = new StagePlayerReport
            {
                Request = request,
                Build   = $"{Application.productName} {Application.version} ({Application.buildGUID})",
                Machine = $"{SystemInfo.processorType}, {SystemInfo.graphicsDeviceName}, {SystemInfo.operatingSystem}",
                Started = DateTime.Now.ToString("yyyy-MM-dd HH:mm"),
            };
            if (Style.TriesEdges) _report.Edges = new StagePlayerEdges(request.Rig);
            // Written as it happens, so that a crash leaves behind what led to it.
            _story = new StreamWriter(Path.Combine(request.Folder, StoryName)) { AutoFlush = true };
            Application.logMessageReceivedThreaded += OnLog;
            _onTheWay = new StagePlayerFingers(request.Rig, new StagePlayerLedger(), (move, hand, any) => false, move => 0f);
            Interlocked.Exchange(ref _beat, DateTime.UtcNow.Ticks);
            new Thread(WatchForHang) { IsBackground = true, Name = "StagePlayerWatchdog" }.Start();
        }

        private IEnumerator Start()
        {
            _body.PlugIn(listen: Style.ForShow);
            _onTheWay.Rest(FightRestX * Screen.width / Screen.height, FightRestY, atOnce: true);
            Tell($"{Style.Name}, by {_request.Rig}, seed {_request.Seed}");
            if (_request.Trouble.Length > 0) { Finish(UnplayableCode); yield break; }

            float spent = 0f;
            while (true)
            {
                DuelEngine engine = null;
                yield return Reach(found => engine = found);
                if (engine == null) { Finish(_report.Fights.Count > 0 ? FailCode : UnplayableCode); yield break; }

                float most = Mathf.Min(_report.Fights.Count == 0 ? Style.FightSeconds : Style.LaterFightSeconds, Style.AllFightsSeconds - spent);
                yield return Fight(engine, most);
                PlayedFight fought = _report.Fights[_report.Fights.Count - 1];
                spent += fought.Seconds;

                bool edgesDone = _report.Edges != null && _report.Edges.Over;
                bool enough = fought.Ending == PlayEnding.Won && (Style.MustWin || Style.ForShow) || fought.Ending == PlayEnding.GivenUp
                              || _report.Fights.Count >= Style.MostFights || spent >= Style.AllFightsSeconds || edgesDone;
                if (enough) break;
            }
            yield return Wait(LingerSeconds);
            _report.Brief.Close(fought: true);
            Finish(_report.Passed ? PassCode : FailCode);
        }

        private static IEnumerator Wait(float seconds)
        {
            for (float until = Now + seconds; Now < until;) yield return null;
        }

        // ── From the title to the fight ───────────────────────────────────────

        /// <summary>Whatever the screen asks, answered as a player would, until the rules of a fight are there.</summary>
        private IEnumerator Reach(Action<DuelEngine> found)
        {
            float from = Now, fighting = float.PositiveInfinity;
            float look = Style.ForShow ? ShowSeconds : LookSeconds;
            while (Now - from < ReachSeconds && _report.Ignored.Count < MostIgnored)
            {
                yield return null;
                if (_screen == null) _screen = FindAnyObjectByType<StageScreen>(FindObjectsInactive.Include);
                if (Flow != null && Flow.Paused) { yield return Resume(); continue; }

                switch (Phase)
                {
                    case StageDuelPhase.Away:
                        Button into = Onward(Style.Practises ? StagePlayerRoute.Practice : null);
                        if (into == null) break;
                        yield return Wait(look);
                        Shoot("title");
                        yield return Click(into, () => Phase != StageDuelPhase.Away);
                        break;

                    case StageDuelPhase.Walking:
                        PlaceWalker walker = _screen.Walker;
                        if (walker == null || walker.Walking || walker.Ways.Count == 0) break;
                        yield return Wait(look);
                        if (Phase == StageDuelPhase.Walking && !walker.Walking && walker.Ways.Count > 0) yield return WalkOn(walker);
                        break;

                    case StageDuelPhase.Lost:
                    case StageDuelPhase.Won:
                        if (!Flow.AnswersOpen) break;
                        yield return Wait(look);
                        Shoot("asked_for_another_try");
                        yield return Again();
                        break;

                    case StageDuelPhase.Fighting:
                        fighting = Mathf.Min(fighting, Now);
                        DuelEngine engine = _screen.Fight?.Engine;
                        if (engine != null && engine.Outcome == DuelOutcome.Ongoing) { found(engine); yield break; }
                        if (Now - fighting < NoRulesSeconds) break;
                        _report.Stopped = "The enemy was reached, but no fight with rules behind it began.";
                        yield break;
                }
            }
            _report.Stopped = $"The fight was not reached. The last thing done was: {_doing}. Buttons to be seen: {Seen()}.";
            Shoot("stuck");
        }

        /// <summary>By pointing at the mark one time and by key the next, so that both are tried.</summary>
        private IEnumerator WalkOn(PlaceWalker walker)
        {
            string from = walker.At.Id;
            Shoot("walk_" + from);
            PlaceWalker.Way way = walker.Towards(0, back: false);
            bool Left() => walker == null || walker.Walking || walker.At.Id != from || Phase != StageDuelPhase.Walking;
            if (_presses++ % 2 == 0 && way != null && walker.OnScreen(way, out Vector2 share))
                yield return ClickAt(new Vector2(share.x * Screen.width, share.y * Screen.height), $"walking on from '{from}' by pointing", Left);
            else
                yield return Tap("UpArrow", $"walking on from '{from}'", Left);
        }

        /// <summary>By Return, by Space and by the button in turn. The clock runs from the press.</summary>
        private IEnumerator Again()
        {
            bool Off() => Phase != StageDuelPhase.Lost && Phase != StageDuelPhase.Won;
            Button again = Onward();
            switch (_report.Fights.Count % 3)
            {
                case 1:  yield return Tap("Enter", "another try", Off); break;
                case 2:  yield return Tap("Space", "another try", Off); break;
                default:
                    if (again != null) yield return Click(again, Off);
                    else yield return Tap("Enter", "another try", Off);
                    break;
            }
            _askedAgain = Off() ? _pressedAt : -1f;
        }
        private float _pressedAt;

        private IEnumerator Resume()
        {
            yield return Wait(PausedSeconds);
            Shoot("paused");
            bool Off() => Flow == null || !Flow.Paused;
            Button on = Onward();
            if (_presses++ % 2 == 0 && on != null) yield return Click(on, () => Off() || Flow.Resuming);
            else yield return Tap("Escape", "going on after a pause", () => Off() || Flow.Resuming);
            for (float until = Now + AnswerSeconds; Now < until && !Off(); ) yield return null;
        }

        // ── Pressing ──────────────────────────────────────────────────────────

        private IEnumerator Tap(string key, string what, Func<bool> done)
        {
            Tell($"{what}, by the key {key}");
            while (!Fingers.Press(key, Now)) yield return null;
            _pressedAt = Now;
            yield return Answered($"{what}, by the key {key}", done);
        }

        private IEnumerator Click(Button button, Func<bool> done)
            => ClickAt(Centre(button), $"pressing '{Called(button)}'", done);

        private IEnumerator ClickAt(Vector2 screen, string what, Func<bool> done)
        {
            Tell(what);
            Fingers.Rest(screen.x / Screen.height, screen.y / Screen.height);
            while (!Fingers.AtRest) yield return null;
            yield return Wait(LookSeconds * 0.3f);
            while (!Fingers.Press(PlayGesture.MouseLeft, Now)) yield return null;
            _pressedAt = Now;
            yield return Answered(what, done);
        }

        private IEnumerator Answered(string what, Func<bool> done)
        {
            for (float until = Now + AnswerSeconds; Now < until; )
            {
                yield return null;
                if (done()) yield break;
            }
            _report.Ignored.Add(what);
        }

        // ── Buttons ───────────────────────────────────────────────────────────

        /// <param name="only">The name of the one button wanted; null for whichever leads on.</param>
        private static Button Onward(string only = null)
        {
            Button best = null;
            int first = int.MaxValue;
            foreach (Button button in FindObjectsByType<Button>(FindObjectsSortMode.None))
            {
                int rank = only == null ? StagePlayerRoute.Rank(button.name, Caption(button)) : button.name == only ? 0 : -1;
                if (rank < 0 || rank >= first || !Reachable(button)) continue;
                best  = button;
                first = rank;
            }
            return best;
        }

        private static string Caption(Button button)
        {
            Text text = button.GetComponentInChildren<Text>();
            return text != null ? text.text : "";
        }

        private static string Called(Button button)
        {
            string caption = Caption(button);
            return caption.Length > 0 ? caption : button.name;
        }

        private static Vector2 Centre(Button button)
        {
            var rect = (RectTransform)button.transform;
            return RectTransformUtility.WorldToScreenPoint(null, rect.TransformPoint(rect.rect.center));
        }

        /// <summary>Nothing lies over it, and it is not deaf while it fades in.</summary>
        private static bool Reachable(Button button)
        {
            EventSystem events = EventSystem.current;
            if (events == null || !button.IsActive() || !button.IsInteractable()) return false;
            Hits.Clear();
            events.RaycastAll(new PointerEventData(events) { position = Centre(button) }, Hits);
            return Hits.Count > 0 && ExecuteEvents.GetEventHandler<IPointerClickHandler>(Hits[0].gameObject) == button.gameObject;
        }

        private static string Seen()
        {
            var names = new List<string>();
            foreach (Button button in FindObjectsByType<Button>(FindObjectsSortMode.None))
                if (Reachable(button)) names.Add($"'{Called(button)}'");
            return names.Count > 0 ? string.Join(", ", names) : "none";
        }

        // ── The fight ─────────────────────────────────────────────────────────

        private IEnumerator Fight(DuelEngine engine, float most)
        {
            int number = _report.Fights.Count + 1;
            float began = Now;
            _breaks = 0;
            _strings = new StagePlayerStrings();
            _throws = false;
            _flying.Clear();
            _view = FindAnyObjectByType<PlaceView>();
            if (_view == null || _view.Duel == null || _view.Duel.Enemy == null)
                _report.Notes.Add("No enemy was found on the stage, so its blows could not be compared with the rules.");
            _report.Brief.Fight(engine.PlayerElement, engine.IsCaster);
            _report.Brief.Quality(StageQuality.ForThisMachine().Name, Application.isMobilePlatform ? StageQuality.Phone.Name : StageQuality.Mac.Name);
            if (_report.MemoryFight <= 0) _report.MemoryFight = Memory();

            // Another try is another fight: the same choices would only lose it the same way.
            PlayStyle style = number == 1 && Style.First != null ? Style.First : Style;
            _duelist = new StagePlayerDuelist(engine, style, _request.Rig, unchecked(_request.Seed * 1000 + number), () => Now,
                                              _report.Inputs, _report.Energy, _report.Edges) { Did = OnDid };
            _duelist.Fingers.Rest(_onTheWay.X, _onTheWay.Y, atOnce: true);
            _duelist.Fingers.Rest(FightRestX * Screen.width / Screen.height, FightRestY);
            engine.OnEvent += OnRules;
            Tell($"fight {number} begins, as {engine.PlayerElement}");

            PlayEnding ending;
            while (true)
            {
                yield return null;
                if (_askedAgain >= 0f && !float.IsPositiveInfinity(_duelist.FreeFrom))
                {
                    _report.Agains.Add(_duelist.FreeFrom - _askedAgain);
                    _askedAgain = -1f;
                }
                if (engine.Outcome != DuelOutcome.Ongoing) { ending = engine.Outcome == DuelOutcome.Won ? PlayEnding.Won : PlayEnding.Lost; break; }
                if (Phase != StageDuelPhase.Fighting) { ending = PlayEnding.Left; break; }
                if (Now - began > most || _report.Edges != null && _report.Edges.Over) { ending = PlayEnding.GivenUp; break; }
                if (Style.Practises && Learnt()) { ending = PlayEnding.GivenUp; break; }
                if (!Flow.Paused) continue;

                _duelist.HandsOff = true;
                _duelist.Fingers.LetGoAll(Now);
                yield return Resume();
                _duelist.Fingers.Rest(FightRestX * Screen.width / Screen.height, FightRestY);
                _duelist.HandsOff = false;
            }

            engine.OnEvent -= OnRules;
            float ended = Now, seconds = ended - began;
            // The throw that ends it is not seen to arrive until this frame is over, and the picture goes on.
            _endedAt = ended;
            while (_report.Contacts.ThrowDue && Now - ended < ThrowLateMost) yield return null;
            _endedAt = float.PositiveInfinity;
            _report.Contacts.Close();
            DuelEnemy enemy = engine.Front ?? (engine.Enemies.Count > 0 ? engine.Enemies[0] : null);
            _report.Fights.Add(new PlayedFight
            {
                Ending = ending, Seconds = seconds, Element = engine.PlayerElement.ToString(), Breaks = _breaks, Strings = _strings,
                Health = engine.PlayerHp / engine.PlayerMaxHp, EnemyHealth = enemy != null ? enemy.HpFraction : 0f,
            });
            _askedAgain = -1f;
            _onTheWay.Rest(_duelist.Fingers.X, _duelist.Fingers.Y, atOnce: true);
            _duelist.Dispose();
            _duelist = null;
            Tell($"the fight ended: {ending}");
            yield return Wait(LingerSeconds * 0.5f);
            Shoot(ending == PlayEnding.Won ? "after_winning" : ending == PlayEnding.Lost ? "after_losing" : "after_stopping");
        }

        private const float StepSeconds = 40f;
        private PracticeStep _step = PracticeStep.Free;
        private float _stepAt;

        /// <summary>Follows practice step by step, and passes over one that this player does not get done.</summary>
        private bool Learnt()
        {
            PracticeLesson lesson = (_screen.Fight as StageFight)?.Practice;
            if (lesson == null) return false;
            if (lesson.Step != _step)
            {
                _step   = lesson.Step;
                _stepAt = Now;
                Tell($"practice: {_step}");
                _report.Notes.Add($"practice came to {_step} after {_duelist.Engine.Time:F0} s");
                Want($"practice_{_step}", delay: CastPictureDelay);
            }
            else if (Now - _stepAt > StepSeconds && _duelist.Fingers.Press("Enter", Now)) _stepAt = Now;
            return _report.Practised = _step == PracticeStep.Free;
        }

        private void OnDid(PlayOrder order)
        {
            Tell($"  {_duelist.Engine.Time:F2}  > {(order.LetGo ? "lets go of " : "")}{order.Move} {order.Hand}");
            if (!order.LetGo && (order.Move == PlayMove.Conjure || order.Move == PlayMove.Great || order.Move == PlayMove.Hold || order.Move == PlayMove.Draw))
                Want(order.Move.ToString().ToLowerInvariant(), delay: CastPictureDelay);
        }

        private void OnRules(DuelEvent e)
        {
            switch (e.Type)
            {
                case DuelEventType.TelegraphStarted: _throws = _duelist.Engine.Front?.CurrentStrike.Projectile ?? false; Want("windup"); break;
                case DuelEventType.StrikeDodged:
                case DuelEventType.StrikeBlocked:
                case DuelEventType.StrikePerfectBlocked:
                case DuelEventType.StrikeParried:
                case DuelEventType.StrikeReflected:
                case DuelEventType.StrikeHitPlayer:
                    if (_view == null || _view.Duel == null || _view.Duel.Enemy == null) { }
                    else if (_throws) _report.Contacts.ThrowLanded(_duelist.Engine.Time);
                    else _report.Contacts.Landed(_duelist.Engine.Time);
                    Want(e.Type switch
                    {
                        DuelEventType.StrikeHitPlayer => "hit",
                        DuelEventType.StrikeParried   => "deflected",
                        DuelEventType.StrikeDodged    => "avoided",
                        _                             => "guarded",
                    });
                    break;
                case DuelEventType.StringStarted: _strings.Thrown(StagePlayerStory.BaseOf(_duelist.Engine.Front)); break;
                case DuelEventType.GuardBroken: _breaks++; Want("guard_broken"); break;
                case DuelEventType.Finisher:    Want("finisher"); break;
                case DuelEventType.PlayerDied:  Want("defeat", true); break;
                case DuelEventType.KillingBlow: Want("killing_blow", true); break;
            }
            DuelEngine engine = _duelist.Engine;
            if (StagePlayerStory.Of(e, engine) is string words) Tell($"  {engine.Time:F2}  {words}   [{StagePlayerStory.Standing(engine)}]");
        }

        // ── Each frame ────────────────────────────────────────────────────────

        private void Update()
        {
            Interlocked.Exchange(ref _beat, DateTime.UtcNow.Ticks);
            if (_body.TheyPressedEscape) { Finish(PassCode, leave: true); return; }
            if (_finished) return;
            if (!Style.ForShow) _report.PluggedIn += _body.KeepOthersOut();
            _report.Seconds = Now;
            double frame = Time.unscaledDeltaTime * 1000.0;
            if (_skip > 0) _skip--;
            else if (_duelist != null) { if (_duelist.Engine.Time > 0f) _report.FightFrames.Add(frame); }
            else if (Phase == StageDuelPhase.Walking && _screen.Walker != null && _screen.Walker.Walking) _report.WalkFrames.Add(frame);

            if (!Application.isFocused) _report.Unfocused += Time.unscaledDeltaTime;
            if (Now > _memoryAt)
            {
                _memoryAt = Now + 1f;
                double memory = Memory();
                if (_report.MemoryStart <= 0) _report.MemoryStart = memory;
                _report.MemoryMost = Math.Max(_report.MemoryMost, memory);
            }
            if (Now > _request.Seconds)
            {
                _report.Stopped = $"It ran out of time after {_request.Seconds:F0} s. The last thing done was: {_doing}.";
                Finish(FailCode);
            }
        }

        private void LateUpdate()
        {
            if (_finished) return;
            if (_duelist != null)
            {
                DuelActor actor = _view != null && _view.Duel != null ? _view.Duel.Enemy : null;
                if (actor != null) _report.Contacts.Watch(actor.Clip, actor.ClipTime, actor.Body.Timing(actor.Clip).Contact, _duelist.Engine.Time);
                WatchThrows(actor);
                if (_skip > 0) _report.Inputs.Disturbed();
                if (Now > _handsAt) LookAtHands();
                _duelist.Frame(Passed);
            }
            else _onTheWay.Step(Now, Passed);
            _body.Send(Fingers);

            if (_wanted == null || Now < _wantedAt) return;
            string label = _wanted;
            _wanted = null;
            Shoot(label);
        }

        /// <summary>What was in the air and is not any more has arrived; with the player, if it ended nearer to them.</summary>
        private void WatchThrows(DuelActor enemy)
        {
            foreach (FireBolt bolt in _view.GetComponentsInChildren<FireBolt>(true))
            {
                if (bolt.Flying) { _flying[bolt] = bolt.transform.GetChild(0).position; continue; }
                if (!_flying.TryGetValue(bolt, out Vector3 last)) continue;
                _flying.Remove(bolt);
                if (Vector3.Distance(last, _view.Eyes.Head.position) < Vector3.Distance(last, enemy.Body.Chest.position)) _report.Contacts.ThrowArrived(_duelist.Engine.Time + Math.Max(0f, Now - _endedAt));
            }
        }

        /// <summary>Everything drawn that hangs from the player's eyes: the hands and what they hold.</summary>
        private void LookAtHands()
        {
            _handsAt = Now + HandsEvery;
            if (_view == null || _view.Eyes == null || _duelist.Engine.Time <= 0f) return;
            Transform eyes = _view.Eyes.Head;
            var parts = new List<string>();
            foreach (Renderer part in eyes.GetComponentsInChildren<Renderer>())
            {
                if (!part.enabled) continue;
                string path = part.name;
                for (Transform at = part.transform.parent; at != null && at != eyes; at = at.parent) path = at.name + "/" + path;
                parts.Add(path);
            }
            _report.Brief.Hands(parts);
        }

        private static double Memory()
            => (Profiler.GetTotalAllocatedMemoryLong() + Profiler.GetAllocatedMemoryForGraphicsDriver()) / Mb;

        // ── Pictures ──────────────────────────────────────────────────────────

        private void Want(string label, bool insist = false, float delay = PictureDelay)
        {
            if (!insist && (_wanted != null || Now - _lastPicture < PictureApart || Often(label) >= MostAlike)) return;
            _wanted   = label;
            _wantedAt = Now + delay;
        }

        private int Often(string label) => _taken.TryGetValue(label, out int n) ? n : 0;

        private void Shoot(string label)
        {
            // It still costs a little, which is no way to be watched.
            // A recording has them all already.
            if (_report.Pictures.Count >= MostPictures || _finished || Style.ForShow || StageRecord.Wanted) return;
            _taken[label] = Often(label) + 1;
            string file = $"{_report.Pictures.Count + 1:00}_{label}.jpg";
            _report.Pictures.Add(file);
            StartCoroutine(AtTheEndOfTheFrame(Path.Combine(_request.Folder, file)));
            _lastPicture = Now;
            _skip = SkipFrames;
            _report.Inputs.Disturbed();
        }

        private IEnumerator AtTheEndOfTheFrame(string path)
        {
            yield return new WaitForEndOfFrame();
            _pictures.Screen(path, PictureWide, PictureQuality);
        }

        // ── The log and the end ───────────────────────────────────────────────

        private void Tell(string line)
        {
            if (!line.StartsWith(" ")) _doing = line;
            lock (_writing) if (!_closing) _story.WriteLine($"{Now,7:F2}  {line}");
        }

        // Called from any thread, so nothing of Unity's is touched here.
        private void OnLog(string message, string trace, LogType type)
        {
            if (type == LogType.Log || type == LogType.Warning) return;
            lock (_writing)
            {
                _report.ErrorCount++;
                string where = (trace ?? "").Split('\n')[0].Trim();
                string line = $"{type}: {message.Split('\n')[0]}{(where.Length > 0 ? "  at " + where : "")}";
                if (_report.Errors.Count < MostErrors && !_report.Errors.Contains(line)) _report.Errors.Add(line);
                if (!_closing) _story.WriteLine("         " + line);
            }
        }

        private void WatchForHang()
        {
            while (true)
            {
                Thread.Sleep(1000);
                if (_finished || Style.ForShow) return;
                double still = (DateTime.UtcNow - new DateTime(Interlocked.Read(ref _beat), DateTimeKind.Utc)).TotalSeconds;
                if (still < HangSeconds) continue;
                _report.Stopped = $"The app stopped responding for {still:F0} s. The last thing done was: {_doing}.";
                try { Write(); } catch (Exception) { }
                // The main thread cannot be asked to quit. The script stops the app if this does not.
                try { System.Diagnostics.Process.GetCurrentProcess().Kill(); } catch (Exception) { }
                return;
            }
        }

        private void Write()
        {
            lock (_writing)
            {
                if (_closing) return;
                _closing = true;
                try { File.WriteAllText(Path.Combine(_request.Folder, JsonName), _report.Json()); }
                finally { File.WriteAllText(Path.Combine(_request.Folder, TextName), _report.Text()); }
                _story.Dispose();
            }
        }

        private void Finish(int code, bool leave = false)
        {
            if (!_finished)
            {
                _finished = true;
                StopAllCoroutines();
                var pipeline = GraphicsSettings.currentRenderPipeline as UniversalRenderPipelineAsset;
                _report.Seconds   = Now;
                _report.Screen    = $"{Screen.width}x{Screen.height} {Screen.fullScreenMode}";
                _report.Quality   = $"{StageQuality.ForThisMachine().Name} quality{(pipeline != null ? $" at {pipeline.renderScale:F2} of the screen" : "")}";
                _report.MemoryEnd = Memory();
                _pictures.Finish();
                if (_pictures.Trouble.Length > 0) _report.Notes.Add("A picture is missing: " + _pictures.Trouble);
                _report.LeftWith  = code;
                Write();
                // Whoever watched may play on from here, by hand.
                if (!Style.ForShow) _body.Unplug();
                else _body.HandOver();
            }
            if (Style.ForShow && !leave) return;
            Forget();
            Application.Quit(code);
        }

        private void OnApplicationQuit()
        {
            if (_finished) return;
            _report.Stopped = "The app was closed before the run was over.";
            Finish(FailCode, leave: true);
        }
    }
}
#endif
