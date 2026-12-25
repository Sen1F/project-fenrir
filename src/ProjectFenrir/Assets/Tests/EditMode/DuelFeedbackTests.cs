using System;
using System.Collections.Generic;
using System.Linq;
using NUnit.Framework;
using Fenrir.Config;
using Fenrir.Duel;
using Fenrir.Presentation;
using UnityEngine;

namespace Fenrir.Tests.EditMode
{
    /// <summary>The Heard and Felt columns of COMBAT_MODEL.md §10.</summary>
    public class DuelFeedbackTests
    {
        private const float Step = 1f / 60f;

        private sealed class Recorder : IFeedbackOutput
        {
            public readonly List<(SoundCue Cue, float Pan, float Pitch, float Volume, float Delay)> Played = new();
            public readonly List<(int Voice, SoundCue Cue, float Pan, float Seconds)> Held = new();
            public float LastHeldPitch;
            public readonly HashSet<int> Sounding = new();
            public readonly List<SoundCue> Cancelled = new();
            public readonly List<HapticCue> Felt = new();
            public float Crackle;
            public float HeldRate;
            public int   Silences;

            public void BeginFight() { }
            public void Play(SoundCue cue, float pan, float pitch, float volume, float delay)
                => Played.Add((cue, pan, pitch, volume, delay));
            public void Cancel(SoundCue cue) => Cancelled.Add(cue);
            public void Hold(int voice, SoundCue cue, float pan, float pitch, float seconds)
            {
                Held.Add((voice, cue, pan, seconds));
                LastHeldPitch = pitch;
                OnVoice[voice] = cue;
                Sounding.Add(voice);
            }
            public void Release(int voice) => Sounding.Remove(voice);
            public void ReleaseAll() => Sounding.Clear();
            public void SetHeldRate(float rate) => HeldRate = rate;
            public void SetCrackle(float level) => Crackle = level;
            public readonly Dictionary<int, SoundCue> OnVoice = new();
            public readonly Dictionary<int, (float Level, float Pitch)> Levels = new();
            public SoundCue Bed;
            public bool  MusicOn, MusicHushed;
            public float Tension;
            public void SetHeld(int voice, float level, float pitch) => Levels[voice] = (level, pitch);
            public void SetAmbience(SoundCue bed) => Bed = bed;
            public void SetMusic(bool on) => MusicOn = on;
            public void SetTension(float tension) => Tension = tension;
            public void HushMusic(bool hushed) => MusicHushed = hushed;
            public void Silence() { Silences++; Played.Clear(); Sounding.Clear(); }
            public void Feel(HapticCue cue) => Felt.Add(cue);

            public int  Count(SoundCue cue) => Played.Count(p => p.Cue == cue);
            public bool Has(SoundCue cue)   => Count(cue) > 0;
        }

        private Recorder     _out;
        private DuelFeedback _feedback;
        private DuelEngine   _engine;

        // ── Builders ──────────────────────────────────────────────────────────

        private static EnemyDefinition Enemy(float hp, float attack, params string[] behaviours) => new EnemyDefinition
        {
            Id = "ash_wolf", DisplayName = "Ash Wolf", Element = Element.Fire,
            MaxHealth = hp, BaseAttack = attack, MoveSpeed = 4.5f, Behaviours = behaviours,
        };

        private static DuelSetup Setup(Element element = Element.Water, params EnemyDefinition[] enemies)
        {
            var setup = new DuelSetup { PlayerElement = element, Seed = 7 };
            setup.Enemies.AddRange(enemies.Length > 0 ? enemies : new[] { Enemy(5000f, 1f, "Lunge") });
            return setup;
        }

        /// <summary>A live engine wired up as DuelScreen does it.</summary>
        private void Start(DuelSetup setup = null)
        {
            _out      = new Recorder();
            _feedback = new DuelFeedback(_out);
            _engine   = new DuelEngine(setup ?? Setup(), null);
            _engine.OnEvent += _feedback.Handle;
            _feedback.Begin(_engine);
        }

        private void Frames(float seconds)
        {
            for (float t = 0f; t < seconds; t += Step) Tick();
        }

        private void Tick()
        {
            _engine.Tick(Step);
            _feedback.Frame(1f);
        }

        private void Until(Func<bool> condition, string what)
        {
            for (int i = 0; i < 20000 && !condition(); i++) Tick();
            Assert.IsTrue(condition(), "never reached: " + what);
        }

        /// <summary>What one event, on its own, makes the player feel.</summary>
        private List<HapticCue> FeltFrom(DuelEvent e)
        {
            Start();
            _feedback.Handle(e);
            _feedback.Frame(1f);
            return _out.Felt;
        }

        private static IEnumerable<DuelEvent> EveryEvent()
        {
            foreach (DuelEventType type in Enum.GetValues(typeof(DuelEventType)))
                foreach (StrikeSide side in Enum.GetValues(typeof(StrikeSide)))
                    foreach (bool flag in new[] { false, true })
                        for (int detail = -1; detail <= 3; detail++)
                            yield return new DuelEvent(type, 0, side, 1f, flag, detail);
        }

        // Joined to text, so a failure shows both lists.
        private static void Same<T>(IEnumerable<T> expected, IEnumerable<T> actual)
            => Assert.AreEqual(string.Join(", ", expected), string.Join(", ", actual));

        private static void SameSet<T>(IEnumerable<T> expected, IEnumerable<T> actual)
            => Same(expected.OrderBy(x => x), actual.OrderBy(x => x));

        // ── Haptic rules ──────────────────────────────────────────────────────

        [Test]
        public void OnlyACleanHitAndDeathUseHeavy()
        {
            var heavy = EveryEvent().Where(e => FeltFrom(e).Contains(HapticCue.Heavy)).Select(e => e.Type).Distinct();
            SameSet(new[] { DuelEventType.StrikeHitPlayer, DuelEventType.PlayerDied }, heavy);
        }

        [Test]
        public void OnlyTheParryUsesTheDoubleTap()
        {
            var taps = EveryEvent().Where(e => FeltFrom(e).Contains(HapticCue.DoubleTap)).Select(e => e.Type).Distinct();
            SameSet(new[] { DuelEventType.StrikeParried }, taps);
        }

        [Test]
        public void OnlyAnUnblockableWindupIsFeltBeforeItsImpact()
        {
            foreach (StrikeSide side in Enum.GetValues(typeof(StrikeSide)))
            {
                Assert.AreEqual(0, FeltFrom(new DuelEvent(DuelEventType.TelegraphStarted, 0, side, 1f)).Count);
                Same(new[] { HapticCue.Rumble },
                                          FeltFrom(new DuelEvent(DuelEventType.TelegraphStarted, 0, side, 1f, true)));
            }
        }

        [Test]
        public void AParry_IsFeltAsOneDoubleTap_ThoughItAlsoOpensTheEnemy()
        {
            Start();
            Until(() => _engine.Front.SecondsToImpact < 0.15f, "impact");
            _engine.Slash(SlashDirection.Up);
            _out.Felt.Clear();
            Until(() => _out.Has(SoundCue.Parry), "parry");

            Same(new[] { HapticCue.DoubleTap }, _out.Felt);
            Assert.IsTrue(_out.Has(SoundCue.Opening));
            Assert.Greater(_out.Played.First(p => p.Cue == SoundCue.Counter).Delay, 0f, "the ring speaks before the cut");
        }

        // ── Wind-ups ──────────────────────────────────────────────────────────

        [Test]
        public void EachWindupHasItsOwnSound_OnItsOwnSide()
        {
            Assert.AreEqual((SoundCue.WindupSide, -1), Windup("SlowCombo"));
            Assert.AreEqual((SoundCue.WindupOverhead, 0), Windup("Lunge"));
            Assert.AreEqual((SoundCue.WindupProjectile, -1), Windup("RangedBurst"));
            Assert.AreEqual((SoundCue.WindupUnblockable, 0), Windup("MeteorPlunge"));
            Assert.AreEqual((SoundCue.WindupSide, 1), Windup("BurningSwipe"));
        }

        private (SoundCue, int) Windup(string behaviour)
        {
            Start(Setup(Element.Water, Enemy(5000f, 1f, behaviour)));
            Until(() => _out.Held.Count > 0, behaviour);
            return (_out.Held[0].Cue, Math.Sign(_out.Held[0].Pan));
        }

        [Test]
        public void AWindupLastsExactlyUntilItsImpact()
        {
            Start();
            Until(() => _out.Held.Count > 0, "wind-up");
            Assert.AreEqual(_engine.Front.WindupSeconds, _out.Held[0].Seconds, 0.0001f);
            Assert.IsTrue(_out.Sounding.Contains(DuelFeedback.WindupVoice(0)));
        }

        [Test]
        public void EveryEndOfAWindup_StopsItsSound()
        {
            var ends = new[]
            {
                DuelEventType.StrikeDodged, DuelEventType.StrikeBlocked, DuelEventType.StrikePerfectBlocked,
                DuelEventType.StrikeParried, DuelEventType.StrikeReflected, DuelEventType.StrikeHitPlayer,
                DuelEventType.StrikeInterrupted, DuelEventType.OpeningStarted, DuelEventType.EnemyDied,
                DuelEventType.PlayerDied, DuelEventType.Won,
            };
            foreach (DuelEventType end in ends)
            {
                Start();
                Until(() => _out.Sounding.Count > 0, "wind-up");
                _feedback.Handle(new DuelEvent(end, 0));
                Assert.AreEqual(0, _out.Sounding.Count, end.ToString());
            }
        }

        [Test]
        public void ADelayedStrike_StallsOnTheHeldNote_ForTheDelay()
        {
            DuelSetup setup = Setup();
            setup.Enemies.Clear();
            setup.ScaleToBuild = true;
            EnemyDefinition enemy = Enemy(80f, 12f, "Lunge");
            enemy.DamageFactor = 0.01f;
            setup.AddEnemy(enemy, 20, EnemyRank.Standard);
            Start(setup);
            Until(() => _engine.Front.CurrentStrikeDelayed, "delayed strike");
            Until(() => _out.Held.Any(h => h.Cue == SoundCue.WindupHeld), "held note");

            var held = _out.Held.Last();
            Assert.AreEqual(DuelFeedback.WindupVoice(0), held.Voice);
            Assert.AreEqual(GameConfig.DelayedStrikeExtraSeconds, held.Seconds, 2 * Step);
            Tick();
            Assert.AreEqual(1, _out.Held.Count(h => h.Cue == SoundCue.WindupHeld), "it starts once");
        }

        [Test]
        public void HeldSoundsFollowTheSpeedOfTheFight()
        {
            Start();
            foreach (float speed in new[] { 0f, 0.5f, 1f })
            {
                _feedback.Frame(speed);
                Assert.AreEqual(speed, _out.HeldRate);
            }
        }

        // ── Attacks ───────────────────────────────────────────────────────────

        [Test]
        public void ATap_NeverStartsTheChargeHum()
        {
            Start();
            _engine.AttackPress();
            Frames(0.2f);
            _engine.AttackCancel();
            _engine.Jab();
            Frames(0.1f);
            Assert.IsFalse(_out.Held.Any(h => h.Cue == SoundCue.ChargeRise));
        }

        [Test]
        public void AHeldCharge_Hums_Locks_AndTapsOnce()
        {
            Start();
            _engine.AttackPress();
            Frames(GameConfig.HeavyAttackChargeSeconds + 0.3f);

            Same(new[] { SoundCue.ChargeRise, SoundCue.ChargeReady },
                                      _out.Held.Where(h => h.Voice == DuelFeedback.ChargeVoice).Select(h => h.Cue));
            Same(new[] { HapticCue.Light }, _out.Felt);

            _engine.AttackCancel();
            _feedback.Frame(1f);
            Assert.IsFalse(_out.Sounding.Contains(DuelFeedback.ChargeVoice));
        }

        [Test]
        public void RendAndRead_ReplaceTheSlashTheyChange()
        {
            Assert.AreEqual(SoundCue.Rend, SlashAfter(ComboPattern.Rend));
            Assert.AreEqual(SoundCue.Read, SlashAfter(ComboPattern.Read));
            Assert.AreEqual(SoundCue.Slash, SlashAfter(ComboPattern.Feint));
            Assert.AreEqual(SoundCue.Slash, SlashAfter(ComboPattern.Cleave));
        }

        private SoundCue SlashAfter(ComboPattern pattern)
        {
            Start();
            _feedback.Handle(new DuelEvent(DuelEventType.PatternTriggered, 0, detail: (int)pattern));
            _feedback.Handle(new DuelEvent(DuelEventType.PlayerSlashHit, 0));
            return _out.Played.Last().Cue;
        }

        [Test]
        public void EverySpellHasASound_AndAnUltimateADifferentOne()
        {
            foreach (Element element in Enum.GetValues(typeof(Element)))
                Assert.AreNotEqual(DuelFeedback.SpellCue(element, false), DuelFeedback.SpellCue(element, true));

            var common = new[] { Element.Fire, Element.Water, Element.Earth, Element.Air };
            Assert.AreEqual(4, common.Select(e => DuelFeedback.SpellCue(e, false)).Distinct().Count());
            Assert.AreEqual(4, common.Select(e => DuelFeedback.SpellCue(e, true)).Distinct().Count());
        }

        [Test]
        public void TheUltimate_ChimesOnce_WhenItsCostIsMet()
        {
            DuelSetup setup = Setup();
            setup.PlayerForm = "tidal";
            setup.Ultimate = new SpellDefinition { Cost = GameConfig.WaterDodgeEnergyGain, IsUltimate = true };
            Start(setup);
            Tick();
            Assert.IsFalse(_out.Has(SoundCue.UltimateReady));

            _engine.Dodge(StrikeSide.Left);
            Frames(0.3f);
            Assert.AreEqual(1, _out.Count(SoundCue.UltimateReady));
        }

        // ── Openings, kills and death ─────────────────────────────────────────

        [Test]
        public void AnOpening_FallsOnce_NearItsEnd()
        {
            Start(Setup(Element.Water, Enemy(5000f, 0f, "Lunge")));
            _engine.SetBlock(true);
            Until(() => _engine.Front.IsOpen, "opening");
            float total = _engine.Front.OpeningTimeLeft;
            Until(() => _out.Has(SoundCue.OpeningEnding), "falling tone");
            Assert.AreEqual(total * DuelFeedback.OpeningWarnFraction, _engine.Front.OpeningTimeLeft, 2 * Step);

            Until(() => !_engine.Front.IsOpen, "guard");
            Assert.AreEqual(1, _out.Count(SoundCue.Opening));
            Assert.AreEqual(1, _out.Count(SoundCue.OpeningEnding));
        }

        [Test]
        public void TheShortOpeningAfterACleanHit_SkipsTheFallingTone()
        {
            Start();
            Until(() => _engine.Front.IsOpen, "opening");
            Until(() => !_engine.Front.IsOpen, "guard");
            Assert.IsTrue(_out.Has(SoundCue.Opening));
            Assert.IsFalse(_out.Has(SoundCue.OpeningEnding));
        }

        [Test]
        public void TheCrackle_SinksInAnOpening_AndDiesWithTheEnemy()
        {
            Start(Setup(Element.Water, Enemy(1f, 0f, "Lunge")));
            Tick();
            Assert.AreEqual(1f, _out.Crackle);
            Until(() => _engine.Front.IsOpen, "opening");
            Assert.Less(_out.Crackle, 1f);
            Assert.Greater(_out.Crackle, 0f);
            Until(() => _engine.CanAct, "recovered from the hit");
            _engine.Slash(SlashDirection.Left);
            _feedback.Frame(1f);
            Assert.AreEqual(0f, _out.Crackle);
        }

        [Test]
        public void TheKillingBlow_IsHeard_AndItsOpeningIsNot()
        {
            Start(Setup(Element.Water, Enemy(1f, 1f, "Lunge")));
            _engine.AttackPress();
            Frames(GameConfig.HeavyAttackChargeSeconds + Step);
            _engine.AttackRelease();
            _feedback.Frame(1f);

            Assert.AreEqual(DuelOutcome.Won, _engine.Outcome);
            Assert.IsTrue(_out.Has(SoundCue.Heavy));
            Assert.IsTrue(_out.Has(SoundCue.EnemyDeath));
            Assert.IsTrue(_out.Cancelled.Contains(SoundCue.Opening));
            Assert.AreEqual(HapticCue.Medium, _out.Felt.Last());
        }

        [Test]
        public void Death_CutsEverything_ToOneRingAndOneHeavyPulse()
        {
            Start(Setup(Element.Water, Enemy(5000f, 1000f, "Lunge")));
            Until(() => _engine.Outcome == DuelOutcome.Lost, "death");
            Frames(0.5f);
            _feedback.Handle(new DuelEvent(DuelEventType.PlayerDodged));

            Assert.AreEqual(1, _out.Silences);
            Same(new[] { SoundCue.PlayerDeath }, _out.Played.Select(p => p.Cue));
            Same(new[] { HapticCue.Heavy }, _out.Felt);
        }

        [Test]
        public void TheGuardBreaking_IsHeardAndFelt_AndPressingItIsHeard()
        {
            Start();
            _feedback.Handle(new DuelEvent(DuelEventType.GuardWorn, 0, detail: (int)GuardWear.Press));
            Assert.AreEqual(1, _out.Count(SoundCue.Deflect), "a cut caught on its guard");
            _feedback.Handle(new DuelEvent(DuelEventType.GuardWorn, 0, detail: (int)GuardWear.Parry));
            Assert.AreEqual(1, _out.Count(SoundCue.Deflect), "a parry has its own sound");

            _feedback.Handle(new DuelEvent(DuelEventType.GuardBroken, 0));
            Assert.AreEqual(1, _out.Count(SoundCue.ArmourBreak));
            _feedback.Frame(1f);
            Same(new[] { HapticCue.Medium }, _out.Felt);
        }

        [Test]
        public void BeingParried_BeingSlipped_AndTheFinisher_AreEachHeard()
        {
            Start();
            _feedback.Handle(new DuelEvent(DuelEventType.AttackSlipped, 0));
            Assert.AreEqual(1, _out.Count(SoundCue.StrikeMiss));
            _feedback.Handle(new DuelEvent(DuelEventType.AttackParried, 0));
            Assert.Less(_out.Played.Last(p => p.Cue == SoundCue.Parry).Pitch, 1f, "lower than the player's own parry");
            _feedback.Handle(new DuelEvent(DuelEventType.Finisher, 0));
            Assert.AreEqual(1, _out.Count(SoundCue.Cleave));
        }

        [Test]
        public void ASweepSoundsLower_AndAThrustHigher_ThanASideBlow()
        {
            float PitchOf(StrikeSide side)
            {
                Start();
                _feedback.Handle(new DuelEvent(DuelEventType.TelegraphStarted, 0, side, amount: 0.5f));
                Assert.AreEqual(1, _out.Held.Count);
                return _out.LastHeldPitch;
            }
            Assert.Less(PitchOf(StrikeSide.Low), PitchOf(StrikeSide.Left));
            Assert.Greater(PitchOf(StrikeSide.Thrust), PitchOf(StrikeSide.Left));
        }

        [Test]
        public void SidedAnswers_ArePannedToTheStrike()
        {
            foreach (DuelEventType type in new[] { DuelEventType.StrikeHitPlayer, DuelEventType.StrikeBlocked,
                                                   DuelEventType.StrikeParried, DuelEventType.StrikeDodged })
            {
                Assert.Less(PanFrom(type, StrikeSide.Left), 0f, type.ToString());
                Assert.AreEqual(0f, PanFrom(type, StrikeSide.Center), type.ToString());
                Assert.Greater(PanFrom(type, StrikeSide.Right), 0f, type.ToString());
            }
        }

        private float PanFrom(DuelEventType type, StrikeSide side)
        {
            Start();
            _feedback.Handle(new DuelEvent(type, 0, side));
            return _out.Played[0].Pan;
        }

        // ── The duel on the stage ─────────────────────────────────────────────

        private StageSounds _stage;

        /// <summary>A fight against the enemy that has sounds of its own.</summary>
        private void StartOnStage(float hp = 5000f, float attack = 1f)
        {
            EnemyDefinition revenant = Enemy(hp, attack, "SlowCombo");
            revenant.Id = StageSounds.Creature;
            Start(Setup(Element.Fire, revenant));
            _stage = _feedback.Stage;
        }

        [Test]
        public void OnlyTheRevenant_IsHeardThroughTheStage()
        {
            Start();
            Assert.IsNull(_feedback.Stage);
            Assert.IsFalse(_out.MusicOn);

            StartOnStage();
            Assert.IsNotNull(_feedback.Stage);
            Assert.IsTrue(_out.MusicOn);
            Assert.AreEqual(SoundCue.AmbienceRavine, _out.Bed);

            _feedback.End();
            Assert.IsNull(_feedback.Stage);
            Assert.IsFalse(_out.MusicOn);
            Assert.AreEqual(0, _out.Sounding.Count);
        }

        [Test]
        public void OnTheStage_EveryBlowGathersInItsOwnWay_UntilContact()
        {
            var cues = new List<SoundCue>();
            foreach (StrikeSide side in Enum.GetValues(typeof(StrikeSide)))
            {
                StartOnStage();
                _feedback.Handle(new DuelEvent(DuelEventType.TelegraphStarted, 0, side, 0.55f));
                var held = _out.Held.Last();
                Assert.AreEqual(DuelFeedback.WindupVoice(0), held.Voice);
                Assert.AreEqual(0.55f, held.Seconds);
                cues.Add(held.Cue);
            }
            Assert.AreEqual(5, cues.Distinct().Count());

            _feedback.Handle(new DuelEvent(DuelEventType.TelegraphStarted, 0, StrikeSide.Center, 0.9f, true));
            Assert.AreEqual(SoundCue.GatherHeavy, _out.Held.Last().Cue);
            _stage.ShardStarted(1.3f);
            Assert.AreEqual(SoundCue.GatherThrown, _out.Held.Last().Cue);
            _stage.Rushes(1f);
            Assert.AreEqual(SoundCue.GatherRush, _out.Held.Last().Cue);
        }

        [Test]
        public void OnTheStage_EveryEndOfABlow_StopsItsGather()
        {
            foreach (DuelEventType end in new[]
                     {
                         DuelEventType.StrikeDodged, DuelEventType.StrikeBlocked, DuelEventType.StrikePerfectBlocked,
                         DuelEventType.StrikeParried, DuelEventType.StrikeReflected, DuelEventType.StrikeHitPlayer,
                         DuelEventType.StrikeInterrupted, DuelEventType.BlowFeinted, DuelEventType.OpeningStarted,
                         DuelEventType.EnemyDied, DuelEventType.PlayerDied, DuelEventType.Won,
                     })
            {
                StartOnStage();
                _feedback.Handle(new DuelEvent(DuelEventType.TelegraphStarted, 0, StrikeSide.Left, 0.6f));
                Assert.IsTrue(_out.Sounding.Contains(DuelFeedback.WindupVoice(0)));
                _feedback.Handle(new DuelEvent(end, 0));
                Assert.IsFalse(_out.Sounding.Contains(DuelFeedback.WindupVoice(0)), end.ToString());
            }
        }

        [Test]
        public void OnTheStage_NoEventUsesTheCommonBlade()
        {
            var steel = new[] { SoundCue.Slash, SoundCue.Jab, SoundCue.Heavy, SoundCue.Counter, SoundCue.Parry, SoundCue.Deflect, SoundCue.Rend };
            foreach (DuelEvent e in EveryEvent())
            {
                StartOnStage();
                _feedback.Handle(e);
                Assert.IsFalse(_out.Played.Any(p => steel.Contains(p.Cue)), e.Type.ToString());
            }
        }

        [Test]
        public void OnTheStage_TheHandsFeelWhatTheyFeelElsewhere()
        {
            foreach (DuelEvent e in EveryEvent())
            {
                List<HapticCue> usual = FeltFrom(e);
                StartOnStage();
                _feedback.Handle(e);
                _feedback.Frame(1f);
                Same(usual, _out.Felt);
            }
        }

        [Test]
        public void ItsGuard_IsHeardInFourSteps_AndTheMusicFallsAwayWhenItBreaks()
        {
            var steps = new[] { 0.9f, 0.6f, 0.4f, 0.1f }.Select(StageSounds.GuardStep).ToArray();
            Same(new[] { SoundCue.GuardSolid, SoundCue.GuardCracked, SoundCue.GuardThin, SoundCue.GuardFailing }, steps);

            StartOnStage();
            _feedback.Handle(new DuelEvent(DuelEventType.GuardWorn, 0, amount: 0.4f, detail: (int)GuardWear.Parry));
            Assert.IsTrue(_out.Has(SoundCue.GuardThin));
            Assert.IsFalse(_out.MusicHushed);
            _feedback.Handle(new DuelEvent(DuelEventType.GuardBroken, 0));
            Assert.IsTrue(_out.Has(SoundCue.GuardBreak));
            Assert.IsTrue(_out.MusicHushed);
            _feedback.Handle(new DuelEvent(DuelEventType.OpeningEnded, 0));
            Assert.IsFalse(_out.MusicHushed);
        }

        [Test]
        public void TheMusic_ThickensLayerByLayer()
        {
            for (int layer = 0; layer < SoundMix.MusicLayers; layer++)
            {
                float last = -1f;
                for (float tension = 0f; tension <= 1.001f; tension += 0.05f)
                {
                    float level = SoundMix.LayerLevel(layer, tension);
                    Assert.GreaterOrEqual(level, last);
                    last = level;
                }
                Assert.AreEqual(1f, last, 0.001f);
                if (layer > 0) Assert.AreEqual(0f, SoundMix.LayerLevel(layer, 0f), "only the low note at rest");
                if (layer > 0) Assert.LessOrEqual(SoundMix.LayerLevel(layer, 0.6f), SoundMix.LayerLevel(layer - 1, 0.6f));
            }
        }

        [Test]
        public void Marks_AreCountedAsTheyLight_AndOneLostIsHeard()
        {
            StartOnStage();
            foreach (int count in new[] { 1, 2, 3, 4, 4, 3 }) _stage.Marks(count);
            _stage.Marks(0, spent: true);
            Same(new[] { SoundCue.MarkOne, SoundCue.MarkTwo, SoundCue.MarkThree, SoundCue.MarkFour, SoundCue.MarkLost },
                 _out.Played.Select(p => p.Cue));
        }

        [Test]
        public void Heat_IsHeardInBothHands_AndOnlyWhenItChanges()
        {
            StartOnStage();
            Assert.AreEqual(SoundCue.FireRestCold, _out.OnVoice[HeldVoices.Rest]);
            _stage.Heat(Heat.Flame);
            _stage.Heat(Heat.Flame);
            Assert.AreEqual(1, _out.Count(SoundCue.FireHeatUp));
            _stage.Heat(Heat.White);
            Assert.AreEqual(SoundCue.FireRestWhite, _out.OnVoice[HeldVoices.Rest]);
            Assert.AreEqual(SoundCue.FireRestWhite, _out.OnVoice[HeldVoices.Rest + 1]);
            _stage.WhiteEnding();
            _stage.WhiteOut(Heat.Cold);
            Assert.IsTrue(_out.Has(SoundCue.FireWhiteEnding) && _out.Has(SoundCue.FireWhiteOut));
            Assert.AreEqual(SoundCue.FireRestCold, _out.OnVoice[HeldVoices.Rest]);
        }

        [Test]
        public void APour_StartsAndEndsOnce_AndItsStepsClimb()
        {
            StartOnStage();
            for (int frame = 0; frame < 5; frame++) _stage.Stream(HandSide.Right, true);
            for (int step = 0; step < 4; step++) _stage.PourStep(HandSide.Right, step);
            for (int frame = 0; frame < 5; frame++) _stage.Stream(HandSide.Right, false);

            Assert.AreEqual(1, _out.Count(SoundCue.FireStreamStart));
            Assert.AreEqual(1, _out.Count(SoundCue.FireStreamEnd));
            Assert.Greater(_out.Played.First(p => p.Cue == SoundCue.FireStreamStart).Pan, 0f, "from the right hand");
            float[] pitches = _out.Played.Where(p => p.Cue == SoundCue.FirePourStep).Select(p => p.Pitch).ToArray();
            Assert.AreEqual(4, pitches.Distinct().Count());
            Same(pitches.OrderBy(p => p), pitches);
            Assert.IsFalse(_out.Sounding.Contains(HeldVoices.Pour + 1));
        }

        [Test]
        public void AGatheredCast_RisesWithItsCharge_AndSaysOnceThatItIsFull()
        {
            StartOnStage();
            _stage.Gather(HandSide.Both, 0.2f);
            float early = _out.Levels[HeldVoices.Gather].Level;
            _stage.Gather(HandSide.Both, 1f);
            _stage.Gather(HandSide.Both, 1f);
            Assert.Greater(_out.Levels[HeldVoices.Gather].Level, early);
            Assert.AreEqual(1, _out.Count(SoundCue.ChargeFull));
            _stage.Great(HandSide.Both);
            Assert.IsFalse(_out.Sounding.Contains(HeldVoices.Gather));
        }

        [Test]
        public void Drawing_ClimbsFourSteps_AndIsHeardToBreak()
        {
            StartOnStage();
            _stage.DrawStarted();
            for (int step = 0; step < 6; step++) _stage.DrawStep();
            float[] pitches = _out.Played.Where(p => p.Cue == SoundCue.DrawStep).Select(p => p.Pitch).ToArray();
            Assert.AreEqual(4, pitches.Distinct().Count());
            _stage.DrawEnded(broken: true);
            _stage.DrawEnded(broken: true);
            Assert.AreEqual(1, _out.Count(SoundCue.DrawBroken));

            _stage.DrawStarted();
            _stage.DrawEnded(broken: false);
            Assert.AreEqual(1, _out.Count(SoundCue.DrawBroken), "let go, not broken off");
            Assert.IsFalse(_out.Sounding.Contains(HeldVoices.Draw));
        }

        [Test]
        public void TheWeapon_TakesOneHand_ThinsAndGivesItBack()
        {
            StartOnStage();
            _stage.Conjure(HandSide.Right, true);
            Assert.IsTrue(_out.Sounding.Contains(HeldVoices.Weapon));
            Assert.IsFalse(_out.Sounding.Contains(HeldVoices.Rest + 1), "the hand that holds it");
            Assert.IsTrue(_out.Sounding.Contains(HeldVoices.Rest), "the other still casts");
            _stage.WeaponLeft(1f);
            float whole = _out.Levels[HeldVoices.Weapon].Level;
            _stage.WeaponLeft(0.2f);
            Assert.Less(_out.Levels[HeldVoices.Weapon].Level, whole);

            _stage.Shatter();
            _stage.Conjure(HandSide.Right, false);
            Assert.IsTrue(_out.Has(SoundCue.FireShatter));
            Assert.IsFalse(_out.Has(SoundCue.FireLetGo), "there was nothing left to let go");
            Assert.IsFalse(_out.Sounding.Contains(HeldVoices.Weapon));
            Assert.IsTrue(_out.Sounding.Contains(HeldVoices.Rest + 1));
        }

        [Test]
        public void EnergyRunningLow_IsToldOnce_AndAnEmptyCastIsHeard()
        {
            StartOnStage();
            foreach (float share in new[] { 1f, 0.3f, 0.2f, 0.1f, 0.3f, 0.2f }) _stage.Energy(share);
            Assert.AreEqual(1, _out.Count(SoundCue.EnergyLow));
            _stage.Energy(0.6f);
            _stage.Energy(0.1f);
            Assert.AreEqual(2, _out.Count(SoundCue.EnergyLow));

            _feedback.SpellDenied();
            Assert.IsTrue(_out.Has(SoundCue.FireFizzle) && _out.Has(SoundCue.EnergyEmpty));
        }

        [Test]
        public void ItsSteps_TellHowNearItIs()
        {
            StartOnStage();
            _stage.EnemyStep(0f);
            Same(new[] { SoundCue.RevenantStepFar }, _out.Played.Select(p => p.Cue));
            _out.Played.Clear();
            _stage.EnemyStep(1f);
            Same(new[] { SoundCue.RevenantStep }, _out.Played.Select(p => p.Cue));
        }

        [Test]
        public void NearDeath_TheHeartIsHeard_AndTheMusicTightens()
        {
            StartOnStage();
            _stage.Health(0.5f);
            Assert.IsFalse(_out.Sounding.Contains(HeldVoices.Heart));
            _stage.Health(0.2f);
            Assert.IsTrue(_out.Sounding.Contains(HeldVoices.Heart));
            _stage.Health(0.6f);
            Assert.IsFalse(_out.Sounding.Contains(HeldVoices.Heart));
        }

        [Test]
        public void BothEndings_StopTheMusic_AndHaveTheirOwn()
        {
            StartOnStage();
            _feedback.Handle(new DuelEvent(DuelEventType.EnemyDied, 0));
            Assert.IsFalse(_out.MusicOn);
            Assert.IsTrue(_out.Has(SoundCue.RevenantDeath) && _out.Has(SoundCue.VictoryEnding));
            Assert.AreEqual(0, _out.Sounding.Count);

            StartOnStage();
            _feedback.Handle(new DuelEvent(DuelEventType.PlayerDied, 0));
            _feedback.Handle(new DuelEvent(DuelEventType.PlayerDodged));
            Same(new[] { SoundCue.PlayerDeath, SoundCue.DefeatEnding }, _out.Played.Select(p => p.Cue));
        }

        // ── The mix ───────────────────────────────────────────────────────────

        [Test]
        public void EveryElementHasACueForEveryCast()
        {
            foreach (Element element in Enum.GetValues(typeof(Element)))
                foreach (CastSound cast in Enum.GetValues(typeof(CastSound)))
                    Assert.AreNotEqual(SoundCue.None, CastSounds.Of(element, cast));
        }

        [Test]
        public void EverythingButTheAnswers_GivesWayToABlow()
        {
            Assert.AreEqual(SoundGroup.Warning, SoundMix.GroupOf(SoundCue.GatherLow));
            Assert.AreEqual(SoundGroup.Cast,    SoundMix.GroupOf(SoundCue.FireStream));
            Assert.AreEqual(SoundGroup.Cast,    SoundMix.GroupOf(SoundCue.FireGather));
            Assert.AreEqual(SoundGroup.Answer,  SoundMix.GroupOf(SoundCue.FireDeflect));
            Assert.AreEqual(SoundGroup.Music,   SoundMix.GroupOf(SoundCue.MusicEdge));
            foreach (SoundGroup group in Enum.GetValues(typeof(SoundGroup)))
                Assert.AreEqual(group == SoundGroup.Warning || group == SoundGroup.Answer, SoundMix.UnderWarning(group) >= 1f, group.ToString());
        }

        [Test]
        public void AGroupThatIsFull_GivesUpItsOwnOldest()
        {
            const int voices = 16;
            var pool = new VoicePool(voices);
            var busy = new bool[voices];
            int parry = pool.Take(SoundGroup.Answer, 0f, i => busy[i]);
            busy[parry] = true;

            int first = -1;
            for (int spark = 0; spark < 30; spark++)
            {
                int taken = pool.Take(SoundGroup.Cast, 1f + spark, i => busy[i]);
                Assert.AreNotEqual(parry, taken);
                if (spark == 0) first = taken;
                if (spark == SoundMix.VoicesOf(SoundGroup.Cast)) Assert.AreEqual(first, taken);
                busy[taken] = true;
            }
            Assert.AreEqual(1 + SoundMix.VoicesOf(SoundGroup.Cast), busy.Count(b => b));
        }

        [Test]
        public void TheWholeMix_NeverClips_AndAQuietOneIsUntouched()
        {
            const int block = 1024;
            float gain = 1f;
            float[] Tone(float size) => Enumerable.Range(0, block).Select(i => size * (float)Math.Sin(i * 0.05)).ToArray();

            float[] quiet = Tone(0.5f), same = Tone(0.5f);
            SoundLimit.Process(quiet, 2, 48000f, ref gain);
            Assert.IsTrue(quiet.SequenceEqual(same));

            float[] loud = Tone(2.3f);
            SoundLimit.Process(loud, 2, 48000f, ref gain);
            Assert.LessOrEqual(loud.Max(Math.Abs), SoundLimit.Ceiling);
            Assert.Greater(loud.Max(Math.Abs), 0.8f, "still loud");
            Assert.Less(gain, 1f);

            for (int i = 0; i < 60; i++) SoundLimit.Process(Tone(0.5f), 2, 48000f, ref gain);
            Assert.AreEqual(1f, gain, 0.001f, "and it comes back");
        }

        [Test]
        public void NoTakeIsHeardTwiceRunning_AndAllAreHeard()
        {
            foreach (int takes in new[] { 1, 2, 3, 4 })
            {
                var random = new System.Random(3);
                var heard = new HashSet<int>();
                int last = -1;
                for (int i = 0; i < 200; i++)
                {
                    int take = SoundTakes.Next(takes, last, (float)random.NextDouble());
                    Assert.IsTrue(take >= 0 && take < takes);
                    if (takes > 1) Assert.AreNotEqual(last, take);
                    heard.Add(last = take);
                }
                Assert.AreEqual(takes, heard.Count);
            }
        }

        // ── Timing and settings ───────────────────────────────────────────────

        [Test]
        public void Fit_EndsTheClipOnTheImpact_WhateverTheLength()
        {
            foreach (float seconds in new[] { 0.25f, 0.6f, 1.6f, 2.4f })
            {
                SoundTiming.Fit(1.6f, seconds, 1.15f, out float startAt, out float pitch);
                Assert.GreaterOrEqual(startAt, 0f);
                Assert.AreEqual(seconds, (1.6f - startAt) / pitch, 0.001f);
            }
        }

        [Test]
        public void Settings_AreOnByDefault_AndStored()
        {
            string sound = PlayerPrefs.GetString(FeedbackSettings.SoundKey, null);
            string haptics = PlayerPrefs.GetString(FeedbackSettings.HapticsKey, null);
            bool soundOn = FeedbackSettings.SoundOn, hapticsOn = FeedbackSettings.HapticsOn;
            try
            {
                if (string.IsNullOrEmpty(sound)) Assert.IsTrue(soundOn);
                if (string.IsNullOrEmpty(haptics)) Assert.IsTrue(hapticsOn);

                FeedbackSettings.SoundOn = true;
                FeedbackSettings.HapticsOn = false;
                Assert.IsTrue(FeedbackSettings.SoundOn);
                Assert.IsFalse(FeedbackSettings.HapticsOn);
                Assert.AreNotEqual(PlayerPrefs.GetString(FeedbackSettings.SoundKey, null),
                                   PlayerPrefs.GetString(FeedbackSettings.HapticsKey, null));
            }
            finally
            {
                FeedbackSettings.SoundOn = soundOn;
                FeedbackSettings.HapticsOn = hapticsOn;
            }
        }

        [Test]
        public void MusicAndEffects_KeepTheirOwnVolumes()
        {
            float music = FeedbackSettings.MusicVolume, effects = FeedbackSettings.EffectsVolume;
            try
            {
                FeedbackSettings.MusicVolume = 0.35f;
                FeedbackSettings.EffectsVolume = 2f;
                Assert.AreEqual(0.35f, FeedbackSettings.MusicVolume, 0.001f);
                Assert.AreEqual(1f, FeedbackSettings.EffectsVolume, "never above full");
            }
            finally
            {
                FeedbackSettings.MusicVolume = music;
                FeedbackSettings.EffectsVolume = effects;
            }
        }
    }
}
