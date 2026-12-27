using System;
using Fenrir.Casting;
using Fenrir.Config;
using Fenrir.Traits;

namespace Fenrir.Duel
{
    /// <summary>
    /// The player as a caster. With a kit in the setup, the two hands of <see cref="Caster"/> take
    /// the place of the sword: this part of the fight passes the player's intents to them and
    /// decides what each cast does when it lands. Without a kit none of this runs.
    ///
    /// What sets one element apart from another is read from its kit, never from its name.
    /// </summary>
    public sealed partial class DuelEngine : ICastHost
    {
        private const int HandShift = 8;   // a kept cast remembers its hand above its direction

        private Caster _caster;
        private Temper _temper;
        private bool   _holdsTemper;                       // the strengthening now unspent came from a spell that keeps the temper
        private AgainstDefinition _against;                // the element's pair against the enemy in front
        private bool   _guardFresh;
        private readonly float[] _poured = new float[2];   // damage dealt by the pour under way, by hand
        private bool   _drawBroken;                        // a blow is ending the channel under way
        private bool   _drawnUnderThreat;                  // the channel under way began with the enemy not open, and has not been signalled
        private float  _drawn;                             // energy drawn by the channel under way
        private float  _answerIn = float.PositiveInfinity; // seconds until a wary enemy gets away from the punish it expected
        private int    _punish;                            // how the broken guard under way was first punished; 0 = not yet
        private readonly int[] _punished = new int[GameConfig.PunishesBeforeAnswer];   // the last broken guards, newest first
        // A spell chosen while its hand still casts, by hand: kept like an input, beside the one other kept input.
        private readonly int[]   _chosen   = { NotChosen, NotChosen };
        private readonly float[] _chosenAt = new float[2];
        private const int NotChosen = -1;
        private bool   _drawWanted;                        // drawing is held but could not begin yet
        private CastShape _rowShape;                       // light casts of one shape landed in a row on the guard
        private int    _row;

        public bool IsCaster => _caster != null;
        /// <summary>The player's hands, or null in a fight without casting.</summary>
        public Caster Hands => _caster;
        public bool IsChannelling => _caster != null && _caster.Channelling;
        public bool IsArmed       => _caster != null && _caster.Armed;
        public bool IsStreaming   => _caster != null && _caster.Streaming;
        /// <summary>The share of the conjured weapon's uses that is left: 1 fresh, 0 none held.</summary>
        public float WeaponLeft   => _caster != null ? _caster.WeaponLeft : 0f;
        /// <summary>The element's temper in this fight (for Fire, its heat), or null if it has none.</summary>
        public Temper Temper => _temper;
        /// <summary>Marks lying on the enemy in front.</summary>
        public int  Marks => Front != null && MarkKind is StatusKind kind ? Front.Statuses.Stacks(kind) : 0;

        private bool  HandsCommitted => _caster != null && _caster.Committed;
        private float PerfectWindow  => IsCaster
            ? Math.Max(GameConfig.PerfectBlockWindow, GameConfig.ParryWindowSeconds) : GameConfig.PerfectBlockWindow;
        private StatusKind? MarkKind => _setup.Kit?.Mark?.Kind;
        private int   EmpowerCasts   => _against != null && _against.EmpowerCasts > 0 ? _against.EmpowerCasts : 1;

        private void BeginCasting()
        {
            if (_setup.Kit == null) return;
            _caster  = new Caster(_setup.Kit, this, _setup.CastModifiers);
            _against = _setup.Kit.AgainstEnemy(_enemies[0].Definition.Id);
            if (_setup.Kit.Temper != null) _temper = new Temper(_setup.Kit.Temper);
            Energy   = Math.Min(GameConfig.EnergyMax, Math.Max(0f, _setup.CasterEnergy ?? GameConfig.EnergyMax));
            foreach (DuelEnemy enemy in _enemies)
            {
                enemy.GuardCeiling = GameConfig.EnemyGuardMax * Math.Min(1f, Math.Max(0f, _setup.EnemyGuardStart));
                enemy.Guard    = enemy.GuardCeiling;
                enemy.Distance = 1f;
                enemy.Movement = EnemyMovement.Stalking;
                enemy.MaxHp   *= enemy.Definition.CasterHealthScale;
                enemy.Hp       = enemy.MaxHp;
            }
        }

        // ── Intents ───────────────────────────────────────────────────────────

        /// <summary>
        /// The press on a hand went down. Let go quickly it is a bolt, flicked a sweep, held the
        /// paid spell of that hand; both hands held with the same spell gather the great cast.
        /// </summary>
        public void HandPress(Hand hand)
        {
            if (!IsCaster || Outcome != DuelOutcome.Ongoing) return;
            _caster.Press(hand);
        }

        /// <summary>
        /// The press moved far enough to be a flick: a sweep that way, and the parry of a blow it is
        /// thrown against. Kept for the first instant it can happen if the hand is busy.
        /// </summary>
        public bool HandFlick(Hand hand, CastWay way)
        {
            if (!IsCaster || Outcome != DuelOutcome.Ongoing || way == CastWay.None) return false;
            // Pouring or gathering, a drifting finger is not a flick, now or later.
            if (_caster.HoldsLong(hand)) return false;
            return SweepOrKeep(hand, way);
        }

        private bool SweepOrKeep(Hand hand, CastWay way)
        {
            if (_caster.Flick(hand, way) || _caster.Begin(hand, CastShape.Sweep, way))
            {
                Flicked(way);
                return true;
            }
            // The waiting press is this flick: it must not also begin, or be let go, as a bolt.
            _caster.SpendPress(hand);
            return Buffer(Intent.Slash, ((int)hand << HandShift) | (int)way);
        }

        /// <summary>The press on a hand was let go. A tap that could not begin yet is kept as a bolt.</summary>
        public void HandRelease(Hand hand)
        {
            if (!IsCaster) return;
            bool pending = _caster.Pending(hand);
            _caster.Release(hand);
            // Letting go is not a newer wish than an evasion asked for after the press.
            if (pending && Outcome == DuelOutcome.Ongoing && _buffered != Intent.Evade) Buffer(Intent.Jab, (int)hand << HandShift);
        }

        /// <summary>The press on a hand ends without meaning anything, as for a pause: it casts nothing and costs nothing.</summary>
        public void HandForget(Hand hand)
        {
            if (IsCaster) _caster.Forget(hand);
        }

        /// <summary>A bolt in one go, as a key gives it.</summary>
        public bool Bolt(Hand hand = Hand.Right)
        {
            if (!IsCaster || Outcome != DuelOutcome.Ongoing) return false;
            return _caster.Begin(hand, CastShape.Bolt, CastWay.None) || Buffer(Intent.Jab, (int)hand << HandShift);
        }

        /// <summary>A sweep in one go, as an arrow key gives it.</summary>
        public bool Sweep(CastWay way, Hand hand = Hand.Right)
            => IsCaster && Outcome == DuelOutcome.Ongoing && way != CastWay.None && SweepOrKeep(hand, way);

        /// <summary>
        /// Puts the spell of a slot into a hand, in the middle of the fight. True if it happened or is
        /// kept for the moment the cast in that hand has left it.
        /// </summary>
        public bool Choose(Hand hand, int slot)
        {
            if (!IsCaster || slot < 0 || slot >= Math.Min(SpellCount, Caster.Choices) || !IsSpellUnlocked(slot)) return false;
            int h = hand == Hand.Left ? 0 : 1;
            _chosen[h] = NotChosen;
            if (_caster.CastsWith(hand) && !_caster.IsArmed(hand) && Outcome == DuelOutcome.Ongoing)
            {
                _chosen[h]   = slot;
                _chosenAt[h] = Time;
                return true;
            }
            if (!_caster.Choose(hand, slot)) return false;
            Raise(new DuelEvent(DuelEventType.SpellChosen, FrontIndex, SideOf(hand), detail: slot));
            return true;
        }

        /// <summary>The next spell the player has, into that hand.</summary>
        public bool ChooseNext(Hand hand)
        {
            if (!IsCaster) return false;
            int count = Math.Min(SpellCount, Caster.Choices);
            int kept  = _chosen[hand == Hand.Left ? 0 : 1];
            int from  = kept != NotChosen ? kept : _caster.ChoiceOf(hand);
            for (int step = 1; step < count; step++)
            {
                int slot = (from + step) % count;
                if (IsSpellUnlocked(slot)) return Choose(hand, slot);
            }
            return false;
        }

        private void FlushChoices()
        {
            for (int h = 0; h < _chosen.Length; h++)
            {
                if (_chosen[h] == NotChosen) continue;
                if (Time - _chosenAt[h] > GameConfig.InputBufferSeconds) _chosen[h] = NotChosen;
                else if (!_caster.CastsWith((Hand)h)) Choose((Hand)h, _chosen[h]);
            }
        }

        /// <summary>
        /// Conjures the weapon of the element into a hand, or lets go of the one held. True if it
        /// happened or is kept for the first instant the hand is free.
        /// </summary>
        public bool Conjure(Hand hand = Hand.Right)
        {
            if (!IsCaster || Outcome != DuelOutcome.Ongoing || _caster.Conjuring) return false;
            // Letting go concerns the hand that holds it, whichever was named.
            if (_caster.IsArmed(Hand.Left)) hand = Hand.Left;
            else if (_caster.IsArmed(Hand.Right)) hand = Hand.Right;
            if (_action == PlayerAction.Ready && _caster.ToggleWeapon(hand)) return true;
            // It is no answer to a blow, so it does not take the place of a kept evasion.
            return !_caster.IsFree(hand) && _buffered != Intent.Evade && Buffer(Intent.Conjure, (int)hand << HandShift);
        }

        /// <summary>
        /// Drawing energy in: held, standing still. It ends with any cast, evasion or guard, and
        /// with being hit; what was drawn is kept. Asked for too early, it begins at the first instant
        /// it can while still held. True if it began or will.
        /// </summary>
        public bool Channel(bool held)
        {
            if (!IsCaster) return false;
            _drawWanted = false;
            if (!held) return _caster.SetChannel(false);
            if (Outcome != DuelOutcome.Ongoing) return false;
            if (!CanDraw || !_caster.SetChannel(true)) _drawWanted = true;
            return true;
        }

        /// <summary>Standing still with nothing raised: a guard still held counts, also while a cast has lowered it.</summary>
        private bool CanDraw => _action == PlayerAction.Ready && !_blockHeld && !IsDodging && _caster.BothFree;

        /// <summary>A drawing asked for too early waits for everything pressed besides it.</summary>
        private bool WantedDrawCanBegin => _drawWanted && _buffered == Intent.None && CanDraw;

        private void BeginWantedDraw()
        {
            if (!IsCaster || !WantedDrawCanBegin) return;
            _drawWanted = false;
            _caster.SetChannel(true);
        }

        private float _lastFlickAt = float.NegativeInfinity;

        /// <summary>
        /// A flick began. It parries only if none was thrown just before, from either hand: flicking
        /// without pause is an attack, not a defence that needs no timing.
        /// </summary>
        private void Flicked(CastWay way)
        {
            bool rearmed = Time - _lastFlickAt >= GameConfig.FlickParryRearmSeconds - Epsilon;
            _lastFlickAt = Time;
            if (rearmed) ArmParry(way);
            else NoteAttackAttempt();
        }

        private void ArmParry(CastWay way)
        {
            NoteAttackAttempt();
            _parryArmed     = true;
            _parryTime      = Time;
            _parryDirection = way switch
            {
                CastWay.Left   => SlashDirection.Left,
                CastWay.Right  => SlashDirection.Right,
                CastWay.Rising => SlashDirection.Up,
                _              => SlashDirection.Down,
            };
        }

        /// <summary>The kept input is one for the hands, not an evasion.</summary>
        private bool KeptForHands => _buffered == Intent.Jab || _buffered == Intent.Slash || _buffered == Intent.Conjure;

        /// <summary>A kept input for the hands happens if they are now free for it. True if the kept input was one.</summary>
        private bool FlushCast()
        {
            if (!KeptForHands) return false;
            if (Time - _bufferedAt > GameConfig.InputBufferSeconds) { _buffered = Intent.None; return true; }

            Intent kept = _buffered;
            Hand hand   = (Hand)(_bufferedArg >> HandShift);
            CastWay way = kept == Intent.Slash ? (CastWay)(_bufferedArg & ((1 << HandShift) - 1)) : CastWay.None;
            if (!_caster.IsFree(hand)) return true;
            _buffered = Intent.None;
            if (kept == Intent.Conjure) { _caster.ToggleWeapon(hand); return true; }
            if (_caster.Begin(hand, way == CastWay.None ? CastShape.Bolt : CastShape.Sweep, way) && way != CastWay.None) Flicked(way);
            return true;
        }

        // ── Time ──────────────────────────────────────────────────────────────

        private float NextCastChangeIn()
        {
            float next = _caster.NextChangeIn;
            foreach (DuelEnemy enemy in _enemies)
                if (!enemy.IsDead) next = Math.Min(next, enemy.Statuses.NextChangeIn);
            if (KeptForHands && _caster.IsFree((Hand)(_bufferedArg >> HandShift))) next = 0f;
            if (WantedDrawCanBegin) next = 0f;
            for (int h = 0; h < _chosen.Length; h++)
                if (_chosen[h] != NotChosen && !_caster.CastsWith((Hand)h)) next = 0f;
            if (_drawWanted && IsDodging) next = Math.Min(next, EvasionEndsAt - Time);
            if (_temper != null) next = Math.Min(next, _temper.NextChangeIn);
            next = Math.Min(next, Math.Max(_answerIn, 0f));
            return next;
        }

        private void TickCasting(float dt)
        {
            if (!IsCaster) return;
            TickAnswer(dt);
            _caster.Tick(dt);
            FlushChoices();
            SyncCaster();
        }

        /// <summary>
        /// Runs first in a step: whatever raises the temper does so at the step's end, and that
        /// step's time must not count against it.
        /// </summary>
        private void TickTemper(float dt)
        {
            if (_temper == null) return;
            _temper.Held = _holdsTemper && _empowerHits > 0;
            int before = _temper.Stage;
            if (_temper.Tick(dt, out bool spent))
                Raise(new DuelEvent(DuelEventType.TemperChanged, FrontIndex, flag: spent, detail: _temper.Stage, count: before));
        }

        private void SyncCaster()
        {
            if (_caster == null) return;
            _caster.Stopped  = _action != PlayerAction.Ready;
            _caster.Guarding = _blocking;
        }

        /// <summary>The enemy's marks do their work and fade, and it keeps its distance or closes it.</summary>
        private void AdvanceCasterEnemy(DuelEnemy enemy, float dt)
        {
            int index = _enemies.IndexOf(enemy);
            float scale = _against?.MarkEffectScale ?? 1f;
            enemy.Statuses.Tick(dt,
                (kind, amount) =>
                {
                    float dealt = DamageEnemy(index, amount * scale * _slashDamage, landedInOpening: false);
                    Raise(new DuelEvent(DuelEventType.StatusHurt, index, amount: dealt, detail: (int)kind));
                },
                kind => Raise(new DuelEvent(DuelEventType.StatusChanged, index, detail: (int)kind)));
            if (enemy.IsDead) return;

            // Between strings it draws off and stalks; with a string it comes in; open, it stays where it is.
            EnemyMovement movement = enemy.Movement;
            if (enemy.State == EnemyState.Idle)
            {
                enemy.Distance = Math.Min(1f, enemy.Distance + dt / GameConfig.DrawOffSeconds);
                movement = enemy.Distance < 1f ? EnemyMovement.DrawingOff : EnemyMovement.Stalking;
            }
            else if (!enemy.IsOpen && enemy.Pattern?.Use != StringUse.Thrown)
            {
                enemy.Distance = Math.Max(0f, enemy.Distance - dt / GameConfig.CloseInSeconds);
                movement = enemy.Distance > 0f ? EnemyMovement.Closing : EnemyMovement.InReach;
            }
            if (movement == enemy.Movement) return;
            enemy.Movement = movement;
            Raise(new DuelEvent(DuelEventType.RangeChanged, index, amount: enemy.Distance, detail: (int)movement));
        }

        /// <summary>A clean hit: whatever was in the hands is lost, and one mark goes out.</summary>
        private void CasterStruck(int attacker, float damage)
        {
            if (!IsCaster) return;
            float holds = _setup.Kit.Draw.HoldsThroughHit;
            _drawBroken = true;
            _caster.Break(keepChannel: holds > 0f && damage < holds * PlayerMaxHp);
            _drawBroken = false;
            SyncCaster();
            _row = 0;
            _drawWanted = false;
            if (MarkKind is StatusKind kind && _enemies[attacker].Statuses.Take(kind, GameConfig.MarksLostOnHit) > 0)
                Raise(new DuelEvent(DuelEventType.StatusChanged, attacker, detail: (int)kind, count: _enemies[attacker].Statuses.Stacks(kind)));
        }

        // ── The enemy learns ──────────────────────────────────────────────────

        private const int PunishGreat = 1, PunishDraw = 2, PunishSpell = 10;

        /// <summary>
        /// As its guard breaks, an enemy that has been punished the same way each time lately is
        /// ready for it again, and shows it.
        /// </summary>
        private void WaryAtBreak(int index)
        {
            if (!IsCaster || _setup.Practice) return;
            int kind = _punished[0];
            foreach (int earlier in _punished) if (earlier != kind) kind = 0;
            _enemies[index].Wary = kind;
            _answerIn = float.PositiveInfinity;
            if (kind != 0) Raise(new DuelEvent(DuelEventType.EnemyWary, index, detail: kind));
        }

        /// <summary>
        /// The first thing the player does with a broken guard is remembered. If it is what a wary
        /// enemy expects, the enemy gets away a beat later, or just before the cast would land.
        /// True if so.
        /// </summary>
        private bool NotePunish(int kind, float before = float.PositiveInfinity)
        {
            DuelEnemy enemy = Front;
            if (enemy == null || !enemy.IsOpen || !enemy.Broken || _punish != 0) return false;

            _punish = kind;
            if (enemy.Wary != kind) { enemy.Wary = 0; return false; }
            _answerIn = Math.Min(GameConfig.PunishAnswerBeatSeconds, before * 0.5f);
            return true;
        }

        private void TickAnswer(float dt)
        {
            if (float.IsPositiveInfinity(_answerIn) || (_answerIn -= dt) > Epsilon) return;
            _answerIn = float.PositiveInfinity;
            int index = FrontIndex;
            DuelEnemy enemy = Front;
            if (enemy == null || !enemy.IsOpen || !enemy.Broken || enemy.Wary == 0) return;

            int kind = enemy.Wary;
            Array.Clear(_punished, 0, _punished.Length);
            _punish = 0;
            Raise(new DuelEvent(DuelEventType.PunishAnswered, index, detail: kind));
            CloseOpening(index);
            // A draw it expected brings it on at once.
            if (kind == PunishDraw && _caster.Channelling)
                ComeForTheDraw(enemy);
        }

        /// <summary>
        /// Drawing brings the enemy on within the notice time: with its rush, or, while the last rush is
        /// too recent, with another string. Otherwise a player who draws in every pause meets nothing else.
        /// </summary>
        private static void ComeForTheDraw(DuelEnemy enemy)
        {
            if (enemy.SinceRush >= GameConfig.StringsBetweenRushes) enemy.Provoked = StringUse.Rush;
            enemy.StateTimer = Math.Min(enemy.StateTimer, GameConfig.ChannelNoticeSeconds);
        }

        /// <summary>A broken guard has closed: how it was punished joins the memory.</summary>
        private void RememberPunish(DuelEnemy enemy)
        {
            enemy.Wary = 0;
            if (_punish == 0) return;
            for (int i = _punished.Length - 1; i > 0; i--) _punished[i] = _punished[i - 1];
            _punished[0] = _punish;
            _punish = 0;
        }

        // ── Evasions with weight ──────────────────────────────────────────────

        private float _protectFrom = Never, _protectTo = Never, _riseEnd = Never;
        private bool  _blowEvaded;
        private EvasionPhase _phaseTold;

        /// <summary>Where the evasion under way is. Always None in the sword's fight, whose evasions have no parts.</summary>
        public EvasionPhase Phase
            => !IsCaster || Time >= _riseEnd - Epsilon ? EvasionPhase.None
             : Time < _protectFrom - Epsilon ? EvasionPhase.Drop
             : Time < _protectTo - Epsilon ? EvasionPhase.Protected
             : EvasionPhase.Rise;

        private float EvasionEndsAt => IsCaster ? _riseEnd : _dodgeStart + GameConfig.DodgeDurationSeconds;

        /// <summary>
        /// What quickens the repeat of an evasion in the sword's fight shortens the rise here, by the
        /// same share; the rise takes the place of the repeat time.
        /// </summary>
        private float RiseScale => _form.DodgeRepeatSeconds / GameConfig.DodgeRepeatSeconds;

        private void BeginWeightedEvasion()
        {
            if (!IsCaster) return;
            int kind = (int)_evasion;
            // The rise is the wait before the next one; the sword's repeat time does not also apply.
            _dodgeReadyAt = Time;
            _protectFrom  = Time + GameConfig.EvasionProtectFrom[kind];
            _protectTo    = Time + GameConfig.EvasionProtectTo[kind] + (EvasionSeconds - GameConfig.DodgeDurationSeconds);
            _riseEnd      = _protectTo + GameConfig.EvasionRiseSeconds[kind] * RiseScale;
            _blowEvaded   = false;
            TellEvasion();
        }

        private bool Protects(float impactTime) => impactTime >= _protectFrom - Epsilon && impactTime <= _protectTo + Epsilon;

        /// <summary>The blow has passed: the caster comes up at once and is free a moment later, however early the evasion began.</summary>
        private void BlowEvaded(float impactTime)
        {
            if (!IsCaster) return;
            _blowEvaded = true;
            _protectTo  = impactTime;
            _riseEnd    = impactTime + GameConfig.EvasionRiseAfterBlowSeconds * RiseScale;
            TellEvasion();
        }

        private float NextEvasionPhaseIn()
        {
            if (!IsCaster) return float.PositiveInfinity;
            float next = Phase switch
            {
                EvasionPhase.Drop      => _protectFrom - Time,
                EvasionPhase.Protected => _protectTo - Time,
                EvasionPhase.Rise      => _riseEnd - Time,
                _                      => float.PositiveInfinity,
            };
            return Math.Max(next, 0f);
        }

        private void TickEvasion()
        {
            if (IsCaster && Phase != _phaseTold) TellEvasion();
        }

        private void TellEvasion()
        {
            EvasionPhase phase = Phase;
            if (phase == _phaseTold && phase != EvasionPhase.Drop) return;
            _phaseTold = phase;
            float lasts = phase switch
            {
                EvasionPhase.Drop      => _protectFrom - Time,
                EvasionPhase.Protected => _protectTo - Time,
                EvasionPhase.Rise      => _riseEnd - Time,
                _                      => 0f,
            };
            Raise(new DuelEvent(DuelEventType.EvasionPhaseChanged, FrontIndex, amount: Math.Max(lasts, 0f),
                                flag: _blowEvaded, detail: (int)phase, count: (int)_evasion));
        }

        // ── Healing ───────────────────────────────────────────────────────────

        private float _lostThisExchange, _lostLastExchange;

        /// <summary>
        /// A caster's healing gives back only what the exchange under way and the one before it
        /// took, blows and health paid for a spell alike, and each point of that only once. Returns how much of a heal may happen.
        /// </summary>
        private float Healable(float heal)
        {
            if (!IsCaster) return heal;
            heal = Math.Max(0f, Math.Min(heal, _lostThisExchange + _lostLastExchange));
            float fromLast = Math.Min(heal, _lostLastExchange);
            _lostLastExchange -= fromLast;
            _lostThisExchange -= heal - fromLast;
            return heal;
        }

        // ── Marks and wear ────────────────────────────────────────────────────

        /// <summary>Lays a mark if this element's marks come from that.</summary>
        private void MarkFrom(MarkSource source, int index)
        {
            if (!IsCaster) return;
            if (_temper != null && _temper.Definition.RisesOn(source))
            {
                int before = _temper.Stage;
                if (_temper.Raise())
                    Raise(new DuelEvent(DuelEventType.TemperChanged, index, detail: _temper.Stage, count: before));
            }
            if (!_setup.Kit.MarksFrom.Contains(source)) return;
            DuelEnemy enemy = _enemies[index];
            if (enemy.IsDead || enemy.IsOpen) return;
            int now = enemy.Statuses.Add(_setup.Kit.Mark, 1 + (_setup.CastModifiers?.ExtraStacks ?? 0));
            Raise(new DuelEvent(DuelEventType.StatusChanged, index, detail: (int)_setup.Kit.Mark.Kind, count: now));
        }

        /// <summary>Takes marks off the enemy for a paid cast. Returns how many it took.</summary>
        private int SpendMarks(int index, int atMost = int.MaxValue)
        {
            if (!(MarkKind is StatusKind kind)) return 0;
            int taken = _enemies[index].Statuses.Take(kind, atMost);
            if (taken > 0)
                Raise(new DuelEvent(DuelEventType.StatusSpent, index, detail: (int)kind, count: taken));
            return taken;
        }

        /// <summary>What an evasion wears off the guard; for an element with a late evasion, that one wears its own amount and may lay a mark.</summary>
        private float EvadeWear(float sinceDodge, int index)
        {
            ElementKit kit = _setup.Kit;
            if (kit == null) return GameConfig.GuardWearEvade;
            if (kit.LateEvadeSeconds > 0f && sinceDodge <= kit.LateEvadeSeconds)
            {
                MarkFrom(MarkSource.LateEvasion, index);
                return kit.LateEvadeWear;
            }
            return kit.EvadeWear ?? GameConfig.GuardWearEvade;
        }

        // ── What the hands ask and tell ───────────────────────────────────────

        float ICastHost.Energy => Energy;
        bool  ICastHost.TargetNear => Front == null || Front.Near;

        bool ICastHost.Spend(float energy)
        {
            if (Energy + Epsilon < energy) return false;
            Energy = Math.Max(0f, Energy - energy);
            return true;
        }

        void ICastHost.Gain(float energy)
        {
            float before = Energy;
            Energy  = Math.Min(GameConfig.EnergyMax, Energy + energy);
            _drawn += Energy - before;
            // Signalled once for each draw that got something out of the risk.
            if (_drawnUnderThreat && Energy > before)
            {
                _drawnUnderThreat = false;
                _emit(new ChannelUnderThreatEvent());
            }
            Raise(new DuelEvent(DuelEventType.ChannelStep, FrontIndex, amount: Energy - before));
        }

        void ICastHost.HandsChanged() => Raise(new DuelEvent(DuelEventType.HandsChanged, FrontIndex));

        void ICastHost.Released(Cast cast)
        {
            bool answered = cast.Shape == CastShape.Great && !cast.Cut ? NotePunish(PunishGreat, cast.Times.ReleaseToLanding)
                          : cast.Shape == CastShape.Burst              ? NotePunish(PunishSpell + cast.Slot, cast.Times.ReleaseToLanding)
                          : false;

            // Judged here, shown when it lands.
            DuelEnemy front = Front;
            cast.Open     = front != null && front.IsOpen;
            // An enemy that expected this cast is gone by the time it lands.
            if (answered) cast.Open = false;
            cast.Finisher = cast.Open && cast.Shape != CastShape.Bolt && IsFinisher(front);
            NoteAttackAttempt();
            Raise(new DuelEvent(DuelEventType.CastReleased, FrontIndex, SideOf(cast.Hand), cast.Times.ReleaseToLanding,
                                cast.Open, (int)cast.Shape, (int)cast.Way));
        }

        void ICastHost.Landed(Cast cast)
        {
            int target = FrontIndex;
            if (Outcome != DuelOutcome.Ongoing || target < 0 || _enemies[target].IsDead) return;
            _blowDirection = cast.Way == CastWay.None ? NoDirection : (int)cast.Way;
            switch (cast.Shape)
            {
                case CastShape.Great: LandGreat(target, cast); break;
                case CastShape.Burst: LandSpell(target, cast); break;
                default:              LandLight(target, cast); break;
            }
        }

        void ICastHost.Ended(Cast cast, CastEnd how)
            => Raise(new DuelEvent(DuelEventType.CastEnded, FrontIndex, SideOf(cast.Hand), detail: (int)cast.Shape, count: (int)how));

        void ICastHost.StreamChanged(Hand hand, bool on, CastEnd? how)
        {
            int h = hand == Hand.Left ? 0 : 1;
            if (on)
            {
                _poured[h] = 0f;
                NotePunish(PunishSpell + _caster.ChoiceOf(hand));
                Raise(new DuelEvent(DuelEventType.StreamStarted, FrontIndex, SideOf(hand), detail: _caster.ChoiceOf(hand)));
                return;
            }

            // Let go as the opening closes, it ends in a burst worth a share of what was poured.
            int target = FrontIndex;
            DuelEnemy enemy = Front;
            float burst = 0f;
            if (how == null && _poured[h] > 0f && enemy != null && enemy.IsOpen && enemy.StateTimer <= GameConfig.PourBurstWindowSeconds)
            {
                bool finisher = IsFinisher(enemy);
                _blowDirection = NoDirection;
                burst = DamageEnemy(target, _poured[h] * GameConfig.PourBurstFraction, landedInOpening: true);
                Raise(new DuelEvent(DuelEventType.SpellLanded, target, SideOf(hand), burst, true, _caster.ChoiceOf(hand)));
                if (finisher) Finish(target, burst, NoDirection);
            }
            if (_poured[h] > 0f && _empowerHits > 0) _empowerHits--;
            _poured[h] = 0f;
            Raise(new DuelEvent(DuelEventType.StreamEnded, FrontIndex, SideOf(hand), burst, burst > 0f,
                                _caster.ChoiceOf(hand), how.HasValue ? (int)how.Value : -1));
        }

        void ICastHost.WeaponChanged(Hand hand, bool held, bool shattered, bool spent)
            => Raise(new DuelEvent(held ? DuelEventType.WeaponConjured : DuelEventType.WeaponDropped, FrontIndex, SideOf(hand),
                                   flag: shattered, detail: spent ? 1 : 0));

        void ICastHost.WeaponWorn(Hand hand, float left, int usesLeft)
        {
            if (usesLeft > 0 && usesLeft <= GameConfig.WeaponWarnUses)
                Raise(new DuelEvent(DuelEventType.WeaponFading, FrontIndex, SideOf(hand), left, count: usesLeft));
        }

        void ICastHost.ChannelChanged(bool on)
        {
            if (!on)
            {
                Raise(new DuelEvent(DuelEventType.ChannelEnded, FrontIndex, amount: _drawn, flag: _drawBroken));
                return;
            }

            _drawn = 0f;
            NotePunish(PunishDraw);
            DuelEnemy enemy = Front;
            bool threat = enemy != null && !enemy.IsOpen;
            if (enemy != null)
            {
                // Drawing gives up the combo; and an enemy that is not open comes for it.
                enemy.Combo = 0;
                enemy.Sequence.Clear();
                if (enemy.State == EnemyState.Idle) ComeForTheDraw(enemy);
            }
            _drawnUnderThreat = threat;
            Raise(new DuelEvent(DuelEventType.ChannelStarted, FrontIndex, amount: enemy != null ? enemy.SecondsToString : float.PositiveInfinity,
                                flag: threat, detail: (int)(enemy != null ? enemy.Provoked : StringUse.Ordinary)));
        }

        CastDelivery? ICastHost.SpellHeld(Hand hand, int slot, out CastTimes times)
        {
            times = default;
            if (_action != PlayerAction.Ready || slot >= SpellCount || !IsSpellUnlocked(slot)) return null;

            SpellDefinition spell = _setup.Spells[slot];
            ElementKit kit        = _setup.Kit;
            CastModifiers mods    = _setup.CastModifiers ?? CastModifiers.None;
            if (spell.Delivery == CastDelivery.Pour)
            {
                times = new CastTimes(kit.Stream.Interval, 0f, 0f, kit.Stream.Recover);
                return CastDelivery.Pour;
            }

            ShapeDefinition burst = kit.Burst;
            bool near = Front == null || Front.Near;
            times = new CastTimes((spell.Gather > 0f ? spell.Gather : burst.Gather) * mods.GatherScale, burst.Release,
                                  (near ? burst.FlightNear : burst.FlightFar) * mods.FlightScale, burst.Recover * mods.RecoverScale);
            Raise(new DuelEvent(DuelEventType.CastGathering, FrontIndex, SideOf(hand), times.Gather, detail: slot));
            return CastDelivery.Gather;
        }

        bool ICastHost.SpellPaid(Cast cast)
        {
            SpellDefinition spell = _setup.Spells[cast.Slot];
            if (!Pay(spell, spell.Cost)) return false;
            if (Array.Exists(spell.Effects, e => e.Type == SpellEffectType.Empower)) _holdsTemper = spell.HoldsTemper;
            Raise(new DuelEvent(DuelEventType.SpellCast, FrontIndex, SideOf(cast.Hand), detail: cast.Slot));
            // What a spell does to its caster happens as it is let go; what it does to the enemy, when it lands.
            foreach (SpellEffect effect in spell.Effects)
                if (!OnTarget(effect)) Apply(effect, cast.Slot);
            return true;
        }

        bool ICastHost.Poured(Hand hand, int slot, int index, out bool last)
        {
            last = false;
            int target = FrontIndex;
            if (target < 0 || slot >= SpellCount) return false;

            SpellDefinition spell = _setup.Spells[slot];
            int steps = Math.Max(1, _setup.Kit.Stream.Count);
            NoteAttackAttempt();
            if (index > 0)
            {
                if (!((ICastHost)this).Spend(spell.Cost * CostScale / steps)) return false;
            }
            else
            {
                if (!Pay(spell, spell.Cost / steps)) return false;
                Raise(new DuelEvent(DuelEventType.SpellCast, target, SideOf(hand), detail: slot));
            }

            DuelEnemy enemy = _enemies[target];
            bool open = enemy.IsOpen;
            float slashes = SpellDamage(spell) / steps;
            if (open)
            {
                slashes += spell.PerMark * SpendMarks(target, 1);
                if (index == 0) enemy.Combo++;
            }
            else
            {
                slashes *= GameConfig.PaidCastGuardedFraction;
                if (_against != null && _against.GuardedPourMend > 0f)
                    enemy.Guard = Math.Min(GameConfig.EnemyGuardMax, enemy.Guard + _against.GuardedPourMend);
            }
            if (_empowerHits > 0) slashes *= 1f + _empowerBonus;
            if (_temper != null) slashes *= _temper.PourScale;

            _blowDirection = NoDirection;
            float dealt = DamageEnemy(target, slashes * _slashDamage * ElementalMultiplier(_setup.PlayerElement, enemy.Definition.Element), open);
            _poured[hand == Hand.Left ? 0 : 1] += dealt;
            Raise(new DuelEvent(DuelEventType.SpellLanded, target, SideOf(hand), dealt, open, slot, index));
            last = index + 1 >= steps;
            return true;
        }

        // ── Landings ──────────────────────────────────────────────────────────

        /// <summary>
        /// A bolt, a sweep or a cut. In an opening it hurts a little. On a standing guard it only
        /// wears it; thrown while a string is under way it may also lay a mark. An idle guard that
        /// has caught enough knocks the next one away.
        /// </summary>
        private void LandLight(int target, Cast cast)
        {
            DuelEnemy enemy = _enemies[target];
            WeaponDefinition weapon = cast.Cut ? _setup.Kit.Weapon : null;
            ShapeDefinition shape   = cast.Definition;

            if (cast.Open || enemy.IsOpen)
            {
                float slashes = weapon != null ? weapon.CutDamage : shape.Damage;
                if (cast.Finisher) slashes *= GameConfig.FinisherDamageMultiplier;
                if (enemy.IsOpen) enemy.Combo++;
                _row = 0;
                _lightLanded++;
                HealIfLow(_form.LowHealthHitHeal);
                float dealt = DamageEnemy(target, slashes * _slashDamage, landedInOpening: true);
                Raise(new DuelEvent(DuelEventType.CastLanded, target, SideOf(cast.Hand), dealt, true, (int)cast.Shape, enemy.Combo));
                if (cast.Finisher) Finish(target, dealt, _blowDirection);
                return;
            }

            bool inString = enemy.State == EnemyState.Telegraph;
            if (!inString)
            {
                int token = cast.Way == CastWay.None ? JabToken : (int)cast.Way;
                enemy.GuardStruck = true;
                if (enemy.PressCount >= GameConfig.PressLimit)
                {
                    enemy.PressCount = 0;
                    enemy.LastPress  = DuelEnemy.NoPress;
                    _row         = 0;
                    _buffered    = Intent.None;
                    _parryArmed  = false;
                    _action      = PlayerAction.HitStun;
                    _actionTimer = GameConfig.PlayerParriedSeconds;
                    _caster.Break();
                    RefreshBlock();
                    enemy.StateTimer = Math.Min(enemy.StateTimer, GameConfig.RiposteDelaySeconds);
                    Raise(new DuelEvent(DuelEventType.AttackParried, target, detail: (int)cast.Shape, count: (int)cast.Way));
                    return;
                }
                enemy.PressCount++;
                if (enemy.LastPress == token)
                {
                    _row = 0;
                    Raise(new DuelEvent(DuelEventType.AttackSlipped, target, detail: (int)cast.Shape, count: (int)cast.Way));
                    return;
                }
                enemy.LastPress = token;
            }

            // Kept up without a break, some elements' light casts bite harder.
            _row      = _rowShape == cast.Shape ? _row + 1 : 1;
            _rowShape = cast.Shape;
            float wear = weapon != null ? weapon.CutWear : shape.Wear;
            if (weapon == null && shape.RowAt > 0 && _row % shape.RowAt == 0) wear *= 1f + shape.RowBonus;

            // A cut thrown into a string counts as a flick does: a mark, and whatever else a flick moves.
            if (inString) MarkFrom(MarkSource.FlickInString, target);
            Raise(new DuelEvent(DuelEventType.CastLanded, target, SideOf(cast.Hand), 0f, false, (int)cast.Shape, Marks));
            Wear(target, wear, inString ? GuardWear.Trade : GuardWear.Press);
        }

        /// <summary>The great cast of both hands, or the held cut that shatters the weapon.</summary>
        private void LandGreat(int target, Cast cast)
        {
            DuelEnemy enemy = _enemies[target];
            WeaponDefinition weapon = cast.Cut ? _setup.Kit.Weapon : null;
            float slashes = weapon != null ? weapon.Shatter : cast.Definition.Damage;
            float perMark = weapon != null ? weapon.ShatterPerMark : cast.Definition.PerMark;
            bool open = cast.Open || enemy.IsOpen;

            int marks = 0;
            if (open)
            {
                marks    = SpendMarks(target);
                slashes += perMark * marks;
                if (cast.Finisher) slashes *= GameConfig.FinisherDamageMultiplier;
                if (enemy.IsOpen) enemy.Combo++;
            }
            else slashes *= GameConfig.PaidCastGuardedFraction;

            _heavyLanded++;
            float dealt = DamageEnemy(target, slashes * _slashDamage, open);
            Raise(new DuelEvent(DuelEventType.CastLanded, target, SideOf(cast.Hand), dealt, open, (int)cast.Shape, marks));
            if (weapon != null) _caster.DropWeapon(shattered: true);
            if (Outcome != DuelOutcome.Ongoing) return;
            if (!open) Wear(target, cast.Definition.Wear, GuardWear.Heavy);
            else if (cast.Finisher) Finish(target, dealt, NoDirection);
        }

        /// <summary>A gathered spell lands: its damage with the marks it spends, then what else it does to the enemy.</summary>
        private void LandSpell(int target, Cast cast)
        {
            DuelEnemy enemy = _enemies[target];
            SpellDefinition spell = _setup.Spells[cast.Slot];
            bool open = cast.Open || enemy.IsOpen;

            float slashes = SpellDamage(spell), dealt = 0f;
            int marks = 0;
            if (slashes > 0f)
            {
                if (open)
                {
                    marks    = SpendMarks(target);
                    slashes += spell.PerMark * marks;
                    if (cast.Finisher) slashes *= GameConfig.FinisherDamageMultiplier;
                    if (enemy.IsOpen) enemy.Combo++;
                }
                else slashes *= GameConfig.PaidCastGuardedFraction;
                if (_empowerHits > 0) { _empowerHits--; slashes *= 1f + _empowerBonus; }
                if (cast.Hand == Hand.Both) slashes *= GameConfig.TogetherSpellFactor;
                dealt = DamageEnemy(target, slashes * _slashDamage * ElementalMultiplier(_setup.PlayerElement, enemy.Definition.Element), open);
            }
            Raise(new DuelEvent(DuelEventType.SpellLanded, target, SideOf(cast.Hand), dealt, open, cast.Slot, marks));

            foreach (SpellEffect effect in spell.Effects)
            {
                if (Outcome != DuelOutcome.Ongoing || enemy.IsDead) return;
                if (OnTarget(effect) && effect.Type != SpellEffectType.Damage) Apply(effect, cast.Slot);
            }
            if (Outcome == DuelOutcome.Ongoing && open && cast.Finisher) Finish(target, dealt, NoDirection);
        }

        // ── Parts ─────────────────────────────────────────────────────────────

        private float CostScale => (_setup.CastModifiers ?? CastModifiers.None).CostScale;

        /// <summary>Takes a paid cast's price and tells the hidden traits how full the caster was. False, and nothing paid, without the energy.</summary>
        private bool Pay(SpellDefinition spell, float cost)
        {
            cost *= CostScale;
            if (Energy + Epsilon < cost) return false;
            if (Energy >= GameConfig.CasterHighEnergyFraction * GameConfig.EnergyMax) _emit(new AbilityUsedFullEnergyEvent());
            else if (Energy <= GameConfig.AbilityLowEnergyFraction * GameConfig.EnergyMax) _emit(new AbilityUsedLowEnergyEvent());
            Energy = Math.Max(0f, Energy - cost);
            if (spell.HealthCost > 0f)
            {
                // Health paid counts as taken, so healing may win it back, and never more than was paid.
                float before = PlayerHp;
                PlayerHp = Math.Max(Math.Min(PlayerHp, GameConfig.HealthCostSurvivalHp), PlayerHp - spell.HealthCost * PlayerMaxHp);
                _lostThisExchange += before - PlayerHp;
            }
            return true;
        }

        private static float SpellDamage(SpellDefinition spell)
        {
            float slashes = 0f;
            foreach (SpellEffect effect in spell.Effects)
                if (effect.Type == SpellEffectType.Damage) slashes += effect.Amount;
            return slashes;
        }

        private static bool OnTarget(SpellEffect effect)
            => effect.Type == SpellEffectType.Damage || effect.Type == SpellEffectType.Stun
            || effect.Type == SpellEffectType.Slow   || effect.Type == SpellEffectType.Interrupt;

        private static StrikeSide SideOf(Hand hand)
            => hand == Hand.Left ? StrikeSide.Left : hand == Hand.Right ? StrikeSide.Right : StrikeSide.Center;

        private const float Epsilon = 1e-4f;
    }
}
