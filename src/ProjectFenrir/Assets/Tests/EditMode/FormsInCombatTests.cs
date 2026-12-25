using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Runtime.CompilerServices;
using System.Threading.Tasks;
using NUnit.Framework;
using Fenrir.Config;
using Fenrir.Duel;
using Fenrir.Entities.Player;
using Fenrir.Evolution;
using Fenrir.Run;
using Fenrir.Save;
using Fenrir.Traits;

namespace Fenrir.Tests.EditMode
{
    /// <summary>COMBAT_MODEL.md §9: every form's passive and its changed spell.</summary>
    public class FormsInCombatTests
    {
        private const float Step = 1f / 60f;
        private const float Near = 0.001f;
        private const int   Level = 5;   // every spell unlocked

        private List<DuelEvent> _events;
        private SpellBook _book;

        [SetUp]
        public void SetUp()
        {
            _events = new List<DuelEvent>();
            _book   = SpellBook.Parse(File.ReadAllText(ConfigPath("Spells.json")));
        }

        private static string ConfigPath(string file, [CallerFilePath] string thisFile = "")
            => Path.Combine(Path.GetDirectoryName(thisFile), "..", "..", "StreamingAssets", "Config", file);

        // ── Builders ──────────────────────────────────────────────────────────

        /// <summary>Lightning is neither the same as nor the opposite of any Common element.</summary>
        private static EnemyDefinition Enemy(string behaviour = "Lunge", float attack = 10f) => new EnemyDefinition
        {
            Id = "enemy", DisplayName = "Enemy", Element = Element.Lightning,
            MaxHealth = 100000f, BaseAttack = attack, MoveSpeed = 4.5f, Behaviours = new[] { behaviour },
        };

        /// <summary>Guards for the whole test.</summary>
        private static EnemyDefinition Dummy()
        {
            EnemyDefinition enemy = Enemy();
            enemy.MoveSpeed = 0.01f;
            return enemy;
        }

        private static Element ElementOf(string form)
        {
            Assert.IsTrue(FormLibrary.TryGet(form, out FormLibrary.Form found), form);
            return found.Element;
        }

        /// <summary>A duel as this form ("" for unevolved, which needs the element) with its spells at cost 1.</summary>
        private DuelEngine Fight(string form, EnemyDefinition enemy, float hp = 100f, Element? element = null)
        {
            Element own = element ?? ElementOf(form);
            var setup = new DuelSetup
            {
                PlayerElement = own, PlayerLevel = Level, PlayerForm = form, PlayerHp = hp, PlayerMaxHp = 100f, Seed = 7,
            };
            setup.Enemies.Add(enemy);
            foreach (SpellDefinition spell in _book.ForElement(own, form))
            {
                spell.Cost = 1f;   // the real costs are checked on the file
                setup.Spells.Add(spell);
            }
            var engine = new DuelEngine(setup, null);
            engine.OnEvent += _events.Add;
            return engine;
        }

        // ── Driving ───────────────────────────────────────────────────────────

        private static void Advance(DuelEngine engine, float seconds)
        {
            for (float t = 0f; t < seconds; t += Step) engine.Tick(Step);
        }

        private bool Has(DuelEventType type) => _events.Exists(e => e.Type == type);
        private int  CountOf(DuelEventType type) => _events.FindAll(e => e.Type == type).Count;
        private DuelEvent Last(DuelEventType type) => _events.FindLast(e => e.Type == type);

        private void Until(DuelEngine engine, DuelEventType type)
        {
            int before = CountOf(type);
            for (int guard = 0; guard < 6000 && CountOf(type) == before; guard++) engine.Tick(Step);
            Assert.Greater(CountOf(type), before, $"{type} never happened");
        }

        private static void ToImpact(DuelEngine engine, float before)
        {
            for (int guard = 0; guard < 6000 && engine.Front.State != EnemyState.Telegraph; guard++) engine.Tick(Step);
            while (engine.Front.SecondsToImpact - Step >= before) engine.Tick(Step);
        }

        private static void UntilFree(DuelEngine engine)
        {
            for (int guard = 0; guard < 600 && !engine.CanAct; guard++) engine.Tick(Step);
        }

        private float Slash(DuelEngine engine, SlashDirection direction)
        {
            UntilFree(engine);
            Assert.IsTrue(engine.Slash(direction), "slash refused");
            return Last(DuelEventType.PlayerSlashHit).Amount / engine.SlashDamage;
        }

        private static void Heavy(DuelEngine engine)
        {
            UntilFree(engine);
            engine.AttackPress();
            Advance(engine, GameConfig.HeavyAttackChargeSeconds + Step * 2);
            engine.AttackRelease();
        }

        private static void PerfectBlock(DuelEngine engine)
        {
            ToImpact(engine, 0.1f);
            engine.SetBlock(true);
            Advance(engine, 0.12f);
            engine.SetBlock(false);
        }

        private static void Block(DuelEngine engine)
        {
            ToImpact(engine, 0.4f);
            engine.SetBlock(true);
            Advance(engine, 0.42f);
            engine.SetBlock(false);
        }

        private static void Parry(DuelEngine engine)   // the lunge is overhead
        {
            ToImpact(engine, 0.15f);
            Assert.IsTrue(engine.Slash(SlashDirection.Up));
            Advance(engine, 0.2f);
        }

        /// <summary>Earns a little energy and casts the slot; the enemy must still be guarding.</summary>
        private void Cast(DuelEngine engine, int slot)
        {
            engine.Dodge(StrikeSide.Left);
            Advance(engine, GameConfig.DodgeDurationSeconds + Step);
            _events.Clear();
            Assert.IsTrue(engine.CastSpell(slot), "cast refused");
        }

        private static float FireSlash => 1f + GameConfig.FireLightDamageBonus;

        // ── The table ─────────────────────────────────────────────────────────

        [Test]
        public void EveryForm_HasTraitsAndOneChangedSpell_InADifferentSlotPerElement()
        {
            CollectionEqual(FormLibrary.AllIds, FormTraits.FormIds);
            Assert.AreEqual(12, _book.FormSpellCount);
            foreach (Element element in new[] { Element.Fire, Element.Water, Element.Earth, Element.Air })
            {
                var slots = new HashSet<int>();
                foreach (string form in FormLibrary.IdsFor(element))
                {
                    SpellDefinition changed = _book.FormSpell(form);
                    Assert.IsNotNull(changed, form);
                    Assert.AreEqual(element, changed.Element, form);
                    Assert.AreNotEqual(FormTraits.None, FormTraits.For(form), form);

                    List<SpellDefinition> plain = _book.ForElement(element), evolved = _book.ForElement(element, form);
                    Assert.AreEqual(3, evolved.Count, form);
                    int slot = evolved.IndexOf(changed);
                    Assert.IsTrue(slots.Add(slot), $"{form} changes a slot another {element} form changes");
                    for (int i = 0; i < 3; i++)
                        if (i != slot) Assert.AreEqual(plain[i], evolved[i], $"{form}, slot {i}");
                    Assert.AreEqual(plain[slot].Name, changed.Name, form);
                }
            }
        }

        private static void CollectionEqual(IEnumerable<string> expected, IEnumerable<string> actual)
            => Assert.AreEqual(string.Join(",", expected.OrderBy(x => x, StringComparer.Ordinal)),
                               string.Join(",", actual.OrderBy(x => x, StringComparer.Ordinal)));

        [Test]
        public void UnevolvedOrUnknownForm_ChangesNothing()
        {
            Assert.AreEqual(FormTraits.None, FormTraits.For(""));
            Assert.AreEqual(FormTraits.None, FormTraits.For(null));
            Assert.AreEqual(FormTraits.None, FormTraits.For("nobody"));
            Assert.AreEqual(_book.ForElement(Element.Fire)[0], _book.ForElement(Element.Fire, "nobody")[0]);
        }

        [TestCase("inferno", 50f, 0f)]
        [TestCase("phoenix_flame", 10f, 0.15f)]
        [TestCase("plasma", 40f, 0f)]
        [TestCase("abyssal_current", 60f, 0f)]
        [TestCase("tidal_wrath", 50f, 0f)]
        [TestCase("mirror_surface", 50f, 0f)]
        [TestCase("bedrock", 50f, 0f)]
        [TestCase("verdant_growth", 60f, 0f)]
        [TestCase("seismic", 60f, 0f)]
        [TestCase("galeform", 40f, 0f)]
        [TestCase("tempest", 40f, 0f)]
        [TestCase("whisper", 50f, 0f)]
        public void ChangedSpell_CostsWhatTheTableSays(string form, float energy, float health)
        {
            Assert.AreEqual(energy, _book.FormSpell(form).Cost, Near);
            Assert.AreEqual(health, _book.FormSpell(form).HealthCost, Near);
        }

        private sealed class MemorySave : ISaveManager
        {
            public SaveData Current { get; } = new SaveData();
            public bool IsDirty { get; private set; }
            public void MarkDirty() => IsDirty = true;
            public Task SaveAsync() => Task.CompletedTask;
            public Task<bool> LoadAsync() => Task.FromResult(false);
        }

        [Test]
        public void ARun_GivesTheDuelTheFormsSpell()
        {
            var save = new MemorySave();
            save.Current.Character.CurrentElement = Element.Fire;
            var traits = new TraitAccumulator(save.Current.Character.Traits, new TraitWeightsConfig(),
                                              new EvolutionChecker(new EvolutionSignaturesConfig()));
            var run = new RunController(save, traits, EnemyRoster.Parse(File.ReadAllText(ConfigPath("EnemyDefinitions.json"))),
                                        traits.Process, spells: _book);
            run.StartNewRun(seed: 3);
            var node = new RunNode { EnemyIds = new[] { RunPath.WolfId } };

            Assert.AreEqual("kindle", run.BuildDuel(node).Spells[1].Id);
            save.Current.Character.CurrentEvolution = "phoenix_flame";
            Assert.AreEqual("kindle_phoenix_flame", run.BuildDuel(node).Spells[1].Id);
        }

        // ── Fire ──────────────────────────────────────────────────────────────

        [Test]
        public void Inferno_TheThirdSlashInAnOpeningOnwardDealsMore_AndJabsDoNotCount()
        {
            DuelEngine engine = Fight("inferno", Enemy());
            PerfectBlock(engine);
            engine.Jab();
            Assert.AreEqual(FireSlash, Slash(engine, SlashDirection.Left), Near);
            Assert.AreEqual(FireSlash, Slash(engine, SlashDirection.Up), Near);
            float late = FireSlash * (1f + GameConfig.InfernoLateSlashBonus);
            Assert.AreEqual(late, Slash(engine, SlashDirection.Right), Near);

            PerfectBlock(engine);
            Assert.AreEqual(FireSlash, Slash(engine, SlashDirection.Left), Near, "a new opening starts the count again");
        }

        [Test]
        public void Inferno_FireSurge_HitsHarderAndDoesNotStopAWindup()
        {
            DuelEngine engine = Fight("inferno", Enemy("Charge"));
            Cast(engine, 0);
            Assert.AreEqual(3.5f, Last(DuelEventType.PlayerSpellHit).Amount / engine.SlashDamage, Near);

            Until(engine, DuelEventType.TelegraphStarted);
            UntilFree(engine);
            Assert.IsTrue(engine.CastSpell(0));
            Assert.IsFalse(Has(DuelEventType.StrikeInterrupted));
            Assert.AreEqual(EnemyState.Telegraph, engine.Front.State);
        }

        [Test]
        public void PhoenixFlame_HealsOnHitsThatLand_OnlyWhileLow()
        {
            DuelEngine engine = Fight("phoenix_flame", Enemy(), hp: 20f);
            engine.Slash(SlashDirection.Left);
            Assert.AreEqual(20f, engine.PlayerHp, Near, "a deflected attack heals nothing");

            PerfectBlock(engine);
            engine.Jab();
            Assert.AreEqual(23f, engine.PlayerHp, Near);
            Slash(engine, SlashDirection.Left);
            Assert.AreEqual(26f, engine.PlayerHp, Near);
            Slash(engine, SlashDirection.Up);
            Assert.AreEqual(26f, engine.PlayerHp, Near, "a quarter or more: no heal");
        }

        [Test]
        public void PhoenixFlame_AHeavyHealsTwiceAsMuch_ACounterHitLikeASlash()
        {
            DuelEngine heavy = Fight("phoenix_flame", Dummy(), hp: 10f);
            Heavy(heavy);
            Assert.AreEqual(10f + 100f * GameConfig.PhoenixHeavyHeal, heavy.PlayerHp, Near);

            DuelEngine counter = Fight("phoenix_flame", Enemy(), hp: 10f);
            Parry(counter);
            Assert.AreEqual(10f + 100f * GameConfig.PhoenixHitHeal, counter.PlayerHp, Near);
        }

        [Test]
        public void PhoenixFlame_HealFromTheKillingBlow_IsKeptAfterTheFight()
        {
            EnemyDefinition weak = Dummy();
            weak.MaxHealth = 1f;
            DuelEngine engine = Fight("phoenix_flame", weak, hp: 10f);
            Heavy(engine);
            Assert.AreEqual(DuelOutcome.Won, engine.Outcome);
            Assert.AreEqual(16f, engine.Result.PlayerHp, Near);
        }

        [Test]
        public void PhoenixFlame_Kindle_CostsHealthAndEmpowersFourSlashes()
        {
            DuelEngine engine = Fight("phoenix_flame", Dummy());
            Cast(engine, 1);
            Assert.AreEqual(85f, engine.PlayerHp, Near);
            Assert.AreEqual(4, engine.EmpoweredSlashesLeft);
        }

        [TestCase(10f)]
        [TestCase(1f)]
        [TestCase(0.5f)]
        public void PhoenixFlame_Kindle_NeverTakesThePlayerBelowOneHealth(float hp)
        {
            DuelEngine engine = Fight("phoenix_flame", Dummy(), hp: hp);
            Cast(engine, 1);
            Assert.AreEqual(Math.Min(1f, hp), engine.PlayerHp, Near);
            Assert.AreEqual(DuelOutcome.Ongoing, engine.Outcome);
        }

        [Test]
        public void Plasma_RendCleaveAndFeintGiveEnergy_ReadDoesNot()
        {
            float Gain(string form, params SlashDirection[] slashes)
            {
                DuelEngine engine = Fight(form, Enemy(), element: Element.Fire);
                PerfectBlock(engine);
                float before = engine.Energy;
                foreach (SlashDirection slash in slashes) Slash(engine, slash);
                return engine.Energy - before;
            }
            SlashDirection up = SlashDirection.Up, down = SlashDirection.Down, left = SlashDirection.Left, right = SlashDirection.Right;

            Assert.AreEqual(Gain("", up, down) + 10f, Gain("plasma", up, down), Near, "Cleave");
            Assert.AreEqual(Gain("", left, right, left) + 10f, Gain("plasma", left, right, left), Near, "Rend");
            Assert.AreEqual(Gain("", left, left), Gain("plasma", left, left), Near, "Read");
        }

        [Test]
        public void Plasma_FeintGivesEnergy()
        {
            DuelEngine engine = Fight("plasma", Enemy());
            PerfectBlock(engine);
            engine.Jab(); UntilFree(engine); engine.Jab();
            float before = engine.Energy;
            Slash(engine, SlashDirection.Left);
            Assert.AreEqual(GameConfig.EnergyGainSlash * GameConfig.FeintEnergyMultiplier + GameConfig.PlasmaPatternEnergy,
                            engine.Energy - before, Near);
        }

        [Test]
        public void Plasma_Backdraft_ThrowsBackTwoStrikes()
        {
            DuelEngine engine = Fight("plasma", Enemy());
            Cast(engine, 2);
            Until(engine, DuelEventType.StrikeReflected);
            Assert.AreEqual(1.4f, Last(DuelEventType.StrikeReflected).Amount / engine.SlashDamage, Near);
            Until(engine, DuelEventType.StrikeReflected);
            Assert.AreEqual(100f, engine.PlayerHp, Near);
            Until(engine, DuelEventType.StrikeHitPlayer);
            Assert.AreEqual(2, CountOf(DuelEventType.StrikeReflected));
        }

        // ── Water ─────────────────────────────────────────────────────────────

        [Test]
        public void AbyssalCurrent_WindupsAreLonger_UntilTheGuardIsStruck_AndAgainAfterTheNextOpening()
        {
            const float lunge = 0.60f;
            float slowed = lunge * (1f + GameConfig.AbyssalPatienceSlow);
            DuelEngine engine = Fight("abyssal_current", Enemy(attack: 0f));

            Until(engine, DuelEventType.TelegraphStarted);
            Assert.AreEqual(slowed, Last(DuelEventType.TelegraphStarted).Amount, Near);

            Until(engine, DuelEventType.OpeningEnded);
            UntilFree(engine);
            engine.Jab();
            Assert.IsTrue(Has(DuelEventType.AttackDeflected));
            Until(engine, DuelEventType.TelegraphStarted);
            Assert.AreEqual(lunge, Last(DuelEventType.TelegraphStarted).Amount, Near);

            Until(engine, DuelEventType.TelegraphStarted);
            Assert.AreEqual(slowed, Last(DuelEventType.TelegraphStarted).Amount, Near, "an opening since: patient again");
        }

        [Test]
        public void AbyssalCurrent_Undertow_StunsForTwoSeconds()
        {
            DuelEngine engine = Fight("abyssal_current", Dummy());
            Cast(engine, 2);
            Assert.AreEqual(2f, Last(DuelEventType.OpeningStarted).Amount, Near);
        }

        [Test]
        public void TidalWrath_SlashesGrowWithTheEnergyBar()
        {
            DuelEngine engine = Fight("tidal_wrath", Enemy());
            PerfectBlock(engine);
            float energy = engine.Energy;
            Assert.Greater(energy, 0f);
            Assert.AreEqual(1f + GameConfig.TidalFullEnergySlashBonus * energy / GameConfig.EnergyMax,
                            Slash(engine, SlashDirection.Left), Near);
        }

        [Test]
        public void TidalWrath_WaterJet_KnocksTheEnemyOpen_AndDoesNotSlowIt()
        {
            DuelEngine engine = Fight("tidal_wrath", Dummy());
            Cast(engine, 0);
            Assert.AreEqual(1.5f, Last(DuelEventType.PlayerSpellHit).Amount / engine.SlashDamage, Near);
            Assert.AreEqual(EnemyState.Stunned, engine.Front.State);
            Assert.AreEqual(0.6f, Last(DuelEventType.OpeningStarted).Amount, Near);

            DuelEngine attacked = Fight("tidal_wrath", Enemy());
            Cast(attacked, 0);
            Until(attacked, DuelEventType.TelegraphStarted);
            Assert.AreEqual(0.60f, Last(DuelEventType.TelegraphStarted).Amount, Near);
        }

        [Test]
        public void AShortStun_NeverCutsAnOpeningShort()
        {
            DuelEngine engine = Fight("tidal_wrath", Enemy());
            PerfectBlock(engine);
            float left = engine.Front.OpeningTimeLeft;
            Assert.Greater(left, 1f);
            Assert.IsTrue(engine.CastSpell(0));
            Assert.AreEqual(left, engine.Front.OpeningTimeLeft, Near);
        }

        [Test]
        public void MirrorSurface_APerfectBlockThrowsTheStrikeBack()
        {
            DuelEngine engine = Fight("mirror_surface", Enemy());
            PerfectBlock(engine);
            Assert.AreEqual(GameConfig.MirrorPerfectBlockThrow, Last(DuelEventType.StrikeReflected).Amount / engine.SlashDamage, Near);
            Assert.AreEqual(GameConfig.EnemyGuardMax - GameConfig.GuardWearPerfectGuard, engine.Front.Guard, Near);
            Assert.AreEqual(100f, engine.PlayerHp, Near);
        }

        [Test]
        public void MirrorSurface_AnOrdinaryBlockThrowsNothingBack()
        {
            DuelEngine engine = Fight("mirror_surface", Enemy());
            Block(engine);
            Assert.IsTrue(Has(DuelEventType.StrikeBlocked));
            Assert.IsFalse(Has(DuelEventType.StrikeReflected));
        }

        [Test]
        public void MirrorSurface_Mend_HealsAndThrowsBackOneStrike()
        {
            DuelEngine engine = Fight("mirror_surface", Enemy(), hp: 50f);
            Cast(engine, 1);
            Assert.AreEqual(1, engine.ReflectHitsLeft);
            Until(engine, DuelEventType.StrikeReflected);
            Assert.AreEqual(1f, Last(DuelEventType.StrikeReflected).Amount / engine.SlashDamage, Near);
            Assert.AreEqual(0, engine.ReflectHitsLeft);
            Assert.Greater(engine.PlayerHp, 50f);
        }

        // ── Earth ─────────────────────────────────────────────────────────────

        [Test]
        public void Bedrock_ABlockLengthensTheNextOpening()
        {
            DuelEngine engine = Fight("bedrock", Enemy());
            Block(engine);
            Assert.IsTrue(Has(DuelEventType.StrikeBlocked));
            Assert.AreEqual(GameConfig.OpeningAfterCleanChainSeconds * (1f + GameConfig.BedrockBlockedOpeningBonus),
                            Last(DuelEventType.OpeningStarted).Amount, Near);
            Assert.IsFalse(engine.NextOpeningExtended, "used up");
        }

        [Test]
        public void Bedrock_APerfectBlockLengthensItsOwnStun()
        {
            DuelEngine engine = Fight("bedrock", Enemy());
            PerfectBlock(engine);
            Assert.AreEqual(GameConfig.OpeningAfterCleanChainSeconds * (1f + GameConfig.BedrockBlockedOpeningBonus),
                            Last(DuelEventType.OpeningStarted).Amount, Near);
        }

        [Test]
        public void Bedrock_KeepsFaultlinesLargerBonus_InsteadOfAddingOrReplacing()
        {
            DuelEngine engine = Fight("bedrock", Enemy());
            Block(engine);   // a dodge would give no energy
            Until(engine, DuelEventType.OpeningEnded);
            Assert.IsTrue(engine.CastSpell(2));
            Block(engine);
            Assert.AreEqual(GameConfig.OpeningAfterCleanChainSeconds * 1.5f, Last(DuelEventType.OpeningStarted).Amount, Near);
        }

        [Test]
        public void Bedrock_ADodgeGivesNoEnergy()
        {
            DuelEngine engine = Fight("bedrock", Dummy());
            Assert.IsTrue(engine.Dodge(StrikeSide.Left));
            Assert.AreEqual(0f, engine.Energy, Near);
        }

        [Test]
        public void Bedrock_Stoneskin_HoldsForThreeHits()
        {
            DuelEngine engine = Fight("bedrock", Enemy());
            Block(engine);
            Until(engine, DuelEventType.OpeningEnded);
            Assert.IsTrue(engine.CastSpell(1));
            Assert.AreEqual(3, engine.ShieldHitsLeft);
            Until(engine, DuelEventType.StrikeHitPlayer);
            Assert.AreEqual(3f, Last(DuelEventType.StrikeHitPlayer).Amount, Near);
        }

        [Test]
        public void VerdantGrowth_HealsOnADodgedPerfectlyBlockedOrParriedStrike()
        {
            DuelEngine dodged = Fight("verdant_growth", Enemy(), hp: 50f);
            ToImpact(dodged, 0.1f);
            dodged.Dodge(StrikeSide.Left);
            Assert.AreEqual(50f, dodged.PlayerHp, Near, "the dodge alone heals nothing; the strike must be answered");
            Advance(dodged, 0.12f);
            Assert.AreEqual(51f, dodged.PlayerHp, Near);

            DuelEngine perfect = Fight("verdant_growth", Enemy(), hp: 50f);
            PerfectBlock(perfect);
            Assert.AreEqual(51f, perfect.PlayerHp, Near);

            DuelEngine parried = Fight("verdant_growth", Enemy(), hp: 50f);
            Parry(parried);
            Assert.AreEqual(51f, parried.PlayerHp, Near);
        }

        [Test]
        public void VerdantGrowth_AnOrdinaryBlockHealsNothing()
        {
            DuelEngine engine = Fight("verdant_growth", Enemy(), hp: 50f);
            Block(engine);
            Assert.AreEqual(50f - Last(DuelEventType.StrikeBlocked).Amount, engine.PlayerHp, Near);
            Assert.IsFalse(Has(DuelEventType.PlayerHealed));
        }

        [Test]
        public void VerdantGrowth_Faultline_AlsoSlowsWindups()
        {
            DuelEngine engine = Fight("verdant_growth", Enemy());
            Cast(engine, 2);
            Assert.IsTrue(engine.NextOpeningExtended);
            Until(engine, DuelEventType.TelegraphStarted);
            Assert.AreEqual(0.60f * 1.3f, Last(DuelEventType.TelegraphStarted).Amount, Near);
        }

        [Test]
        public void Seismic_TheSlashAfterAGuardBreakDealsDouble_Once()
        {
            DuelEngine engine = Fight("seismic", Dummy());
            Heavy(engine);
            Assert.IsTrue(Has(DuelEventType.EnemyStaggered));
            Assert.AreEqual(2f, Slash(engine, SlashDirection.Left), Near);
            Assert.AreEqual(0, engine.EmpoweredSlashesLeft);
        }

        [Test]
        public void Seismic_AHeavyIntoAnOpenEnemy_LeavesNoAftershock()
        {
            DuelEngine engine = Fight("seismic", Enemy());
            PerfectBlock(engine);
            Heavy(engine);
            Assert.IsTrue(Has(DuelEventType.PlayerHeavyHit));
            Assert.AreEqual(0, engine.EmpoweredSlashesLeft);
        }

        [Test]
        public void Seismic_StoneSlam_StunsForLess_AndDoublesTheNextSlash()
        {
            DuelEngine engine = Fight("seismic", Dummy());
            Cast(engine, 0);
            Assert.AreEqual(1f, Last(DuelEventType.OpeningStarted).Amount, Near);
            Assert.AreEqual(1.5f, Last(DuelEventType.PlayerSpellHit).Amount / engine.SlashDamage, Near);
            Assert.AreEqual(2f, Slash(engine, SlashDirection.Left), Near);
        }

        // ── Air ───────────────────────────────────────────────────────────────

        [Test]
        public void Galeform_DodgesComeBackSooner()
        {
            DuelEngine engine = Fight("galeform", Dummy());
            engine.Dodge(StrikeSide.Left);
            Advance(engine, GameConfig.DodgeDurationSeconds + GameConfig.GaleformDodgeCooldownSeconds + Step);
            Assert.IsTrue(engine.CanDodge);

            DuelEngine plain = Fight("", Dummy(), element: Element.Air);
            plain.Dodge(StrikeSide.Left);
            Advance(plain, GameConfig.DodgeDurationSeconds + GameConfig.GaleformDodgeCooldownSeconds + Step);
            Assert.IsFalse(plain.CanDodge);
        }

        [Test]
        public void Galeform_BlocksStopLess_ButProjectilesAsBefore()
        {
            DuelEngine engine = Fight("galeform", Enemy());
            Block(engine);
            Assert.AreEqual(10f * (1f - GameConfig.GaleformBlockReduction), Last(DuelEventType.StrikeBlocked).Amount, Near);
            Assert.Less(GameConfig.GaleformBlockReduction, GameConfig.BaseBlockDamageReduction);

            DuelEngine volley = Fight("galeform", Enemy("RangedBurst"));
            Block(volley);
            Assert.AreEqual(10f * 0.6f * (1f - GameConfig.ProjectileBlockReduction), Last(DuelEventType.StrikeBlocked).Amount, Near);
        }

        [Test]
        public void Galeform_WindDash_PassesStrikesForAFullSecond_AndHitsForLess()
        {
            DuelEngine engine = Fight("galeform", Enemy());
            engine.Dodge(StrikeSide.Left);
            ToImpact(engine, 0.55f);   // beyond the ordinary half second
            Assert.IsTrue(engine.CastSpell(0));
            Assert.AreEqual(1f, Last(DuelEventType.PlayerSpellHit).Amount / engine.SlashDamage, Near);
            Advance(engine, 0.9f);
            Assert.IsTrue(Last(DuelEventType.StrikeDodged).Flag);
            Assert.AreEqual(100f, engine.PlayerHp, Near);
            Advance(engine, 0.2f);
            Assert.IsFalse(engine.IsEvading);
        }

        [Test]
        public void Tempest_ABrokenGuardHoldsTheEnemyOpenLonger()
        {
            DuelEngine engine = Fight("tempest", Enemy());
            // Parries, with slashes at the guard in between so it has no time to recover.
            for (int i = 0; i < 12 && !Has(DuelEventType.GuardBroken); i++)
            {
                Parry(engine);
                while (engine.Front.IsOpen) engine.Tick(Step);
                engine.Slash(i % 2 == 0 ? SlashDirection.Left : SlashDirection.Right);
            }
            Assert.IsTrue(Has(DuelEventType.GuardBroken));
            Assert.AreEqual(GameConfig.TempestGuardBreakSeconds, Last(DuelEventType.OpeningStarted).Amount, Near);
            Assert.Greater(GameConfig.TempestGuardBreakSeconds, GameConfig.GuardBreakSeconds);
        }

        [Test]
        public void Tempest_LosesAirsLongerDodgeWindow()
        {
            // A sidestep protects for a set time; this strike lands after the plain one has run out and inside Air's longer one.
            float Taken(string form)
            {
                DuelEngine engine = Fight(form, Enemy(), element: Element.Air);
                ToImpact(engine, GameConfig.DodgeDurationSeconds + GameConfig.AirDodgeExtraSeconds * 0.6f);
                Assert.Greater(engine.Front.SecondsToImpact, GameConfig.DodgeDurationSeconds);
                engine.Dodge(StrikeSide.Left);
                Advance(engine, 0.6f);
                return 100f - engine.PlayerHp;
            }
            Assert.AreEqual(0f, Taken(""), Near);
            Assert.AreEqual(10f, Taken("tempest"), Near);
        }

        [Test]
        public void Tempest_Tailwind_AlsoEmpowersTwoSlashes()
        {
            DuelEngine engine = Fight("tempest", Dummy());
            Cast(engine, 1);
            Assert.IsTrue(engine.IsHasted);
            Assert.AreEqual(2, engine.EmpoweredSlashesLeft);
        }

        [Test]
        public void Whisper_SlashesDealMore_UntilTheFirstCleanHit()
        {
            DuelEngine engine = Fight("whisper", Enemy());
            PerfectBlock(engine);
            Assert.AreEqual(1f + GameConfig.WhisperUnhurtSlashBonus, Slash(engine, SlashDirection.Left), Near);

            Until(engine, DuelEventType.StrikeHitPlayer);
            Until(engine, DuelEventType.OpeningEnded);
            PerfectBlock(engine);
            Assert.AreEqual(1f, Slash(engine, SlashDirection.Left), Near);
        }

        [Test]
        public void Whisper_ABlockedStrikeDoesNotEndTheBonus()
        {
            DuelEngine engine = Fight("whisper", Enemy());
            Block(engine);
            Assert.IsTrue(Has(DuelEventType.StrikeBlocked));
            Assert.AreEqual(1f + GameConfig.WhisperUnhurtSlashBonus, Slash(engine, SlashDirection.Left), Near);
        }

        [Test]
        public void Whisper_Stillness_StopsTheWindup_AndSlowsTheNext()
        {
            DuelEngine engine = Fight("whisper", Enemy());
            engine.Dodge(StrikeSide.Left);
            Until(engine, DuelEventType.TelegraphStarted);
            Assert.IsTrue(engine.CastSpell(2));
            Assert.IsTrue(Has(DuelEventType.StrikeInterrupted));
            Until(engine, DuelEventType.TelegraphStarted);
            Assert.AreEqual(0.60f * 1.3f, Last(DuelEventType.TelegraphStarted).Amount, Near);
        }
    }
}
