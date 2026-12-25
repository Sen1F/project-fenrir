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
                Sounding.Add(voice);
            }
            public void Release(int voice) => Sounding.Remove(voice);
            public void ReleaseAll() => Sounding.Clear();
            public void SetHeldRate(float rate) => HeldRate = rate;
            public void SetCrackle(float level) => Crackle = level;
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
    }
}
