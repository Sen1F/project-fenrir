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
    /// The hands are alike. Each holds one of the element's spells, chosen in the middle of the
    /// fight. A press begins to gather at once, before its meaning is known, so a tap, a flick and a
    /// hold are told apart without waiting: let go quickly and it is a bolt, move and it is a sweep
    /// that way (both free), keep holding and it becomes the paid spell of that hand, gathered until
    /// the press is let go. The same spell held in both hands is the great cast. The gathering
    /// already done counts toward whichever it becomes.
    /// </summary>
    public sealed class Caster
    {
        /// <summary>What a hand can hold: one of the element's spells, by slot.</summary>
        public const int Choices = 3;

        private sealed class Unit
        {
            public Hand  Hand;
            public int   Choice;
            public bool  HeldSpell;     // the cast in this hand is its paid spell, gathering until the press is let go
            public bool  Carried;       // that gathered spell has already been carried through one evasion
            public Cast  Cast;          // the cast still in this hand: gathering or being let go
            public float Gathered;      // seconds that cast has gathered
            public bool  Undecided;     // pressed, shape not yet known
            public bool  Held;          // the press is still down
            public bool  Spent;         // this press has already become a cast
            public bool  LongPress;     // this press has been down too long to be a tap or a flick
            public float Recover;       // seconds until the hand is free after a cast left it
            public float SinceLeft = float.PositiveInfinity;
            public bool  Streaming;
            public float StreamNext;
            public int   StreamIndex;
            public float StreamInterval;
            public float StreamRecover;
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
        private float _conjuring;       // seconds left of drawing the weapon
        private int   _weaponUses;      // cuts the weapon has left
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
        /// <summary>Cuts the weapon has left, and that as a share of what it began with: 1 fresh, 0 gone.</summary>
        public int   WeaponUsesLeft => Armed ? _weaponUses : 0;
        public float WeaponLeft => Armed && _kit.Weapon != null ? (float)_weaponUses / Math.Max(1, _kit.Weapon.Uses) : 0f;
        /// <summary>Seconds a channel has held, or below 0 when not channelling.</summary>
        public float ChannelSeconds => _channelled;
        public bool Channelling => _channelled >= 0f;
        /// <summary>The bare guard is up. Set by the fight, so the hands can show it.</summary>
        public bool Guarding { get; set; }
        /// <summary>The caster is reeling: no hand begins anything until it ends. Set by the fight.</summary>
        public bool Stopped { get; set; }
        /// <summary>The press on this hand is down and has not yet become anything.</summary>
        public bool Pending(Hand hand) => U(hand).Held && !U(hand).Spent;
        /// <summary>Casts that have left a hand and not yet landed.</summary>
        public IReadOnlyList<Cast> InFlight => _flights;

        /// <summary>The slot of the spell the hand holds.</summary>
        public int ChoiceOf(Hand hand) => U(hand).Choice;
        /// <summary>The cast still in the hand (for both hands, the great cast), or null.</summary>
        public Cast InHand(Hand hand) => _great ?? U(hand).Cast;
        public bool IsStreaming(Hand hand) => U(hand).Streaming;
        public bool Streaming => _units[0].Streaming || _units[1].Streaming;
        public bool GatheringGreat => _great != null && _great.Phase == CastPhase.Gather;
        /// <summary>0 to 1: how far the great cast has gathered.</summary>
        public float GreatProgress => GatheringGreat ? Math.Min(1f, _greatGathered / Math.Max(_great.Times.Gather, 1e-4f)) : 0f;
        public bool GreatReady => GatheringGreat && _greatGathered >= _great.Times.Gather;

        /// <summary>The hand can begin something new.</summary>
        public bool IsFree(Hand hand)
        {
            Unit unit = U(hand);
            return !Stopped && _great == null && _conjuring <= 0f && unit.Cast == null && !unit.Joined && unit.Recover <= 0f
                && !unit.Streaming;
        }

        public bool AnyFree => IsFree(Hand.Left) || IsFree(Hand.Right);
        public bool BothFree => IsFree(Hand.Left) && IsFree(Hand.Right);

        /// <summary>
        /// A cast occupies a hand: gathering, being let go, or pouring. The bare guard is down for as
        /// long as this holds, and returns by itself afterwards if its button is still held.
        /// </summary>
        /// <summary>The weapon is being drawn into the hand.</summary>
        public bool Conjuring => _conjuring > 0f;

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
                    if (unit.Cast != null && (unit.Cast.Phase == CastPhase.Release
                                              || (unit.Cast.Shape == CastShape.Burst && !unit.HeldSpell))) return true;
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
            Cast cast = unit.Cast ?? (unit.Joined ? Other(unit).Cast : null);
            if (cast != null) return cast.Phase == CastPhase.Release ? HandState.Casting : HandState.Gathering;
            if (unit.Recover > 0f) return HandState.Recovering;
            if (Channelling) return HandState.Channelling;
            if (Guarding) return HandState.Warding;
            return unit.Armed ? HandState.Armed : HandState.Empty;
        }

        // ── Intents ───────────────────────────────────────────────────────────

        /// <summary>
        /// Changes what a hand holds, in the middle of the fight and without a pause: also while the
        /// hand recovers, waits to begin a press or the caster reels. False while it casts or holds the weapon.
        /// </summary>
        public bool Choose(Hand hand, int choice)
        {
            Unit unit = U(hand);
            if (choice < 0 || choice >= Choices || unit.Armed || CastsWith(hand)) return false;
            if (unit.Choice == choice) return true;
            unit.Choice = choice;
            _host.HandsChanged();
            return true;
        }

        /// <summary>A cast is in this hand or it takes part in one: gathering, being let go or pouring.</summary>
        public bool CastsWith(Hand hand) => _great != null || U(hand).Cast != null || U(hand).Joined || U(hand).Streaming;

        /// <summary>The press on a hand went down. What it does depends on what the hand holds.</summary>
        public void Press(Hand hand)
        {
            Unit unit = U(hand);
            unit.Held  = true;
            unit.Spent = false;
            unit.LongPress = false;
            TryBeginPress(unit);
        }

        /// <summary>The press on this hand is still down and has become a hold: its movement means nothing any more.</summary>
        public bool HoldsLong(Hand hand) => U(hand).Held && U(hand).LongPress;

        /// <summary>The waiting press on a hand has been read as something else; it begins nothing of its own.</summary>
        public void SpendPress(Hand hand) => U(hand).Spent = true;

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
            // The heavy cut of the weapon belongs to the hand that holds it; the other lets go only of its own.
            if (_greatHeld && _great != null && (!_great.Cut || unit.Armed)) ReleaseGreat();
            else if (unit.HeldSpell && unit.Cast != null) ReleaseHeldSpell(unit);
            else if (unit.Undecided && unit.Cast != null) Decide(unit, CastShape.Bolt, CastWay.None);
            else if (unit.Streaming) EndStream(unit, null);
        }

        /// <summary>
        /// The press on a hand ends without meaning anything, as when the game is paused: what it was
        /// gathering is dropped and nothing is paid. A pour stops as if let go.
        /// </summary>
        public void Forget(Hand hand)
        {
            Unit unit = U(hand);
            bool held = unit.Held;
            unit.Held  = false;
            unit.Spent = true;
            if (!held) return;
            if (_greatHeld && _great != null && (!_great.Cut || unit.Armed)) DropGreat(CastEnd.Cancelled);
            else if (unit.Cast != null && (unit.HeldSpell || unit.Undecided)) Drop(unit, CastEnd.Cancelled);
            else if (unit.Streaming) EndStream(unit, null);
        }

        /// <summary>A bolt or a sweep begun in one go, as a key does. False if the hand is not free or holds something else.</summary>
        public bool Begin(Hand hand, CastShape shape, CastWay way)
        {
            Unit unit = U(hand);
            if (!IsFree(unit.Hand) || (shape != CastShape.Bolt && shape != CastShape.Sweep)) return false;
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
            if (armed == null && _units[0].Choice != _units[1].Choice) return false;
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
            // A second ask while it is still being drawn is a slip of the finger, not a wish to drop it.
            if (Conjuring) return false;
            Unit held = _units[0].Armed ? _units[0] : _units[1].Armed ? _units[1] : null;
            if (held != null) return DropWeapon(shattered: false);

            Unit unit = U(hand);
            WeaponDefinition weapon = _kit.Weapon;
            if (weapon == null || !IsFree(unit.Hand) || !_host.Spend(weapon.Cost * _mods.CostScale)) return false;
            EndChannel();
            unit.Armed  = true;
            _weaponUses = weapon.Uses;
            _conjuring = weapon.Gather * _mods.GatherScale;
            _host.WeaponChanged(unit.Hand, true, false, false);
            _host.HandsChanged();
            return true;
        }

        /// <summary>The weapon leaves the hand: let go, or shattered by its own finisher.</summary>
        public bool DropWeapon(bool shattered, bool spent = false)
        {
            foreach (Unit unit in _units)
            {
                if (!unit.Armed) continue;
                if (!shattered && !spent && (unit.Cast != null || _great != null)) return false;
                if (spent && _great != null) DropGreat(CastEnd.Cancelled);
                unit.Armed  = false;
                _weaponUses = 0;
                _host.WeaponChanged(unit.Hand, false, shattered, spent);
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
        /// A sidestep or a duck: one hand's gathered spell is carried through it, once, and may be
        /// let go during it. The great cast is always dropped, and so is everything by a step back
        /// or the guard.
        /// </param>
        public bool Withdraw(bool keepGathered = false)
        {
            EndChannel();
            // Asked before a pour stops: the pour leaves its own hand to recover, which must not keep
            // what the other hand holds.
            bool committed = Committed, poured = Streaming;
            if (!committed && _great != null) DropGreat(CastEnd.Cancelled);
            foreach (Unit unit in _units)
            {
                if (unit.Streaming) { EndStream(unit, CastEnd.Cancelled); continue; }
                if (committed) continue;
                if (unit.HeldSpell && unit.Cast != null && keepGathered && !unit.Carried) { unit.Carried = true; continue; }
                if (unit.Cast != null) Drop(unit, CastEnd.Cancelled);
                // What a cast already let go still costs is paid in full: a defence does not shorten it.
                unit.Spent   = true;
            }
            return !committed && !poured;
        }

        /// <summary>A blow struck the caster: whatever was still in the hands is lost. Casts already flying fly on.</summary>
        /// <param name="keepChannel">The blow was too light to end this element's drawing.</param>
        public void Break(bool keepChannel = false)
        {
            if (!keepChannel) EndChannel();
            if (_great != null) DropGreat(CastEnd.Broken);
            foreach (Unit unit in _units)
            {
                if (unit.Streaming) EndStream(unit, CastEnd.Broken);
                if (unit.Cast != null) Drop(unit, CastEnd.Broken);
                unit.Spent   = true;
                unit.Recover = 0f;
            }
            // The cut knocked away was the weapon's last: it is gone all the same.
            if (Armed && _weaponUses <= 0) DropWeapon(shattered: false, spent: true);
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
                    if (unit.Cast != null && unit.HeldSpell && unit.Cast.Phase == CastPhase.Gather)
                    {
                        float full = unit.Cast.Times.Gather;
                        next = Math.Min(next, (unit.Gathered < full ? full : full + GameConfig.HeldSpellFadeSeconds) - unit.Gathered);
                    }
                    else if (unit.Cast != null)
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
                    float due = _kit.Draw.StartSeconds + (StepsAt(_channelled) + 1) * _kit.Draw.StepSeconds;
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
                    _host.Gain(_kit.Draw.StepEnergy(step) * _mods.ChannelScale);
            }

            // Every clock moves before anything happens: what begins in this step starts with its full
            // time, or a long frame would shorten it.
            foreach (Unit unit in _units)
            {
                if (unit.Recover > 0f && (unit.Recover -= dt) <= Epsilon) { unit.Recover = 0f; _host.HandsChanged(); }
                if (unit.SinceLeft < float.MaxValue) unit.SinceLeft += dt;
                if (unit.Streaming) unit.StreamNext -= dt;
            }
            foreach (Cast cast in _flights) cast.PhaseLeft -= dt;

            TickGreat(dt);
            foreach (Unit unit in _units) TickHand(unit, dt);
            LandDue();
            foreach (Unit unit in _units) PourDue(unit);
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
                if (unit.HeldSpell)
                {
                    // Held ready for too long, it fades: nothing was paid, nothing is cast.
                    if (unit.Gathered >= cast.Times.Gather + GameConfig.HeldSpellFadeSeconds - Epsilon) Drop(unit, CastEnd.Cancelled);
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
            bool lastCut = cast.Cut && unit.Armed && _weaponUses <= 0;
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
            // The cut that emptied the weapon still counts; the weapon is gone after it.
            if (lastCut && unit.Armed) DropWeapon(shattered: false, spent: true);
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
            LandDue();
        }

        private void LandDue()
        {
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

        private void PourDue(Unit unit)
        {
            while (unit.Streaming && unit.StreamNext <= Epsilon)
            {
                if (!_host.Poured(unit.Hand, unit.Choice, unit.StreamIndex, out bool last)) { EndStream(unit, CastEnd.Fizzled); return; }
                unit.StreamIndex++;
                unit.StreamNext += unit.StreamInterval;
                if (last) EndStream(unit, null);
            }
        }

        // ── Parts ─────────────────────────────────────────────────────────────

        /// <summary>How many steps of energy a channel has given after this many seconds.</summary>
        private int StepsAt(float seconds)
            => seconds < _kit.Draw.StartSeconds ? 0
             : (int)Math.Floor((seconds - _kit.Draw.StartSeconds + Epsilon) / _kit.Draw.StepSeconds);

        private Unit U(Hand hand) => _units[hand == Hand.Left ? 0 : 1];
        private Unit Other(Unit unit) => _units[unit.Hand == Hand.Left ? 1 : 0];
        private void TryBeginPress(Unit unit)
        {
            if (!unit.Held || unit.Spent || !IsFree(unit.Hand)) return;
            unit.Spent = true;
            EndChannel();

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
        /// cut. If the other hand holds the same spell and has also been held that long, the two
        /// gather the great cast. Otherwise the hand gathers its own paid spell, or pours it.
        /// </summary>
        private void DecideHeld(Unit unit)
        {
            unit.LongPress = true;
            Unit other = Other(unit);
            bool otherHolds = other.HeldSpell && other.Cast != null && other.Cast.Phase == CastPhase.Gather;
            bool together = !unit.Armed && !other.Armed && other.Held && other.Choice == unit.Choice
                         && (otherHolds || other.Streaming
                             || (other.Undecided && other.Gathered + Epsilon >= GameConfig.StreamAfterSeconds));
            if (unit.Armed || together)
            {
                float gathered = unit.Gathered;
                unit.Cast = null;
                unit.Undecided = false;
                if (together)
                {
                    gathered = Math.Max(gathered, other.Gathered);
                    other.Cast = null; other.Undecided = false; other.HeldSpell = false;
                    if (other.Streaming) { other.Streaming = false; _host.StreamChanged(other.Hand, false, null); }
                }
                StartGreat(gathered, unit.Armed ? unit : null);
                return;
            }

            CastDelivery? delivery = _host.SpellHeld(unit.Hand, unit.Choice, out CastTimes times);
            if (delivery == null) return;   // nothing to hold: it stays a bolt until let go

            unit.Undecided = false;
            if (delivery == CastDelivery.Gather)
            {
                unit.Cast = new Cast
                {
                    Hand = unit.Hand, Shape = CastShape.Burst, Slot = unit.Choice, Phase = CastPhase.Gather, Times = times,
                    PhaseLeft = times.Gather,
                };
                unit.HeldSpell = true;
                unit.Carried   = false;
                _host.HandsChanged();
                return;
            }

            // It pours: a step each interval for as long as the press is held.
            unit.Cast           = null;
            unit.Streaming      = true;
            unit.StreamIndex    = 0;
            unit.StreamInterval = Math.Max(times.Gather, GameConfig.DuelMinSubstepSeconds);
            unit.StreamRecover  = times.Recover;
            unit.StreamNext     = unit.StreamInterval;
            _host.StreamChanged(unit.Hand, true, null);
            _host.HandsChanged();
        }

        /// <summary>The press holding a gathered spell was let go: paid for and cast if it had gathered, dropped if not.</summary>
        private void ReleaseHeldSpell(Unit unit)
        {
            Cast cast = unit.Cast;
            if (unit.Gathered + Epsilon < cast.Times.Gather) { Drop(unit, CastEnd.Cancelled); return; }
            if (!_host.SpellPaid(cast))
            {
                Drop(unit, CastEnd.Fizzled);
                unit.Recover   = GameConfig.CastFizzleRecoverSeconds;
                unit.SinceLeft = float.PositiveInfinity;
                return;
            }
            unit.HeldSpell = false;
            LetGo(cast);
        }

        /// <param name="armed">The hand whose weapon gathers a heavy cut, or null for the great cast of both hands.</param>
        private void StartGreat(float gathered, Unit armed)
        {
            ShapeDefinition great = _kit.Great;
            _greatHeld     = true;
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
            if (cast.Cut && cast.Shape != CastShape.Great && _weaponUses > 0)
            {
                _weaponUses--;
                _host.WeaponWorn(cast.Hand, WeaponLeft, _weaponUses);
            }
            _host.Released(cast);
            _host.HandsChanged();
        }

        private void Drop(Unit unit, CastEnd how)
        {
            Cast cast = unit.Cast;
            unit.Cast      = null;
            unit.Undecided = false;
            unit.HeldSpell = false;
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
            unit.Recover   = unit.StreamRecover * _mods.RecoverScale;
            unit.SinceLeft = float.PositiveInfinity;   // it stops at any time: the hand rests, but may be pulled away at once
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
