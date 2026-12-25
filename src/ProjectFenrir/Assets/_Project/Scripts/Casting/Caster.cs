using System;
using System.Collections.Generic;
using Fenrir.Config;

namespace Fenrir.Casting
{
    /// <summary>
    /// The player's two hands and the casts they make: what each hand holds, who may begin what, when
    /// each cast is let go, leaves the hand and lands, and how one ends early. It knows nothing of
    /// enemies; the fight it is in (<see cref="ICastHost"/>) decides what a landing does.
    ///
    /// The hands are alike. Each holds a choice made in the middle of the fight: the element itself,
    /// one of its spells, or the ward. A press on a hand holding the element begins to gather at
    /// once, before the shape is known, so a tap, a flick and a hold are told apart without waiting:
    /// let go quickly and it is a bolt, move and it is a sweep that way, keep holding and it becomes
    /// a stream. Both hands held on the element gather the great cast. The gathering already done
    /// counts toward whichever it becomes.
    /// </summary>
    public sealed class Caster
    {
        /// <summary>What a hand can hold: the element, its three spells in slot order, the ward.</summary>
        public const int ChoiceElement = 0;
        public const int ChoiceFirstSpell = 1;
        public const int ChoiceLastSpell = 3;
        public const int ChoiceWard = 4;
        public const int Choices = 5;

        private sealed class Unit
        {
            public Hand  Hand;
            public int   Choice = ChoiceElement;
            public Cast  Cast;          // the cast still in this hand: gathering or being let go
            public float Gathered;      // seconds that cast has gathered
            public bool  Undecided;     // pressed, shape not yet known
            public bool  Held;          // the press is still down
            public bool  Spent;         // this press has already become a cast
            public float Recover;       // seconds until the hand is free after a cast left it
            public float SinceLeft = float.PositiveInfinity;
            public bool  Streaming;
            public float StreamNext;
            public int   StreamIndex;
            public bool  Warding;       // holding the ward spell up
            public bool  Joined;        // its part in a cast the other hand carries
            public bool  Armed;         // holds the conjured weapon
        }

        private readonly ElementKit    _kit;
        private readonly ICastHost     _host;
        private readonly CastModifiers _mods;
        private readonly List<Cast>    _flights = new();
        private readonly Unit[]        _units = { new Unit { Hand = Hand.Left }, new Unit { Hand = Hand.Right } };

        private Cast  _great;           // the great cast, carried by both hands
        private float _greatGathered;
        private bool  _greatHeld;
        private bool  _greatSurvived;   // the gathered cast has already been carried through one evasion
        private float _conjuring;       // seconds left of drawing the weapon
        private float _channelled = -1f; // seconds channelling has held; below 0 when not channelling

        public Caster(ElementKit kit, ICastHost host, CastModifiers modifiers = null)
        {
            _kit  = kit ?? throw new ArgumentNullException(nameof(kit));
            _host = host ?? throw new ArgumentNullException(nameof(host));
            _mods = modifiers ?? CastModifiers.None;
        }

        // ── State ─────────────────────────────────────────────────────────────

        public ElementKit Kit => _kit;
        /// <summary>The conjured weapon is held. It fills one hand; the other still casts.</summary>
        public bool Armed => _units[0].Armed || _units[1].Armed;
        public bool IsArmed(Hand hand) => U(hand).Armed;
        /// <summary>Seconds a channel has held, or below 0 when not channelling.</summary>
        public float ChannelSeconds => _channelled;
        public bool Channelling => _channelled >= 0f;
        /// <summary>The bare guard is up. Set by the fight, so the hands can show it.</summary>
        public bool Guarding { get; set; }
        /// <summary>Casts that have left a hand and not yet landed.</summary>
        public IReadOnlyList<Cast> InFlight => _flights;

        /// <summary>What the hand holds: <see cref="ChoiceElement"/>, a spell, or <see cref="ChoiceWard"/>.</summary>
        public int ChoiceOf(Hand hand) => U(hand).Choice;
        /// <summary>The cast still in the hand (for both hands, the great cast), or null.</summary>
        public Cast InHand(Hand hand) => _great ?? U(hand).Cast;
        public bool IsStreaming(Hand hand) => U(hand).Streaming;
        public bool Streaming => _units[0].Streaming || _units[1].Streaming;
        /// <summary>How many hands hold a ward up: 0, 1 or 2.</summary>
        public int WardHands => (_units[0].Warding ? 1 : 0) + (_units[1].Warding ? 1 : 0);

        public bool GatheringGreat => _great != null && _great.Phase == CastPhase.Gather;
        /// <summary>0 to 1: how far the great cast has gathered.</summary>
        public float GreatProgress => GatheringGreat ? Math.Min(1f, _greatGathered / Math.Max(_great.Times.Gather, 1e-4f)) : 0f;
        public bool GreatReady => GatheringGreat && _greatGathered >= _great.Times.Gather;

        /// <summary>The hand can begin something new.</summary>
        public bool IsFree(Hand hand)
        {
            Unit unit = U(hand);
            return _great == null && _conjuring <= 0f && unit.Cast == null && !unit.Joined && unit.Recover <= 0f
                && !unit.Streaming && !unit.Warding;
        }

        public bool AnyFree => IsFree(Hand.Left) || IsFree(Hand.Right);
        public bool BothFree => IsFree(Hand.Left) && IsFree(Hand.Right);

        /// <summary>
        /// A cast occupies a hand: gathering, being let go, or pouring. The bare guard is down for as
        /// long as this holds, and returns by itself afterwards if its button is still held.
        /// </summary>
        public bool Casting => _great != null || _conjuring > 0f
                            || _units[0].Cast != null || _units[1].Cast != null || Streaming;

        /// <summary>
        /// The hands cannot be pulled away for a defence: a cast is being let go, a spell is under
        /// way, or a cast left a hand too recently.
        /// </summary>
        public bool Committed
        {
            get
            {
                if (_conjuring > 0f || (_great != null && _great.Phase == CastPhase.Release)) return true;
                foreach (Unit unit in _units)
                {
                    if (unit.Cast != null && (unit.Cast.Phase == CastPhase.Release || unit.Cast.Shape == CastShape.Burst)) return true;
                    if (unit.Recover > 0f && unit.SinceLeft < GameConfig.AttackCommitSeconds) return true;
                }
                return false;
            }
        }

        public HandState StateOf(Hand hand)
        {
            Unit unit = U(hand);
            if (_great != null) return _great.Phase == CastPhase.Release ? HandState.Casting : HandState.Gathering;
            if (_conjuring > 0f) return HandState.Gathering;
            if (unit.Streaming) return HandState.Streaming;
            if (unit.Warding) return HandState.Warding;
            Cast cast = unit.Cast ?? (unit.Joined ? Other(unit).Cast : null);
            if (cast != null) return cast.Phase == CastPhase.Release ? HandState.Casting : HandState.Gathering;
            if (unit.Recover > 0f) return HandState.Recovering;
            if (Channelling) return HandState.Channelling;
            if (Guarding) return HandState.Warding;
            return unit.Armed ? HandState.Armed : HandState.Empty;
        }

        // ── Intents ───────────────────────────────────────────────────────────

        /// <summary>
        /// Changes what a hand holds, in the middle of the fight and without a pause. False if the
        /// hand is busy, or holds the weapon.
        /// </summary>
        public bool Choose(Hand hand, int choice)
        {
            Unit unit = U(hand);
            if (choice < 0 || choice >= Choices || unit.Armed || !IsFree(hand) || unit.Held) return false;
            if (unit.Choice == choice) return true;
            unit.Choice = choice;
            _host.HandsChanged();
            return true;
        }

        /// <summary>The press on a hand went down. What it does depends on what the hand holds.</summary>
        public void Press(Hand hand)
        {
            Unit unit = U(hand);
            unit.Held  = true;
            unit.Spent = false;
            TryBeginPress(unit);
        }

        /// <summary>The press moved far enough to be a flick. True if the cast in the hand became a sweep.</summary>
        public bool Flick(Hand hand, CastWay way)
        {
            Unit unit = U(hand);
            // Past the point where a press is a hold, no flick is read from it: a drifting finger is not a sweep.
            if (!unit.Undecided || unit.Cast == null || unit.Gathered >= GameConfig.StreamAfterSeconds) return false;
            Decide(unit, CastShape.Sweep, way);
            return true;
        }

        /// <summary>The press on a hand was let go.</summary>
        public void Release(Hand hand)
        {
            Unit unit = U(hand);
            unit.Held = false;
            if (unit.Warding) { unit.Warding = false; _host.HandsChanged(); }
            else if (_greatHeld && _great != null) ReleaseGreat();
            else if (unit.Undecided && unit.Cast != null) Decide(unit, CastShape.Bolt, CastWay.None);
            else if (unit.Streaming) EndStream(unit, null);
        }

        /// <summary>A bolt or a sweep begun in one go, as a key does. False if the hand is not free or holds something else.</summary>
        public bool Begin(Hand hand, CastShape shape, CastWay way)
        {
            Unit unit = U(hand);
            if (!IsFree(unit.Hand) || (shape != CastShape.Bolt && shape != CastShape.Sweep)) return false;
            if (!unit.Armed && unit.Choice != ChoiceElement) return false;
            EndChannel();
            unit.Cast = NewCast(unit, shape, way);
            unit.Gathered  = 0f;
            unit.Undecided = false;
            unit.Spent     = true;
            _host.HandsChanged();
            return true;
        }

        /// <summary>
        /// Both hands begin to gather the great cast, or the hand with the weapon its heavy cut. It
        /// gathers until <see cref="ReleaseGreat"/>.
        /// </summary>
        public bool BeginGreat()
        {
            if (!BothFree) return false;
            Unit armed = _units[0].Armed ? _units[0] : _units[1].Armed ? _units[1] : null;
            if (armed == null && (_units[0].Choice != ChoiceElement || _units[1].Choice != ChoiceElement)) return false;
            EndChannel();
            StartGreat(0f, armed);
            return true;
        }

        /// <summary>
        /// Lets the great cast go. Gathered long enough and paid for, it is released; too early, it
        /// is dropped; without the energy, it fizzles.
        /// </summary>
        public void ReleaseGreat()
        {
            if (!GatheringGreat) return;
            _greatHeld = false;
            if (_greatGathered < _great.Times.Gather) { DropGreat(CastEnd.Cancelled); return; }
            if (!_great.Cut && !_host.Spend(_great.Definition.Cost * _mods.CostScale))
            {
                DropGreat(CastEnd.Fizzled);
                foreach (Unit unit in _units) { unit.Recover = GameConfig.CastFizzleRecoverSeconds; unit.SinceLeft = float.PositiveInfinity; }
                return;
            }
            LetGo(_great);
        }

        /// <summary>
        /// A spell leaves this hand: gathered and let go without a hold, and committed from its
        /// first instant. If the other hand began the same spell a moment ago, the two cast it
        /// together: one cast from both hands. Null if the hand is not free.
        /// </summary>
        public Cast BeginSpell(Hand hand, int slot, CastTimes times)
        {
            Unit unit = U(hand), other = Other(unit);
            if (!IsFree(hand)) return null;
            EndChannel();
            unit.Spent = true;
            if (other.Cast != null && other.Cast.Shape == CastShape.Burst && other.Cast.Slot == slot
                && other.Cast.Phase == CastPhase.Gather && other.Cast.Hand != Hand.Both)
            {
                other.Cast.Hand = Hand.Both;
                unit.Joined = true;
                _host.HandsChanged();
                return other.Cast;
            }
            unit.Cast = new Cast
            {
                Hand = hand, Shape = CastShape.Burst, Slot = slot, Phase = CastPhase.Gather, Times = times, PhaseLeft = times.Gather,
            };
            unit.Gathered  = 0f;
            unit.Undecided = false;
            _host.HandsChanged();
            return unit.Cast;
        }

        /// <summary>
        /// Conjures the weapon into a hand, or lets go of the one held. It is paid for once and stays
        /// until it is let go. False if it could not be done now.
        /// </summary>
        public bool ToggleWeapon(Hand hand = Hand.Right)
        {
            Unit held = _units[0].Armed ? _units[0] : _units[1].Armed ? _units[1] : null;
            if (held != null) return DropWeapon(shattered: false);

            Unit unit = U(hand);
            WeaponDefinition weapon = _kit.Weapon;
            if (weapon == null || !IsFree(unit.Hand) || !_host.Spend(weapon.Cost * _mods.CostScale)) return false;
            EndChannel();
            unit.Armed = true;
            _conjuring = weapon.Gather * _mods.GatherScale;
            _host.WeaponChanged(unit.Hand, true, false);
            _host.HandsChanged();
            return true;
        }

        /// <summary>The weapon leaves the hand: let go, or shattered by its own finisher.</summary>
        public bool DropWeapon(bool shattered)
        {
            foreach (Unit unit in _units)
            {
                if (!unit.Armed) continue;
                if (!shattered && (unit.Cast != null || _great != null)) return false;
                unit.Armed = false;
                _host.WeaponChanged(unit.Hand, false, shattered);
                _host.HandsChanged();
                return true;
            }
            return false;
        }

        /// <summary>
        /// Channelling: standing still with open hands, drawing energy in. Nothing flows for its
        /// first moment, then faster the longer it holds. A cast, a defence or a blow ends it; what
        /// was drawn is kept. False if the hands are not free to begin.
        /// </summary>
        public bool SetChannel(bool held)
        {
            if (!held) { EndChannel(); return true; }
            if (Channelling) return true;
            if (!BothFree) return false;
            _channelled = 0f;
            _host.ChannelChanged(true);
            _host.HandsChanged();
            return true;
        }

        /// <summary>
        /// Pulls the hands back for a defence. Channelling ends, casts still gathering are dropped,
        /// streams stop and wards come down. False while a hand is committed: the defence has to wait.
        /// </summary>
        /// <param name="keepGathered">
        /// A sidestep or a duck: the great cast being gathered is carried through it, once, and may
        /// be let go during it. A step back, or the guard, drops it.
        /// </param>
        public bool Withdraw(bool keepGathered = false)
        {
            EndChannel();
            foreach (Unit unit in _units)
                if (unit.Streaming) EndStream(unit, CastEnd.Cancelled);
            if (Committed) return false;
            if (GatheringGreat && keepGathered && !_greatSurvived) { _greatSurvived = true; return true; }
            if (_great != null) DropGreat(CastEnd.Cancelled);
            foreach (Unit unit in _units)
            {
                if (unit.Cast != null) Drop(unit, CastEnd.Cancelled);
                unit.Warding = false;
                unit.Spent   = true;
                unit.Recover = 0f;
            }
            return true;
        }

        /// <summary>A blow struck the caster: whatever was still in the hands is lost. Casts already flying fly on.</summary>
        public void Break()
        {
            EndChannel();
            if (_great != null) DropGreat(CastEnd.Broken);
            foreach (Unit unit in _units)
            {
                if (unit.Streaming) EndStream(unit, CastEnd.Broken);
                if (unit.Cast != null) Drop(unit, CastEnd.Broken);
                unit.Warding = false;
                unit.Spent   = true;
                unit.Recover = 0f;
            }
        }

        // ── Time ──────────────────────────────────────────────────────────────

        /// <summary>Seconds until something here changes on its own, so the fight can step exactly onto it.</summary>
        public float NextChangeIn
        {
            get
            {
                float next = float.PositiveInfinity;
                if (_great != null)
                {
                    if (_great.Phase == CastPhase.Release) next = _great.PhaseLeft;
                    else if (_greatGathered < _great.Times.Gather) next = _great.Times.Gather - _greatGathered;
                }
                foreach (Unit unit in _units)
                {
                    if (unit.Cast != null)
                        next = Math.Min(next, unit.Cast.Phase == CastPhase.Release || !unit.Undecided
                            ? unit.Cast.PhaseLeft : GameConfig.StreamAfterSeconds - unit.Gathered);
                    if (unit.Streaming) next = Math.Min(next, unit.StreamNext);
                    if (unit.Recover > 0f)
                    {
                        next = Math.Min(next, unit.Recover);
                        if (unit.SinceLeft < GameConfig.AttackCommitSeconds) next = Math.Min(next, GameConfig.AttackCommitSeconds - unit.SinceLeft);
                    }
                }
                foreach (Cast cast in _flights) next = Math.Min(next, cast.PhaseLeft);
                if (_conjuring > 0f) next = Math.Min(next, _conjuring);
                if (Channelling)
                {
                    float due = GameConfig.ChannelStartSeconds + (StepsAt(_channelled) + 1) * GameConfig.ChannelStepSeconds;
                    next = Math.Min(next, due - _channelled);
                }
                return next > 0f ? next : 0f;
            }
        }

        public void Tick(float dt)
        {
            if (dt <= 0f) return;

            if (_conjuring > 0f && (_conjuring -= dt) <= Epsilon) { _conjuring = 0f; _host.HandsChanged(); }
            if (Channelling)
            {
                // Energy arrives in steps the player can see, each a little larger than the last.
                float before = _channelled;
                _channelled += dt;
                int had = StepsAt(before), has = StepsAt(_channelled);
                for (int step = had + 1; step <= has; step++)
                    _host.Gain(Math.Min(GameConfig.ChannelStepMax, GameConfig.ChannelStepEnergy + (step - 1) * GameConfig.ChannelStepGrowth)
                               * _mods.ChannelScale);
            }

            TickGreat(dt);
            foreach (Unit unit in _units)
            {
                if (unit.Recover > 0f && (unit.Recover -= dt) <= Epsilon) { unit.Recover = 0f; _host.HandsChanged(); }
                if (unit.SinceLeft < float.MaxValue) unit.SinceLeft += dt;
                if (unit.Warding && !_host.Spend(_kit.Ward.Drain * _mods.CostScale * dt))
                {
                    unit.Warding = false;
                    _host.Ended(new Cast { Hand = unit.Hand, Shape = CastShape.Ward }, CastEnd.Fizzled);
                    _host.HandsChanged();
                }
                TickHand(unit, dt);
            }
            TickFlights(dt);
            foreach (Unit unit in _units) TickStream(unit, dt);
            foreach (Unit unit in _units) TryBeginPress(unit);
        }

        private void TickGreat(float dt)
        {
            if (_great == null) return;
            if (_great.Phase == CastPhase.Gather) { _greatGathered += dt; return; }

            _great.PhaseLeft -= dt;
            if (_great.PhaseLeft > Epsilon) return;
            Cast cast = _great;
            _great = null;
            foreach (Unit unit in _units) { unit.Recover = cast.Times.Recover; unit.SinceLeft = 0f; }
            Fly(cast);
        }

        private void TickHand(Unit unit, float dt)
        {
            Cast cast = unit.Cast;
            if (cast == null) return;

            if (cast.Phase == CastPhase.Gather)
            {
                unit.Gathered += dt;
                if (unit.Undecided)
                {
                    if (unit.Gathered + Epsilon >= GameConfig.StreamAfterSeconds) DecideHeld(unit);
                    return;
                }
                cast.PhaseLeft -= dt;
                if (cast.PhaseLeft > Epsilon) return;

                float cost = cast.Definition != null ? cast.Definition.Cost * _mods.CostScale : 0f;
                if (!cast.Cut && cost > 0f && !_host.Spend(cost))
                {
                    Drop(unit, CastEnd.Fizzled);
                    unit.Recover   = GameConfig.CastFizzleRecoverSeconds;
                    unit.SinceLeft = float.PositiveInfinity;
                    return;
                }
                LetGo(cast);
                return;
            }

            cast.PhaseLeft -= dt;
            if (cast.PhaseLeft > Epsilon) return;

            // It leaves the hand: the hand recovers while the cast flies.
            unit.Cast      = null;
            unit.Recover   = cast.Times.Recover;
            unit.SinceLeft = 0f;
            Unit other = Other(unit);
            if (other.Joined)
            {
                other.Joined    = false;
                other.Recover   = cast.Times.Recover;
                other.SinceLeft = 0f;
            }
            Fly(cast);
        }

        private void Fly(Cast cast)
        {
            int count = cast.Definition != null ? Math.Max(1, cast.Definition.Count) : 1;
            for (int i = 0; i < count; i++)
            {
                Cast flying = i == 0 ? cast : Copy(cast, i);
                flying.Phase     = CastPhase.Flight;
                flying.PhaseLeft = cast.Times.Flight + i * (cast.Definition?.Interval ?? 0f);
                _flights.Add(flying);
            }
            _host.HandsChanged();
            // A cast with no flight lands in the same instant it leaves the hand.
            TickFlights(0f);
        }

        private void TickFlights(float dt)
        {
            for (int i = 0; i < _flights.Count; i++) _flights[i].PhaseLeft -= dt;
            // Landing may start or end other casts; take them one at a time, soonest first.
            while (true)
            {
                Cast due = null;
                foreach (Cast cast in _flights)
                    if (cast.PhaseLeft <= Epsilon && (due == null || cast.PhaseLeft < due.PhaseLeft)) due = cast;
                if (due == null) return;
                _flights.Remove(due);
                due.Phase     = CastPhase.Landing;
                due.PhaseLeft = 0f;
                _host.Landed(due);
            }
        }

        private void TickStream(Unit unit, float dt)
        {
            if (!unit.Streaming) return;
            unit.StreamNext -= dt;
            while (unit.Streaming && unit.StreamNext <= Epsilon)
            {
                ShapeDefinition stream = _kit.Stream;
                if (!_host.Spend(stream.Cost * _mods.CostScale * stream.Interval)) { EndStream(unit, CastEnd.Fizzled); return; }
                unit.StreamNext += stream.Interval;
                _host.Landed(new Cast
                {
                    Hand = unit.Hand, Shape = CastShape.Stream, Phase = CastPhase.Landing, Definition = stream,
                    Times = stream.Times(_host.TargetNear), Index = unit.StreamIndex++,
                });
            }
        }

        // ── Parts ─────────────────────────────────────────────────────────────

        /// <summary>How many steps of energy a channel has given after this many seconds.</summary>
        private static int StepsAt(float seconds)
            => seconds < GameConfig.ChannelStartSeconds ? 0
             : (int)Math.Floor((seconds - GameConfig.ChannelStartSeconds + Epsilon) / GameConfig.ChannelStepSeconds);

        private Unit U(Hand hand) => _units[hand == Hand.Left ? 0 : 1];
        private Unit Other(Unit unit) => _units[unit.Hand == Hand.Left ? 1 : 0];
        private void TryBeginPress(Unit unit)
        {
            if (!unit.Held || unit.Spent || !IsFree(unit.Hand)) return;
            unit.Spent = true;
            EndChannel();

            if (!unit.Armed && unit.Choice == ChoiceWard)
            {
                if (_host.Energy <= 0f) { _host.Ended(new Cast { Hand = unit.Hand, Shape = CastShape.Ward }, CastEnd.Fizzled); return; }
                unit.Warding = true;
                _host.HandsChanged();
                return;
            }
            if (!unit.Armed && unit.Choice != ChoiceElement)
            {
                _host.SpellPressed(unit.Hand, unit.Choice - ChoiceFirstSpell);
                return;
            }
            // Begun as a bolt; a flick or a hold may yet make it something else.
            unit.Cast = NewCast(unit, CastShape.Bolt, CastWay.None);
            unit.Gathered  = 0f;
            unit.Undecided = true;
            _host.HandsChanged();
        }

        /// <summary>The undecided cast in the hand becomes a bolt or a sweep, keeping what it has gathered.</summary>
        private void Decide(Unit unit, CastShape shape, CastWay way)
        {
            unit.Undecided = false;
            Cast cast = NewCast(unit, shape, way);
            cast.PhaseLeft = Math.Max(0f, cast.Times.Gather - unit.Gathered);
            unit.Cast = cast;
        }

        /// <summary>
        /// Held past the point where it could be a tap. The hand with the weapon gathers its heavy
        /// cut. If the other hand, on the element too, has also been held that long, the two gather
        /// the great cast. Otherwise a stream.
        /// </summary>
        private void DecideHeld(Unit unit)
        {
            Unit other = Other(unit);
            bool together = !other.Armed && other.Held && other.Choice == ChoiceElement
                         && (other.Streaming || (other.Undecided && other.Gathered + Epsilon >= GameConfig.StreamAfterSeconds));
            if (unit.Armed || together)
            {
                float gathered = unit.Gathered;
                unit.Cast = null;
                unit.Undecided = false;
                if (!unit.Armed)
                {
                    if (other.Undecided) { other.Cast = null; other.Undecided = false; }
                    if (other.Streaming) { other.Streaming = false; _host.StreamChanged(other.Hand, false, null); }
                }
                StartGreat(gathered, unit.Armed ? unit : null);
                return;
            }

            ShapeDefinition stream = _kit.Stream;
            if (stream == null || _host.Energy < GameConfig.StreamMinEnergy) return;   // stays a bolt until let go
            unit.Undecided = false;
            unit.Cast      = null;
            unit.Streaming = true;
            unit.StreamIndex = 0;
            unit.StreamNext  = stream.Release + (_host.TargetNear ? stream.FlightNear : stream.FlightFar) * _mods.FlightScale;
            _host.StreamChanged(unit.Hand, true, null);
            _host.HandsChanged();
        }

        /// <param name="armed">The hand whose weapon gathers a heavy cut, or null for the great cast of both hands.</param>
        private void StartGreat(float gathered, Unit armed)
        {
            ShapeDefinition great = _kit.Great;
            _greatHeld     = true;
            _greatSurvived = false;
            _greatGathered = gathered;
            _great = new Cast
            {
                Hand = armed?.Hand ?? Hand.Both, Shape = CastShape.Great, Cut = armed != null, Phase = CastPhase.Gather,
                Definition = great, Times = Scaled(great, armed != null),
            };
            _great.PhaseLeft = _great.Times.Gather;
            _host.HandsChanged();
        }

        private Cast NewCast(Unit unit, CastShape shape, CastWay way)
        {
            ShapeDefinition definition = _kit.Of(shape);
            var cast = new Cast
            {
                Hand = unit.Hand, Shape = unit.Armed ? CastShape.Weapon : shape, Way = way, Cut = unit.Armed,
                Phase = CastPhase.Gather, Definition = definition, Times = Scaled(definition, unit.Armed),
            };
            cast.PhaseLeft = cast.Times.Gather;
            return cast;
        }

        /// <summary>The kit's seconds with the modifiers applied; a cut has no flight but may need a step in.</summary>
        private CastTimes Scaled(ShapeDefinition definition, bool cut)
        {
            bool  near    = _host.TargetNear;
            float flight  = cut ? (near ? 0f : _kit.Weapon.Reach) : (near ? definition.FlightNear : definition.FlightFar) * _mods.FlightScale;
            float recover = definition.Recover * _mods.RecoverScale * (cut ? _kit.Weapon.CutRecover : 1f);
            return new CastTimes(definition.Gather * _mods.GatherScale, definition.Release, flight, recover);
        }

        private void LetGo(Cast cast)
        {
            _greatHeld = false;
            // The flight is measured to where the enemy stands now, not where it stood at the first touch.
            if (cast.Definition != null)
                cast.Times = new CastTimes(cast.Times.Gather, cast.Times.Release, Scaled(cast.Definition, cast.Cut).Flight, cast.Times.Recover);
            cast.Phase     = CastPhase.Release;
            cast.PhaseLeft = cast.Times.Release;
            _host.Released(cast);
            _host.HandsChanged();
        }

        private void Drop(Unit unit, CastEnd how)
        {
            Cast cast = unit.Cast;
            unit.Cast      = null;
            unit.Undecided = false;
            Other(unit).Joined = false;
            if (cast == null) return;
            cast.Phase = CastPhase.None;
            _host.Ended(cast, how);
            _host.HandsChanged();
        }

        private void DropGreat(CastEnd how)
        {
            Cast cast = _great;
            _great     = null;
            _greatHeld = false;
            foreach (Unit unit in _units) unit.Spent = true;
            if (cast == null) return;
            cast.Phase = CastPhase.None;
            _host.Ended(cast, how);
            _host.HandsChanged();
        }

        private void EndStream(Unit unit, CastEnd? how)
        {
            if (!unit.Streaming) return;
            unit.Streaming = false;
            unit.Spent     = true;
            unit.Recover   = _kit.Stream.Recover * _mods.RecoverScale;
            unit.SinceLeft = 0f;
            _host.StreamChanged(unit.Hand, false, how);
            _host.HandsChanged();
        }

        private void EndChannel()
        {
            if (!Channelling) return;
            _channelled = -1f;
            _host.ChannelChanged(false);
            _host.HandsChanged();
        }

        private static Cast Copy(Cast cast, int index) => new Cast
        {
            Hand = cast.Hand, Shape = cast.Shape, Way = cast.Way, Cut = cast.Cut, Slot = cast.Slot, Index = index,
            Times = cast.Times, Definition = cast.Definition,
        };

        private const float Epsilon = 1e-5f;
    }
}
