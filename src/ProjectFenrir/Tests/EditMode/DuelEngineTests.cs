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

            _events.Clear();
            engine.SetBlock(true);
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
                Light(engine);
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
