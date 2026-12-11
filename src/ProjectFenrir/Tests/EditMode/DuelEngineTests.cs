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

        private List<BehaviorEvent> _emitted;
        private List<DuelEvent>     _events;

        [SetUp]
        public void SetUp()
        {
            _emitted = new List<BehaviorEvent>();
            _events  = new List<DuelEvent>();
        }

        // ── Builders ──────────────────────────────────────────────────────────

        private static EnemyDefinition Wolf(float hp = 80f, float attack = 12f) => new EnemyDefinition
        {
            Id = "ash_wolf", DisplayName = "Ash Wolf", Element = Element.Fire,
            MaxHealth = hp, BaseAttack = attack, MoveSpeed = 4.5f,
            Behaviours = new[] { "Patrol", "Chase", "Lunge" },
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

        private DuelEngine Engine(Element element = Element.Water, params EnemyDefinition[] enemies)
        {
            var setup = new DuelSetup { PlayerElement = element, Seed = 7 };
            setup.Enemies.AddRange(enemies.Length > 0 ? enemies : new[] { Wolf() });
            var engine = new DuelEngine(setup, _emitted.Add);
            engine.OnEvent += _events.Add;
            return engine;
        }

        private static void Advance(DuelEngine engine, float seconds)
        {
            for (float t = 0f; t < seconds; t += Step) engine.Tick(Step);
        }

        /// <summary>Ticks until the enemy starts a wind-up, then to the given time before impact.</summary>
        private void AdvanceToBeforeImpact(DuelEngine engine, float secondsBeforeImpact, int enemy = 0)
        {
            int guard = 0;
            while (engine.Enemies[enemy].State != EnemyState.Telegraph && guard++ < 2000) engine.Tick(Step);
            Assert.AreEqual(EnemyState.Telegraph, engine.Enemies[enemy].State, "enemy never attacked");

            float wait = engine.Enemies[enemy].CurrentStrike.TelegraphSeconds - secondsBeforeImpact;
            for (float t = Step; t < wait; t += Step) engine.Tick(Step);
        }

        private void AdvanceUntil(DuelEngine engine, DuelEventType type)
        {
            int guard = 0;
            while (!Has(type) && guard++ < 4000) engine.Tick(Step);
            Assert.IsTrue(Has(type), $"{type} never happened");
        }

        private bool Has(DuelEventType type) => _events.Exists(e => e.Type == type);
        private int  Count<T>() where T : BehaviorEvent => _emitted.FindAll(e => e is T).Count;

        private static void Light(DuelEngine engine)
        {
            engine.AttackPress();
            engine.AttackRelease();
        }

        private static void Heavy(DuelEngine engine)
        {
            engine.AttackPress();
            Advance(engine, GameConfig.HeavyAttackChargeSeconds + Step * 2);
            engine.AttackRelease();
        }

        // ── Player attacks ────────────────────────────────────────────────────

        [Test]
        public void QuickRelease_IsALightAttack()
        {
            DuelEngine engine = Engine();
            Light(engine);

            Assert.AreEqual(80f - GameConfig.LightAttackDamage, engine.Front.Hp, 0.001f);
            Assert.AreEqual(GameConfig.EnergyGainLightHit, engine.Energy, 0.001f);
            Assert.AreEqual(1, Count<LightAttackLandedEvent>());
            Assert.AreEqual(0, Count<HeavyAttackLandedEvent>());
        }

        [Test]
        public void HeldCharge_IsAHeavyAttack_AndStaggers()
        {
            DuelEngine engine = Engine();
            Heavy(engine);

            Assert.AreEqual(80f - GameConfig.HeavyAttackDamage, engine.Front.Hp, 0.001f);
            Assert.AreEqual(EnemyState.Staggered, engine.Front.State);
            Assert.AreEqual(1, Count<HeavyAttackLandedEvent>());
        }

        [Test]
        public void AttackDuringRecovery_IsIgnored()
        {
            DuelEngine engine = Engine();
            Light(engine);
            Light(engine);   // still recovering from the first

            Assert.AreEqual(1, Count<LightAttackLandedEvent>());
        }

        [Test]
        public void StaggerImmunity_PreventsStunLock()
        {
            DuelEngine engine = Engine(Element.Water, Wolf(hp: 1000f));
            Heavy(engine);
            Advance(engine, GameConfig.StaggerSeconds + Step * 2);
            Heavy(engine);   // lands inside the immunity window

            Assert.AreNotEqual(EnemyState.Staggered, engine.Front.State);
            Assert.AreEqual(1, _events.FindAll(e => e.Type == DuelEventType.EnemyStaggered).Count);
        }

        [Test]
        public void FirePlayer_LightAttackDealsBonusDamage()
        {
            DuelEngine engine = Engine(Element.Fire);
            Light(engine);

            float expected = GameConfig.LightAttackDamage * (1f + GameConfig.FireLightDamageBonus);
            Assert.AreEqual(80f - expected, engine.Front.Hp, 0.001f);
        }

        // ── Ability ───────────────────────────────────────────────────────────

        [Test]
        public void Ability_NeedsEnergy()
        {
            DuelEngine engine = Engine();
            Assert.IsFalse(engine.Ability());
            Assert.AreEqual(80f, engine.Front.Hp, 0.001f);
        }

        [Test]
        public void Ability_AppliesElementalWeaknessAndResistance()
        {
            DuelEngine water = Engine(Element.Water, Dummy());
            FillEnergy(water);
            float before = water.Front.Hp;
            Assert.IsTrue(water.Ability());
            Assert.AreEqual(GameConfig.AbilityDamage * 1.25f, before - water.Front.Hp, 0.001f);

            DuelEngine fire = Engine(Element.Fire, Dummy());
            FillEnergy(fire);
            before = fire.Front.Hp;
            Assert.IsTrue(fire.Ability());
            Assert.AreEqual(GameConfig.AbilityDamage * 0.75f, before - fire.Front.Hp, 0.001f);
        }

        [Test]
        public void Ability_AtFullEnergy_EmitsFullEnergyEvent()
        {
            DuelEngine engine = Engine(Element.Water, Dummy());
            FillEnergy(engine);
            Assert.AreEqual(GameConfig.EnergyMax, engine.Energy, 0.001f);

            engine.Ability();
            Assert.AreEqual(1, Count<AbilityUsedFullEnergyEvent>());
            Assert.AreEqual(0, Count<AbilityUsedLowEnergyEvent>());
        }

        [Test]
        public void Ability_LeavingEnergyLow_EmitsLowEnergyEvent()
        {
            DuelEngine engine = Engine(Element.Water, Dummy());
            while (engine.Energy < GameConfig.AbilityEnergyCost + 5f)
            {
                Light(engine);
                Advance(engine, GameConfig.LightRecoverSeconds + Step * 2);
            }

            Assert.IsTrue(engine.Ability());
            Assert.AreEqual(1, Count<AbilityUsedLowEnergyEvent>());
            Assert.AreEqual(0, Count<AbilityUsedFullEnergyEvent>());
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
            Assert.AreEqual(1, Count<DodgeUsedEvent>());
        }

        [Test]
        public void Dodge_TooEarly_StillGetsHitByACentreStrike()
        {
            DuelEngine engine = Engine();
            AdvanceToBeforeImpact(engine, 0.32f);   // past the 0.2 s invincibility, inside the 0.4 s dodge
            engine.Dodge(StrikeSide.Left);
            Advance(engine, 0.5f);

            Assert.IsTrue(Has(DuelEventType.StrikeHitPlayer));
        }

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
        public void Dodge_IntoASideStrike_OnlyProtectsDuringInvincibility()
        {
            DuelEngine engine = Engine(Element.Water, SideStriker());
            AdvanceToBeforeImpact(engine, 0.32f);
            engine.Dodge(engine.Front.CurrentStrike.Side);
            Advance(engine, 0.4f);

            Assert.IsTrue(Has(DuelEventType.StrikeHitPlayer));
        }

        private static EnemyDefinition SideStriker()
        {
            EnemyDefinition definition = Wolf(hp: 1000f);
            definition.Behaviours = new[] { "SlowCombo" };
            return definition;
        }

        [Test]
        public void Dodge_HasACooldown()
        {
            DuelEngine engine = Engine();
            Assert.IsTrue(engine.Dodge(StrikeSide.Left));
            Advance(engine, GameConfig.DodgeDurationSeconds + 0.1f);
            Assert.IsFalse(engine.Dodge(StrikeSide.Right), "still cooling down");

            Advance(engine, GameConfig.DodgeCooldownSeconds);
            Assert.IsTrue(engine.Dodge(StrikeSide.Right));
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
        public void BlockRaisedJustBeforeImpact_IsPerfect_AndStunsTheAttacker()
        {
            DuelEngine engine = Engine();
            AdvanceToBeforeImpact(engine, 0.1f);
            engine.SetBlock(true);
            Advance(engine, 0.2f);

            Assert.IsTrue(Has(DuelEventType.StrikePerfectBlocked));
            Assert.AreEqual(GameConfig.PlayerMaxHp, engine.PlayerHp, 0.001f);
            Assert.AreEqual(EnemyState.Stunned, engine.Front.State);
            Assert.AreEqual(1, Count<PerfectBlockEvent>());
            Assert.AreEqual(GameConfig.EnergyGainPerfectBlock, engine.Energy, 0.001f);
        }

        [Test]
        public void Counter_InsideWindow_NullifiesStunsAndDamages()
        {
            DuelEngine engine = Engine();
            AdvanceToBeforeImpact(engine, 0.15f);
            Assert.IsTrue(engine.Counter());
            Advance(engine, 0.25f);

            Assert.IsTrue(Has(DuelEventType.StrikeCountered));
            Assert.AreEqual(GameConfig.PlayerMaxHp, engine.PlayerHp, 0.001f);
            Assert.AreEqual(80f - GameConfig.CounterDamage, engine.Front.Hp, 0.001f);
            Assert.AreEqual(EnemyState.Stunned, engine.Front.State);
            Assert.AreEqual(1, Count<CounterLandedEvent>());
        }

        [Test]
        public void Counter_TooEarly_Whiffs()
        {
            DuelEngine engine = Engine();
            AdvanceToBeforeImpact(engine, 0.5f);
            engine.Counter();
            Advance(engine, 0.7f);

            Assert.IsFalse(Has(DuelEventType.StrikeCountered));
            Assert.IsTrue(Has(DuelEventType.StrikeHitPlayer));
            Assert.AreEqual(0, Count<CounterLandedEvent>());
        }

        // ── Outcomes ──────────────────────────────────────────────────────────

        [Test]
        public void KillingEveryEnemy_Wins()
        {
            DuelEngine engine = Engine(Element.Water, Wolf(hp: 20f), Wolf(hp: 20f));
            Heavy(engine);
            Assert.AreEqual(1, engine.FrontIndex, "front should advance to the second wolf");
            Advance(engine, GameConfig.HeavyRecoverSeconds + Step * 2);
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
            var setup = new DuelSetup { PlayerElement = Element.Water, Seed = 3 };
            setup.Enemies.Add(Wolf(hp: 5000f, attack: 30f));
            setup.PriorDeathsByEnemyId["ash_wolf"] = GameConfig.DeathPatternFailPriorDeaths;
            var engine = new DuelEngine(setup, _emitted.Add);
            Advance(engine, 60f);

            Assert.AreEqual(PlayerDeathType.PatternFail, engine.Result.DeathType);
            Assert.AreEqual(1, Count<DeathPatternFailEvent>());
        }

        [Test]
        public void NothingHappensAfterTheDuelEnds()
        {
            DuelEngine engine = Engine(Element.Water, Wolf(hp: 20f));
            Heavy(engine);
            int emitted = _emitted.Count;

            Light(engine);
            engine.Dodge(StrikeSide.Left);
            Advance(engine, 5f);

            Assert.AreEqual(emitted, _emitted.Count);
            Assert.AreEqual(GameConfig.PlayerMaxHp, engine.PlayerHp, 0.001f);
        }

        // ── Boss ──────────────────────────────────────────────────────────────

        [Test]
        public void AshArmour_ReducesDamage_UntilThreeCleanHits()
        {
            DuelEngine engine = Engine(Element.Water, Boss());
            Assert.IsTrue(engine.Front.ArmourActive);

            Light(engine);
            float armoured = GameConfig.LightAttackDamage * (1f - GameConfig.AshArmourReduction);
            Assert.AreEqual(1200f - armoured, engine.Front.Hp, 0.001f);

            for (int i = 0; i < 2; i++)
            {
                Advance(engine, GameConfig.LightRecoverSeconds + Step * 2);
                Light(engine);
            }
            Assert.IsFalse(engine.Front.ArmourActive);
            Assert.IsTrue(Has(DuelEventType.ArmourBroken));

            float before = engine.Front.Hp;
            Advance(engine, GameConfig.LightRecoverSeconds + Step * 2);
            Light(engine);
            Assert.AreEqual(GameConfig.LightAttackDamage, before - engine.Front.Hp, 0.001f);
        }

        [Test]
        public void TakingAHit_ResetsTheArmourCombo()
        {
            DuelEngine engine = Engine(Element.Water, Boss());
            Light(engine);
            Advance(engine, GameConfig.LightRecoverSeconds + Step * 2);
            Light(engine);
            AdvanceUntil(engine, DuelEventType.StrikeHitPlayer);
            Advance(engine, GameConfig.PlayerHitStunSeconds + Step * 2);
            Light(engine);

            Assert.IsTrue(engine.Front.ArmourActive, "combo should have restarted after the hit");
        }

        [Test]
        public void Boss_ChangesPhaseAtHealthThresholds_AndHitsHarder()
        {
            DuelEngine engine = Engine(Element.Water, Boss());
            DamageBossTo(engine, 0.59f);
            Assert.AreEqual(1, engine.Front.Phase);
            Assert.IsFalse(engine.Front.ArmourActive);

            _events.Clear();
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

            // A pattern begun before the phase change still ends with its blockable strikes.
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

        /// <summary>Whittles the boss down with light attacks, dodging nothing; the player has ample health for it.</summary>
        private void DamageBossTo(DuelEngine engine, float hpFraction)
        {
            int guard = 0;
            while (engine.Outcome == DuelOutcome.Ongoing && engine.Front.HpFraction > hpFraction && guard++ < 200000)
            {
                // Stop attacking ahead of a blockable strike, so the recovery is over before the block is needed.
                bool blockableIncoming = engine.Front.State == EnemyState.Telegraph
                                         && !engine.Front.CurrentStrike.Unblockable
                                         && engine.Front.TelegraphProgress > 0.6f;
                if (!blockableIncoming) Light(engine);
                engine.Tick(Step);
                // Perfect-block everything so the player survives the long fight.
                if (engine.Front.State == EnemyState.Telegraph && !engine.Front.CurrentStrike.Unblockable
                    && engine.Front.TelegraphProgress > 0.9f)
                    engine.SetBlock(true);
                else
                    engine.SetBlock(false);
                if (engine.Front.State == EnemyState.Telegraph && engine.Front.CurrentStrike.Unblockable
                    && engine.Front.TelegraphProgress > 0.95f && engine.CanDodge)
                    engine.Dodge(StrikeSide.Left);
            }
        }

        // ── Step size ─────────────────────────────────────────────────────────

        private static void TickFor(DuelEngine engine, float step, float seconds)
        {
            for (float t = 0f; t < seconds; t += step) engine.Tick(step);
        }

        private static float TimeToImpact(DuelEngine engine, int enemy)
        {
            DuelEnemy target = engine.Enemies[enemy];
            return (1f - target.TelegraphProgress) * target.CurrentStrike.TelegraphSeconds;
        }

        /// <summary>Ticks in steps of the given size, then lands exactly <paramref name="lead"/> seconds before impact.</summary>
        private static void TickToLead(DuelEngine engine, float step, float lead, int enemy = 0)
        {
            for (int guard = 0; guard < 20000; guard++)
            {
                if (engine.Enemies[enemy].State == EnemyState.Telegraph)
                {
                    float left = TimeToImpact(engine, enemy);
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
        public void Counter_PressedJustInsideTheWindow_LandsAtAnyStepSize(float step)
        {
            DuelEngine engine = Engine();
            TickToLead(engine, step, GameConfig.CounterWindowSeconds - 0.01f);
            Assert.IsTrue(engine.Counter());
            TickFor(engine, step, 0.4f);

            Assert.IsTrue(Has(DuelEventType.StrikeCountered));
            Assert.AreEqual(GameConfig.PlayerMaxHp, engine.PlayerHp, 0.001f);
        }

        [TestCase(1f / 60f)]
        [TestCase(0.05f)]
        public void BlockThatEngagesJustAfterImpact_DoesNotCatchTheStrike(float step)
        {
            DuelEngine engine = Engine(Element.Water, Wolf(hp: 1000f));
            // The light attack's recovery ends 0.04 s after the impact, with block already held.
            TickToLead(engine, step, GameConfig.LightRecoverSeconds - 0.04f);
            Light(engine);
            engine.SetBlock(true);
            TickFor(engine, step, 0.3f);

            Assert.IsTrue(Has(DuelEventType.StrikeHitPlayer));
            Assert.IsFalse(Has(DuelEventType.StrikePerfectBlocked));
            Assert.IsFalse(Has(DuelEventType.StrikeBlocked));
        }

        [TestCase(1f / 60f)]
        [TestCase(0.04f)]
        public void BlockHeldThroughARecovery_StartsItsPerfectWindowWhenTheRecoveryEnds(float step)
        {
            DuelEngine engine = Engine(Element.Water, Wolf(hp: 1000f));
            // The block engages just outside the perfect window before impact.
            TickToLead(engine, step, GameConfig.LightRecoverSeconds + GameConfig.PerfectBlockWindow + 0.01f);
            Light(engine);
            engine.SetBlock(true);
            TickFor(engine, step, 0.7f);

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

            Advance(engine, GameConfig.HeavyRecoverSeconds + Step * 2);
            Light(engine);
            Assert.AreEqual(1000f - GameConfig.LightAttackDamage, engine.Enemies[1].Hp, 0.001f);
        }

        [Test]
        public void PackFight_CounterAgainstAnEnemyBehindTheFront_StunsAndHitsThatEnemy()
        {
            DuelEngine engine = Engine(Element.Water, Dummy(), Wolf());
            AdvanceToBeforeImpact(engine, 0.15f, enemy: 1);
            Assert.IsTrue(engine.Counter());
            Advance(engine, 0.25f);

            Assert.IsTrue(_events.Exists(e => e.Type == DuelEventType.StrikeCountered && e.Enemy == 1));
            Assert.AreEqual(EnemyState.Stunned, engine.Enemies[1].State);
            Assert.AreEqual(80f - GameConfig.CounterDamage, engine.Enemies[1].Hp, 0.001f);
            Assert.AreEqual(5000f, engine.Enemies[0].Hp, 0.001f, "the front enemy is untouched");
            Assert.AreEqual(GameConfig.PlayerMaxHp, engine.PlayerHp, 0.001f);
        }

        [Test]
        public void PackFight_PerfectBlockAgainstAnEnemyBehindTheFront_StunsThatEnemy()
        {
            DuelEngine engine = Engine(Element.Water, Dummy(), Wolf());
            AdvanceToBeforeImpact(engine, 0.1f, enemy: 1);
            engine.SetBlock(true);
            Advance(engine, 0.2f);

            Assert.IsTrue(_events.Exists(e => e.Type == DuelEventType.StrikePerfectBlocked && e.Enemy == 1));
            Assert.AreEqual(EnemyState.Stunned, engine.Enemies[1].State);
            Assert.AreNotEqual(EnemyState.Stunned, engine.Enemies[0].State);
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

        // ── Boss rules in the slice ───────────────────────────────────────────

        private static EnemyDefinition SinglePhaseBoss(float hp, float attack, params string[] behaviours) => new EnemyDefinition
        {
            Id = "emberlord", DisplayName = "The Emberlord", Element = Element.Fire,
            MaxHealth = hp, BaseAttack = attack, MoveSpeed = 3f, IsBoss = true,
            Phases = new[] { new EnemyPhase { PhaseIndex = 0, HealthThreshold = 1.0f, Behaviours = behaviours } },
        };

        [Test]
        public void Boss_DoesNotEnrage_EvenWhenItsPhaseListsBerserk()
        {
            DuelEngine engine = Engine(Element.Water, SinglePhaseBoss(100f, 0f, AttackLibrary.Berserk, "Lunge"));
            for (int guard = 0; guard < 20000 && engine.Front.HpFraction > GameConfig.EnrageHpFraction; guard++)
            {
                Light(engine);
                engine.Tick(Step);
            }
            Assert.LessOrEqual(engine.Front.HpFraction, GameConfig.EnrageHpFraction);

            var times = new List<float>();
            engine.OnEvent += e => { if (e.Type == DuelEventType.TelegraphStarted) times.Add(engine.Time); };
            for (int guard = 0; guard < 20000 && times.Count < 2; guard++) engine.Tick(Step);
            Assert.AreEqual(2, times.Count);

            float calmGap = GameConfig.EnemyAttackGapSeconds * (GameConfig.EnemyReferenceMoveSpeed / 3f);
            float expected = 0.60f + GameConfig.EnemyStrikeRecoverSeconds + calmGap;   // Lunge wind-up, recovery, gap
            Assert.AreEqual(expected, times[1] - times[0], 0.01f);
        }

        [Test]
        public void MeteorPlunge_NeverKillsThePlayer()
        {
            var setup = new DuelSetup { PlayerElement = Element.Water, Seed = 7, PlayerHp = 5f };
            setup.Enemies.Add(SinglePhaseBoss(1200f, 35f, "MeteorPlunge"));
            var engine = new DuelEngine(setup, _emitted.Add);
            engine.OnEvent += _events.Add;
            Advance(engine, 30f);

            Assert.GreaterOrEqual(_events.FindAll(e => e.Type == DuelEventType.StrikeHitPlayer).Count, 2);
            Assert.AreEqual(DuelOutcome.Ongoing, engine.Outcome);
            Assert.AreEqual(GameConfig.UnblockableSurvivalHp, engine.PlayerHp, 0.001f);
        }

        // ── Death classification in a duel ────────────────────────────────────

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
        public void AttackCancel_DropsTheChargeWithoutAttacking()
        {
            DuelEngine engine = Engine(Element.Water, Dummy());
            float hpBefore = engine.Front.Hp;

            engine.AttackPress();
            Assert.IsTrue(engine.IsCharging);
            engine.AttackCancel();
            engine.AttackRelease();
            engine.Tick(0.1f);

            Assert.IsFalse(engine.IsCharging);
            Assert.AreEqual(hpBefore, engine.Front.Hp, 0.001f);
        }
    }
}
