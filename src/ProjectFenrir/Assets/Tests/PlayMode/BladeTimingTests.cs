using System;
using System.Collections;
using System.Collections.Generic;
using System.IO;
using Fenrir.Casting;
using Fenrir.Config;
using Fenrir.Duel;
using Fenrir.Stage;
using NUnit.Framework;
using UnityEngine;
using UnityEngine.TestTools;
using Object = UnityEngine.Object;

namespace Fenrir.Tests.PlayMode
{
    /// <summary>
    /// Every string of the Revenant with every ending, fought by the real rules in the real place: each blow
    /// and each link between two must arrive on screen when the rules say it lands, whatever became of the
    /// blow before it and however slow the frames are.
    /// </summary>
    public sealed class BladeTimingTests
    {
        private const string Creature = "ash_revenant", PlaceId = "char_ravine", OpeningString = "cross_cut";
        private const float  Allowed       = 25f;       // milliseconds; more than 50 is felt
        private const float  FightSeconds  = 40f;
        private const int    MostFights    = 8, TimeoutMs = 15 * 60 * 1000;
        private const float  Endless       = 1e7f;      // health, so that nobody falls
        private const float  FeetDownFor   = 0.08f, AtContact = 0.018f;     // seconds before the contact
        private const float  StepsAllowed  = 0.02f;     // of the blows of one kind: a body that was shoved just before may have to
        private const float  AnswerAt      = 0.10f, GuardAt = 0.25f;

        private enum Answer { None, Guard, Step, Flick, Harry, InTurn }     // Harry: casts at it all the while, so that every landing stops the picture

        private PlaceView _view;
        private readonly Dictionary<string, (double worst, int seen)> _blows = new();
        private readonly Dictionary<string, (int stepped, int late, int seen)> _feet = new();     // blows, those in which a foot was on a step of its own just before the contact, and those in which it still was then

        [TearDown]
        public void TearDown()
        {
            if (_view != null) Object.Destroy(_view.gameObject);
        }

        [UnityTest, Timeout(TimeoutMs)]
        public IEnumerator Every_blow_and_link_lands_when_the_rules_say([Values(30, 60)] int framesPerSecond)
        {
            _blows.Clear();
            _feet.Clear();
            _view = PlaceView.Create(null, PlaceId, StageQuality.Mac, Color.red);
            yield return null;
            Assert.IsTrue(_view.Duel.Enemy.UsesModel, "The Revenant's model is missing.");

            foreach (AttackPattern pattern in Roster().Strings)
            {
                var endings = new HashSet<string>();
                var seen    = new HashSet<string>();
                int wanted = pattern.Forked != null ? 2 : 1;
                foreach (Answer answer in Enum.GetValues(typeof(Answer)))
                {
                    endings.Clear();
                    for (int seed = 0; seed < MostFights && endings.Count < wanted; seed++) Fight(pattern.Name, answer, seed, 1f / framesPerSecond, endings);
                    seen.UnionWith(endings);        // an answer that breaks its guard may never let a string finish
                    yield return null;
                }
                Assert.AreEqual(wanted, seen.Count, $"{pattern.Name} was not seen with every ending.");
            }

            var late = new List<string>();
            foreach (KeyValuePair<string, (double worst, int seen)> blow in _blows)
            {
                TestContext.WriteLine($"{framesPerSecond} fps  {blow.Value.worst,6:F1} ms  {blow.Value.seen,4}x  {blow.Key}");
                if (blow.Value.worst > Allowed) late.Add($"{blow.Key} {blow.Value.worst:F1} ms");
            }
            Write(framesPerSecond);
            Assert.IsEmpty(late, "Off the rules' time: " + string.Join("; ", late));
            foreach (KeyValuePair<string, (int stepped, int late, int seen)> clip in _feet)
                if (clip.Value.late > clip.Value.seen * StepsAllowed) late.Add($"{clip.Key} in {clip.Value.late} of {clip.Value.seen}");
            Assert.IsEmpty(late, "A foot was still on a step of its own as the blow landed: " + string.Join("; ", late));
        }

        // ── One fight with one string ─────────────────────────────────────────

        private static EnemyDefinition Roster()
            => EnemyRoster.Parse(File.ReadAllText(Path.Combine(Application.streamingAssetsPath, "Config/EnemyDefinitions.json"))).Get(Creature);

        private void Fight(string name, Answer answer, int seed, float frame, HashSet<string> endings)
        {
            EnemyDefinition enemy = Roster();
            AttackPattern pattern = Array.Find(enemy.Strings, s => s.Name == name);
            AttackPattern opening = Array.Find(enemy.Strings, s => s.Name == OpeningString);
            foreach (AttackPattern each in new[] { pattern, pattern.Forked })
                if (each != null) (each.MinRating, each.MinExchange, each.AfterChange) = (GameConfig.RatingMin, 0, false);
            // A rush or a throw comes only between ordinary strings.
            enemy.Strings = pattern.Use == StringUse.Ordinary ? new[] { pattern } : new[] { opening, pattern };

            var setup = new DuelSetup
            {
                PlayerHp = Endless, PlayerMaxHp = Endless, Seed = seed,
                Kit = CastingBook.Parse(File.ReadAllText(Path.Combine(Application.streamingAssetsPath, "Config/Casting.json"))).KitFor(Element.Fire),
            };
            setup.AddEnemy(enemy, enemy.Level, DifficultyScale.DefaultRank(enemy, 1));
            var engine = new DuelEngine(setup, _ => { });
            DuelStage stage = _view.Duel;
            stage.Restore(Color.red);
            var shown    = new StageDuel(stage, engine);
            var contacts = new StagePlayerContacts();
            string before = "", clip = "";
            double summed = 0;
            float pictured = 0f;
            int judged = 0, answered = 0, blow = 0, stepping = -1;

            engine.OnEvent += e =>
            {
                if (e.Type == DuelEventType.TelegraphStarted) blow++;
                bool lands = e.Type is DuelEventType.StrikeDodged or DuelEventType.StrikeBlocked or DuelEventType.StrikePerfectBlocked
                                    or DuelEventType.StrikeParried or DuelEventType.StrikeHitPlayer or DuelEventType.StrikeReflected;
                if (lands)
                {
                    // A throw is judged by the thing itself, which stands where the end of this frame has it already.
                    if (stage.ThrownArrivesIn is float left) contacts.Gaps.Add(Math.Abs(left + pictured - engine.Time) * 1000.0);
                    else contacts.Landed(engine.Time);
                    Assert.AreEqual(0, contacts.Unseen, $"{name}: a blow landed while {stage.Enemy.Clip} was shown.");
                    if (contacts.Gaps.Count > judged)
                    {
                        judged = contacts.Gaps.Count;
                        double sum = contacts.Gaps.Average * judged, gap = sum - summed;
                        summed = sum;
                        string key = before.Length > 0 ? $"{clip} out of {before}" : clip;
                        _blows.TryGetValue(key, out (double worst, int seen) known);
                        _blows[key] = (Math.Max(known.worst, gap), known.seen + 1);
                    }
                }
                shown.Handle(e);
                if (e.Type == DuelEventType.StringEnded && engine.Front.Pattern != null && (engine.Front.Pattern == pattern || engine.Front.Pattern == pattern.Forked))
                    endings.Add(engine.Front.Pattern == pattern ? "first" : "other");
            };

            while (engine.Time < FightSeconds)
            {
                Respond(engine, pattern, answer, blow, ref answered);
                float played = _view.Advance(frame);
                pictured = engine.Time + played;
                engine.Tick(played);
                shown.AfterTick();
                DuelActor actor = stage.Enemy;
                if (actor.Clip != clip) (before, clip) = (clip, actor.Clip);
                float contact = actor.Body.Timing(actor.Clip).Contact;
                contacts.Watch(actor.Clip, actor.ClipTime, contact, engine.Time);
                WatchFeet(actor, contact - actor.ClipTime, ref stepping);
            }
        }

        private static void Respond(DuelEngine engine, AttackPattern pattern, Answer answer, int blow, ref int answered)
        {
            DuelEnemy enemy = engine.Front;
            if (answer == Answer.Harry && pattern.Use != StringUse.Rush && engine.Hands.AnyFree) engine.Sweep(blow % 2 == 0 ? CastWay.Left : CastWay.Right);
            if (enemy.State == EnemyState.Idle)
            {
                engine.SetBlock(false);
                if (pattern.Use == StringUse.Rush && !engine.IsChannelling) engine.Channel(true);
                return;
            }
            if (enemy.State != EnemyState.Telegraph) return;
            if (engine.IsChannelling) engine.Channel(false);
            if (answer == Answer.InTurn) answer = (Answer)(blow % (int)Answer.InTurn);
            if (answer == Answer.Guard)
            {
                engine.SetBlock(enemy.SecondsToImpact < GuardAt);
                return;
            }
            engine.SetBlock(false);
            if (answered == blow || enemy.SecondsToImpact > AnswerAt) return;
            answered = blow;
            StrikeSide side = enemy.CurrentStrike.Side;
            if (answer == Answer.Step) engine.Evade(side == StrikeSide.Low ? Evasion.Back : Evasion.Left);
            else if (answer == Answer.Flick)
                engine.Sweep(side switch
                {
                    StrikeSide.Left  => CastWay.Left,
                    StrikeSide.Right => CastWay.Right,
                    StrikeSide.Low   => CastWay.Falling,
                    _                => CastWay.Rising,
                });
        }

        // The clips have both feet down by then, so a foot that is lifted there is lifted by the footing alone.
        private void WatchFeet(DuelActor actor, float untilContact, ref int stepping)
        {
            if (actor.Body.Timing(actor.Clip).Contact <= 0f || !(untilContact >= 0f && untilContact <= FeetDownFor))
            {
                stepping = -1;
                return;
            }
            _feet.TryGetValue(actor.Clip, out (int stepped, int late, int seen) known);
            if (stepping < 0) (known.seen, stepping) = (known.seen + 1, 0);
            bool steps = actor.FootDoing(0) == "step" || actor.FootDoing(1) == "step";
            if (steps && stepping == 0) (known.stepped, stepping) = (known.stepped + 1, 1);
            if (steps && stepping == 1 && untilContact <= AtContact) (known.late, stepping) = (known.late + 1, 2);
            _feet[actor.Clip] = known;
        }

        /// <summary>
        /// Every two blows that follow each other in the strings, the first one blocked: the second starts late in its own
        /// clip, past the steps it is made of, and both feet must be down all the same when it lands.
        /// </summary>
        [UnityTest, Timeout(TimeoutMs)]
        public IEnumerator Feet_are_down_when_a_blow_follows_a_blocked_one([Values(30, 60)] int framesPerSecond)
        {
            _view = PlaceView.Create(null, PlaceId, StageQuality.Mac, Color.red);
            yield return null;
            DuelStage duel = _view.Duel;
            float frame = 1f / framesPerSecond;
            var up    = new List<string>();
            var lines = new List<string>();
            var links = CasterHandsTests.Links();
            Assert.IsNotEmpty(links);

            void Go(float seconds) { for (float t = 0f; t < seconds; t += frame) _view.Advance(frame); }

            foreach ((Blow first, Blow then, float written, float shortest) in links)
            {
                foreach (float tell in new[] { written, shortest })
                foreach (BlowEnd end in new[] { BlowEnd.Guarded, BlowEnd.GuardedPerfectly })
                {
                    duel.Restore(Color.red);
                    duel.Begin(0f);
                    Go(RestsFor);
                    duel.PlayerGuards(true);
                    Go(GuardUpFor);
                    duel.BlowStarted(first, FirstTell, true);
                    for (int i = 0; i < MostFrames && duel.Enemy.UntilContact > frame * 0.5f; i++) _view.Advance(frame);
                    duel.BlowEnded(end);
                    duel.BlowStarted(then, tell, then != Blow.Heavy);

                    int steps = 0, frames = 0;
                    string left = "", right = "";
                    // The last picture before it lands is the one that is seen to land.
                    for (int i = 0; i < MostFrames && !float.IsPositiveInfinity(duel.Enemy.UntilContact); i++)
                    {
                        (left, right) = (duel.Enemy.FootDoing(0), duel.Enemy.FootDoing(1));
                        _view.Advance(frame);
                        frames++;
                        if (left == "step" || right == "step") steps++;
                    }
                    string which = $"{first} then {then} in {tell:F2} s, {end}";
                    lines.Add($"{which,-52} left {left,-5} right {right,-5} at the contact; a foot stepped in {steps,3} of {frames,3} frames");
                    if (left == "step" || right == "step") up.Add(which);
                    duel.PlayerGuards(false);
                }
                yield return null;
            }
            Save($"feet_after_block_{framesPerSecond}.txt", lines);
            Assert.IsEmpty(up, "A foot was still on a step of its own as the blow landed: " + string.Join("; ", up));
        }
        private const float RestsFor = 1.5f, GuardUpFor = 0.4f, FirstTell = 0.7f;
        private const int   MostFrames = 300;

        private static void Save(string name, List<string> lines)
        {
            string root = Environment.GetEnvironmentVariable("FENRIR_VERIFY_OUT");
            if (string.IsNullOrEmpty(root)) return;
            Directory.CreateDirectory(Path.Combine(root, "stage-fight"));
            File.WriteAllLines(Path.Combine(root, "stage-fight", name), lines);
        }

        private void Write(int framesPerSecond)
        {
            var lines = new List<string>();
            foreach (KeyValuePair<string, (double worst, int seen)> blow in _blows) lines.Add($"{blow.Value.worst,7:F1} ms  {blow.Value.seen,4}x  {blow.Key}");
            lines.Sort(StringComparer.Ordinal);
            lines.Reverse();
            Save($"blade_{framesPerSecond}.txt", lines);

            lines.Clear();
            foreach (KeyValuePair<string, (int stepped, int late, int seen)> clip in _feet) lines.Add($"{clip.Key,-24} {clip.Value.stepped,4} just before the contact and {clip.Value.late,4} at it, of {clip.Value.seen,4} blows");
            lines.Sort(StringComparer.Ordinal);
            Save($"feet_{framesPerSecond}.txt", lines);
        }
    }
}
