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
    /// <summary>A hand's button and the pointer, at frame rates from quick to poor: what was meant is what is cast.</summary>
    public class HandGestureTests
    {
        private const float Height = 1000f, Far = 120f, Slow = 1f / 20f;

        private DuelEngine _engine;
        private HandGesture _hand;
        private readonly List<DuelEvent> _casts = new();

        [SetUp]
        public void SetUp()
        {
            var setup = new DuelSetup { PlayerElement = Element.Fire, Seed = 7, Kit = CastingBook.Parse(File.ReadAllText(Shipped("Casting.json"))).KitFor(Element.Fire) };
            setup.Enemies.Add(new EnemyDefinition
            {
                Id = "still", DisplayName = "Still", MaxHealth = 100000f, BaseAttack = 1f, MoveSpeed = 0.1f,
                Strings = new[] { new AttackPattern("only", new Strike(StrikeSide.Left, 5f, 1f)) },
            });
            setup.Spells.AddRange(SpellBook.Parse(File.ReadAllText(Shipped("Spells.json"))).ForElement(Element.Fire));
            _engine = new DuelEngine(setup, null);
            _casts.Clear();
            _engine.OnEvent += e => { if (e.Type == DuelEventType.CastReleased) _casts.Add(e); };
            _hand = new HandGesture(Hand.Right);
            Frame(false, false, 0f, 0f);
        }

        private static string Shipped(string file, [CallerFilePath] string thisFile = "")
            => Path.Combine(Path.GetDirectoryName(thisFile), "..", "..", "StreamingAssets", "Config", file);

        private void Frame(bool held, bool clicked, float x, float y)
        {
            _hand.Frame(_engine, held, clicked, byPointer: clicked, x, y, Height);
            _engine.Tick(Slow);
        }

        private void Cast(CastShape shape, CastWay way)
        {
            for (int i = 0; i < 10; i++) Frame(false, false, 0f, 0f);
            Assert.AreEqual(1, _casts.Count, "casts");
            Assert.AreEqual(shape, (CastShape)_casts[0].Detail);
            Assert.AreEqual(way, (CastWay)_casts[0].Count);
        }

        // ── Before the fight begins ───────────────────────────────────────────

        private System.Action<DuelEngine> Wait(bool held, bool clicked, float x) => _hand.Wait(held, clicked, clicked, x, 0f, Height);

        [Test]
        public void ATapBeforeTheFightIsCastAsItBegins()
        {
            Assert.IsNull(Wait(true, true, 0f));
            System.Action<DuelEngine> asked = Wait(false, false, 0f);
            Assert.IsNotNull(asked);
            asked(_engine);
            Cast(CastShape.Bolt, CastWay.None);
        }

        [Test]
        public void AFlickBeforeTheFightIsOneSweep_ThoughTheButtonIsStillDown()
        {
            Assert.IsNull(Wait(true, true, 0f));
            System.Action<DuelEngine> asked = Wait(true, false, Far);
            Assert.IsNotNull(asked);
            Assert.IsNull(Wait(false, false, Far));
            asked(_engine);
            Cast(CastShape.Sweep, CastWay.Right);
        }

        [Test]
        public void AHandHeldAsTheFightBeginsIsPressedThen_AndPours()
        {
            bool poured = false;
            _engine.OnEvent += e => poured |= e.Type == DuelEventType.StreamStarted;
            Assert.IsNull(Wait(true, true, 0f));
            Assert.IsNull(Wait(true, false, 0f));
            for (int i = 0; i < 10; i++) Frame(true, false, 0f, 0f);
            Assert.IsTrue(poured);
        }

        [Test]
        public void AButtonLetGoOfUnseenAsTheFightBeginsLeavesNothingHeld()
        {
            Wait(true, true, 0f);
            for (int i = 0; i < 10; i++) Frame(false, false, 0f, 0f);
            Assert.AreEqual(0, _casts.Count);
        }

        [Test]
        public void AFlickSeenWhileTheButtonIsDownIsASweep()
        {
            Frame(true, true, 0f, 0f);
            Frame(true, false, Far, 0f);
            Frame(false, false, Far, 0f);
            Cast(CastShape.Sweep, CastWay.Right);
        }

        [Test]
        public void AFlickThatEndsBeforeTheNextFrameIsStillASweep()
        {
            Frame(true, true, 0f, 0f);
            Frame(false, false, -Far, 0f);
            Cast(CastShape.Sweep, CastWay.Left);
        }

        [Test]
        public void AFlickWithinOneFrameIsStillASweep()
        {
            Frame(false, true, 0f, Far);
            Cast(CastShape.Sweep, CastWay.Rising);
        }

        [Test]
        public void AClickWithinOneFrameIsATapAndIsNotLost()
        {
            Frame(false, true, 0f, 0f);
            Cast(CastShape.Bolt, CastWay.None);
        }

        [Test]
        public void ATapThatTremblesStaysATap()
        {
            Frame(true, true, 0f, 0f);
            Frame(false, false, Height * GameConfig.FlickScreenFraction * 0.9f, 0f);
            Cast(CastShape.Bolt, CastWay.None);
        }

        [Test]
        public void OneFlickIsOneSweepHoweverFarItGoes()
        {
            Frame(true, true, 0f, 0f);
            Frame(true, false, Far, 0f);
            Frame(true, false, Far * 2f, 0f);
            Frame(false, false, Far * 3f, 0f);
            Cast(CastShape.Sweep, CastWay.Right);
        }
    }
}
