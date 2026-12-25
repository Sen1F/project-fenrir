using System;
using System.Collections;
using System.Collections.Generic;
using System.IO;
using Fenrir.Casting;
using Fenrir.Config;
using Fenrir.Duel;
using Fenrir.Presentation;
using NUnit.Framework;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.TestTools;

namespace Fenrir.Tests.PlayMode
{
    /// <summary>
    /// The keyboard and mouse of a caster's duel, pressed as real devices: every key does what it is for, and
    /// what is asked for before the fight begins happens as it does. How a press becomes a tap, a flick or a
    /// hold is tested without devices in HandGestureTests.
    /// </summary>
    public sealed class CasterKeysTests
    {
        private const float Frame = 1f / 60f;
        private const int   Tap = 2, Held = 30, After = 20;       // frames
        private const int   SeveralSpells = 4;                    // the level at which there is a choice
        private const float FlickMost = 0.2f;                     // of the screen's height

        private readonly List<DuelEvent> _events = new();
        private Desk _desk;
        private DuelCasterInput _input;
        private DuelEngine _engine;
        private bool _begun;

        [SetUp]
        public void SetUp()
        {
            _desk = new Desk();
            Renew();
        }

        [TearDown]
        public void TearDown() => _desk.Dispose();

        private static T Shipped<T>(string file, Func<string, T> parse) => parse(File.ReadAllText(Path.Combine(Application.streamingAssetsPath, "Config", file)));

        /// <summary>Another fight, which has yet to begin, against somebody who leaves the player alone.</summary>
        private void Renew()
        {
            var setup = new DuelSetup { PlayerElement = Element.Fire, PlayerLevel = SeveralSpells, Seed = 7, Kit = Shipped("Casting.json", CastingBook.Parse).KitFor(Element.Fire) };
            setup.Enemies.Add(new EnemyDefinition
            {
                Id = "still", DisplayName = "Still", MaxHealth = 100000f, BaseAttack = 1f, MoveSpeed = 0.1f,
                Strings = new[] { new AttackPattern("only", new Strike(StrikeSide.Left, 5f, 1f)) },
            });
            setup.Spells.AddRange(Shipped("Spells.json", SpellBook.Parse).ForElement(Element.Fire));
            _events.Clear();
            _engine = new DuelEngine(setup, null);
            _engine.OnEvent += _events.Add;
            _input  = new DuelCasterInput();
            _begun  = false;
        }

        private IEnumerator Frames(int count)
        {
            for (int i = 0; i < count; i++)
            {
                _desk.Send();
                yield return null;
                if (!_begun) { _input.Wait(); continue; }
                _input.Update(_engine);
                _engine.Tick(Frame);
            }
        }

        private IEnumerator Press(Key key, int frames)
        {
            _desk.Keys.Add(key);
            yield return Frames(frames);
            _desk.Keys.Remove(key);
        }

        private IEnumerator Begin()
        {
            _begun = true;
            yield return Frames(1);
        }

        private int Count(DuelEventType type) => _events.FindAll(e => e.Type == type).Count;
        private DuelEvent Only(DuelEventType type, object key)
        {
            Assert.AreEqual(1, Count(type), $"{key} should have caused one {type}");
            return _events.Find(e => e.Type == type);
        }

        // ── In the fight ──────────────────────────────────────────────────────

        [UnityTest]
        public IEnumerator Each_key_evades_its_own_way()
        {
            foreach ((Key key, Evasion way) in new[] { (Key.A, Evasion.Left), (Key.D, Evasion.Right), (Key.S, Evasion.Back), (Key.C, Evasion.Duck) })
            {
                Renew();
                yield return Begin();
                yield return Press(key, Tap);
                yield return Frames(1);
                Assert.AreEqual(way, (Evasion)Only(DuelEventType.PlayerDodged, key).Detail, $"{key}");
            }
        }

        [UnityTest]
        public IEnumerator Hands_and_arrows_cast()
        {
            foreach ((Key key, CastShape shape, CastWay way, StrikeSide? side) in new (Key, CastShape, CastWay, StrikeSide?)[]
            {
                (Key.J, CastShape.Bolt, CastWay.None, StrikeSide.Left), (Key.L, CastShape.Bolt, CastWay.None, StrikeSide.Right),
                (Key.LeftArrow, CastShape.Sweep, CastWay.Left, null), (Key.RightArrow, CastShape.Sweep, CastWay.Right, null),
                (Key.UpArrow, CastShape.Sweep, CastWay.Rising, null), (Key.DownArrow, CastShape.Sweep, CastWay.Falling, null),
            })
            {
                Renew();
                yield return Begin();
                yield return Press(key, Tap);
                yield return Frames(After);
                DuelEvent cast = Only(DuelEventType.CastReleased, key);
                Assert.AreEqual(shape, (CastShape)cast.Detail, $"{key}");
                Assert.AreEqual(way, (CastWay)cast.Count, $"{key}");
                if (side != null) Assert.AreEqual(side, cast.Side, $"{key}");
            }
        }

        [UnityTest]
        public IEnumerator Each_button_of_the_mouse_is_a_hand()
        {
            foreach (bool left in new[] { true, false })
            {
                Renew();
                yield return Begin();
                (_desk.LeftButton, _desk.RightButton) = (left, !left);
                yield return Frames(Tap);
                _desk.LeftButton = _desk.RightButton = false;
                yield return Frames(After);
                DuelEvent cast = Only(DuelEventType.CastReleased, "a click");
                Assert.AreEqual(CastShape.Bolt, (CastShape)cast.Detail);
                Assert.AreEqual(left ? StrikeSide.Left : StrikeSide.Right, cast.Side);
            }
        }

        [UnityTest]
        public IEnumerator The_mouse_flicks_a_sweep()
        {
            yield return Begin();
            _desk.RightButton = true;
            yield return Frames(1);
            _desk.Pointer.x -= FlickMost;
            yield return Frames(1);
            _desk.RightButton = false;
            yield return Frames(After);
            DuelEvent cast = Only(DuelEventType.CastReleased, "a flick");
            Assert.AreEqual(CastShape.Sweep, (CastShape)cast.Detail);
            Assert.AreEqual(CastWay.Left, (CastWay)cast.Count);
        }

        [UnityTest]
        public IEnumerator What_is_held_lasts_as_long_as_the_key()
        {
            yield return Begin();
            yield return Press(Key.Space, Tap);
            Assert.IsTrue(_engine.IsBlocking, "Space should raise the guard");
            yield return Frames(After);
            Assert.IsFalse(_engine.IsBlocking, "and let it down");

            yield return Press(Key.R, Held);
            Assert.AreEqual(1, Count(DuelEventType.ChannelStarted), "R should draw");
            Assert.AreEqual(0, Count(DuelEventType.ChannelEnded));
            yield return Frames(After);
            Assert.AreEqual(1, Count(DuelEventType.ChannelEnded), "and stop when it is let go");

            yield return Press(Key.J, Held);
            Assert.AreEqual(1, Count(DuelEventType.StreamStarted), "a hand held should pour");
            yield return Frames(After);
            Assert.AreEqual(1, Count(DuelEventType.StreamEnded));
        }

        [UnityTest]
        public IEnumerator Each_hand_changes_its_own_spell()
        {
            foreach ((Key key, StrikeSide side) in new[] { (Key.Q, StrikeSide.Left), (Key.E, StrikeSide.Right) })
            {
                Renew();
                yield return Begin();
                yield return Press(key, Tap);
                yield return Frames(1);
                Assert.AreEqual(side, Only(DuelEventType.SpellChosen, key).Side, $"{key}");
            }
        }

        // ── Before it begins ──────────────────────────────────────────────────

        [UnityTest]
        public IEnumerator An_evasion_asked_for_early_happens_first_and_once()
        {
            yield return Press(Key.D, Tap);
            yield return Frames(After);
            Assert.AreEqual(0, _events.Count, "nothing happens before the fight");
            yield return Begin();
            Assert.AreEqual(Evasion.Right, (Evasion)Only(DuelEventType.PlayerDodged, Key.D).Detail);
            yield return Frames(After * 2);
            Only(DuelEventType.PlayerDodged, Key.D);
        }

        [UnityTest]
        public IEnumerator Of_several_things_asked_for_early_only_the_last_happens()
        {
            yield return Press(Key.A, Tap);
            yield return Frames(1);
            yield return Press(Key.L, Tap);
            yield return Frames(1);
            yield return Begin();
            yield return Frames(After);
            Assert.AreEqual(0, Count(DuelEventType.PlayerDodged));
            Only(DuelEventType.CastReleased, Key.L);
        }

        [UnityTest]
        public IEnumerator What_is_still_held_as_it_begins_goes_on()
        {
            _desk.Keys.Add(Key.Space);
            yield return Frames(After);
            yield return Begin();
            Assert.IsTrue(_engine.IsBlocking, "the guard should be up from the first instant");

            _desk.Keys.Clear();
            Renew();
            yield return Frames(Tap);
            _desk.Keys.Add(Key.R);
            yield return Frames(After);
            yield return Begin();
            yield return Frames(Tap);
            Assert.AreEqual(1, Count(DuelEventType.ChannelStarted), "R still held should draw");
        }

        [UnityTest]
        public IEnumerator What_was_let_go_or_forgotten_does_not()
        {
            yield return Press(Key.R, After);
            yield return Frames(1);
            yield return Press(Key.A, Tap);
            _input.ReleaseAll(null);        // a pause
            yield return Frames(1);
            yield return Begin();
            yield return Frames(After);
            Assert.AreEqual(0, Count(DuelEventType.ChannelStarted));
            Assert.AreEqual(0, Count(DuelEventType.PlayerDodged));
        }
    }
}
