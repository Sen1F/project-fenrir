#if DEVELOPMENT_BUILD || UNITY_EDITOR
using System;
using Fenrir.Casting;
using Fenrir.Config;
using Fenrir.Duel;
using Fenrir.Presentation;

namespace Fenrir.Stage
{
    using CastingHand = Fenrir.Casting.Hand;

    /// <summary>
    /// One fight by the scripted player: looks at the rules, lets the mind decide, moves the fingers,
    /// and writes down what came of it. Never tells the rules anything; whoever reads the fingers does,
    /// which in the game is the Input System.
    /// </summary>
    public sealed class StagePlayerDuelist : IDisposable
    {
        private const float StartSeconds = 6f;       // the entrance may take this long before the clock runs
        private const float HeldSeconds  = 1.5f;     // longer than any hit-stop

        private readonly DuelEngine _engine;
        private readonly StagePlayerMind _mind;
        private readonly StagePlayerEdges _edges;
        private readonly StagePlayerLedger _ledger;
        private readonly StagePlayerEnergy _energy;

        private int   _blow, _break;
        private float _clock, _moved;
        private readonly Func<float> _now;
        private bool  _ticking, _blocking, _great;

        public StagePlayerFingers Fingers { get; }
        public DuelEngine Engine => _engine;
        /// <summary>Told of each thing the player begins to do.</summary>
        public Action<PlayOrder> Did;
        /// <summary>The fingers are lent to something else, such as a menu.</summary>
        public bool HandsOff;
        /// <summary>Seconds of real time the rules' clock has stood still.</summary>
        public float StoodFor => _now() - _moved;
        /// <summary>The first moment the player could do something, or infinity.</summary>
        public float FreeFrom { get; private set; } = float.PositiveInfinity;

        public StagePlayerDuelist(DuelEngine engine, PlayStyle style, PlayRig rig, int seed, Func<float> now,
                                  StagePlayerLedger ledger, StagePlayerEnergy energy, StagePlayerEdges edges = null)
        {
            _engine = engine;
            _ledger = ledger;
            _energy = energy;
            _edges  = style.TriesEdges ? edges : null;
            _mind   = new StagePlayerMind(style, seed, _edges);
            Fingers = new StagePlayerFingers(rig, ledger, Free, move => StagePlayerMoves.Gathers(_engine, move));
            _clock  = engine.Time;
            _now    = now;
            _moved  = now();
            energy.FightBegins(now(), engine.Energy);
            engine.OnEvent += Hear;
        }

        // The rules do nothing while their clock stands still.
        private bool Free(PlayMove move, CastingHand hand, bool anyHand) => _ticking && StagePlayerMoves.Free(_engine, move, hand, anyHand);

        private void Hear(DuelEvent e)
        {
            if (e.Type == DuelEventType.TelegraphStarted) _blow++;
            else if (e.Type == DuelEventType.OpeningStarted) _break++;
            _ledger.Hear(e, _now());
            _energy.Hear(e, _now());
            _edges?.Hear(e);
        }

        /// <summary>Call once a frame, after the rules have moved.</summary>
        public void Frame(float seconds)
        {
            float now = _now();
            _ticking = _engine.Time > _clock;
            _clock   = _engine.Time;
            if (_ticking) _moved = now;

            if (_engine.IsBlocking && !_blocking) _ledger.Taken(PlayMove.Guard, now);
            _blocking = _engine.IsBlocking;
            bool great = _engine.IsCaster && _engine.Hands.GatheringGreat;
            if (great && !_great)
            {
                bool cut = _engine.Hands.Armed;
                _ledger.Taken(cut ? PlayMove.Hold : PlayMove.Great, now);
                _edges?.GreatBegins();
            }
            _great = great;

            _ledger.Look(now, Free);
            _energy.Look(_engine, now, Fingers.Does(PlayMove.Draw));
            if (HandsOff || !_ticking) _edges?.Spoil();
            _edges?.Look(now);

            if (_ticking && float.IsPositiveInfinity(FreeFrom) && _engine.CanDodge) FreeFrom = now;
            // Nothing is taken during the entrance; whoever sees that waits for it to end.
            bool entrance = _engine.Time <= 0f && StoodFor < StartSeconds;
            if (!HandsOff && !entrance && _engine.Outcome == DuelOutcome.Ongoing) Act(See(now), now);

            float x = Fingers.X, y = Fingers.Y;
            Fingers.Step(now, seconds);
            bool down = Fingers.Down.Count > 0;
            _edges?.Fingers(now, down, down && Math.Abs(Fingers.X - x) + Math.Abs(Fingers.Y - y) >= GameConfig.FlickScreenFraction);
        }

        private void Act(in PlaySight see, float now)
        {
            PlayOrder order = _mind.Decide(see);
            if (!order.Any) return;
            if (order.LetGo) Fingers.LetGo(order.Move, now);
            else if (Fingers.Do(order, now) == null) return;
            Did?.Invoke(order);
        }

        private PlaySight See(float now)
        {
            Caster hands = _engine.Hands;
            var see = new PlaySight
            {
                Now = now, Held = StoodFor > (_engine.Time > 0f ? HeldSeconds : StartSeconds), Blow = _blow, Break = _break,
                CanStep = _engine.CanDodge, Energy = _engine.Energy / GameConfig.EnergyMax, ToContact = float.PositiveInfinity,
                LeftFree  = hands != null ? hands.IsFree(CastingHand.Left)  : _engine.CanAct,
                RightFree = hands != null ? hands.IsFree(CastingHand.Right) : _engine.CanAct,
                Armed = _engine.IsArmed, Pouring = _engine.IsStreaming, Drawing = _engine.IsChannelling,
                FingersFree = Fingers.Idle,
            };
            if (hands != null)
            {
                see.NoWeapon   = hands.Kit.Weapon == null;
                see.InLeft     = hands.ChoiceOf(CastingHand.Left);
                see.SameSpells = see.InLeft == hands.ChoiceOf(CastingHand.Right);
            }

            DuelEnemy enemy = _engine.Front;
            if (enemy == null) return see;
            see.Winding   = enemy.State == EnemyState.Telegraph;
            see.Side      = enemy.CurrentStrike.Side;
            see.Heavy     = enemy.CurrentStrike.Unblockable;
            see.ToContact = enemy.SecondsToImpact;
            see.Open      = enemy.IsOpen;
            see.OpenLeft  = enemy.OpeningTimeLeft;
            see.Standing  = enemy.State == EnemyState.Idle;
            see.Braced    = enemy.Braced;
            see.Near      = enemy.Near;
            see.Wary      = enemy.Wary;
            return see;
        }

        public void Dispose()
        {
            _engine.OnEvent -= Hear;
            Fingers.LetGoAll(_now());
            _ledger.Close();
            _energy.FightEnds(_now());
        }
    }

    /// <summary>
    /// The same player without devices, for tests: what the fingers do is passed to the rules as the
    /// game's own controls would pass it, one frame later.
    /// </summary>
    public sealed class StagePlayerBench : IDisposable
    {
        private static readonly string[] Lefts = { PlayGesture.MouseLeft, "J" }, Rights = { PlayGesture.MouseRight, "L" };
        private static readonly (string key, Evasion way)[] Steps = { ("A", Evasion.Left), ("D", Evasion.Right), ("S", Evasion.Back), ("C", Evasion.Duck) };
        private static readonly (string key, CastWay way)[] Arrows =
        {
            ("LeftArrow", CastWay.Left), ("RightArrow", CastWay.Right), ("UpArrow", CastWay.Rising), ("DownArrow", CastWay.Falling),
        };

        private readonly System.Collections.Generic.HashSet<string> _was = new();
        private readonly bool[]  _held = new bool[2], _flicked = new bool[2];
        private readonly float[] _x = new float[2], _y = new float[2];
        private readonly HandGesture[] _gestures = { new(CastingHand.Left), new(CastingHand.Right) };
        private float _clock;

        public readonly StagePlayerLedger Ledger = new();
        public readonly StagePlayerEnergy Energy = new();
        public readonly StagePlayerEdges  Edges;
        public StagePlayerDuelist Duelist { get; }
        public float Clock => _clock;

        public StagePlayerBench(DuelEngine engine, PlayStyle style, int seed, PlayRig rig = PlayRig.Mouse)
        {
            Edges   = new StagePlayerEdges(rig);
            Duelist = new StagePlayerDuelist(engine, style, rig, seed, () => _clock, Ledger, Energy, Edges);
            Duelist.Fingers.Rest(0.8f, 0.55f, atOnce: true);
        }

        /// <summary>Call before the rules move: gives them what the fingers did in the last frame.</summary>
        public void Give(float seconds)
        {
            DuelEngine engine = Duelist.Engine;
            _clock += seconds;
            if (engine.Outcome != DuelOutcome.Ongoing) return;
            StagePlayerFingers fingers = Duelist.Fingers;

            foreach ((string key, Evasion way) in Steps) if (Pressed(key)) engine.Evade(way);
            engine.SetBlock(fingers.Down.Contains("Space"));
            if (engine.IsCaster)
            {
                if (Pressed("Q")) engine.ChooseNext(CastingHand.Left);
                if (Pressed("E")) engine.ChooseNext(CastingHand.Right);
                if (Pressed("F")) engine.Conjure();
                if (Pressed("R")) engine.Channel(true);
                if (!fingers.Down.Contains("R") && _was.Contains("R")) engine.Channel(false);
            }
            Track(engine, CastingHand.Left, Lefts);
            Track(engine, CastingHand.Right, Rights);
            foreach ((string key, CastWay way) in Arrows)
                if (Pressed(key)) Flick(engine, engine.IsCaster && !engine.Hands.IsFree(CastingHand.Right) && engine.Hands.IsFree(CastingHand.Left) ? CastingHand.Left : CastingHand.Right, way);

            _was.Clear();
            _was.UnionWith(fingers.Down);
        }

        /// <summary>A frame in which the game does not listen.</summary>
        public void GiveNothing(float seconds)
        {
            _clock += seconds;
            _was.Clear();
            _was.UnionWith(Duelist.Fingers.Down);
        }

        /// <summary>Call after the rules have moved.</summary>
        public void Look(float seconds) => Duelist.Frame(seconds);

        private bool Pressed(string key) => Duelist.Fingers.Down.Contains(key) && !_was.Contains(key);

        private void Track(DuelEngine engine, CastingHand hand, string[] touches)
        {
            int i = (int)hand;
            StagePlayerFingers fingers = Duelist.Fingers;
            bool mouse = fingers.Down.Contains(touches[0]), down = mouse || fingers.Down.Contains(touches[1]);
            if (engine.IsCaster)
            {
                // Read by what reads it in the game: a click beside a key that is already held means nothing there.
                _gestures[i].Frame(engine, down, Pressed(touches[0]) || Pressed(touches[1]), Pressed(touches[0]), fingers.X, fingers.Y, 1f);
                return;
            }
            if (down && !_held[i])
            {
                _x[i] = fingers.X;
                _y[i] = fingers.Y;
                _flicked[i] = false;
            }
            else if (!down && _held[i])
            {
                if (!_flicked[i]) engine.Jab();
            }
            else if (down && mouse && !_flicked[i])
            {
                float x = fingers.X - _x[i], y = fingers.Y - _y[i];
                if (Math.Sqrt(x * x + y * y) >= GameConfig.FlickScreenFraction)
                {
                    _flicked[i] = true;
                    Flick(engine, hand, Math.Abs(x) >= Math.Abs(y) ? (x < 0f ? CastWay.Left : CastWay.Right) : (y > 0f ? CastWay.Rising : CastWay.Falling));
                }
            }
            _held[i] = down;
        }

        // Without a kit the rules still know only the sword's intents.
        private static void Flick(DuelEngine engine, CastingHand hand, CastWay way)
        {
            if (engine.IsCaster) engine.Sweep(way, hand);
            else engine.Slash((SlashDirection)(int)way);
        }

        public void Dispose() => Duelist.Dispose();
    }
}
#endif
