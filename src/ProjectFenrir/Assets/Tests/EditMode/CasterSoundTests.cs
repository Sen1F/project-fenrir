using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Runtime.CompilerServices;
using NUnit.Framework;
using Fenrir.Casting;
using Fenrir.Config;
using Fenrir.Duel;
using Fenrir.Presentation;
using T = Fenrir.Duel.DuelEventType;

namespace Fenrir.Tests.EditMode
{
    /// <summary>The wiring table of tools/audio/CUES.md, held against whole duels of a Fire caster and the Ash Revenant.</summary>
    public class CasterSoundTests
    {
        private const float Step = 1f / 60f;
        private const float RushTellsBlowFrom = 0.45f;

        /// <summary>Writes down what is played and what begins to be held, in order.</summary>
        private sealed class Ledger : IFeedbackOutput
        {
            public readonly List<string> Heard = new();
            public readonly Dictionary<int, SoundCue> Sounding = new();
            public readonly List<(SoundCue Cue, float Seconds)> Held = new();
            public readonly List<HapticCue> Felt = new();

            public void BeginFight() { }
            public void Play(SoundCue cue, float pan, float pitch, float volume, float delay) => Heard.Add(cue.ToString());
            public void Cancel(SoundCue cue) { }
            public void Hold(int voice, SoundCue cue, float pan, float pitch, float seconds)
            {
                Sounding[voice] = cue;
                Held.Add((cue, seconds));
                // The hands' own loops change under everything else; HeatIsInTheHands has them.
                if (voice != HeldVoices.Rest && voice != HeldVoices.Rest + 1) Heard.Add("hold " + cue);
            }
            public void Release(int voice) => Sounding.Remove(voice);
            public void ReleaseAll() => Sounding.Clear();
            public void SetHeldRate(float rate) { }
            public void SetHeld(int voice, float level, float pitch) { }
            public void SetCrackle(float level) { }
            public void SetAmbience(SoundCue bed) { }
            public void SetMusic(bool on) { }
            public void SetTension(float tension) { }
            public void HushMusic(bool hushed) { }
            public void Silence() => Sounding.Clear();
            public void Feel(HapticCue cue) => Felt.Add(cue);
        }

        private Ledger       _out;
        private DuelFeedback _feedback;
        private DuelEngine   _engine;

        private static string ThisFile([CallerFilePath] string path = "") => path;
        private static string InAssets(params string[] parts)
            => File.ReadAllText(Path.Combine(Path.GetDirectoryName(ThisFile()), "..", "..", Path.Combine(parts)));
        private static string Shipped(string file) => InAssets("StreamingAssets", "Config", file);

        private void Start(int seed, float? energy = null, float guard = 1f, bool gentle = false, EnemyDefinition enemy = null)
        {
            EnemyDefinition revenant = EnemyRoster.Parse(Shipped("EnemyDefinitions.json")).Get(StageSounds.Creature);
            // Its strings and times as they are; only how much a blow takes, so that clumsy hands see all of a fight.
            if (gentle) { revenant.DamageFactor *= 0.02f; revenant.HealthFactor *= 0.2f; }
            var setup = new DuelSetup
            {
                PlayerElement = Element.Fire, PlayerLevel = 6, ScaleToBuild = enemy == null, Seed = seed,
                Kit = CastingBook.Parse(Shipped("Casting.json")).KitFor(Element.Fire), CasterEnergy = energy, EnemyGuardStart = guard,
            };
            if (enemy != null) setup.Enemies.Add(enemy);
            else setup.AddEnemy(revenant, 6, EnemyRank.Standard);
            setup.Spells.AddRange(SpellBook.Parse(Shipped("Spells.json")).ForElement(Element.Fire));
            _out      = new Ledger();
            _feedback = new DuelFeedback(_out);
            _engine   = new DuelEngine(setup, null);
            _feedback.Begin(_engine);
            _out.Heard.Clear();
        }

        /// <summary>One that stands still for a long time and then strikes slowly.</summary>
        private static EnemyDefinition Patient(float speed = 0.001f) => new EnemyDefinition
        {
            Id = StageSounds.Creature, DisplayName = "Patient", Element = Element.Fire, MaxHealth = 100000f, BaseAttack = 1f, MoveSpeed = speed,
            Strings = new[]
            {
                new AttackPattern("only", new[] { new Strike(StrikeSide.Left, 0.6f, 1f) }),
                new AttackPattern("rush", new[] { new Strike(StrikeSide.Thrust, 0.8f, 1f) }) { Use = StringUse.Rush },
            },
        };

        private void Advance(float seconds)
        {
            for (float t = 0f; t < seconds; t += Step) { _engine.Tick(Step); _feedback.Frame(1f); }
        }

        // ── Every event of whole duels ────────────────────────────────────────

        /// <summary>What the table says each event sounds like, kept apart from the code that plays it.</summary>
        private sealed class Table
        {
            private readonly DuelEngine _engine;
            private int  _marks, _light;
            private bool _hard, _full, _rushHeard, _rush, _guardGone;
            private HandSideOfWeapon _weapon = HandSideOfWeapon.None;
            private int  _heat;
            private enum HandSideOfWeapon { None, Held }
            public float GuardBefore;

            public Table(DuelEngine engine) => _engine = engine;

            public string[] Of(DuelEvent e)
            {
                var heard = new List<string>();
                void Say(params string[] cues) => heard.AddRange(cues);
                bool oneHand = e.Side == StrikeSide.Left || e.Side == StrikeSide.Right;
                bool pours = e.Detail == 0;     // Fire Surge is the first of its three

                switch (e.Type)
                {
                    case T.StringStarted: _rush = e.Detail == (int)StringUse.Rush; break;
                    case T.TelegraphStarted:
                        bool rushing = _rush && e.Detail == 0 && e.Amount > RushTellsBlowFrom;
                        if (rushing) { if (!_rushHeard) Say("hold GatherRush"); }
                        else if (_engine.Enemies[e.Enemy].CurrentStrike.Projectile) Say("hold GatherThrown");
                        else Say("hold Gather" + (e.Flag ? "Heavy" : e.Side == StrikeSide.Center ? "Overhead" : e.Side.ToString()));
                        _rushHeard = false;
                        break;

                    case T.StrikeDodged:
                        Say(_engine.Enemies[e.Enemy].CurrentStrike.Projectile ? "ShardPass" : "BladePass"); break;
                    case T.StrikeBlocked:        Say("FireWardStruck"); break;
                    case T.StrikePerfectBlocked: Say("FireWardPerfect"); break;
                    case T.StrikeParried:
                    case T.StrikeReflected:      Say("FireDeflect"); break;
                    case T.StrikeHitPlayer:      Say("PlayerHurt"); break;
                    case T.BlowFeinted:          Say("RevenantFeint"); break;

                    case T.GuardWorn:            Say(StageSounds.GuardStep(e.Amount).ToString()); break;
                    case T.GuardBroken:          Say("GuardBreak"); _guardGone = true; break;
                    case T.OpeningStarted:       if (!_guardGone) Say("Opening"); _rushHeard = false; break;
                    case T.OpeningEnded:         _guardGone = false; break;
                    case T.EnemyStaggered:       Say("RevenantStagger"); break;
                    case T.AttackSlipped:
                    case T.PunishAnswered:       Say("RevenantCloak", "RevenantStep"); break;
                    case T.AttackParried:        Say("GuardSolid", "BladePass"); break;
                    case T.EnemyChanged:         Say("RevenantChanges"); break;
                    case T.EnemyDied:            Say("RevenantDeath", "VictoryEnding"); break;
                    case T.PlayerDied:           Say("PlayerDeath", "DefeatEnding"); break;
                    case T.PlayerDodged:
                        Say(_engine.LastEvasion == Evasion.Duck ? "Duck" : _engine.LastEvasion == Evasion.Back ? "StepBack" : "Sidestep"); break;

                    case T.CastReleased:
                        switch ((CastShape)e.Detail)
                        {
                            case CastShape.Bolt:   Say("FireBolt"); Breath(); break;
                            case CastShape.Sweep:
                                Say(e.Count == (int)CastWay.Rising ? "FireRise" : e.Count == (int)CastWay.Falling ? "FireFall" : "FireSweep");
                                Breath();
                                break;
                            case CastShape.Weapon: Say("FireCut"); break;
                            case CastShape.Great:  Say(oneHand ? "FireCut" : "FireGreat"); break;
                        }
                        void Breath() { if (++_light % 3 == 0) Say("FireBreath"); }
                        break;
                    case T.CastLanded:
                        _hard = e.Detail == (int)CastShape.Great;
                        if (_hard && oneHand) break;
                        if (!e.Flag) Say("FireHitGuard");
                        else if (_hard) Say("FireHitHeavy", "RevenantHurt");
                        else if (e.Detail == (int)CastShape.Bolt) Say("FireHitArmour");
                        else Say("FireHitArmour", "RevenantHurt");
                        break;
                    case T.Finisher:
                        if (!_hard) Say("FireHitHeavy");
                        Say("RevenantStagger");
                        break;
                    case T.CastEnded:            if (e.Count == (int)CastEnd.Fizzled) Say("FireFizzle", "EnergyEmpty"); break;

                    case T.SpellCast:            if (!pours) Say(e.Detail == 1 ? "FireKindle" : "FireGreat"); break;
                    case T.SpellLanded:
                        _hard = false;
                        if (!pours) break;      // Kindle and Backdraft work on the caster
                        if (!_engine.Hands.IsStreaming((Hand)(int)(e.Side == StrikeSide.Left ? 0 : 1))) { Say("FirePourBurst"); break; }
                        Say("FirePourStep");
                        if (!e.Flag && _engine.Front.GuardFraction > GuardBefore + 0.02f) Say("GuardMends");
                        GuardBefore = _engine.Front.GuardFraction;
                        break;
                    case T.StreamStarted:        Say("FireStreamStart", "hold FireStream"); break;
                    case T.StreamEnded:
                        Say("FireStreamEnd");
                        if (e.Count == (int)CastEnd.Fizzled) Say("FireFizzle", "EnergyEmpty");
                        break;

                    case T.SpellChosen:          Say(e.Detail == 0 ? "ChooseStream" : e.Detail == 1 ? "ChooseSpell" : "ChooseWard"); break;

                    case T.WeaponConjured:       Say("FireConjure", "hold FireWeaponRest"); _weapon = HandSideOfWeapon.Held; break;
                    case T.WeaponFading:         Say("FireWeaponThin"); break;
                    case T.WeaponDropped:
                        Assert.AreEqual(HandSideOfWeapon.Held, _weapon);
                        _weapon = HandSideOfWeapon.None;
                        Say(e.Flag ? "FireShatter" : e.Detail == 1 ? "FireDissipate" : "FireLetGo");
                        break;

                    case T.ChannelStarted:
                        _full = false;
                        Say("hold FireDraw");
                        if (e.Detail == (int)StringUse.Rush && !_rushHeard && _engine.Front.State == EnemyState.Idle) { _rushHeard = true; Say("hold GatherRush"); }
                        break;
                    case T.ChannelStep:
                        if (e.Amount > 0f) Say("DrawStep");
                        if (_engine.Energy >= GameConfig.EnergyMax && !_full) { _full = true; Say("DrawFull"); }
                        break;
                    case T.ChannelEnded:         if (_engine.IsReeling) Say("DrawBroken"); break;

                    case T.StatusChanged:
                        if (e.Count > _marks) Say(new[] { "MarkOne", "MarkTwo", "MarkThree", "MarkFour" }[e.Count - 1]);
                        else if (e.Count < _marks) Say("MarkLost");
                        _marks = e.Count;
                        break;
                    case T.StatusSpent:          _marks -= e.Count; break;

                    case T.TemperChanged:
                        Say(e.Flag ? "FireWhiteOut" : e.Detail < _heat ? "FireHeatDown" : e.Detail == 2 ? "FireHeatWhite" : "FireHeatUp");
                        _heat = e.Detail;
                        break;

                    // Said by another event, or nothing to say.
                    case T.HandsChanged: case T.CastGathering: case T.RangeChanged: case T.CounterHit: case T.StringEnded: case T.KillingBlow:
                    case T.Won: case T.EnemyStunned: case T.PlayerHealed: case T.EvasionPhaseChanged: case T.EnemyWary:
                        break;
                    default: Assert.IsTrue(false, "an event the table does not know: " + e.Type); break;
                }
                return heard.ToArray();
            }
        }

        /// <summary>Hands that try everything, some of it well: enough to bring about every event there is.</summary>
        private static void Play(DuelEngine engine, Random rng, bool[] held, ref float next, ref bool drawing, ref float until)
        {
            DuelEnemy front = engine.Front;
            if (front == null) return;
            if (drawing && engine.Time > until) { engine.Channel(false); drawing = false; }

            // One blow in two it answers as it should.
            if (front.State == EnemyState.Telegraph && front.SecondsToImpact < 0.1f && front.SecondsToImpact > 0.1f - Step && rng.Next(2) == 0)
            {
                engine.Channel(false);
                drawing = false;
                Hand free = engine.Hands.IsFree(Hand.Left) ? Hand.Left : Hand.Right;
                switch (rng.Next(4))
                {
                    case 0: engine.SetBlock(true); break;
                    case 1: engine.Evade(front.CurrentStrike.Side == StrikeSide.Low ? Evasion.Back : (Evasion)rng.Next(4)); break;
                    default:
                        engine.Sweep(front.CurrentStrike.Side switch
                        {
                            StrikeSide.Right => CastWay.Right, StrikeSide.Low => CastWay.Falling, StrikeSide.Center => CastWay.Rising, _ => CastWay.Left,
                        }, free);
                        break;
                }
                next = engine.Time + 0.3f;
                return;
            }
            if (engine.Time < next) return;

            var hand = (Hand)rng.Next(2);
            int h = (int)hand;
            engine.SetBlock(false);
            // More often quick than slow: three attacks in one pause are what the enemy knocks away.
            double pause = rng.NextDouble();
            next = engine.Time + 0.08f + 0.5f * (float)(pause * pause);
            for (int i = 0; i < 2; i++)
                if (held[i] && rng.Next(3) > 0) { held[i] = false; engine.HandRelease((Hand)i); }
            switch (rng.Next(12))
            {
                case 0: case 1: engine.Bolt(hand); break;
                case 2: case 3: engine.Sweep((CastWay)rng.Next(4), hand); break;
                case 4: engine.Choose(hand, rng.Next(3)); break;
                case 5: if (rng.Next(3) == 0) engine.Conjure(hand); break;
                case 6: case 7:
                    drawing = engine.Channel(true);
                    until = engine.Time + 3f * (float)rng.NextDouble();
                    if (drawing) next = until;
                    break;
                case 8:
                    if (engine.Hands.BothFree && !engine.IsArmed)
                    {
                        engine.Choose(Hand.Left, 1); engine.Choose(Hand.Right, 1);
                        engine.HandPress(Hand.Left); engine.HandPress(Hand.Right);
                        held[0] = held[1] = true;
                        next = engine.Time + 1.1f;
                    }
                    break;
                default:
                    if (held[h]) break;
                    held[h] = true;
                    engine.HandPress(hand);
                    next = engine.Time + 0.3f + 1.2f * (float)rng.NextDouble();
                    break;
            }
        }

        [Test]
        public void EveryEventOfWholeDuels_MakesExactlyItsSounds_Once()
        {
            var seen = new HashSet<string>();
            int won = 0, lost = 0;
            for (int seed = 0; seed < 40; seed++)
            {
                Start(seed, energy: seed % 3 == 0 ? 20f : (float?)null, gentle: seed % 4 != 0);
                var table = new Table(_engine);
                table.GuardBefore = 1f;
                bool over = false;
                _engine.OnEvent += e =>
                {
                    string[] expected = over ? Array.Empty<string>() : table.Of(e);
                    int from = _out.Heard.Count;
                    _feedback.Handle(e);
                    string at = $"seed {seed}, {_engine.Time:F2} s, {e.Type} {e.Side} {e.Detail} {e.Count} {e.Flag} {e.Amount}";
                    Assert.AreEqual(string.Join(", ", expected), string.Join(", ", _out.Heard.Skip(from)), at);
                    foreach (string cue in expected) seen.Add(cue);
                    seen.Add(e.Type.ToString());
                    over |= e.Type == T.PlayerDied;
                };

                var rng = new Random(900 + seed);
                var held = new bool[2];
                float next = 0f, until = 0f;
                bool drawing = false;
                while (_engine.Outcome == DuelOutcome.Ongoing && _engine.Time < 240f)
                {
                    Play(_engine, rng, held, ref next, ref drawing, ref until);
                    _engine.Tick(Step);
                    _feedback.Frame(1f);
                    if (_engine.Front != null) table.GuardBefore = _engine.Front.GuardFraction;
                }
                won  += _engine.Outcome == DuelOutcome.Won ? 1 : 0;
                lost += _engine.Outcome == DuelOutcome.Lost ? 1 : 0;
                if (_engine.Outcome == DuelOutcome.Ongoing) continue;
                Assert.IsFalse(_out.Sounding.Keys.Any(v => v >= HeldVoices.Pour), "held on after the end, seed " + seed);
            }
            Console.WriteLine($"duels won {won}, lost {lost}");

            // Nothing in the table went untried.
            string[] wanted =
            {
                "FireBolt", "FireSweep", "FireRise", "FireFall", "FireBreath", "FireGreat", "FireCut", "FireKindle", "FireHitGuard", "FireHitArmour",
                "FireHitHeavy", "FireStreamStart", "FireStreamEnd", "FirePourStep", "FirePourBurst", "GuardMends", "FireFizzle", "FireConjure",
                "FireWeaponThin", "FireShatter", "FireDissipate", "FireLetGo", "ChooseStream", "ChooseSpell", "ChooseWard", "DrawStep", "DrawFull",
                "DrawBroken", "MarkOne", "MarkTwo", "MarkThree", "MarkFour", "MarkLost", "FireHeatUp", "FireHeatWhite", "FireHeatDown", "FireWhiteOut",
                "FireDeflect", "FireWardStruck", "FireWardPerfect", "PlayerHurt", "ShardPass", "BladePass", "RevenantFeint", "RevenantChanges",
                "RevenantDeath", "PlayerDeath", "hold GatherRush", "hold GatherThrown", "hold GatherHeavy", "hold GatherLow", "hold GatherThrust",
                nameof(T.PunishAnswered), nameof(T.AttackParried), nameof(T.AttackSlipped), nameof(T.Finisher), nameof(T.CastGathering),
            };
            Assert.AreEqual("", string.Join(", ", wanted.Where(w => !seen.Contains(w))), "never came up");
        }

        // ── What is read from the fight between its events ────────────────────

        [Test]
        public void AGatheredSpell_SwellsInItsHand_AndIsToldFullWhenItIs()
        {
            Start(1, enemy: Patient());
            _engine.OnEvent += _feedback.Handle;
            _engine.Choose(Hand.Right, 1);
            _engine.HandPress(Hand.Right);
            Advance(0.55f);
            Assert.IsTrue(_out.Sounding.ContainsKey(HeldVoices.Gather + 1));
            Assert.AreEqual(0, _out.Heard.Count(c => c == "ChargeFull"));
            Advance(0.1f);
            Assert.AreEqual(1, _out.Heard.Count(c => c == "ChargeFull"));
            _engine.HandRelease(Hand.Right);
            Advance(0.6f);
            Assert.IsFalse(_out.Sounding.ContainsKey(HeldVoices.Gather + 1));
        }

        [Test]
        public void TheGreatCast_GathersOnce_InTheMiddle_AndTapsWhenItIsReady()
        {
            Start(1, enemy: Patient());
            _engine.OnEvent += _feedback.Handle;
            _engine.HandPress(Hand.Left);
            _engine.HandPress(Hand.Right);
            Advance(1.2f);
            Assert.AreEqual(1, _out.Heard.Count(c => c == "hold FireGather"));
            Assert.AreEqual(1, _out.Heard.Count(c => c == "ChargeFull"));
            Assert.AreEqual(1, _out.Felt.Count(c => c == HapticCue.Light));
            _engine.HandRelease(Hand.Left);
            Advance(0.8f);
            Assert.AreEqual(1, _out.Heard.Count(c => c == "FireGreat"));
            Assert.AreEqual(1, _out.Heard.Count(c => c == "FireHitGuard"));
            Assert.IsTrue(_out.Felt.Contains(HapticCue.Medium));
        }

        [Test]
        public void DrawingBeforeAWaitingEnemy_IsAnsweredByTheRush_AndThenByItsBlow()
        {
            Start(1, energy: 0f, enemy: Patient());
            _engine.OnEvent += _feedback.Handle;
            Advance(1f);
            _engine.Channel(true);
            Assert.AreEqual("hold GatherRush", _out.Heard.Last());
            float arrives = _out.Held.Last().Seconds, from = _engine.Time;
            while (_out.Held.Last().Cue != SoundCue.GatherThrust && _engine.Time < from + 3f) Advance(Step);
            Assert.AreEqual(from + arrives, _engine.Time, 0.15f, "the running stops as the blow is told");
            Assert.AreEqual(_engine.Front.SecondsToImpact, _out.Held.Last().Seconds, 0.001f);
            Assert.AreEqual(RushTellsBlowFrom, _out.Held.Last().Seconds, 0.03f);
            Assert.AreEqual(1, _out.Heard.Count(c => c == "hold GatherRush"));
        }

        [Test]
        public void WhiteIsAnnounced_OneSecondBeforeItFlares_AndNotWhenItCools()
        {
            foreach (bool kept in new[] { true, false })
            {
                Start(1, enemy: Patient());
                _engine.OnEvent += _feedback.Handle;
                float white = -1f, warned = -1f, flared = -1f;
                while (_engine.Time < 5.9f)
                {
                    if ((white < 0f || kept) && _engine.Time % 0.5f < Step) RaiseHeat(_engine);
                    if (white < 0f && _engine.Temper.AtTop)
                    {
                        white = _engine.Time;
                        _feedback.Handle(new DuelEvent(T.TemperChanged, 0, detail: 2, count: 1));
                    }
                    Advance(Step / 2f);
                    if (warned < 0f && _out.Heard.Contains("FireWhiteEnding")) warned = _engine.Time;
                    if (flared < 0f && _out.Heard.Contains("FireWhiteOut")) flared = _engine.Time;
                    if (flared > 0f || (!kept && white > 0f && !_engine.Temper.AtTop)) break;
                }
                Assert.Greater(white, 0f);
                Assert.AreEqual(kept, warned > 0f);
                if (kept) Assert.AreEqual(1f, flared - warned, 0.05f);
            }
        }

        private static void RaiseHeat(DuelEngine engine) => engine.Temper.Raise();

        [Test]
        public void TheBreath_IsOnEveryThirdLightCast()
        {
            Start(1);
            StageSounds stage = _feedback.Stage;
            for (int i = 0; i < 9; i++)
                if (i % 2 == 0) stage.Bolt(HandSide.Right); else stage.Shape(HandSide.Left, Fenrir.Stage.Slash.Up);
            Assert.AreEqual(3, _out.Heard.Count(c => c == "FireBreath"));
            Assert.AreEqual("FireBreath", _out.Heard[3]);
        }

        // ── Its feet ──────────────────────────────────────────────────────────

        [Test]
        public void ItsFeetFall_WithinTheClipsItWalksIn()
        {
            string json = InAssets("_Project", "Resources", "Creatures", StageSounds.Creature + ".json");
            var clips = (Dictionary<string, object>)((Dictionary<string, object>)JsonLite.Parse(json))["clips"];
            float Length(string clip) => Convert.ToSingle(((Dictionary<string, object>)clips[clip])["length"]);

            Assert.AreEqual(4, StageSounds.FootfallsOf("approach").Count);
            foreach (float fall in StageSounds.FootfallsOf("approach")) Assert.Less(fall, Length("approach"));
            foreach (string stalk in clips.Keys.Where(k => k.StartsWith("stalk")))
            {
                // One foot and then the other, half the loop apart.
                Assert.AreEqual(0f, StageSounds.FootfallsOf(stalk)[0], stalk);
                Assert.AreEqual(Length(stalk) / 2f, StageSounds.FootfallsOf(stalk)[1], 0.001f, stalk);
            }
        }

        [Test]
        public void EachFootIsHeardOnce_ForwardsBackwardsAndRoundTheLoop()
        {
            int Falls(string clip, IEnumerable<float> times)
            {
                Start(1);
                float before = times.First();
                foreach (float now in times.Skip(1)) { _feedback.Stage.Walks(clip, before, now, 1f); before = now; }
                return _out.Heard.Count(c => c == "RevenantStep");
            }

            float[] through = Enumerable.Range(0, 171).Select(i => i * Step).ToArray();
            Assert.AreEqual(4, Falls("approach", through));
            Assert.AreEqual(4, Falls("approach", through.Reverse()));
            Assert.AreEqual(6, Falls("stalk_left", Enumerable.Range(1, 253).Select(i => i * Step % 1.4f)), "three times round");
            Assert.AreEqual(0, Falls("prowl", through));
        }
    }
}
