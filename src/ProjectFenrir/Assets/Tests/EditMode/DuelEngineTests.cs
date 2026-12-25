using System;
using System.Collections.Generic;
using NUnit.Framework;
using Fenrir.Config;
using Fenrir.Duel;
using Fenrir.Entities.Player;
using Fenrir.Traits;

namespace Fenrir.Tests.EditMode
{
    public class DuelEngineTests
    {
        private const float Step = 1f / 60f;
        private const float Slash15 = GameConfig.BaseSlashDamage;   // level 1 slash
        private const float Deflected = 0f;   // an attack caught on the guard wears it and does no damage

        private List<BehaviorEvent> _emitted;
        private List<DuelEvent>     _events;

        [SetUp]
        public void SetUp()
        {
            _emitted = new List<BehaviorEvent>();
            _events  = new List<DuelEvent>();
        }

        // ── Builders ──────────────────────────────────────────────────────────

        private static EnemyDefinition Wolf(float hp = 80f, float attack = 12f, params string[] behaviours) => new EnemyDefinition
        {
            Id = "ash_wolf", DisplayName = "Ash Wolf", Element = Element.Fire,
            MaxHealth = hp, BaseAttack = attack, MoveSpeed = 4.5f,
            Behaviours = behaviours.Length > 0 ? behaviours : new[] { "Patrol", "Chase", "Lunge" },
        };

        /// <summary>An enemy slow enough that it never attacks within a test; isolates player actions.</summary>
        private static EnemyDefinition Dummy(float hp = 5000f)
        {
            EnemyDefinition definition = Wolf(hp);
            definition.MoveSpeed = 0.01f;
            return definition;
        }

        private static EnemyDefinition Boss() => new EnemyDefinition
        {
            Id = "emberlord", DisplayName = "The Emberlord", Element = Element.Fire,
            MaxHealth = 1200f, BaseAttack = 35f, MoveSpeed = 3f, IsBoss = true,
            Phases = new[]
            {
                new EnemyPhase { PhaseIndex = 0, HealthThreshold = 1.0f, Behaviours = new[] { "HeavySlam" } },
                new EnemyPhase { PhaseIndex = 1, HealthThreshold = 0.6f, Behaviours = new[] { "HeavySlam" } },
                new EnemyPhase { PhaseIndex = 2, HealthThreshold = 0.3f, Behaviours = new[] { "MeteorPlunge" } },
            },
        };

        private static EnemyDefinition SinglePhaseBoss(float hp, float attack, params string[] behaviours) => new EnemyDefinition
        {
            Id = "emberlord", DisplayName = "The Emberlord", Element = Element.Fire,
            MaxHealth = hp, BaseAttack = attack, MoveSpeed = 3f, IsBoss = true,
            Phases = new[] { new EnemyPhase { PhaseIndex = 0, HealthThreshold = 1.0f, Behaviours = behaviours } },
        };

        private static DuelSetup Setup(Element element, params EnemyDefinition[] enemies)
        {
            var setup = new DuelSetup { PlayerElement = element, Seed = 7 };
            setup.Enemies.AddRange(enemies.Length > 0 ? enemies : new[] { Wolf() });
            return setup;
        }

        private DuelEngine Start(DuelSetup setup)
        {
            var engine = new DuelEngine(setup, _emitted.Add);
            engine.OnEvent += _events.Add;
            return engine;
        }

        private DuelEngine Engine(Element element = Element.Water, params EnemyDefinition[] enemies)
            => Start(Setup(element, enemies));

        private static SpellEffect Effect(SpellEffectType type, float amount = 0f, float seconds = 0f, int hits = 0,
                                          bool affectsBoss = false)
            => new SpellEffect { Type = type, Amount = amount, Seconds = seconds, Hits = hits, AffectsBoss = affectsBoss };

        private static SpellDefinition Spell(float cost, int unlock, params SpellEffect[] effects) => new SpellDefinition
        {
            Id = "test_" + unlock, Name = "Test", Element = Element.Water, Cost = cost, UnlockLevel = unlock, Effects = effects,
        };

        /// <summary>A Water engine whose one cheap spell is the given effect; one dodge pays for it.</summary>
        private DuelEngine WithSpell(SpellEffect effect, params EnemyDefinition[] enemies)
        {
            DuelSetup setup = Setup(Element.Water, enemies);
            setup.Spells.Add(Spell(GameConfig.WaterDodgeEnergyGain, 1, effect));
            DuelEngine engine = Start(setup);
            engine.Dodge(StrikeSide.Left);
            Advance(engine, GameConfig.DodgeDurationSeconds + Step);
            return engine;
        }

        // ── Driving ───────────────────────────────────────────────────────────

        private static void Advance(DuelEngine engine, float seconds)
        {
            for (float t = 0f; t < seconds; t += Step) engine.Tick(Step);
        }

        /// <summary>Ticks until the enemy starts a wind-up, then to just inside the given time before impact.</summary>
        private static void AdvanceToBeforeImpact(DuelEngine engine, float secondsBeforeImpact, int enemy = 0)
        {
            int guard = 0;
            while (engine.Enemies[enemy].State != EnemyState.Telegraph && guard++ < 4000) engine.Tick(Step);
            Assert.AreEqual(EnemyState.Telegraph, engine.Enemies[enemy].State, "enemy never attacked");
            while (engine.Enemies[enemy].SecondsToImpact - Step >= secondsBeforeImpact) engine.Tick(Step);
        }

        private void AdvanceUntil(DuelEngine engine, DuelEventType type)
        {
            int guard = 0;
            while (!Has(type) && guard++ < 4000) engine.Tick(Step);
            Assert.IsTrue(Has(type), $"{type} never happened");
        }

        /// <summary>Blocks the front enemy's chain so it opens for the long opening, then lowers the guard.</summary>
        private void AdvanceToOpening(DuelEngine engine)
        {
            engine.SetBlock(true);
            int guard = 0;
            while (!engine.Front.IsOpen && guard++ < 4000) engine.Tick(Step);
            Assert.IsTrue(engine.Front.IsOpen, "the enemy never opened");
            engine.SetBlock(false);
        }

        private static void UntilFree(DuelEngine engine)
        {
            int guard = 0;
            while (!engine.CanAct && guard++ < 600) engine.Tick(Step);
        }

        private bool Has(DuelEventType type) => _events.Exists(e => e.Type == type);
        private int  CountOf(DuelEventType type) => _events.FindAll(e => e.Type == type).Count;
        private int  Count<T>() where T : BehaviorEvent => _emitted.FindAll(e => e is T).Count;
        private DuelEvent Last(DuelEventType type) => _events.FindLast(e => e.Type == type);
        private bool Pattern(ComboPattern pattern)
            => _events.Exists(e => e.Type == DuelEventType.PatternTriggered && e.Detail == (int)pattern);

        private static void Heavy(DuelEngine engine)
        {
            engine.AttackPress();
            Advance(engine, GameConfig.HeavyAttackChargeSeconds + Step * 2);
            engine.AttackRelease();
        }

        /// <summary>Slashes and returns the damage the hit dealt.</summary>
        private float SlashFor(DuelEngine engine, SlashDirection direction)
        {
            UntilFree(engine);
            float before = engine.Front.Hp;
            Assert.IsTrue(engine.Slash(direction), "slash refused");
            return before - engine.Front.Hp;
        }

        /// <summary>Fills the bar by dodging, the one energy source that needs no enemy involvement.</summary>
        private void FillEnergy(DuelEngine engine)
        {
            int guard = 0;
            while (engine.Energy < GameConfig.EnergyMax && guard++ < 20000)
            {
                if (engine.CanDodge) engine.Dodge(StrikeSide.Left);
                engine.Tick(Step);
            }
            Advance(engine, GameConfig.DodgeDurationSeconds + Step * 2);
            _emitted.Clear();
            _events.Clear();
        }

        // ── Guard and deflection ──────────────────────────────────────────────

        [Test]
        public void Jab_IntoAGuard_IsDeflected()
        {
            DuelEngine engine = Engine();
            Assert.IsTrue(engine.Front.IsGuarding);
            Assert.IsTrue(engine.Jab());

            Assert.AreEqual(80f,
                            engine.Front.Hp, 0.001f);
            Assert.AreEqual(0f, engine.Energy, 0.001f, "a deflected attack earns no energy");
            Assert.AreEqual(1, CountOf(DuelEventType.AttackDeflected));
            Assert.AreEqual((int)PlayerAttack.Jab, Last(DuelEventType.AttackDeflected).Detail);
            Assert.AreEqual(0, CountOf(DuelEventType.PlayerJabHit), "a deflected attack did not land");
        }

        [Test]
        public void Slash_IntoAGuard_IsDeflected_WithTheLongerRecovery()
        {
            DuelEngine engine = Engine(Element.Water, Dummy());
            Assert.IsTrue(engine.Slash(SlashDirection.Left));
            Assert.AreEqual(5000f - Deflected, engine.Front.Hp, 0.001f);

            Advance(engine, GameConfig.SlashRecoverSeconds + Step);
            Assert.IsFalse(engine.CanAct, "a deflection recovers for longer than a slash");
            Advance(engine, GameConfig.DeflectRecoverSeconds - GameConfig.SlashRecoverSeconds);
            Assert.IsTrue(engine.CanAct);
        }

        [Test]
        public void TappingIntoTheGuard_NeverKillsBeforeTheEnemyStrikes()
        {
            // The review's exploit: mashing before the first strike must not win.
            DuelEngine engine = Engine();
            while (!Has(DuelEventType.TelegraphStarted)) { engine.Jab(); engine.Tick(Step); }
            Assert.Greater(engine.Front.HpFraction, 0.9f);
        }

        // ── Attacks in an opening ─────────────────────────────────────────────

        [Test]
        public void Jab_InAnOpening_Lands()
        {
            DuelEngine engine = Engine(Element.Water, Wolf(attack: 0f));
            AdvanceToOpening(engine);
            float before = engine.Front.Hp, energy = engine.Energy;
            Assert.IsTrue(engine.Jab());

            Assert.AreEqual(Slash15 * GameConfig.JabDamageMultiplier, before - engine.Front.Hp, 0.001f);
            Assert.AreEqual(GameConfig.EnergyGainJab, engine.Energy - energy, 0.001f);
            Assert.AreEqual(1, CountOf(DuelEventType.PlayerJabHit));
        }

        [Test]
        public void Slash_InAnOpening_Lands()
        {
            DuelEngine engine = Engine(Element.Water, Wolf(attack: 0f));
            AdvanceToOpening(engine);
            float energy = engine.Energy;

            Assert.AreEqual(Slash15, SlashFor(engine, SlashDirection.Right), 0.001f);
            Assert.AreEqual(GameConfig.EnergyGainSlash, engine.Energy - energy, 0.001f);
            Assert.AreEqual(1, CountOf(DuelEventType.PlayerSlashHit));
            Assert.AreEqual((int)SlashDirection.Right, Last(DuelEventType.PlayerSlashHit).Detail);
        }

        [Test]
        public void FirePlayer_JabsAndSlashesDealBonusDamage()
        {
            DuelEngine engine = Engine(Element.Fire, Wolf(attack: 0f));
            AdvanceToOpening(engine);
            Assert.AreEqual(Slash15 * (1f + GameConfig.FireLightDamageBonus), SlashFor(engine, SlashDirection.Left), 0.001f);
        }

        [Test]
        public void AttackDuringRecovery_IsKept_AndTheLatestWins()
        {
            DuelEngine engine = Engine(Element.Water, Wolf(attack: 0f));
            AdvanceToOpening(engine);
            Assert.IsTrue(engine.Slash(SlashDirection.Left));
            Assert.IsTrue(engine.Slash(SlashDirection.Right), "kept");
            Assert.IsTrue(engine.Jab(), "replaces the kept slash");
            Assert.AreEqual(1, CountOf(DuelEventType.PlayerSlashHit) + CountOf(DuelEventType.PlayerJabHit));
            Assert.IsTrue(engine.HasBufferedInput);

            Advance(engine, GameConfig.SlashRecoverSeconds + Step);
            Assert.AreEqual(1, CountOf(DuelEventType.PlayerSlashHit), "the slash that was replaced never happens");
            Assert.AreEqual(1, CountOf(DuelEventType.PlayerJabHit));
            Assert.IsFalse(engine.HasBufferedInput);
        }

        [Test]
        public void KeptInput_HappensTheInstantTheRecoveryEnds_AtAnyStepSize()
        {
            foreach (float step in new[] { 1f / 60f, 0.05f, 0.11f })
            {
                _events.Clear();
                DuelEngine engine = Engine(Element.Water, Wolf(attack: 0f));
                AdvanceToOpening(engine);
                engine.Slash(SlashDirection.Left);
                float at = engine.Time;
                engine.Slash(SlashDirection.Right);
                float second = float.NaN;
                engine.OnEvent += e => { if (e.Type == DuelEventType.PlayerSlashHit && float.IsNaN(second)) second = engine.Time; };
                for (int i = 0; i < 20 && float.IsNaN(second); i++) engine.Tick(step);
                Assert.AreEqual(at + GameConfig.SlashRecoverSeconds, second, 0.002f, $"step {step}");
            }
        }

        [Test]
        public void KeptInput_IsDroppedOnceItIsTooOld()
        {
            DuelSetup setup = Setup(Element.Water, Dummy());
            setup.Spells.Add(Spell(0f, 1));
            DuelEngine engine = Start(setup);
            Assert.IsTrue(engine.CastSpell(0));                     // a cast cannot be cut short
            Assert.Greater(GameConfig.SpellCastSeconds, GameConfig.InputBufferSeconds);
            engine.Slash(SlashDirection.Left);                      // too early to be kept until the cast ends
            Advance(engine, GameConfig.SpellCastSeconds + 0.1f);
            Assert.AreEqual(0, CountOf(DuelEventType.AttackDeflected));
            Assert.IsFalse(engine.HasBufferedInput);
        }

        [Test]
        public void Evasion_CutsARecoveryShort_OnlyAfterItsFirstMoment()
        {
            DuelEngine engine = Engine(Element.Water, Dummy());
            engine.Slash(SlashDirection.Left);
            Assert.IsFalse(engine.CanDodge, "committed");
            Assert.IsTrue(engine.Evade(Evasion.Duck), "kept");
            Assert.AreEqual(0, CountOf(DuelEventType.PlayerDodged));

            Advance(engine, GameConfig.AttackCommitSeconds + Step);
            Assert.AreEqual(1, CountOf(DuelEventType.PlayerDodged), "happens as soon as the first moment has passed");
            Assert.AreEqual((int)Evasion.Duck, Last(DuelEventType.PlayerDodged).Detail);
            Assert.IsTrue(engine.CanAct, "the rest of the recovery is gone");
        }

        [Test]
        public void Guard_CutsARecoveryShort_OnlyAfterItsFirstMoment()
        {
            DuelEngine engine = Engine(Element.Water, Dummy());
            engine.Slash(SlashDirection.Left);
            engine.SetBlock(true);
            Assert.IsFalse(engine.IsBlocking, "committed");
            Advance(engine, GameConfig.AttackCommitSeconds + Step);
            Assert.IsTrue(engine.IsBlocking);
            Assert.Less(GameConfig.AttackCommitSeconds, GameConfig.DeflectRecoverSeconds);
        }

        [Test]
        public void ACast_CannotBeCutShort()
        {
            DuelSetup setup = Setup(Element.Water, Dummy());
            setup.Spells.Add(Spell(0f, 1));
            DuelEngine engine = Start(setup);
            engine.CastSpell(0);
            Advance(engine, GameConfig.SpellCastSeconds - 0.1f);
            Assert.IsFalse(engine.CanDodge);
            engine.SetBlock(true);
            Assert.IsFalse(engine.IsBlocking);
        }

        [Test]
        public void HigherLevel_SlashesHarder()
        {
            DuelSetup setup = Setup(Element.Water, Wolf(hp: 500f, attack: 0f));
            setup.PlayerLevel = 5;
            DuelEngine engine = Start(setup);
            float expected = Slash15 * (1f + 4 * GameConfig.SlashDamagePerLevel);
            Assert.AreEqual(expected, engine.SlashDamage, 0.001f);

            AdvanceToOpening(engine);
            Assert.AreEqual(expected, SlashFor(engine, SlashDirection.Left), 0.001f);
        }

        // ── Heavy attack ──────────────────────────────────────────────────────

        [Test]
        public void Heavy_BreaksTheGuard_AndStaggers()
        {
            DuelEngine engine = Engine();
            Heavy(engine);

            Assert.AreEqual(80f - Slash15 * GameConfig.HeavyDamageMultiplier, engine.Front.Hp, 0.001f);
            Assert.AreEqual(EnemyState.Staggered, engine.Front.State);
            Assert.IsTrue(engine.Front.IsOpen);
            Assert.AreEqual(GameConfig.StaggerSeconds, Last(DuelEventType.OpeningStarted).Amount, 0.001f);
            Assert.AreEqual(1, CountOf(DuelEventType.PlayerHeavyHit));
        }

        [Test]
        public void Heavy_ReleasedBeforeTheChargeIsReady_DoesNothing()
        {
            DuelEngine engine = Engine(Element.Water, Dummy());
            engine.AttackPress();
            Advance(engine, GameConfig.HeavyAttackChargeSeconds * 0.5f);
            engine.AttackRelease();

            Assert.AreEqual(5000f, engine.Front.Hp, 0.001f);
            Assert.IsFalse(engine.IsCharging);
            Assert.IsTrue(engine.CanAct);
            Assert.AreEqual(0, CountOf(DuelEventType.PlayerJabHit) + CountOf(DuelEventType.PlayerHeavyHit));
        }

        [Test]
        public void StaggerImmunity_TheGuardHoldsAgainstASecondHeavy()
        {
            DuelEngine engine = Engine(Element.Water, Wolf(hp: 1000f));
            Heavy(engine);
            Advance(engine, GameConfig.StaggerSeconds + Step * 2);
            Assert.IsTrue(engine.Front.IsGuarding);
            float before = engine.Front.Hp;
            Heavy(engine);

            Assert.AreNotEqual(EnemyState.Staggered, engine.Front.State);
            Assert.AreEqual(1, CountOf(DuelEventType.EnemyStaggered));
            Assert.AreEqual((int)PlayerAttack.Heavy, Last(DuelEventType.AttackDeflected).Detail);
            Assert.AreEqual(0f,
                            before - engine.Front.Hp, 0.001f);
        }

        [Test]
        public void Heavy_IntoAnOpening_DoesNotCutItShort()
        {
            DuelEngine engine = Engine(Element.Water, Wolf(hp: 1000f, attack: 0f));
            AdvanceToOpening(engine);
            float before = engine.Front.Hp;
            Heavy(engine);

            Assert.AreEqual(EnemyState.Recover, engine.Front.State);
            Assert.AreEqual(Slash15 * GameConfig.HeavyDamageMultiplier, before - engine.Front.Hp, 0.001f);
        }

        [Test]
        public void AttackCancel_DropsTheChargeWithoutAttacking()
        {
            DuelEngine engine = Engine(Element.Water, Dummy());
            engine.AttackPress();
            Assert.IsTrue(engine.IsCharging);
            engine.AttackCancel();
            engine.AttackRelease();
            engine.Tick(0.1f);

            Assert.IsFalse(engine.IsCharging);
            Assert.AreEqual(5000f, engine.Front.Hp, 0.001f);
        }

        // ── Openings ──────────────────────────────────────────────────────────

        [Test]
        public void Opening_AfterAChainWithNoCleanHit_IsLong()
        {
            DuelEngine engine = Engine();
            AdvanceToOpening(engine);

            Assert.AreEqual(EnemyState.Recover, engine.Front.State);
            Assert.AreEqual(GameConfig.OpeningAfterCleanChainSeconds, Last(DuelEventType.OpeningStarted).Amount, 0.001f);
            Assert.AreEqual(GameConfig.OpeningAfterCleanChainSeconds, engine.Front.OpeningTimeLeft, Step * 2);
        }

        [Test]
        public void Opening_AfterTakingACleanHit_IsBrief()
        {
            DuelEngine engine = Engine();
            AdvanceUntil(engine, DuelEventType.OpeningStarted);

            Assert.IsTrue(Has(DuelEventType.StrikeHitPlayer));
            Assert.AreEqual(GameConfig.OpeningAfterHitChainSeconds, Last(DuelEventType.OpeningStarted).Amount, 0.001f);
        }

        [Test]
        public void Opening_Closes_AndTheEnemyGuardsAgain()
        {
            DuelEngine engine = Engine(Element.Water, Wolf(attack: 0f));
            AdvanceToOpening(engine);
            Advance(engine, GameConfig.OpeningAfterCleanChainSeconds + Step * 2);

            Assert.IsTrue(Has(DuelEventType.OpeningEnded));
            Assert.IsTrue(engine.Front.IsGuarding);
            Assert.AreEqual(0f, engine.Front.OpeningTimeLeft);
            engine.Slash(SlashDirection.Left);
            Assert.IsTrue(Has(DuelEventType.AttackDeflected));
        }

        // ── Defence ───────────────────────────────────────────────────────────

        [Test]
        public void UnansweredStrike_DealsFullDamage()
        {
            DuelEngine engine = Engine();
            AdvanceUntil(engine, DuelEventType.StrikeHitPlayer);

            Assert.AreEqual(GameConfig.PlayerMaxHp - 12f, engine.PlayerHp, 0.001f);
            Assert.AreEqual(1, Count<HitTakenNoDodgeEvent>());
            Assert.AreEqual(GameConfig.EnergyGainDamageTaken, engine.Energy, 0.001f);
        }

        [Test]
        public void FirePlayer_TakesExtraDamage()
        {
            DuelEngine engine = Engine(Element.Fire);
            AdvanceUntil(engine, DuelEventType.StrikeHitPlayer);

            float expected = 12f * (1f + GameConfig.FireDamageTakenPenalty);
            Assert.AreEqual(GameConfig.PlayerMaxHp - expected, engine.PlayerHp, 0.001f);
        }

        [Test]
        public void Dodge_InsideInvincibility_AvoidsACentreStrike()
        {
            DuelEngine engine = Engine();
            AdvanceToBeforeImpact(engine, 0.1f);
            Assert.IsTrue(engine.Dodge(StrikeSide.Left));
            Advance(engine, 0.3f);

            Assert.IsTrue(Has(DuelEventType.StrikeDodged));
            Assert.AreEqual(GameConfig.PlayerMaxHp, engine.PlayerHp, 0.001f);
            Assert.AreEqual(1, CountOf(DuelEventType.PlayerDodged));
        }

        [Test]
        public void Dodge_TooEarly_StillGetsHitByACentreStrike()
        {
            DuelEngine engine = Engine();
            AdvanceToBeforeImpact(engine, GameConfig.DodgeDurationSeconds + 0.1f);   // the sidestep is over before the blow lands
            engine.Dodge(StrikeSide.Left);
            Advance(engine, 0.6f);

            Assert.IsTrue(Has(DuelEventType.StrikeHitPlayer));
        }

        private static EnemyDefinition SideStriker() => Wolf(1000f, 12f, "SlowCombo");

        [Test]
        public void Dodge_AwayFromASideStrike_IsSafeForTheWholeDodge()
        {
            DuelEngine engine = Engine(Element.Water, SideStriker());
            AdvanceToBeforeImpact(engine, 0.32f);
            StrikeSide away = engine.Front.CurrentStrike.Side == StrikeSide.Left ? StrikeSide.Right : StrikeSide.Left;
            engine.Dodge(away);
            Advance(engine, 0.4f);

            Assert.IsTrue(Has(DuelEventType.StrikeDodged));
            Assert.IsFalse(Has(DuelEventType.StrikeHitPlayer));
        }

        [Test]
        public void Dodge_IntoASideStrike_NeverProtects()
        {
            DuelEngine engine = Engine(Element.Water, SideStriker());
            AdvanceToBeforeImpact(engine, 0.1f);
            engine.Dodge(engine.Front.CurrentStrike.Side);
            Advance(engine, 0.4f);

            Assert.IsTrue(Has(DuelEventType.StrikeHitPlayer));
        }

        [Test]
        public void Dodge_HasACooldown()
        {
            DuelEngine engine = Engine();
            Assert.IsTrue(engine.Dodge(StrikeSide.Left));
            Advance(engine, GameConfig.DodgeRepeatSeconds * 0.5f);
            Assert.IsFalse(engine.CanDodge, "still cooling down");
            Assert.IsTrue(engine.Dodge(StrikeSide.Right), "kept until it can happen");
            Assert.AreEqual(1, CountOf(DuelEventType.PlayerDodged));

            Advance(engine, GameConfig.DodgeRepeatSeconds * 0.5f + Step);
            Assert.AreEqual(2, CountOf(DuelEventType.PlayerDodged));
            Assert.Less(GameConfig.DodgeRepeatSeconds, GameConfig.MinTellSeconds, "every blow of the fastest string can be stepped out of");
        }

        [Test]
        public void WaterPlayer_GainsMoreEnergyFromDodging()
        {
            DuelEngine water = Engine(Element.Water);
            water.Dodge(StrikeSide.Left);
            Assert.AreEqual(GameConfig.WaterDodgeEnergyGain, water.Energy, 0.001f);

            DuelEngine earth = Engine(Element.Earth);
            earth.Dodge(StrikeSide.Left);
            Assert.AreEqual(GameConfig.EnergyGainDodge, earth.Energy, 0.001f);
        }

        [Test]
        public void Block_ReducesDamage()
        {
            DuelEngine engine = Engine();
            engine.SetBlock(true);
            AdvanceUntil(engine, DuelEventType.StrikeBlocked);

            float expected = 12f * (1f - GameConfig.BaseBlockDamageReduction);
            Assert.AreEqual(GameConfig.PlayerMaxHp - expected, engine.PlayerHp, 0.001f);
            Assert.AreEqual(1, Count<BlockUsedEvent>());
            Assert.AreEqual(0, Count<HitTakenNoDodgeEvent>());
        }

        [Test]
        public void EarthPlayer_BlocksMore()
        {
            DuelEngine engine = Engine(Element.Earth);
            engine.SetBlock(true);
            AdvanceUntil(engine, DuelEventType.StrikeBlocked);

            float expected = 12f * (1f - GameConfig.EarthBlockReduction);
            Assert.AreEqual(GameConfig.PlayerMaxHp - expected, engine.PlayerHp, 0.001f);
        }

        [Test]
        public void HeldBlock_IsNotAPerfectBlock()
        {
            // Regression: the old block reset its perfect window every frame it was held.
            DuelEngine engine = Engine();
            engine.SetBlock(true);
            for (int i = 0; i < 600 && !Has(DuelEventType.StrikeBlocked) && !Has(DuelEventType.StrikePerfectBlocked); i++)
            {
                engine.SetBlock(true);
                engine.Tick(Step);
            }

            Assert.IsTrue(Has(DuelEventType.StrikeBlocked));
            Assert.AreEqual(0, Count<PerfectBlockEvent>());
        }

        [Test]
        public void BlockRaisedJustBeforeImpact_IsPerfect_AndWearsTheAttackersGuard()
        {
            DuelEngine engine = Engine();
            AdvanceToBeforeImpact(engine, 0.1f);
            engine.SetBlock(true);
            Advance(engine, 0.2f);

            Assert.IsTrue(Has(DuelEventType.StrikePerfectBlocked));
            Assert.AreEqual(GameConfig.PlayerMaxHp, engine.PlayerHp, 0.001f);
            Assert.IsFalse(Has(DuelEventType.EnemyStunned), "a perfect block no longer stuns");
            Assert.AreEqual(GameConfig.EnemyGuardMax - GameConfig.GuardWearPerfectGuard, engine.Front.Guard, 0.001f);
            Assert.AreEqual((int)GuardWear.PerfectGuard, Last(DuelEventType.GuardWorn).Detail);
            Assert.AreEqual(1, Count<PerfectBlockEvent>());
            Assert.AreEqual(GameConfig.EnergyGainPerfectBlock, engine.Energy, 0.001f);
        }

        // ── Parry ─────────────────────────────────────────────────────────────

        private static EnemyDefinition StrikerFrom(StrikeSide side) => side switch
        {
            StrikeSide.Left  => Wolf(80f, 12f, "SlowCombo"),     // opens with a left strike
            StrikeSide.Right => Wolf(80f, 12f, "BurningSwipe"),  // opens with a right strike
            _                => Wolf(80f, 12f, "Lunge"),
        };

        private static SlashDirection Toward(StrikeSide side) => side switch
        {
            StrikeSide.Left  => SlashDirection.Left,
            StrikeSide.Right => SlashDirection.Right,
            _                => SlashDirection.Up,
        };

        [Test]
        public void Parry_IsPaidInOpeningTime_NotInItsCounterHit()
        {
            Assert.Greater(GameConfig.GuardBreakSeconds, GameConfig.OpeningAfterCleanChainSeconds, "a broken guard is worth more than a chain met well");
            Assert.Greater(GameConfig.GuardWearParry, GameConfig.GuardWearPerfectGuard, "a parry wears the guard most");
            Assert.Greater(GameConfig.GuardWearPerfectGuard, GameConfig.GuardWearEvade);
            Assert.Less(GameConfig.CounterDamageMultiplier, GameConfig.JabDamageMultiplier, "parries alone must not win a fight");
        }

        [TestCase(StrikeSide.Left)]
        [TestCase(StrikeSide.Right)]
        [TestCase(StrikeSide.Center)]
        public void Parry_TowardTheStrike_NullifiesKnocksAsideAndCounters(StrikeSide side)
        {
            DuelEngine engine = Engine(Element.Water, StrikerFrom(side));
            AdvanceToBeforeImpact(engine, 0.15f);
            Assert.AreEqual(side, engine.Front.CurrentStrike.Side);
            Assert.IsTrue(engine.Slash(Toward(side)));
            Advance(engine, 0.2f);

            Assert.IsTrue(Has(DuelEventType.StrikeParried));
            Assert.IsFalse(Has(DuelEventType.StrikeHitPlayer));
            Assert.AreEqual(GameConfig.PlayerMaxHp, engine.PlayerHp, 0.001f);
            Assert.IsFalse(Has(DuelEventType.EnemyStunned), "one parry does not break the guard");
            Assert.AreEqual(GameConfig.EnemyGuardMax - GameConfig.GuardWearParry, engine.Front.Guard, 0.001f);
            Assert.AreEqual((int)Toward(side), Last(DuelEventType.StrikeParried).Detail);
            float counter = Slash15 * GameConfig.CounterDamageMultiplier;
            Assert.AreEqual(80f - Deflected - counter, engine.Front.Hp, 0.001f, "the swipe meets the blow, the counter lands");
            Assert.AreEqual(counter, Last(DuelEventType.CounterHit).Amount, 0.001f);
            Assert.AreEqual(1, Count<CounterLandedEvent>());
            Assert.AreEqual(GameConfig.EnergyGainCounter, engine.Energy, 0.001f);
            Assert.IsTrue(engine.CanAct, "the counter replaces the slash's recovery");
        }

        [Test]
        public void Parry_TooEarly_IsATradedHit_AndTheStrikeLands()
        {
            DuelEngine engine = Engine();
            AdvanceToBeforeImpact(engine, GameConfig.ParryWindowSeconds + 0.1f);
            engine.Slash(SlashDirection.Up);
            Advance(engine, 0.6f);

            Assert.IsFalse(Has(DuelEventType.StrikeParried));
            Assert.IsTrue(Last(DuelEventType.PlayerSlashHit).Flag, "landed while it wound up");
            Assert.AreEqual(Slash15 * GameConfig.TradeDamageFraction, Last(DuelEventType.PlayerSlashHit).Amount, 0.001f);
            Assert.IsTrue(Has(DuelEventType.StrikeHitPlayer));
            Assert.AreEqual(0, Count<CounterLandedEvent>());
        }

        [TestCase(SlashDirection.Left)]
        [TestCase(SlashDirection.Down)]
        public void Parry_InTheWrongDirection_TheStrikeLands(SlashDirection direction)
        {
            DuelEngine engine = Engine();   // the lunge is overhead: only up parries it
            AdvanceToBeforeImpact(engine, 0.15f);
            engine.Slash(direction);
            Advance(engine, 0.3f);

            Assert.IsFalse(Has(DuelEventType.StrikeParried));
            Assert.IsTrue(Has(DuelEventType.StrikeHitPlayer));
        }

        [Test]
        public void Parry_Late_CannotUndoTheHit()
        {
            DuelEngine engine = Engine();
            AdvanceUntil(engine, DuelEventType.StrikeHitPlayer);
            engine.Slash(SlashDirection.Up);
            Assert.IsFalse(Has(DuelEventType.PlayerSlashHit) || Has(DuelEventType.AttackDeflected), "reeling from the hit: the swipe waits");
            Advance(engine, GameConfig.PlayerHitStunSeconds + Step);
            Advance(engine, 0.2f);

            Assert.IsFalse(Has(DuelEventType.StrikeParried));
            Assert.AreEqual(GameConfig.PlayerMaxHp - 12f, engine.PlayerHp, 0.001f);
        }

        [Test]
        public void Parry_CannotStopAnUnblockableStrike()
        {
            var setup = Setup(Element.Water, SinglePhaseBoss(1200f, 35f, "MeteorPlunge"));
            setup.PlayerHp = 100f;
            DuelEngine engine = Start(setup);
            AdvanceToBeforeImpact(engine, 0.15f);
            engine.Slash(SlashDirection.Up);
            Advance(engine, 0.3f);

            Assert.IsFalse(Has(DuelEventType.StrikeParried));
            Assert.IsTrue(Has(DuelEventType.StrikeHitPlayer));
        }

        // ── Delayed strikes ───────────────────────────────────────────────────

        private DuelEngine Scaled(int rating, EnemyDefinition enemy = null, int playerLevel = 3)
        {
            DuelSetup setup = Setup(Element.Water);
            setup.Enemies.Clear();
            setup.ScaleToBuild = true;
            setup.PlayerLevel  = playerLevel;
            setup.PlayerMaxHp  = setup.PlayerHp = PlayerBuild.MaxHp(playerLevel);
            enemy ??= Wolf();
            int matchup = DifficultyScale.Matchup(enemy, setup.PlayerElement, setup.StrongAgainst, setup.WeakAgainst);
            setup.AddEnemy(enemy, playerLevel + rating - GameConfig.RatingEven - matchup, EnemyRank.Standard);
            DuelEngine engine = Start(setup);
            Assert.AreEqual(rating, engine.Enemies[0].Rating, "the helper must hit the rating it was asked for");
            return engine;
        }

        [Test]
        public void Engine_PutsTheMatchupIntoEachEnemysRating()
        {
            DuelSetup setup = Setup(Element.Water);
            setup.Enemies.Clear();
            setup.ScaleToBuild = true;
            setup.PlayerLevel  = 3;
            setup.StrongAgainst.Add(EnemyTag.Swift);
            EnemyDefinition wolf = Wolf();
            wolf.Tags = new[] { EnemyTag.Swift };
            setup.AddEnemy(wolf, 3, EnemyRank.Standard);
            setup.AddEnemy(Wolf(), 3, EnemyRank.Standard);
            DuelEngine engine = Start(setup);

            Assert.AreEqual(-2, engine.Enemies[0].Matchup, "opposite element −1 and strong form −2, kept at −2");
            Assert.AreEqual(2, engine.Enemies[0].Rating);
            Assert.AreEqual(-1, engine.Enemies[1].Matchup, "no tags: element only");
            Assert.AreEqual(3, engine.Enemies[1].Rating);
        }

        [Test]
        public void Engine_EnemyNumbersFollowTheRatingTheMatchupProduces()
        {
            DuelSetup easy = Setup(Element.Water);
            easy.Enemies.Clear();
            easy.ScaleToBuild = true;
            easy.PlayerLevel  = 3;
            easy.AddEnemy(Wolf(), 3, EnemyRank.Standard);
            DuelSetup hard = Setup(Element.Fire);
            hard.Enemies.Clear();
            hard.ScaleToBuild = true;
            hard.PlayerLevel  = 3;
            hard.AddEnemy(Wolf(), 3, EnemyRank.Standard);

            DuelEnemy water = Start(easy).Enemies[0], fire = Start(hard).Enemies[0];
            Assert.AreEqual(3, water.Rating);
            Assert.AreEqual(5, fire.Rating);
            Assert.AreEqual(DifficultyScale.EnemyMaxHp(Wolf(), 3, 3), water.MaxHp, 0.001f);
            Assert.AreEqual(DifficultyScale.EnemyMaxHp(Wolf(), 5, 3), fire.MaxHp, 0.001f);
        }

        /// <summary>A scaled wolf whose strikes barely hurt, so long observation runs never kill the player.</summary>
        private static EnemyDefinition Harmless(params string[] behaviours)
        {
            EnemyDefinition definition = Wolf(80f, 12f, behaviours);
            definition.DamageFactor = 0.01f;
            return definition;
        }

        private int DelayedWindups(DuelEngine engine, float seconds)
        {
            int delayed = 0;
            engine.OnEvent += e => { if (e.Type == DuelEventType.TelegraphStarted && engine.Enemies[e.Enemy].CurrentStrikeDelayed) delayed++; };
            for (float t = 0f; t < seconds; t += Step)
            {
                engine.SetBlock(true);   // survive; a held block is never fooled by a delay
                engine.Tick(Step);
            }
            return delayed;
        }

        [Test]
        public void DelayedStrikes_BeginAtRatingSix()
        {
            Assert.AreEqual(0, DelayedWindups(Scaled(GameConfig.DelayedStrikesFromRating - 1, Harmless()), 60f));
            Assert.Greater(DelayedWindups(Scaled(GameConfig.DelayedStrikesFromRating, Harmless()), 60f), 0);
        }

        [Test]
        public void DelayedStrike_HoldsAtTheTopOfItsWindup_AndBaitsAnEarlyParry()
        {
            DuelEngine engine = Scaled(GameConfig.DelayedStrikesFromRating, Harmless());
            int guard = 0;
            while (!(engine.Front.State == EnemyState.Telegraph && engine.Front.CurrentStrikeDelayed) && guard++ < 20000)
            {
                engine.SetBlock(true);
                engine.Tick(Step);
            }
            engine.SetBlock(false);
            Assert.IsTrue(engine.Front.CurrentStrikeDelayed, "no delayed strike in time");

            while (engine.Front.TelegraphProgress < 1f) engine.Tick(Step);
            Assert.Greater(engine.Front.SecondsToImpact, GameConfig.ParryWindowSeconds,
                           "the wind-up looks finished while the strike is still held back");
            _events.Clear();
            UntilFree(engine);
            engine.Slash(SlashDirection.Up);
            Advance(engine, GameConfig.DelayedStrikeExtraSeconds + 0.1f);

            Assert.IsFalse(Has(DuelEventType.StrikeParried));
            Assert.IsTrue(Has(DuelEventType.StrikeHitPlayer));
        }

        // ── Patterns ──────────────────────────────────────────────────────────

        private DuelEngine Opened()
        {
            DuelEngine engine = Engine(Element.Water, Wolf(hp: 1000f, attack: 0f));
            AdvanceToOpening(engine);
            _events.Clear();
            return engine;
        }

        [Test]
        public void Rend_ASlashItsOppositeAndTheFirstAgain_DoublesTheThird()
        {
            DuelEngine engine = Opened();
            Assert.AreEqual(Slash15, SlashFor(engine, SlashDirection.Left), 0.001f);
            Assert.AreEqual(Slash15, SlashFor(engine, SlashDirection.Right), 0.001f);
            Assert.IsFalse(Pattern(ComboPattern.Rend));
            Assert.AreEqual(Slash15 * GameConfig.RendDamageMultiplier, SlashFor(engine, SlashDirection.Left), 0.001f);
            Assert.IsTrue(Pattern(ComboPattern.Rend));
        }

        [Test]
        public void Read_TheSameSlashTwice_HalvesTheRepeat()
        {
            DuelEngine engine = Opened();
            SlashFor(engine, SlashDirection.Right);
            Assert.AreEqual(Slash15 * GameConfig.ReadDamageMultiplier, SlashFor(engine, SlashDirection.Right), 0.001f);
            Assert.IsTrue(Pattern(ComboPattern.Read));
        }

        [Test]
        public void Feint_TapTapSlash_TriplesTheSlashEnergy()
        {
            DuelEngine engine = Opened();
            float start = engine.Energy;
            engine.Jab();
            UntilFree(engine);
            engine.Jab();
            UntilFree(engine);
            engine.Slash(SlashDirection.Down);

            float expected = 2 * GameConfig.EnergyGainJab + GameConfig.EnergyGainSlash * GameConfig.FeintEnergyMultiplier;
            Assert.AreEqual(expected, engine.Energy - start, 0.001f);
            Assert.IsTrue(Pattern(ComboPattern.Feint));
        }

        [Test]
        public void Cleave_UpThenDown_HoldsTheEnemyOpenLonger_OncePerOpening()
        {
            DuelEngine engine = Opened();
            SlashFor(engine, SlashDirection.Up);
            UntilFree(engine);
            float before = engine.Front.OpeningTimeLeft;
            engine.Slash(SlashDirection.Down);
            Assert.AreEqual(before + GameConfig.CleaveExtraSeconds, engine.Front.OpeningTimeLeft, 0.001f);
            Assert.AreEqual(1, _events.FindAll(e => e.Type == DuelEventType.PatternTriggered && e.Detail == (int)ComboPattern.Cleave).Count);

            SlashFor(engine, SlashDirection.Up);
            UntilFree(engine);
            before = engine.Front.OpeningTimeLeft;
            engine.Slash(SlashDirection.Down);
            Assert.AreEqual(before, engine.Front.OpeningTimeLeft, 0.001f, "Cleave works once per opening");
            Assert.AreEqual(1, _events.FindAll(e => e.Type == DuelEventType.PatternTriggered && e.Detail == (int)ComboPattern.Cleave).Count);
        }

        [Test]
        public void UpDownUp_IsCleaveThenRend()
        {
            DuelEngine engine = Opened();
            SlashFor(engine, SlashDirection.Up);
            SlashFor(engine, SlashDirection.Down);
            Assert.IsTrue(Pattern(ComboPattern.Cleave));
            Assert.IsFalse(Pattern(ComboPattern.Rend));

            Assert.AreEqual(Slash15 * GameConfig.RendDamageMultiplier, SlashFor(engine, SlashDirection.Up), 0.001f);
            List<DuelEvent> patterns = _events.FindAll(e => e.Type == DuelEventType.PatternTriggered);
            Assert.AreEqual(2, patterns.Count, "no Read: the last two slashes differ");
            Assert.AreEqual((int)ComboPattern.Cleave, patterns[0].Detail);
            Assert.AreEqual((int)ComboPattern.Rend, patterns[1].Detail);
        }

        [Test]
        public void ClosingTheOpening_ClearsTheSequence()
        {
            DuelEngine engine = Engine(Element.Water, Wolf(hp: 1000f, attack: 0f));
            AdvanceToOpening(engine);
            SlashFor(engine, SlashDirection.Left);
            SlashFor(engine, SlashDirection.Right);
            AdvanceUntil(engine, DuelEventType.OpeningEnded);
            AdvanceToOpening(engine);

            Assert.AreEqual(Slash15, SlashFor(engine, SlashDirection.Left), 0.001f);
            Assert.IsFalse(Pattern(ComboPattern.Rend));
        }

        [Test]
        public void ACleanHitTaken_ClearsTheSequence()
        {
            // The front wolf opens after a blocked lunge; the second wolf's lunge lands during that opening.
            DuelEngine engine = Engine(Element.Water, Wolf(hp: 1000f, attack: 0f), Wolf(hp: 1000f, attack: 1f));
            AdvanceToOpening(engine);
            SlashFor(engine, SlashDirection.Left);
            SlashFor(engine, SlashDirection.Right);
            int guard = 0;
            while (!Has(DuelEventType.StrikeHitPlayer) && guard++ < 600) engine.Tick(Step);
            Assert.IsTrue(Has(DuelEventType.StrikeHitPlayer));
            Assert.IsTrue(engine.Front.IsOpen, "still inside the front wolf's opening");

            Assert.AreEqual(Slash15, SlashFor(engine, SlashDirection.Left), 0.001f);
            Assert.IsFalse(Pattern(ComboPattern.Rend));
        }

        // ── Spells ────────────────────────────────────────────────────────────

        [Test]
        public void Spells_UnlockByLevel()
        {
            DuelSetup setup = Setup(Element.Water, Dummy());
            setup.Spells.Add(Spell(10f, 1, Effect(SpellEffectType.Damage, 1f)));
            setup.Spells.Add(Spell(10f, 3, Effect(SpellEffectType.Damage, 1f)));
            setup.Spells.Add(Spell(10f, 5, Effect(SpellEffectType.Damage, 1f)));
            setup.PlayerLevel = 3;
            DuelEngine engine = Start(setup);
            FillEnergy(engine);

            Assert.AreEqual(3, engine.SpellCount);
            Assert.IsTrue(engine.IsSpellUnlocked(0));
            Assert.IsTrue(engine.IsSpellUnlocked(1));
            Assert.IsFalse(engine.IsSpellUnlocked(2));
            Assert.IsFalse(engine.CanCastSpell(2));
            Assert.IsFalse(engine.CastSpell(2));
            Assert.IsFalse(engine.CastSpell(3), "no such slot");
            Assert.IsTrue(engine.CastSpell(1));
        }

        [Test]
        public void Spell_NeedsEnergy_AndSpendsItsCost()
        {
            DuelSetup setup = Setup(Element.Water, Dummy());
            setup.Spells.Add(Spell(50f, 1, Effect(SpellEffectType.Damage, 1f)));
            DuelEngine engine = Start(setup);
            Assert.IsFalse(engine.CastSpell(0));

            FillEnergy(engine);
            Assert.IsTrue(engine.CastSpell(0));
            Assert.AreEqual(GameConfig.EnergyMax - 50f, engine.Energy, 0.001f);
            Assert.IsTrue(_events.Exists(e => e.Type == DuelEventType.SpellCast && e.Detail == 0 && !e.Flag));
        }

        [Test]
        public void Spell_CannotBeCastWhileBlocking_AndWaitsOutAHit()
        {
            DuelEngine engine = WithSpell(Effect(SpellEffectType.Damage, 1f));
            engine.SetBlock(true);
            Assert.IsFalse(engine.CastSpell(0));
            engine.SetBlock(false);

            AdvanceUntil(engine, DuelEventType.StrikeHitPlayer);
            Assert.IsTrue(engine.CastSpell(0), "kept");
            Assert.IsFalse(Has(DuelEventType.SpellCast), "reeling from a hit");
            Advance(engine, GameConfig.PlayerHitStunSeconds + Step);
            Assert.IsTrue(Has(DuelEventType.SpellCast));
        }

        [Test]
        public void Spell_AtFullEnergy_EmitsFullEnergyEvent()
        {
            DuelSetup setup = Setup(Element.Water, Dummy());
            setup.Spells.Add(Spell(50f, 1, Effect(SpellEffectType.Damage, 1f)));
            DuelEngine engine = Start(setup);
            FillEnergy(engine);

            engine.CastSpell(0);
            Assert.AreEqual(1, Count<AbilityUsedFullEnergyEvent>());
            Assert.AreEqual(0, Count<AbilityUsedLowEnergyEvent>());
        }

        [Test]
        public void Spell_LeavingEnergyLow_IsAnOrdinaryCast()
        {
            AssertCastSignals(energy: 60f, cost: 50f, expectedLow: 0);
        }

        [Test]
        public void Spell_CastWithLowEnergyInHand_EmitsLowEnergyEvent()
        {
            // Three Water dodges: exactly the 30 the rule allows.
            AssertCastSignals(energy: 3f * GameConfig.WaterDodgeEnergyGain, cost: 20f, expectedLow: 1);
        }

        private void AssertCastSignals(float energy, float cost, int expectedLow)
        {
            DuelSetup setup = Setup(Element.Water, Dummy());
            setup.Spells.Add(Spell(cost, 1, Effect(SpellEffectType.Damage, 1f)));
            DuelEngine engine = Start(setup);
            while (engine.Energy < energy)
            {
                if (engine.CanDodge) engine.Dodge(StrikeSide.Left);
                engine.Tick(Step);
            }
            Advance(engine, GameConfig.DodgeDurationSeconds);

            Assert.IsTrue(engine.CastSpell(0));
            Assert.AreEqual(expectedLow, Count<AbilityUsedLowEnergyEvent>());
            Assert.AreEqual(0, Count<AbilityUsedFullEnergyEvent>());
        }

        [Test]
        public void Damage_GoesThroughTheGuard_WithElementModifiers()
        {
            DuelEngine water = WithSpell(Effect(SpellEffectType.Damage, 2.5f), Dummy());
            Assert.IsTrue(water.Front.IsGuarding);
            Assert.IsTrue(water.CastSpell(0));
            Assert.AreEqual(2.5f * Slash15 * (1f + GameConfig.ElementalWeaknessMod), 5000f - water.Front.Hp, 0.001f);
            Assert.IsTrue(Has(DuelEventType.PlayerSpellHit));

            DuelSetup setup = Setup(Element.Fire, Dummy());
            setup.Spells.Add(Spell(GameConfig.EnergyGainDodge, 1, Effect(SpellEffectType.Damage, 2.5f)));
            DuelEngine fire = Start(setup);
            fire.Dodge(StrikeSide.Left);
            Advance(fire, GameConfig.DodgeDurationSeconds + Step);
            Assert.IsTrue(fire.CastSpell(0));
            Assert.AreEqual(2.5f * Slash15 * (1f + GameConfig.ElementalResistanceMod), 5000f - fire.Front.Hp, 0.001f);
        }

        [Test]
        public void Stun_OpensTheEnemy()
        {
            DuelEngine engine = WithSpell(Effect(SpellEffectType.Stun, seconds: 1.2f), Dummy());
            engine.CastSpell(0);

            Assert.AreEqual(EnemyState.Stunned, engine.Front.State);
            Assert.IsTrue(engine.Front.IsOpen);
            Assert.AreEqual(1.2f, Last(DuelEventType.OpeningStarted).Amount, 0.001f);
        }

        [Test]
        public void Slow_LengthensTheNextWindups()
        {
            DuelEngine engine = WithSpell(Effect(SpellEffectType.Slow, 0.5f, 4f));
            engine.CastSpell(0);
            AdvanceUntil(engine, DuelEventType.TelegraphStarted);
            Assert.AreEqual(0.60f * 1.5f, Last(DuelEventType.TelegraphStarted).Amount, 0.001f);
        }

        [Test]
        public void Heal_RestoresHealthOverTime()
        {
            DuelSetup setup = Setup(Element.Water, Dummy());
            setup.PlayerHp = 50f;
            setup.Spells.Add(Spell(GameConfig.WaterDodgeEnergyGain, 1, Effect(SpellEffectType.Heal, 0.2f, 3f)));
            DuelEngine engine = Start(setup);
            engine.Dodge(StrikeSide.Left);
            Advance(engine, GameConfig.DodgeDurationSeconds + Step);
            engine.CastSpell(0);

            Advance(engine, 1.5f);
            Assert.AreEqual(60f, engine.PlayerHp, 0.5f);
            Advance(engine, 2f);
            Assert.AreEqual(70f, engine.PlayerHp, 0.001f);
        }

        [Test]
        public void Shield_CutsTheNextHits()
        {
            DuelEngine engine = WithSpell(Effect(SpellEffectType.Shield, 0.7f, hits: 2));
            engine.CastSpell(0);
            var hits = new List<float>();
            engine.OnEvent += e => { if (e.Type == DuelEventType.StrikeHitPlayer) hits.Add(e.Amount); };
            for (int guard = 0; guard < 6000 && hits.Count < 3; guard++) engine.Tick(Step);

            Assert.AreEqual(12f * 0.3f, hits[0], 0.001f);
            Assert.AreEqual(12f * 0.3f, hits[1], 0.001f);
            Assert.AreEqual(12f, hits[2], 0.001f);
        }

        [Test]
        public void Reflect_ThrowsTheNextStrikeBack()
        {
            DuelEngine engine = WithSpell(Effect(SpellEffectType.Reflect, 2.3f, hits: 1));
            engine.CastSpell(0);
            AdvanceUntil(engine, DuelEventType.StrikeReflected);

            Assert.AreEqual(GameConfig.PlayerMaxHp, engine.PlayerHp, 0.001f);
            Assert.AreEqual(80f - 2.3f * Slash15 * (1f + GameConfig.ElementalWeaknessMod), engine.Front.Hp, 0.001f);
            AdvanceUntil(engine, DuelEventType.StrikeHitPlayer);
            Assert.AreEqual(1, CountOf(DuelEventType.StrikeReflected), "only one strike is reflected");
        }

        [Test]
        public void Haste_ShortensRecoveries()
        {
            DuelEngine engine = WithSpell(Effect(SpellEffectType.Haste, 0.4f, 5f), Dummy());
            engine.CastSpell(0);
            UntilFree(engine);
            engine.Jab();   // deflected: 0.45 s, hasted to 0.27 s
            Advance(engine, GameConfig.DeflectRecoverSeconds * 0.6f + Step * 2);

            Assert.IsTrue(engine.IsHasted);
            Assert.IsTrue(engine.CanAct);
        }

        [Test]
        public void Interrupt_CancelsAWindup_ButNotABossesUnlessItSaysSo()
        {
            DuelEngine engine = WithSpell(Effect(SpellEffectType.Interrupt));
            AdvanceToBeforeImpact(engine, 0.4f);
            Assert.IsTrue(engine.CastSpell(0));
            Assert.AreEqual(EnemyState.Idle, engine.Front.State);
            Assert.IsTrue(Has(DuelEventType.StrikeInterrupted));
            Advance(engine, 0.5f);
            Assert.IsFalse(Has(DuelEventType.StrikeHitPlayer));

            _events.Clear();
            DuelEngine boss = WithSpell(Effect(SpellEffectType.Interrupt), SinglePhaseBoss(1200f, 1f, "Lunge"));
            AdvanceToBeforeImpact(boss, 0.4f);
            boss.CastSpell(0);
            Assert.AreEqual(EnemyState.Telegraph, boss.Front.State);

            DuelEngine still = WithSpell(Effect(SpellEffectType.Interrupt, affectsBoss: true), SinglePhaseBoss(1200f, 1f, "Lunge"));
            AdvanceToBeforeImpact(still, 0.4f);
            still.CastSpell(0);
            Assert.AreEqual(EnemyState.Idle, still.Front.State);
        }

        [Test]
        public void Evade_PassesThroughTheStrikeInFlight()
        {
            DuelEngine engine = WithSpell(Effect(SpellEffectType.Evade, seconds: 0.5f));
            AdvanceToBeforeImpact(engine, 0.2f);
            engine.CastSpell(0);
            Advance(engine, 0.4f);

            Assert.IsTrue(_events.Exists(e => e.Type == DuelEventType.StrikeDodged && e.Flag));
            Assert.AreEqual(GameConfig.PlayerMaxHp, engine.PlayerHp, 0.001f);
        }

        [Test]
        public void ExtendOpening_LengthensTheNextOpening()
        {
            DuelEngine engine = WithSpell(Effect(SpellEffectType.ExtendOpening, 0.5f));
            engine.CastSpell(0);
            Assert.IsTrue(engine.NextOpeningExtended);
            UntilFree(engine);
            AdvanceToOpening(engine);

            Assert.AreEqual(GameConfig.OpeningAfterCleanChainSeconds * 1.5f, Last(DuelEventType.OpeningStarted).Amount, 0.001f);
            Assert.IsFalse(engine.NextOpeningExtended);
        }

        [Test]
        public void Empower_StrengthensTheNextSlashesThatLand()
        {
            DuelEngine engine = WithSpell(Effect(SpellEffectType.Empower, 0.5f, hits: 3), Wolf(hp: 1000f, attack: 0f));
            engine.CastSpell(0);
            UntilFree(engine);
            AdvanceToOpening(engine);

            float strong = Slash15 * 1.5f;
            Assert.AreEqual(strong, SlashFor(engine, SlashDirection.Left), 0.001f);
            Assert.AreEqual(strong, SlashFor(engine, SlashDirection.Right), 0.001f);
            Assert.AreEqual(strong, SlashFor(engine, SlashDirection.Down), 0.001f);
            Assert.AreEqual(Slash15, SlashFor(engine, SlashDirection.Up), 0.001f);
        }

        [Test]
        public void Ultimate_NeedsAForm_AndFullEnergy()
        {
            var ultimate = new SpellDefinition
            {
                Id = "water_ultimate", Name = "Ultimate", Element = Element.Water, Cost = 100f, IsUltimate = true,
                Effects = new[] { Effect(SpellEffectType.Stun, seconds: 1.5f), Effect(SpellEffectType.Damage, 5f) },
            };

            DuelSetup unevolved = Setup(Element.Water, Dummy());
            unevolved.Ultimate = ultimate;
            DuelEngine plain = Start(unevolved);
            FillEnergy(plain);
            Assert.IsFalse(plain.HasUltimate);
            Assert.IsFalse(plain.CastUltimate());

            DuelSetup evolved = Setup(Element.Water, Dummy());
            evolved.Ultimate   = ultimate;
            evolved.PlayerForm = "tidal";
            DuelEngine engine = Start(evolved);
            Assert.IsTrue(engine.HasUltimate);
            Assert.IsFalse(engine.CanCastUltimate);
            FillEnergy(engine);
            Assert.IsTrue(engine.CastUltimate());

            Assert.AreEqual(0f, engine.Energy, 0.001f);
            Assert.AreEqual(EnemyState.Stunned, engine.Front.State);
            Assert.AreEqual(5f * Slash15 * (1f + GameConfig.ElementalWeaknessMod), 5000f - engine.Front.Hp, 0.001f);
            Assert.IsTrue(_events.Exists(e => e.Type == DuelEventType.SpellCast && e.Flag && e.Detail == DuelEngine.UltimateSlot));
        }

        // ── Difficulty scale ──────────────────────────────────────────────────

        [TestCase(1)]
        [TestCase(3)]
        [TestCase(6)]
        public void SameLevelStandardEnemy_HasTheTablesHealthAndDamage(int level)
        {
            DuelEngine engine = Scaled(GameConfig.RatingEven, playerLevel: level);
            DuelEnemy wolf = engine.Front;
            Assert.AreEqual(4, wolf.Rating);

            float slash = Slash15 * (1f + GameConfig.SlashDamagePerLevel * (level - 1));
            float openings = GameConfig.OpeningsToKillByRating[3], hits = GameConfig.CleanHitsToKillByRating[3];
            Assert.AreEqual(openings * 4f * slash, wolf.MaxHp, 0.001f, "the table's openings of four slashes");
            Assert.AreEqual(wolf.MaxHp, wolf.Hp, 0.001f);

            AdvanceUntil(engine, DuelEventType.StrikeHitPlayer);
            float maxHp = 100f + 5f * (level - 1);
            Assert.AreEqual(maxHp / hits * GameConfig.DifficultyEnemyDamage, Last(DuelEventType.StrikeHitPlayer).Amount, 0.001f,
                            "the table's clean hits kill, times the difficulty dial");
        }

        [Test]
        public void Rating_ScalesWindups_AndChainLength()
        {
            DuelEngine engine = Scaled(7, Harmless());
            var windups = new List<float>();
            int longest = 0;
            engine.OnEvent += e =>
            {
                if (e.Type != DuelEventType.TelegraphStarted) return;
                windups.Add(e.Amount);
                longest = Math.Max(longest, engine.Front.ChainLength);
            };
            DelayedWindups(engine, 60f);

            Assert.AreEqual(0.60f * GameConfig.WindupScaleByRating[6], windups[0], 0.001f);
            Assert.AreEqual(3, longest, "a single lunge is repeated up to the rating's longest chain");
        }

        [Test]
        public void Rating_EvenEnemy_NeverChainsMoreThanTwo()
        {
            DuelEngine engine = Scaled(GameConfig.RatingEven, Harmless("SpiralBurst"));
            int longest = 0;
            engine.OnEvent += e => { if (e.Type == DuelEventType.TelegraphStarted) longest = Math.Max(longest, engine.Front.ChainLength); };
            DelayedWindups(engine, 30f);
            Assert.AreEqual(2, longest, "the three-strike burst is cut to two");
        }

        [Test]
        public void TempoFactor_QuickensWindups()
        {
            EnemyDefinition sprite = Wolf();
            sprite.TempoFactor = 1.2f;
            DuelEngine engine = Scaled(GameConfig.RatingEven, sprite);
            AdvanceUntil(engine, DuelEventType.TelegraphStarted);
            Assert.AreEqual(0.60f / 1.2f, Last(DuelEventType.TelegraphStarted).Amount, 0.001f);
        }

        [Test]
        public void HealthAndDamageFactors_ScaleTheTablesNumbers()
        {
            EnemyDefinition revenant = Wolf();
            revenant.HealthFactor = 1.4f;
            revenant.DamageFactor = 1.3f;
            DuelEngine engine = Scaled(GameConfig.RatingEven, revenant, playerLevel: 1);

            Assert.AreEqual(GameConfig.OpeningsToKillByRating[3] * 4f * Slash15 * 1.4f, engine.Front.MaxHp, 0.001f);
            AdvanceUntil(engine, DuelEventType.StrikeHitPlayer);
            Assert.AreEqual(100f / GameConfig.CleanHitsToKillByRating[3] * 1.3f * GameConfig.DifficultyEnemyDamage, Last(DuelEventType.StrikeHitPlayer).Amount, 0.001f);
        }

        [Test]
        public void Boss_HasTheBossHealthMultiplier()
        {
            DuelSetup setup = Setup(Element.Earth);   // neutral to Fire, so no matchup
            setup.Enemies.Clear();
            setup.ScaleToBuild = true;
            setup.PlayerLevel  = 6;
            setup.AddEnemy(Boss(), 6, EnemyRank.Boss);
            DuelEngine engine = Start(setup);

            Assert.AreEqual(7, engine.Front.Rating);
            float slash = Slash15 * (1f + 5 * GameConfig.SlashDamagePerLevel);
            Assert.AreEqual(GameConfig.OpeningsToKillByRating[6] * 4f * slash * GameConfig.BossHealthMultiplier,
                            engine.Front.MaxHp, 0.01f);
        }

        // ── Outcomes ──────────────────────────────────────────────────────────

        [Test]
        public void KillingEveryEnemy_Wins()
        {
            DuelEngine engine = Engine(Element.Water, Wolf(hp: 20f), Wolf(hp: 20f));
            Heavy(engine);
            Assert.AreEqual(1, engine.FrontIndex, "front should advance to the second wolf");
            UntilFree(engine);
            Heavy(engine);

            Assert.AreEqual(DuelOutcome.Won, engine.Outcome);
            Assert.AreEqual(2, engine.Result.KilledEnemyIds.Count);
        }

        [Test]
        public void WinningWithoutDodging_EmitsNoDodgeEvent()
        {
            DuelEngine engine = Engine(Element.Water, Wolf(hp: 20f));
            Heavy(engine);
            Assert.AreEqual(1, Count<CombatCompletedNoDodgeEvent>());
        }

        [Test]
        public void WinningAfterDodging_DoesNotEmitNoDodgeEvent()
        {
            DuelEngine engine = Engine(Element.Water, Wolf(hp: 20f));
            engine.Dodge(StrikeSide.Left);
            Advance(engine, GameConfig.DodgeDurationSeconds + Step * 2);
            Heavy(engine);

            Assert.AreEqual(DuelOutcome.Won, engine.Outcome);
            Assert.AreEqual(0, Count<CombatCompletedNoDodgeEvent>());
            Assert.AreEqual(1, Count<DodgeUsedEvent>());
        }

        [Test]
        public void DodgingAndTheAttackMix_AreJudgedOnce_WhenTheFightIsWon()
        {
            DuelEngine engine = Engine(Element.Water, Wolf(hp: 80f, attack: 0f));
            for (float t = 0f; t < 120f && engine.Outcome == DuelOutcome.Ongoing; t += Step)
            {
                if (engine.CanDodge) engine.Dodge(StrikeSide.Left);
                if (engine.Front.IsOpen) engine.Slash(SlashDirection.Left);
                engine.Tick(Step);
                if (engine.Outcome == DuelOutcome.Ongoing)
                    Assert.AreEqual(0, Count<DodgeUsedEvent>() + Count<LightMixEvent>(), "nothing is judged mid-fight");
            }

            Assert.AreEqual(DuelOutcome.Won, engine.Outcome);
            Assert.Greater(CountOf(DuelEventType.PlayerDodged), 1);
            Assert.Greater(CountOf(DuelEventType.PlayerSlashHit), 1);
            Assert.AreEqual(1, Count<DodgeUsedEvent>());
            Assert.AreEqual(1, Count<LightMixEvent>());
            Assert.AreEqual(0, Count<HeavyMixEvent>());
        }

        [Test]
        public void WinningWithHeavies_IsAHeavyFight_AndAnEvenMixIsNeither()
        {
            DuelEngine heavy = Engine(Element.Water, Wolf(hp: 20f));
            Heavy(heavy);
            Assert.AreEqual(1, Count<HeavyMixEvent>());
            Assert.AreEqual(0, Count<LightMixEvent>());

            _emitted.Clear();
            DuelEngine even = Engine(Element.Water, Wolf(hp: 40f));
            Heavy(even);   // staggers, which opens the enemy for the slash
            Advance(even, GameConfig.HeavyRecoverSeconds + Step);
            Assert.IsTrue(even.Slash(SlashDirection.Left));
            Assert.AreEqual(DuelOutcome.Won, even.Outcome);
            Assert.AreEqual(0, Count<HeavyMixEvent>() + Count<LightMixEvent>());
        }

        [Test]
        public void ALostFight_IsNotJudged()
        {
            DuelEngine engine = Engine(Element.Water, Wolf(hp: 5000f, attack: 30f));
            Assert.IsTrue(engine.Dodge(StrikeSide.Left));
            Advance(engine, 60f);

            Assert.AreEqual(DuelOutcome.Lost, engine.Outcome);
            Assert.AreEqual(0, Count<DodgeUsedEvent>() + Count<CombatCompletedNoDodgeEvent>());
            Assert.AreEqual(0, Count<LightMixEvent>() + Count<HeavyMixEvent>());
        }

        [Test]
        public void StandingStill_DiesReckless_AndEmitsExactlyOneDeathEvent()
        {
            DuelEngine engine = Engine(Element.Water, Wolf(hp: 5000f, attack: 30f));
            Advance(engine, 60f);

            Assert.AreEqual(DuelOutcome.Lost, engine.Outcome);
            Assert.AreEqual(PlayerDeathType.Reckless, engine.Result.DeathType);
            Assert.AreEqual("ash_wolf", engine.Result.KilledById);
            Assert.AreEqual(1, Count<DeathRecklessEvent>());
            Assert.AreEqual(0, Count<DeathOverwhelmedEvent>());
        }

        [Test]
        public void ThirdDeathToTheSameEnemy_IsPatternFailure()
        {
            DuelSetup setup = Setup(Element.Water, Wolf(hp: 5000f, attack: 30f));
            setup.Seed = 3;
            setup.PriorDeathsByEnemyId["ash_wolf"] = GameConfig.DeathPatternFailPriorDeaths;
            DuelEngine engine = Start(setup);
            Advance(engine, 60f);

            Assert.AreEqual(PlayerDeathType.PatternFail, engine.Result.DeathType);
            Assert.AreEqual(1, Count<DeathPatternFailEvent>());
        }

        [Test]
        public void DodgingOnce_ThenTakingCleanHits_IsNotReckless()
        {
            DuelEngine engine = Engine(Element.Water, Wolf(hp: 5000f, attack: 30f));
            Assert.IsTrue(engine.Dodge(StrikeSide.Left));
            Advance(engine, 60f);

            Assert.AreEqual(DuelOutcome.Lost, engine.Outcome);
            Assert.AreEqual(PlayerDeathType.Overwhelmed, engine.Result.DeathType);
            Assert.AreEqual(0, Count<DeathRecklessEvent>());
            Assert.AreEqual(1, Count<DeathOverwhelmedEvent>());
        }

        [Test]
        public void NothingHappensAfterTheDuelEnds()
        {
            DuelEngine engine = Engine(Element.Water, Wolf(hp: 20f));
            Heavy(engine);
            int emitted = _emitted.Count;

            engine.Jab();
            engine.Slash(SlashDirection.Left);
            engine.Dodge(StrikeSide.Left);
            Advance(engine, 5f);

            Assert.AreEqual(emitted, _emitted.Count);
            Assert.AreEqual(GameConfig.PlayerMaxHp, engine.PlayerHp, 0.001f);
        }

        // ── Attack id ─────────────────────────────────────────────────────────

        /// <summary>Records the striking enemy's attack id at every event of the given type.</summary>
        private static List<string> AttackIdsAt(DuelEngine engine, DuelEventType type)
        {
            var ids = new List<string>();
            engine.OnEvent += e => { if (e.Type == type) ids.Add(engine.Enemies[e.Enemy].CurrentAttackId); };
            return ids;
        }

        private static void AssertIds(List<string> actual, params string[] expected)
            => Assert.AreEqual(string.Join(",", expected), string.Join(",", actual));

        [Test]
        public void AttackId_IsSetThroughWindupAndStrike_AndClearedAfterTheChain()
        {
            DuelEngine engine = Engine(Element.Water, Wolf(80f, 12f, AttackLibrary.Lunge));
            List<string> atStrike = AttackIdsAt(engine, DuelEventType.StrikeHitPlayer);
            Assert.AreEqual("", engine.Front.CurrentAttackId, "guarding between chains");

            AdvanceToBeforeImpact(engine, 0.2f);
            Assert.AreEqual(AttackLibrary.Lunge, engine.Front.CurrentAttackId, "winding up");

            AdvanceUntil(engine, DuelEventType.OpeningStarted);
            AssertIds(atStrike, AttackLibrary.Lunge);
            Assert.AreEqual(EnemyState.Recover, engine.Front.State);
            Assert.AreEqual("", engine.Front.CurrentAttackId, "cleared once the chain ends");
        }

        [Test]
        public void AttackId_HoldsForEveryStrikeOfAChain()
        {
            DuelEngine engine = Engine(Element.Water, Wolf(80f, 1f, AttackLibrary.SlowCombo));
            List<string> atStrike = AttackIdsAt(engine, DuelEventType.StrikeHitPlayer);
            AdvanceUntil(engine, DuelEventType.OpeningStarted);

            AssertIds(atStrike, AttackLibrary.SlowCombo, AttackLibrary.SlowCombo);
        }

        [Test]
        public void AttackId_NamesTheUnblockablePlunge_SoTheScreenNeedNotInferIt()
        {
            var setup = Setup(Element.Water, SinglePhaseBoss(1200f, 35f, AttackLibrary.MeteorPlunge));
            setup.PlayerHp = 100f;
            DuelEngine engine = Start(setup);
            List<string> atStrike = AttackIdsAt(engine, DuelEventType.StrikeHitPlayer);

            AdvanceToBeforeImpact(engine, 0.2f);
            Assert.AreEqual(AttackLibrary.MeteorPlunge, engine.Front.CurrentAttackId);
            Assert.IsTrue(engine.Front.CurrentStrike.Unblockable);

            AdvanceUntil(engine, DuelEventType.StrikeHitPlayer);
            AssertIds(atStrike, AttackLibrary.MeteorPlunge);
        }

        [Test]
        public void AttackId_ClearsWhenTheWindupIsInterrupted()
        {
            DuelEngine engine = WithSpell(Effect(SpellEffectType.Interrupt));
            AdvanceToBeforeImpact(engine, 0.4f);
            Assert.AreEqual(AttackLibrary.Lunge, engine.Front.CurrentAttackId);

            Assert.IsTrue(engine.CastSpell(0));
            Assert.AreEqual("", engine.Front.CurrentAttackId);
        }

        [Test]
        public void AttackId_IsSetWhenTheStrikeIsParried_AndClearedWhenTheChainEnds()
        {
            DuelEngine engine = Engine(Element.Water, Wolf(80f, 12f, AttackLibrary.Lunge));
            List<string> atParry = AttackIdsAt(engine, DuelEventType.StrikeParried);
            AdvanceToBeforeImpact(engine, 0.15f);
            engine.Slash(SlashDirection.Up);
            AdvanceUntil(engine, DuelEventType.StrikeParried);

            AssertIds(atParry, AttackLibrary.Lunge);
            Assert.AreEqual(EnemyState.Recover, engine.Front.State);
            Assert.AreEqual("", engine.Front.CurrentAttackId);
        }

        // ── Boss ──────────────────────────────────────────────────────────────

        [Test]
        public void AshArmour_DeflectedHitsDoNotCount()
        {
            DuelEngine engine = Engine(Element.Water, Boss());
            engine.Jab();
            UntilFree(engine);
            engine.Slash(SlashDirection.Left);
            Assert.IsTrue(engine.Front.ArmourActive);
            Assert.AreEqual(2, CountOf(DuelEventType.AttackDeflected));
        }

        [Test]
        public void AshArmour_BreaksAfterThreeHitsLandedInOpenings()
        {
            DuelEngine engine = Engine(Element.Water, Boss());
            Assert.IsTrue(engine.Front.ArmourActive);
            AdvanceToOpening(engine);

            Assert.AreEqual(Slash15 * (1f - GameConfig.AshArmourReduction), SlashFor(engine, SlashDirection.Left), 0.001f);
            SlashFor(engine, SlashDirection.Down);
            Assert.IsTrue(engine.Front.ArmourActive);
            SlashFor(engine, SlashDirection.Right);
            Assert.IsFalse(engine.Front.ArmourActive);
            Assert.IsTrue(Has(DuelEventType.ArmourBroken));

            Assert.AreEqual(Slash15, SlashFor(engine, SlashDirection.Up), 0.001f);
        }

        [Test]
        public void AshArmour_ACleanHitRestartsTheCount()
        {
            DuelEngine engine = Engine(Element.Water, Boss());
            AdvanceToOpening(engine);
            SlashFor(engine, SlashDirection.Left);
            SlashFor(engine, SlashDirection.Right);
            AdvanceUntil(engine, DuelEventType.StrikeHitPlayer);   // the next slam lands clean
            int guard = 0;
            while (!engine.Front.IsOpen && guard++ < 2000) engine.Tick(Step);
            SlashFor(engine, SlashDirection.Down);

            Assert.IsTrue(engine.Front.ArmourActive, "the count restarted after the hit");
        }

        [Test]
        public void Boss_ChangesPhaseAtHealthThresholds_AndHitsHarder()
        {
            DuelEngine engine = Engine(Element.Water, Boss());
            DamageBossTo(engine, 0.59f);
            Assert.AreEqual(1, engine.Front.Phase);
            Assert.IsFalse(engine.Front.ArmourActive);

            _events.Clear();
            engine.SetBlock(false);
            float before = engine.PlayerHp;
            AdvanceUntil(engine, DuelEventType.StrikeHitPlayer);
            float expected = 35f * 1.5f * (1f + GameConfig.BossPhaseDamageBonus);
            Assert.AreEqual(expected, before - engine.PlayerHp, 0.01f);
        }

        [Test]
        public void MeteorPlunge_IgnoresBlock()
        {
            DuelEngine engine = Engine(Element.Water, Boss());
            DamageBossTo(engine, 0.29f);
            Assert.AreEqual(2, engine.Front.Phase);

            // A chain begun before the phase change still ends with its blockable strikes.
            engine.SetBlock(true);
            for (int i = 0; i < 2000 && !(engine.Front.State == EnemyState.Telegraph && engine.Front.CurrentStrike.Unblockable); i++)
                engine.Tick(Step);

            _events.Clear();
            for (int i = 0; i < 2000 && !Has(DuelEventType.StrikeHitPlayer) && !Has(DuelEventType.StrikeBlocked); i++)
            {
                engine.SetBlock(true);
                engine.Tick(Step);
            }

            Assert.IsTrue(Has(DuelEventType.StrikeHitPlayer), "an unblockable strike must land through a block");
            Assert.IsFalse(Has(DuelEventType.StrikeBlocked));
        }

        [Test]
        public void KillingTheBoss_EmitsBossKilledEvent()
        {
            DuelEngine engine = Engine(Element.Water, Boss());
            DamageBossTo(engine, 0f);

            Assert.AreEqual(DuelOutcome.Won, engine.Outcome);
            Assert.AreEqual(1, Count<BossKilledEvent>());
        }

        [Test]
        public void MeteorPlunge_NeverKillsThePlayer()
        {
            DuelSetup setup = Setup(Element.Water, SinglePhaseBoss(1200f, 35f, "MeteorPlunge"));
            setup.PlayerHp = 5f;
            DuelEngine engine = Start(setup);
            Advance(engine, 30f);

            Assert.GreaterOrEqual(CountOf(DuelEventType.StrikeHitPlayer), 2);
            Assert.AreEqual(DuelOutcome.Ongoing, engine.Outcome);
            Assert.AreEqual(GameConfig.UnblockableSurvivalHp, engine.PlayerHp, 0.001f);
        }

        [Test]
        public void Boss_DoesNotEnrage_EvenWhenItsPhaseListsBerserk()
        {
            DuelEngine engine = Engine(Element.Water, SinglePhaseBoss(100f, 0f, AttackLibrary.Berserk, "Lunge"));
            for (int guard = 0; guard < 40000 && engine.Front.HpFraction > GameConfig.EnrageHpFraction; guard++)
            {
                engine.Jab();
                engine.Tick(Step);
            }
            Assert.LessOrEqual(engine.Front.HpFraction, GameConfig.EnrageHpFraction);

            var times = new List<float>();
            engine.OnEvent += e => { if (e.Type == DuelEventType.TelegraphStarted) times.Add(engine.Time); };
            for (int guard = 0; guard < 20000 && times.Count < 2; guard++) engine.Tick(Step);
            Assert.AreEqual(2, times.Count);

            // Lunge wind-up, the brief opening after a clean hit, the calm gap.
            float calmGap  = GameConfig.EnemyAttackGapSeconds * (GameConfig.EnemyReferenceMoveSpeed / 3f);
            float expected = 0.60f + GameConfig.OpeningAfterHitChainSeconds + calmGap;
            Assert.AreEqual(expected, times[1] - times[0], 0.01f);
        }

        /// <summary>Perfect-blocks every blockable strike, dodges the rest and slashes into each stun.</summary>
        private void DamageBossTo(DuelEngine engine, float hpFraction)
        {
            var cycle = new[] { SlashDirection.Left, SlashDirection.Down, SlashDirection.Right, SlashDirection.Up };
            int next = 0;
            int guard = 0;
            while (engine.Outcome == DuelOutcome.Ongoing && engine.Front.HpFraction > hpFraction && guard++ < 200000)
            {
                DuelEnemy boss = engine.Front;
                bool striking = boss.State == EnemyState.Telegraph;
                engine.SetBlock(striking && !boss.CurrentStrike.Unblockable && boss.SecondsToImpact <= 0.1f);
                if (striking && boss.CurrentStrike.Unblockable && boss.SecondsToImpact <= 0.1f && engine.CanDodge)
                    engine.Dodge(StrikeSide.Left);
                if (boss.IsOpen && engine.CanAct) engine.Slash(cycle[next++ % cycle.Length]);
                engine.Tick(Step);
            }
        }

        // ── Step size ─────────────────────────────────────────────────────────

        private static void TickFor(DuelEngine engine, float step, float seconds)
        {
            for (float t = 0f; t < seconds; t += step) engine.Tick(step);
        }

        /// <summary>Ticks in steps of the given size, then lands exactly <paramref name="lead"/> seconds before impact.</summary>
        private static void TickToLead(DuelEngine engine, float step, float lead, int enemy = 0)
        {
            for (int guard = 0; guard < 20000; guard++)
            {
                if (engine.Enemies[enemy].State == EnemyState.Telegraph)
                {
                    float left = engine.Enemies[enemy].SecondsToImpact;
                    if (left - step < lead)
                    {
                        Assert.GreaterOrEqual(left, lead, "wind-up shorter than the lead");
                        engine.Tick(left - lead);
                        return;
                    }
                }
                engine.Tick(step);
            }
            Assert.IsTrue(false, "enemy never attacked");
        }

        [TestCase(1f / 60f)]
        [TestCase(0.04f)]
        [TestCase(0.05f)]
        public void Parry_JustInsideTheWindow_LandsAtAnyStepSize(float step)
        {
            DuelEngine engine = Engine();
            TickToLead(engine, step, GameConfig.ParryWindowSeconds - 0.01f);
            Assert.IsTrue(engine.Slash(SlashDirection.Up));
            TickFor(engine, step, 0.4f);

            Assert.IsTrue(Has(DuelEventType.StrikeParried));
            Assert.AreEqual(GameConfig.PlayerMaxHp, engine.PlayerHp, 0.001f);
        }

        [TestCase(1f / 60f)]
        [TestCase(0.04f)]
        [TestCase(0.05f)]
        public void Parry_JustOutsideTheWindow_FailsAtAnyStepSize(float step)
        {
            DuelEngine engine = Engine();
            TickToLead(engine, step, GameConfig.ParryWindowSeconds + 0.01f);
            Assert.IsTrue(engine.Slash(SlashDirection.Up));
            TickFor(engine, step, 0.4f);

            Assert.IsFalse(Has(DuelEventType.StrikeParried));
            Assert.IsTrue(Has(DuelEventType.StrikeHitPlayer));
        }

        [TestCase(1f / 60f)]
        [TestCase(0.05f)]
        public void BlockThatEngagesJustAfterImpact_DoesNotCatchTheStrike(float step)
        {
            DuelEngine engine = Engine(Element.Water, Wolf(hp: 1000f));
            // The first moment of the jab's recovery, which the guard cannot cut, ends 0.04 s after the impact.
            TickToLead(engine, step, GameConfig.AttackCommitSeconds - 0.04f);
            engine.Jab();
            engine.SetBlock(true);
            TickFor(engine, step, 0.5f);

            Assert.IsTrue(Has(DuelEventType.StrikeHitPlayer));
            Assert.IsFalse(Has(DuelEventType.StrikePerfectBlocked));
            Assert.IsFalse(Has(DuelEventType.StrikeBlocked));
        }

        [TestCase(1f / 60f)]
        [TestCase(0.04f)]
        public void BlockHeldThroughARecovery_StartsItsPerfectWindowWhenItEngages(float step)
        {
            DuelEngine engine = Engine(Element.Water, Wolf(1000f, 12f, "Charge"));   // a wind-up long enough for the lead
            // The block engages just outside the perfect window before impact.
            TickToLead(engine, step, GameConfig.AttackCommitSeconds + GameConfig.PerfectBlockWindow + 0.01f);
            engine.Jab();
            engine.SetBlock(true);
            TickFor(engine, step, 0.9f);

            Assert.IsTrue(Has(DuelEventType.StrikeBlocked));
            Assert.IsFalse(Has(DuelEventType.StrikePerfectBlocked));
        }

        private List<float> TelegraphTimes(float step, float seconds, int enemyIndex, params EnemyDefinition[] enemies)
        {
            DuelEngine engine = Engine(Element.Water, enemies);
            var times = new List<float>();
            engine.OnEvent += e =>
            {
                if (e.Type == DuelEventType.TelegraphStarted && e.Enemy == enemyIndex) times.Add(engine.Time);
            };
            TickFor(engine, step, seconds);
            return times;
        }

        [Test]
        public void EnemyPace_DoesNotDependOnStepSize()
        {
            List<float> fine   = TelegraphTimes(1f / 60f, 15f, 0, Wolf(hp: 1000f, attack: 0f));
            List<float> coarse = TelegraphTimes(0.05f,    15f, 0, Wolf(hp: 1000f, attack: 0f));

            Assert.GreaterOrEqual(fine.Count, 5);
            Assert.AreEqual(fine.Count, coarse.Count);
            for (int i = 0; i < fine.Count; i++)
                Assert.AreEqual(fine[i], coarse[i], 0.002f, $"wind-up {i} drifted");
        }

        // ── Packs ─────────────────────────────────────────────────────────────

        [Test]
        public void PackFight_FrontMovesToTheNextLivingEnemy_AndTakesThePlayersAttacks()
        {
            DuelEngine engine = Engine(Element.Water, Wolf(hp: 20f), Dummy(hp: 1000f));
            Heavy(engine);

            Assert.IsTrue(engine.Enemies[0].IsDead);
            Assert.AreEqual(1, engine.FrontIndex);
            Assert.IsTrue(_events.Exists(e => e.Type == DuelEventType.FrontChanged && e.Enemy == 1));

            UntilFree(engine);
            engine.Slash(SlashDirection.Left);
            Assert.AreEqual(1000f - Deflected, engine.Enemies[1].Hp, 0.001f, "the new front guards");
        }

        [Test]
        public void PackFight_ParryAgainstAnEnemyBehindTheFront_KnocksAsideAndHitsThatEnemy()
        {
            DuelEngine engine = Engine(Element.Water, Dummy(), Wolf());
            AdvanceToBeforeImpact(engine, 0.15f, enemy: 1);
            Assert.IsTrue(engine.Slash(SlashDirection.Up));
            Advance(engine, 0.25f);

            Assert.IsTrue(_events.Exists(e => e.Type == DuelEventType.StrikeParried && e.Enemy == 1));
            Assert.AreEqual(GameConfig.EnemyGuardMax - GameConfig.GuardWearParry, engine.Enemies[1].Guard, 0.001f);
            Assert.AreEqual(GameConfig.EnemyGuardMax - GameConfig.GuardWearSlash, engine.Enemies[0].Guard, 0.001f,
                            "the swipe itself met the front's guard");
            Assert.AreEqual(80f - Slash15 * GameConfig.CounterDamageMultiplier, engine.Enemies[1].Hp, 0.001f);
            Assert.AreEqual(5000f - Deflected, engine.Enemies[0].Hp, 0.001f, "the slash itself met the front's guard");
            Assert.AreEqual(GameConfig.PlayerMaxHp, engine.PlayerHp, 0.001f);
        }

        [Test]
        public void PackFight_PerfectBlockAgainstAnEnemyBehindTheFront_WearsThatEnemysGuard()
        {
            DuelEngine engine = Engine(Element.Water, Dummy(), Wolf());
            AdvanceToBeforeImpact(engine, 0.1f, enemy: 1);
            engine.SetBlock(true);
            Advance(engine, 0.2f);

            Assert.IsTrue(_events.Exists(e => e.Type == DuelEventType.StrikePerfectBlocked && e.Enemy == 1));
            Assert.AreEqual(GameConfig.EnemyGuardMax - GameConfig.GuardWearPerfectGuard, engine.Enemies[1].Guard, 0.001f);
            Assert.AreEqual(GameConfig.EnemyGuardMax, engine.Enemies[0].Guard, 0.001f);
            Assert.AreEqual(GameConfig.PlayerMaxHp, engine.PlayerHp, 0.001f);
        }

        [Test]
        public void PackFight_EachEnemyAttacksOnItsOwnTimer()
        {
            List<float> first  = TelegraphTimes(Step, 12f, 0, Wolf(hp: 1000f, attack: 0f), Wolf(hp: 1000f, attack: 0f));
            List<float> second = TelegraphTimes(Step, 12f, 1, Wolf(hp: 1000f, attack: 0f), Wolf(hp: 1000f, attack: 0f));

            Assert.GreaterOrEqual(first.Count, 3);
            Assert.GreaterOrEqual(second.Count, 3);
            Assert.AreEqual(GameConfig.PackAttackOffsetSeconds, second[0] - first[0], 0.002f);
        }

        [Test]
        public void PackFight_MembersAreMinions_OneRatingBelowAStandardEnemy()
        {
            DuelSetup setup = Setup(Element.Earth);   // neutral to Fire, so no matchup
            setup.Enemies.Clear();
            setup.ScaleToBuild = true;
            setup.Enemies.Add(Wolf());
            setup.Enemies.Add(Wolf());
            DuelEngine engine = Start(setup);

            foreach (DuelEnemy wolf in engine.Enemies)
            {
                Assert.AreEqual(EnemyRank.Minion, wolf.Rank);
                Assert.AreEqual(GameConfig.RatingEven - 1, wolf.Rating);
                Assert.AreEqual(GameConfig.OpeningsToKillByRating[2] * 4f * Slash15, wolf.MaxHp, 0.001f);
            }
        }

        [Test]
        public void PackFight_AnOpeningOnTheFrontLetsSlashesLand_WhileTheOtherGuards()
        {
            DuelEngine engine = Engine(Element.Water, Wolf(hp: 1000f, attack: 0f), Wolf(hp: 1000f, attack: 0f));
            AdvanceToOpening(engine);
            Assert.IsTrue(engine.Enemies[0].IsOpen);
            Assert.IsTrue(engine.Enemies[1].IsGuarding);
            Assert.AreEqual(Slash15, SlashFor(engine, SlashDirection.Left), 0.001f);
        }

        // ── Review fixes ──────────────────────────────────────────────────────

        private DuelEngine WithSpells(DuelSetup setup, params SpellEffect[][] spells)
        {
            for (int i = 0; i < spells.Length; i++)
            {
                SpellDefinition spell = Spell(1f, 1, spells[i]);
                spell.Id = "test_" + i;
                setup.Spells.Add(spell);
            }
            DuelEngine engine = Start(setup);
            FillEnergy(engine);
            return engine;
        }

        [Test]
        public void StunThatReplacesAStagger_StillLeavesTheStaggerImmunity()
        {
            DuelEngine engine = WithSpells(Setup(Element.Water, Dummy()), new[] { Effect(SpellEffectType.Stun, seconds: 1.5f) });
            Heavy(engine);
            Assert.AreEqual(EnemyState.Staggered, engine.Front.State);
            UntilFree(engine);
            Assert.IsTrue(engine.CastSpell(0));
            Assert.AreEqual(EnemyState.Stunned, engine.Front.State);

            int guard = 0;
            while (engine.Front.IsOpen && guard++ < 600) engine.Tick(Step);
            Assert.AreEqual(EnemyState.Idle, engine.Front.State);
            Assert.IsFalse(engine.Front.CanBeStaggered(engine.Time), "heavy, stun, heavy must not loop");
        }

        [Test]
        public void Faultline_IsNotUsedUpByAStunOnAnEnemyThatIsAlreadyOpen()
        {
            DuelEngine engine = WithSpells(Setup(Element.Water, Dummy()),
                new[] { Effect(SpellEffectType.ExtendOpening, 0.5f) }, new[] { Effect(SpellEffectType.Stun, seconds: 1.5f) });
            Assert.IsTrue(engine.CastSpell(1));
            UntilFree(engine);
            Assert.IsTrue(engine.CastSpell(0));
            UntilFree(engine);
            Assert.IsTrue(engine.Front.IsOpen, "still stunned from the first cast");
            Assert.IsTrue(engine.CastSpell(1));

            Assert.IsTrue(engine.NextOpeningExtended);
            Assert.AreEqual(1.5f, Last(DuelEventType.OpeningStarted).Amount, 0.001f, "the second stun is not lengthened");
        }

        [Test]
        public void Faultline_IsNotUsedUpByABackEnemyOpening()
        {
            DuelEngine engine = WithSpells(Setup(Element.Water, Dummy(), Wolf(attack: 1f)),
                new[] { Effect(SpellEffectType.ExtendOpening, 0.5f) });
            Assert.AreEqual(0, engine.FrontIndex);
            int wait = 0;
            while ((engine.Enemies[1].IsOpen || !engine.CanAct) && wait++ < 4000) engine.Tick(Step);
            Assert.IsTrue(engine.CastSpell(0));

            engine.SetBlock(true);
            int guard = 0;
            while (!engine.Enemies[1].IsOpen && guard++ < 4000) engine.Tick(Step);
            Assert.IsTrue(engine.Enemies[1].IsOpen, "the back wolf never opened");
            Assert.IsTrue(engine.NextOpeningExtended, "kept for the front enemy");
        }

        [Test]
        public void SpellStun_DoesNotStopABossWindup_ButItsDamageLands()
        {
            DuelEngine engine = WithSpells(Setup(Element.Water, SinglePhaseBoss(5000f, 1f, "HeavySlam")),
                new[] { Effect(SpellEffectType.Stun, seconds: 1.5f), Effect(SpellEffectType.Damage, 1f) });
            AdvanceToBeforeImpact(engine, 0.4f);
            float before = engine.Front.Hp;
            Assert.IsTrue(engine.CastSpell(0));

            Assert.AreEqual(EnemyState.Telegraph, engine.Front.State);
            Assert.IsFalse(Has(DuelEventType.EnemyStunned));
            Assert.Less(engine.Front.Hp, before);
        }

        [Test]
        public void SpellStun_StillStunsABossThatIsNotWindingUp()
        {
            DuelEngine engine = WithSpells(Setup(Element.Water, SinglePhaseBoss(5000f, 1f, "HeavySlam")),
                new[] { Effect(SpellEffectType.Stun, seconds: 1.5f) });
            int guard = 0;
            while ((engine.Front.State != EnemyState.Idle || !engine.CanAct) && guard++ < 4000) engine.Tick(Step);
            Assert.AreEqual(EnemyState.Idle, engine.Front.State);
            Assert.IsTrue(engine.CastSpell(0));
            Assert.AreEqual(EnemyState.Stunned, engine.Front.State);
        }

        [Test]
        public void Reflect_DoesNotThrowBackAnUnblockableStrike_NorGetUsedUp()
        {
            DuelEngine engine = WithSpells(Setup(Element.Water, SinglePhaseBoss(5000f, 1f, "MeteorPlunge")),
                new[] { Effect(SpellEffectType.Reflect, 2.3f, hits: 1) });
            Assert.IsTrue(engine.CastSpell(0));
            AdvanceUntil(engine, DuelEventType.StrikeHitPlayer);

            Assert.IsFalse(Has(DuelEventType.StrikeReflected));
            Assert.AreEqual(1, engine.ReflectHitsLeft);
        }

        [Test]
        public void HealOverTime_RaisesPlayerHealed_AFewTimes_ForTheWholeAmount()
        {
            DuelSetup setup = Setup(Element.Water, Dummy());
            setup.PlayerMaxHp = 100f;
            setup.PlayerHp    = 50f;
            DuelEngine engine = WithSpells(setup, new[] { Effect(SpellEffectType.Heal, 0.2f, seconds: 3f) });
            Assert.IsTrue(engine.CastSpell(0));
            Advance(engine, 3.5f);

            List<DuelEvent> heals = _events.FindAll(e => e.Type == DuelEventType.PlayerHealed);
            int expected = (int)Math.Round(0.2f / GameConfig.HealEventFraction);
            Assert.GreaterOrEqual(heals.Count, expected - 1);
            Assert.LessOrEqual(heals.Count, expected + 1, "a few pulses, not one per sub-step");
            float total = 0f;
            foreach (DuelEvent heal in heals) total += heal.Amount;
            Assert.AreEqual(20f, total, 0.01f);
            Assert.AreEqual(70f, engine.PlayerHp, 0.01f);
        }
    }
}
