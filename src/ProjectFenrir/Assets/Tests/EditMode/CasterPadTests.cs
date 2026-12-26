using System;
using System.Collections.Generic;
using System.IO;
using System.Runtime.CompilerServices;
using NUnit.Framework;
using Fenrir.Casting;
using Fenrir.Config;
using Fenrir.Duel;
using Fenrir.Presentation;

namespace Fenrir.Tests.EditMode
{
    /// <summary>A pad in a caster's duel, from what its controls say to what the fight does. That a real pad's controls are read right is tested in PadTests.</summary>
    public class CasterPadTests
    {
        private const float Frame = 1f / 60f, Pushed = 0.9f, Pulled = 1f;
        private const int   Tap = 3, Held = 30, After = 25;      // frames

        private DuelEngine _engine;
        private CasterPad _pad;
        private CasterControls _controls;
        private PadFrame _now;
        private bool _keyGuard;
        private readonly List<DuelEvent> _events = new();

        [SetUp]
        public void SetUp()
        {
            var setup = new DuelSetup { PlayerElement = Element.Fire, PlayerLevel = 4, Seed = 7, Kit = CastingBook.Parse(File.ReadAllText(Shipped("Casting.json"))).KitFor(Element.Fire) };
            setup.Enemies.Add(new EnemyDefinition
            {
                Id = "still", DisplayName = "Still", MaxHealth = 100000f, BaseAttack = 1f, MoveSpeed = 0.1f,
                Strings = new[] { new AttackPattern("only", new Strike(StrikeSide.Left, 5f, 1f)) },
            });
            setup.Spells.AddRange(SpellBook.Parse(File.ReadAllText(Shipped("Spells.json"))).ForElement(Element.Fire));
            _engine = new DuelEngine(setup, null);
            _events.Clear();
            _engine.OnEvent += _events.Add;
            _pad = new CasterPad();
            _controls = new CasterControls();
            _keyGuard = false;
            _now = new PadFrame { Id = 1 };
            Frames(1);
        }

        private static string Shipped(string file, [CallerFilePath] string thisFile = "")
            => Path.Combine(Path.GetDirectoryName(thisFile), "..", "..", "StreamingAssets", "Config", file);

        private CasterFrame Read(DuelEngine engine)
        {
            var frame = new CasterFrame { Height = 1000f };
            if (!_pad.Add(_now, ref frame)) _controls.ReleaseAll(engine);
            frame.Guard.Held |= _keyGuard;
            _now.LeftShoulder.Pressed = _now.South.Pressed = _now.East.Pressed = _now.West.Pressed = _now.North.Pressed = false;
            _now.DpadLeft.Pressed = _now.DpadRight.Pressed = false;
            return frame;
        }

        private void Frames(int count)
        {
            for (int i = 0; i < count; i++)
            {
                _controls.Update(_engine, Read(_engine));
                _engine.Tick(Frame);
            }
        }

        private void Waits(int count) { for (int i = 0; i < count; i++) _controls.Wait(Read(null)); }

        private static readonly PadButton Down = new PadButton { Held = true, Pressed = true };
        private int Count(DuelEventType type) => _events.FindAll(e => e.Type == type).Count;
        private DuelEvent Only(DuelEventType type)
        {
            Assert.AreEqual(1, Count(type), type.ToString());
            return _events.Find(e => e.Type == type);
        }

        // ── The hands ─────────────────────────────────────────────────────────

        [Test]
        public void ATriggerPulledAndLetGoIsABoltFromItsHand()
        {
            foreach (bool left in new[] { true, false })
            {
                SetUp();
                if (left) _now.LeftTrigger = Pulled; else _now.RightTrigger = Pulled;
                Frames(Tap);
                Assert.AreEqual(0, Count(DuelEventType.CastReleased), "it counts when it is let go");
                _now.LeftTrigger = _now.RightTrigger = 0f;
                Frames(After);
                DuelEvent cast = Only(DuelEventType.CastReleased);
                Assert.AreEqual(CastShape.Bolt, (CastShape)cast.Detail);
                Assert.AreEqual(left ? StrikeSide.Left : StrikeSide.Right, cast.Side);
            }
        }

        [Test]
        public void ATriggerHeldPoursUntilItIsLetGo()
        {
            _now.RightTrigger = Pulled;
            Frames(Held);
            Assert.AreEqual(1, Count(DuelEventType.StreamStarted));
            Assert.AreEqual(0, Count(DuelEventType.StreamEnded));
            _now.RightTrigger = 0f;
            Frames(After);
            Assert.AreEqual(1, Count(DuelEventType.StreamEnded));
        }

        [Test]
        public void BothTriggersHeldAreTheGreatCast()
        {
            // The great cast is one spell held in both hands.
            while (_engine.Hands.ChoiceOf(Hand.Right) != _engine.Hands.ChoiceOf(Hand.Left)) { _now.DpadRight = Down; Frames(1); }
            _now.LeftTrigger = _now.RightTrigger = Pulled;
            Frames(120);
            _now.LeftTrigger = _now.RightTrigger = 0f;
            Frames(After);
            Assert.IsTrue(_events.Exists(e => e.Type == DuelEventType.CastReleased && (CastShape)e.Detail == CastShape.Great));
        }

        [Test]
        public void AFingerRestingBetweenPressAndReleaseIsOnePull()
        {
            float between = (GameConfig.PadTriggerPress + GameConfig.PadTriggerRelease) * 0.5f;
            _now.LeftTrigger = between;
            Frames(Tap);
            _now.LeftTrigger = 0f;
            Frames(After);
            Assert.AreEqual(0, Count(DuelEventType.CastReleased), "not far enough to be a press");

            for (int i = 0; i < Tap; i++)
            {
                _now.LeftTrigger = GameConfig.PadTriggerPress + 0.02f; Frames(1);
                _now.LeftTrigger = between; Frames(1);
            }
            Assert.AreEqual(0, Count(DuelEventType.CastReleased), "still down");
            _now.LeftTrigger = 0f;
            Frames(After);
            Only(DuelEventType.CastReleased);
        }

        // ── The right stick ───────────────────────────────────────────────────

        [Test]
        public void EachPushOfTheRightStickSweepsItsWay()
        {
            foreach ((float x, float y, CastWay way) in new[] { (-Pushed, 0.2f, CastWay.Left), (Pushed, -0.2f, CastWay.Right), (0.2f, Pushed, CastWay.Rising), (0f, -Pushed, CastWay.Falling) })
            {
                SetUp();
                (_now.RightX, _now.RightY) = (x, y);
                Frames(Tap);
                (_now.RightX, _now.RightY) = (0f, 0f);
                Frames(After);
                DuelEvent cast = Only(DuelEventType.CastReleased);
                Assert.AreEqual(CastShape.Sweep, (CastShape)cast.Detail);
                Assert.AreEqual(way, (CastWay)cast.Count);
            }
        }

        [Test]
        public void AStickFlicksOncePerPushAndMustComeBackFirst()
        {
            var stick = new PadStick();
            Assert.AreEqual(CastWay.None, stick.Read(Pushed, 0f), "already pushed over when first seen");
            stick.Read(0f, 0f);
            Assert.AreEqual(CastWay.Right, stick.Read(Pushed, 0f));
            Assert.AreEqual(CastWay.None, stick.Read(Pushed, 0f), "held over");
            Assert.AreEqual(CastWay.None, stick.Read(-Pushed, 0f), "swung round without coming back");
            stick.Read(GameConfig.PadStickRearm + 0.05f, 0f);
            Assert.AreEqual(CastWay.None, stick.Read(Pushed, 0f), "not far enough back");
            stick.Read(GameConfig.PadStickRearm - 0.05f, 0f);
            Assert.AreEqual(CastWay.Falling, stick.Read(0f, -Pushed));
        }

        [Test]
        public void ASweepDuringAPourComesFromTheOtherHand()
        {
            _now.RightTrigger = Pulled;
            Frames(Tap);
            _now.RightX = -Pushed;
            Frames(After);
            DuelEvent cast = Only(DuelEventType.CastReleased);
            Assert.AreEqual(CastShape.Sweep, (CastShape)cast.Detail);
            Assert.AreEqual(StrikeSide.Left, cast.Side);
        }

        // ── Defending ─────────────────────────────────────────────────────────

        [Test]
        public void CircleEvadesWhereTheLeftStickLeans_AndCrossDucks()
        {
            foreach ((float x, float y, Evasion way) in new[] { (0f, 0f, Evasion.Back), (-Pushed, 0f, Evasion.Left), (Pushed, 0.3f, Evasion.Right), (0.2f, -Pushed, Evasion.Back), (0f, Pushed, Evasion.Back), (0.2f, 0f, Evasion.Back) })
            {
                SetUp();
                (_now.LeftX, _now.LeftY) = (x, y);
                Frames(Tap);
                Assert.AreEqual(0, Count(DuelEventType.PlayerDodged), "the stick alone moves nobody");
                _now.East = Down;
                Frames(Tap);
                Assert.AreEqual(way, (Evasion)Only(DuelEventType.PlayerDodged).Detail, $"{x}, {y}");
            }
            SetUp();
            _now.LeftX = Pushed;
            _now.South = Down;
            Frames(Tap);
            Assert.AreEqual(Evasion.Duck, (Evasion)Only(DuelEventType.PlayerDodged).Detail);
        }

        [Test]
        public void TheGuardIsUpWhileEitherTheShoulderOrTheKeyHoldsIt()
        {
            _now.LeftShoulder = Down;
            Frames(Tap);
            Assert.IsTrue(_engine.IsBlocking);
            _keyGuard = true;
            _now.LeftShoulder = default;
            Frames(Tap);
            Assert.IsTrue(_engine.IsBlocking, "the key has it now");
            _keyGuard = false;
            Frames(After);
            Assert.IsFalse(_engine.IsBlocking);
        }

        // ── The rest ──────────────────────────────────────────────────────────

        [Test]
        public void SquareDrawsWhileHeld()
        {
            _now.West = Down;
            Frames(Held);
            Assert.AreEqual(1, Count(DuelEventType.ChannelStarted));
            Assert.AreEqual(0, Count(DuelEventType.ChannelEnded));
            _now.West = default;
            Frames(After);
            Assert.AreEqual(1, Count(DuelEventType.ChannelEnded));
        }

        [Test]
        public void TheDpadChangesEachHandsSpell_AndTriangleConjures()
        {
            _now.DpadLeft = Down;
            Frames(1);
            Assert.AreEqual(StrikeSide.Left, Only(DuelEventType.SpellChosen).Side);
            _events.Clear();
            _now.DpadRight = Down;
            Frames(1);
            Assert.AreEqual(StrikeSide.Right, Only(DuelEventType.SpellChosen).Side);

            var frame = new CasterFrame();
            _now.North = Down;
            _pad.Add(_now, ref frame);
            Assert.IsTrue(frame.Conjure);
        }

        // ── Pulled out, paused, before the fight ──────────────────────────────

        [Test]
        public void APadPulledOutLetsGoOfEverything()
        {
            _now.LeftShoulder = Down;
            Frames(Tap);
            _now = default;
            Frames(1);
            Assert.IsFalse(_engine.IsBlocking, "the guard");

            SetUp();
            _now.West = Down;
            Frames(Held);
            _now = default;
            Frames(1);
            Assert.AreEqual(1, Count(DuelEventType.ChannelEnded), "the draw");

            SetUp();
            _now.RightTrigger = Pulled;
            Frames(Held);
            _now = default;
            Frames(1);
            Assert.AreEqual(1, Count(DuelEventType.StreamEnded), "the pour");

            SetUp();
            _now.RightTrigger = Pulled;
            Frames(Tap);
            _now = default;
            Frames(After);
            Assert.AreEqual(0, Count(DuelEventType.CastReleased), "a press cut short is not a cast");
            _now = new PadFrame { Id = 2, RightTrigger = 0f };
            Frames(1);
            _now.RightTrigger = Pulled;
            Frames(Tap);
            _now.RightTrigger = 0f;
            Frames(After);
            Only(DuelEventType.CastReleased);
        }

        [Test]
        public void APauseWithAStickPushedOverDoesNotFlickAfterIt()
        {
            _controls.ReleaseAll(_engine);
            _pad.Rest();
            _now.RightX = Pushed;
            Frames(After);
            Assert.AreEqual(0, Count(DuelEventType.CastReleased));
        }

        [Test]
        public void WhatThePadAsksForBeforeTheFightHappensAsItBegins()
        {
            foreach ((Action ask, Func<bool> done) in new (Action, Func<bool>)[]
            {
                (() => { _now.LeftX = -Pushed; _now.East = Down; }, () => (Evasion)Only(DuelEventType.PlayerDodged).Detail == Evasion.Left),
                (() => _now.South = Down,     () => (Evasion)Only(DuelEventType.PlayerDodged).Detail == Evasion.Duck),
                (() => _now.RightY = Pushed,  () => (CastWay)Only(DuelEventType.CastReleased).Count == CastWay.Rising),
                (() => _now.LeftTrigger = Pulled, () => Only(DuelEventType.CastReleased).Side == StrikeSide.Left),
            })
            {
                SetUp();
                Waits(1);
                ask();
                Waits(Tap);
                _now = new PadFrame { Id = 1 };
                Waits(Tap);
                Assert.AreEqual(0, _events.Count, "nothing before it begins");
                Frames(After);
                Assert.IsTrue(done());
            }

            SetUp();
            _now.LeftShoulder = Down;
            Waits(Tap);
            Frames(1);
            Assert.IsTrue(_engine.IsBlocking, "a guard still held is up from the first instant");
            SetUp();
            _now.West = Down;
            Waits(Tap);
            Frames(Tap);
            Assert.AreEqual(1, Count(DuelEventType.ChannelStarted), "and a draw still held draws");
        }
    }
}
