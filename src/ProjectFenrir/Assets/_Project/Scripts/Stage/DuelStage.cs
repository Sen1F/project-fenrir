using Fenrir.Presentation;
using Fenrir.Run;
using UnityEngine;

namespace Fenrir.Stage
{
    /// <summary>
    /// The duel as the player sees it. Takes the calls of <see cref="IDuelStage"/> and turns each into
    /// one moment shared by the enemy, the player's hands, the camera and the sparks between them.
    /// </summary>
    public sealed class DuelStage : MonoBehaviour, IDuelStage
    {
        // ── Hit-stop, in seconds ──────────────────────────────────────────────
        private const float StopGuarded = 0.045f, StopHit = 0.065f, StopParry = 0.066f, StopCut = 0.040f, StopHeavyCut = 0.066f, StopPerfect = 0.066f, StopThrown = 0.066f, StopSpell = 0.066f;
        private const float StopBroken = 0.10f, StopFinisher = 0.10f, StopKill = 0.18f;
        private const float CreepInStop = 0.05f;      // the picture never freezes outright

        // A cast that lands stops the picture alone, for two or three frames. The rules go on, and the picture
        // is level with them again before anything can be answered.
        private const float FreezeLight = 0.036f, FreezeGreat = 0.050f, FreezeWorn = 0.034f;
        private const float CatchUp = 0.6f;           // how much faster than the rules it runs until it is level
        private const float FreezeNeeds = 0.16f;      // seconds before a blow lands in which nothing may stop it
        // What the view feels as a strike meets something, beyond the body that went with it: degrees and metres for a full one.
        private const float PushDegrees = 1.2f, PushMetres = 0.020f, PushIn = 0.025f, PushOnGuard = 0.6f;

        // ── The player's steps: metres off the line, degrees of lean ──────────
        private static readonly Vector3 SideStep = new Vector3(0.88f, -0.07f, 0.04f), SideLean = new Vector3(0.5f, 0f, 6.5f);
        private static readonly Vector3 DuckStep = new Vector3(0f, -0.74f, 0.05f),    DuckLean = new Vector3(-7f, 0f, 1.5f);
        private static readonly Vector3 BackStep = new Vector3(0f, -0.05f, -1.05f),   BackLean = new Vector3(1.8f, 0f, 0f);
        private static readonly Vector3 GuardStep = new Vector3(0f, -0.05f, -0.06f),  GuardLean = new Vector3(0.6f, 0f, 0f);
        private static readonly Vector3 FallStep = new Vector3(0.18f, -1.22f, -0.35f), FallLean = new Vector3(-14f, 6f, 27f);

        // After the blow that ends it, time comes back slowly.
        private const float SlowSeconds = 1.3f, SlowRate = 0.28f;
        private const float SettleBeforeFight = 0.35f;
        private const float DrivenByBreak = 0.4f, DrivenByGreat = 1f;
        // How a cast meets the enemy: how hard it is felt, 0..1, by what was thrown.
        private const float LightWeight = 0.45f, PourWeight = 0.6f, CutWeight = 0.75f, GreatWeight = 1f;
        private const float ChangedBurns = 1.9f;      // how much higher its ember burns once it has changed
        private const float ChestDepth = 0.24f;       // metres from the middle of its chest to the front of its armour
        private const float DemoFlight = 0.05f;       // of a stroke that lands the moment it is asked for
        private const float CastSeen = 0.7f;          // seconds for which a cast still explains what lands
        private const float ShardFlight = 0.36f, ShardSize = 1.3f;     // what it throws: seconds in the air
        private const float ShardLit = 0.10f, ShardAtFirst = 0.65f;     // seconds until the hand is alight, and how large the fire is then
        private const float DeathEmbersEvery = 0.22f, DeathEmbersFor = 2.8f, DeathEmbersFrom = 0.9f;

        private const float EnemyTrailStrength = 1.35f;
        private const float EnemyTrailNear     = 1.5f;    // metres: nearer than this it would curtain the view
        private static readonly Color SteelSpark  = new Color(1.00f, 0.72f, 0.36f);
        private static readonly Color EmberSpark  = new Color(1.00f, 0.36f, 0.08f);
        private static readonly Color WardSpark   = new Color(1.00f, 0.55f, 0.18f);
        private static readonly Color BlowTrail   = new Color(1.00f, 0.40f, 0.12f);

        private DuelActor _enemy;
        private CasterHands _hands;
        private StageCamera _eyes;
        private ContactSparks _sparks;
        private BladeTrail _enemyTrail;
        private EnemyMarks _marks;
        private FireBolt _shard;
        private Mesh _flame, _disc;
        private float _sinceCast = float.MaxValue, _shardIn = -1f;

        private PlaceStage _place;
        private Color _accent;
        private float _stop, _slowLeft, _stepLeft, _deadFor = -1f, _nextEmbers;
        private int _slips;
        private Blow _blow;
        private bool _guarding, _open, _playerFell;

        public DuelActor Enemy => _enemy;
        public CasterHands Hands => _hands;
        /// <summary>The name its rules, model and timings go by.</summary>
        public string Creature { get; private set; }


        /// <summary>The enemy stands here, waiting, from the moment the place is built.</summary>
        public static DuelStage Create(PlaceStage place, StageCamera eyes, PlacePoint point, Color accent)
        {
            var root = new GameObject("Duel");
            root.transform.SetParent(place.transform, false);
            var duel = root.AddComponent<DuelStage>();
            Vector3 at = place.Terrain.OnGround(point.EnemyAt);
            duel._eyes   = eyes;
            duel._place  = place;
            duel._accent = accent;
            duel.Creature = point.Enemy;
            duel._enemy  = DuelActor.Create(root.transform, point.Enemy, place.Materials, at);
            duel.TakeHands();
            duel._sparks = ContactSparks.Create(root.transform, place.Materials, place.Quality, at.y);
            Material trail = place.Materials.Glow(StageMaterials.GlowShape.Trail, BlowTrail, EnemyTrailStrength);
            trail.SetFloat(StageMaterials.Id.Near, EnemyTrailNear);
            duel._enemyTrail = BladeTrail.Create(root.transform, duel._enemy.Body.BladeBase, duel._enemy.Body.BladeTip, trail);
            var sheet = new MeshMaker();
            sheet.Grid(2, 2, (c, r) => new Vector3(c - 0.5f, r, 0f), (c, r) => new Vector2(c, r));
            duel._flame = place.Materials.Own(sheet.Build("Flame"));
            var disc = new MeshMaker();
            disc.Grid(2, 2, (c, r) => new Vector3(c - 0.5f, r - 0.5f, 0f), (c, r) => new Vector2(c, r));
            duel._disc  = place.Materials.Own(disc.Build("Disc"));
            duel._shard = FireBolt.Create(root.transform, place.Materials, duel._disc, EmberSpark, duel._flame);
            duel._marks = EnemyMarks.Create(root.transform, place.Materials, duel._flame, duel._disc, accent);
            duel._enemy.Wait(duel._enemy.Furthest, onGuard: false);
            return duel;
        }

        private void TakeHands()
        {
            _hands = CasterHands.Create(transform, _eyes, _place.Materials, _place.Quality, StageDuelFlow.Locked, _enemy.transform.position.y);
            _hands.Face(_enemy.Body.Chest);
            _caught = _hands.Catches;
            if (_pourStep > 0f) _hands.PourStep = _pourStep;
        }

        /// <summary>Seconds between two counts of a pour, as the rules of the coming fight have it.</summary>
        public float PourStep { set => _hands.PourStep = _pourStep = value; }
        private float _pourStep;

        /// <summary>
        /// Puts right everything a fight left behind, for another. The enemy is on its feet at the
        /// distance it fights from.
        /// </summary>
        public void Restore(Color accent, bool waiting = false)
        {
            if (_playerFell)
            {
                Destroy(_hands.gameObject);
                TakeHands();
            }
            _accent   = accent;
            _guarding = _open = _playerFell = false;
            _stop     = _slowLeft = 0f;
            _freeze   = _behind   = 0f;
            _reaching = _handsAhead = 0f;
            _shardIn  = -1f;
            _throws   = false;
            _shard.Forget();
            _marks.Show(0);
            _hands.Stream(Hand.Both, false, Vector3.zero);
            _hands.Gather(Hand.Both, 0f);
            _hands.Channel(false, 0f);
            _hands.Brace(false);
            _pours[0] = _pours[1] = _draws = false;
            _deadFor  = -1f;
            StandUpright();
            _hands.Ward(Hand.Both, false);
            _enemy.Wait(waiting ? _enemy.Furthest : Mathf.Min(StageDuel.StalkMetres, _enemy.Furthest), onGuard: !waiting);
        }

        /// <summary>The two face each other: the enemy comes to where it fights from. Returns the seconds until it is there.</summary>
        /// <param name="distance">Metres behind the mark where its blows land.</param>
        public float Begin(float distance = 0f)
        {
            _hands.Ready(true);
            _enemy.Stand(ActorClips.Guard);
            _enemy.Range(distance);
            return Mathf.Max(SettleBeforeFight, _enemy.SecondsToRange);
        }

        /// <summary>It is over: the player's weapon goes down.</summary>
        public void Lower() => _hands.Ready(false);

        // ── Time ──────────────────────────────────────────────────────────────

        public float Advance(float seconds)
        {
            float held   = Mathf.Min(_stop, seconds);
            _stop       -= held;
            float played = seconds - held * (1f - CreepInStop);
            if (_slowLeft > 0f && held <= 0f)
            {
                float back = 1f - _slowLeft / SlowSeconds;
                _slowLeft -= seconds;
                played    *= Mathf.Lerp(SlowRate, 1f, back * back);
            }

            float rules = played;
            played = Shown(rules);

            if (_stepLeft > 0f && !_playerFell)
            {
                _stepLeft -= played;
                if (_stepLeft <= 0f) StandUpright();
            }
            if (_deadFor >= 0f) ShedEmbers(played);

            _enemy.Met = _guarding ? _onGuard ??= (hilt, point) => _hands.OffGuard(hilt, point, 0f) : null;
            _enemy.Advance(played, transform.InverseTransformPoint(_eyes.Head.position), seconds);
            _eyes.Advance(played, _freeze > 0f ? 0f : seconds);
            for (int i = 0; i < _pours.Length; i++) if (_pours[i]) _hands.Stream((Hand)i, true, Target);   // the enemy moves under it
            _hands.ViewFollows = ComfortSettings.ViewShare;
            HandsHad = HandsHave(played, seconds);
            _hands.Advance(HandsHad, rules);
            if (_hands.Catches != _caught) Clash();
            _enemyTrail.Advance(played, _enemy.Swinging);
            _sparks.Advance(played, _eyes.Head);
            _marks.Advance(played, _enemy.Body.Chest, _eyes.Head);
            AdvanceShard(played);
            _sinceCast += played;
            return rules;
        }

        /// <summary>How much of the rules' time the picture shows: none while it is frozen, and then more until it is level.</summary>
        private float Shown(float rules)
        {
            if (_freeze > 0f)
            {
                float frozen = Mathf.Min(_freeze, rules);
                _freeze -= frozen;
                _behind += frozen;
                if (_freeze < FreezeOver) _freeze = 0f;
                return rules - frozen;
            }
            float more = Mathf.Min(_behind, rules * CatchUp);
            _behind -= more;
            return rules + more;
        }

        /// <summary>
        /// A parry stops the picture as the two meet, but the claw is still on its way to the blade: the hand has its
        /// own time until it is there. It gives that back while it holds on, and is level with the rest again.
        /// </summary>
        private float HandsHave(float played, float seconds)
        {
            if (_reaching > 0f)
            {
                float own = Mathf.Max(played, Mathf.Min(_reaching, seconds));
                _reaching -= own;
                _handsAhead += own - played;
                return own;
            }
            float back = Mathf.Min(_handsAhead, played * HandsGiveBack);
            _handsAhead -= back;
            return played - back;
        }
        private const float HandsGiveBack = 0.5f;
        /// <summary>Seconds of their own the hands had in the last step.</summary>
        public float HandsHad { get; private set; }
        private float _reaching, _handsAhead;

        private const float FreezeOver = 1e-4f;
        private float _freeze, _behind;

        /// <summary>A cast has landed on it: both stand still for a moment, unless a blow is about to land.</summary>
        private void Freeze(float seconds)
        {
            float due = Mathf.Min(_enemy.UntilContact, ThrownArrivesIn is float left && left > 0f ? left : float.MaxValue);
            if (due < FreezeNeeds || _stop > 0f) return;
            _freeze = Mathf.Max(_freeze, seconds - _behind);
        }

        private void Strikes(Vector3 along, float weight)
            => _eyes.Strike(new Vector3(-along.y, along.x, -along.x * 0.6f) * (PushDegrees * weight), new Vector3(along.x * PushMetres, along.y * PushMetres, PushIn) * weight);

        /// <summary>For a blow that is thrown: seconds until it reaches the player, below nothing once it has. None for any other.</summary>
        public float? ThrownArrivesIn => !_throws ? null : _shardIn >= 0f ? _shardIn + ShardFlight : _shard.Left;
        private bool _throws;
        private float _shardHeld;     // seconds it burns in the hand

        // From the first moment of the warning the fire is in the hand, and grows until it leaves it.
        private void AdvanceShard(float seconds)
        {
            if (_shardIn >= 0f && !_enemy.Throwing) DropShard();
            if (_shardIn >= 0f && (_shardIn -= seconds) < 0f)
            {
                _shard.Throw(_enemy.OffHand.position, _eyes.Head.position + Vector3.down * ShardAims, Vector3.up * 0.3f, ShardSize, ShardFlight);
                seconds = -_shardIn;      // it has been in the air only since it left the hand
            }
            else if (_shardIn >= 0f)
            {
                float held = _shardHeld - _shardIn, grown = Mathf.Lerp(ShardAtFirst, 1f, held / Mathf.Max(_shardHeld, ShardLit));
                _shard.Carry(_enemy.OffHand.position, ShardSize * grown * Mathf.Clamp01(held / ShardLit), _eyes.Head);
            }
            _shard.Advance(seconds, _eyes.Head);
        }

        private void DropShard()
        {
            _shardIn = -1f;
            _throws  = false;
            _shard.Forget();
        }

        private void Hold(float seconds) => _stop = Mathf.Max(_stop, seconds);

        private void StandUpright()
        {
            _stepLeft = 0f;
            _eyes.Lean(_guarding ? GuardStep : Vector3.zero, _guarding ? GuardLean : Vector3.zero);
        }

        // ── The enemy ─────────────────────────────────────────────────────────

        public void BlowStarted(Blow blow, float untilContact, bool canBeGuarded)
        {
            _blow = blow;
            _throws = false;
            _hands.Brace(true);
            _enemy.Strike(blow, untilContact + _behind, canBeGuarded);      // it will have caught up by then
        }

        public void BlowEnded(BlowEnd end)
        {
            _hands.Brace(false);
            Vector3 way = WayOf(_blow);
            switch (end)
            {
                case BlowEnd.Hit:
                    _hands.Throw(1f);
                    _eyes.Knock(new Vector3(-way.y * 7f - 2f, way.x * 9f, -way.x * 7f), new Vector3(way.x * 0.12f, way.y * 0.10f, -0.20f));
                    _eyes.Shake(1f);
                    _eyes.Hurt(1f);
                    _sparks.Fly(_eyes.Head.TransformPoint(new Vector3(-way.x * 0.25f, -0.22f, 0.9f)), way * 0.8f, EmberSpark, 0.7f, 0f);
                    Hold(StopHit);
                    break;

                case BlowEnd.Guarded:
                    BlockAt(1f, perfect: false);
                    _eyes.Knock(new Vector3(-way.y * 1.2f + 0.8f, way.x * 2.6f, -way.x * 2f), new Vector3(way.x * 0.03f, way.y * 0.03f, -0.10f));     // little up or down: the blade would leave the light on the guard
                    _eyes.Shake(0.45f);
                    Hold(StopGuarded);
                    break;

                case BlowEnd.GuardedPerfectly:
                    BlockAt(0.35f, perfect: true);
                    _eyes.Knock(new Vector3(0.8f, way.x * 1.2f, -way.x), new Vector3(0f, 0f, 0.05f));
                    _eyes.Shake(0.35f);
                    Hold(StopPerfect);
                    break;

                default:
                    _eyes.Shake(0.10f);     // the wind of it
                    break;
            }
        }

        // The blade stops where it touches the guard, and is thrown back from there once the picture goes on.
        private void BlockAt(float weight, bool perfect)
        {
            if (_throws)
            {
                Vector3 to = _eyes.Head.position + Vector3.down * ShardAims, from = _enemy.OffHand.position;
                Vector3 at = to + (from - to).normalized * ShardMeets;
                _hands.WardStruck(weight, perfect, at, at);
                return;
            }
            _enemy.Checked(_blow, (hilt, point) => _hands.OffGuard(hilt, point, perfect ? 0f : weight));
            _hands.WardStruck(weight, perfect, _enemy.Body.BladeBase.position, _enemy.Body.BladeTip.position);
        }
        private const float ShardAims = 0.2f, ShardMeets = 0.75f;      // metres: below the eyes, and from there to where a guard stands
        private System.Func<Vector3, Vector3, float> _onGuard;

        public void EnemyRuns() => _enemy.Run();

        public void EnemyChanges()
        {
            _enemy.Kindle(ChangedBurns);
            _sparks.Fly(_enemy.Body.Chest.position, Vector3.up, EmberSpark, 2f, 1.6f);
            _eyes.Shake(0.7f);
            Hold(StopThrown);
        }

        public void EnemyThrows(float untilContact)
        {
            _blow = Blow.Thrust;
            _hands.Brace(true);
            untilContact += _behind;
            float leaves = Mathf.Max(0f, untilContact - ShardFlight);
            if (_throws = _enemy.Throw(leaves)) _shardIn = _shardHeld = leaves;
            else _enemy.Strike(Blow.Thrust, untilContact, canBeGuarded: true);
        }

        public void BlowPulled()
        {
            _hands.Brace(false);
            _enemy.Pull();
        }

        public void KnockedAside(Blow blow)
        {
            _hands.Brace(false);
            Vector3 way = WayOf(blow);
            // A blow from the left is met by the left hand; one from above or below takes both.
            Hand by = blow == Blow.Left ? Hand.Left : blow == Blow.Right || blow == Blow.Thrust ? Hand.Right : Hand.Both;
            _enemy.Caught(blow, (hilt, point) => _hands.OffClaws(by, blow, hilt, point));
            _hands.Deflect(by, blow, _enemy.Body.BladeBase.position, _enemy.Body.BladeTip.position);
            _reaching  = CasterHands.ParrySeconds;
            _parried   = way;
            _eyes.Knock(new Vector3(way.y * 2f + 0.6f, -way.x * 3.4f, way.x * 4f), new Vector3(-way.x * 0.05f, 0f, 0.11f));
            _eyes.Shake(0.55f);
            Hold(CasterHands.ParrySeconds + StopParry);      // all of the stop is seen with the claw on the blade
        }

        private void Clash()
        {
            _caught = _hands.Catches;
            _sparks.Fly(_hands.MetAt, _eyes.Head.rotation * new Vector3(-_parried.x * 0.9f, 0.55f, 0.35f), WardSpark, 1.7f, 1.4f, ContactSparks.QuarterView);
            _sparks.Fly(_hands.MetAt, _eyes.Head.rotation * new Vector3(-_parried.x * 0.2f, 1.0f, -0.2f), SteelSpark, 0.8f, 0f);
        }
        private Vector3 _parried;     // the way the last blow that was parried was going
        private int _caught;

        public void Approaches() => _enemy.Range(0f);
        public void EnemyRange(float metres) => _enemy.Range(metres);
        public void Taunts()     => _enemy.Gesture(ActorClips.Taunt);

        // It leans to each side in turn.
        public void EnemySlips() => _enemy.Slip((_slips++ & 1) == 0 ? 1f : -1f);

        public void EnemyStruck(Slash way, float weight, bool staggers)
        {
            Vector3 along = WayOf(way);
            if (staggers) _enemy.Reel(way, _open ? ActorClips.Open : ActorClips.Guard, weight);
            else          _enemy.Flinch(weight);
            _enemy.Knock(way == Slash.Left ? -1 : way == Slash.Right ? 1 : 0, Mathf.Lerp(KnockLight, KnockHard, weight));
            Bleed(along, 0.5f + weight);
            _eyes.Shake(0.45f * weight);
            if (weight >= 1f) Hold(StopSpell);
        }

        // ── Guards ────────────────────────────────────────────────────────────

        public void GuardWorn(Fighter whose, float left)
        {
            if (whose == Fighter.Player) return;      // the blow that wore it has been shown by its end
            _enemy.Jolt(ActorClips.GuardHit, _castFrom, ActorClips.Guard);
            _enemy.Knock(-_castFrom, KnockLight);
            Vector3 at = Vector3.Lerp(_enemy.Body.BladeBase.position, _enemy.Body.BladeTip.position, 0.3f);
            _sparks.Fly(at, new Vector3(0f, 0.7f, -0.8f), SteelSpark, 0.7f + 0.6f * (1f - left), 0.8f);
            Freeze(FreezeWorn);
        }

        public void GuardBroken(Fighter whose)
        {
            _eyes.Shake(0.8f);
            if (whose == Fighter.Player)
            {
                _guarding = false;
                _hands.Ward(Hand.Both, false);
                _hands.Throw(1f);
                _eyes.Knock(new Vector3(-6f, 0f, 3f), new Vector3(0f, -0.05f, -0.25f));
            }
            else
            {
                _open = true;
                _enemy.Jolt(ActorClips.GuardBreak, _castFrom, ActorClips.Open, 0.6f);
                _enemy.Knock(-_castFrom, KnockHard);
                _enemy.Drive(DrivenByBreak);
                _eyes.Knock(new Vector3(1.4f, 0f, 0f), new Vector3(0f, 0f, 0.16f));
                Vector3 at = _enemy.Body.Chest.position;
                _sparks.Fly(at + Vector3.back * 0.3f, new Vector3(0.5f, 0.8f, -0.7f), SteelSpark, 1.9f, 1.6f);
                _sparks.Fly(at + Vector3.back * 0.3f, new Vector3(-0.6f, 0.5f, -0.6f), EmberSpark, 1.5f, 0f);
            }
            Hold(StopBroken);
        }

        public void Opened(float seconds)
        {
            _open = true;
            _enemy.Stand(ActorClips.Open);
        }

        public void OpeningClosed()
        {
            _open = false;
            if (_deadFor < 0f) _enemy.Recover();
        }

        // ── The player ────────────────────────────────────────────────────────

        // What the arms do while the body is thrown aside: metres in towards the chest, down and back.
        private static readonly Vector3 PressedByDuck = new Vector3(0.055f, -0.060f, -0.085f), PressedByStep = new Vector3(0.030f, -0.030f, -0.050f);

        public void PlayerSteps(Step step, float seconds)
        {
            (Vector3 offset, Vector3 lean) = step switch
            {
                Step.Left  => (new Vector3(-SideStep.x, SideStep.y, SideStep.z), SideLean),
                Step.Right => (SideStep, new Vector3(SideLean.x, SideLean.y, -SideLean.z)),
                Step.Duck  => (DuckStep, DuckLean),
                _          => (BackStep, BackLean),
            };
            _eyes.Evade(offset, lean, seconds);
            _hands.Pressed(step == Step.Duck ? PressedByDuck : PressedByStep, seconds);
            _stepLeft = seconds;
        }

        public void PlayerRises()
        {
            _eyes.Rise();
            _hands.Released();
        }

        public void PlayerGuards(bool up)
        {
            _guarding = up;
            _hands.Ward(Hand.Both, up);
            if (_stepLeft <= 0f) StandUpright();
        }

        public void PlayerThrown()
        {
            _enemy.Jolt(ActorClips.GuardHit, _castFrom, ActorClips.Guard);
            _hands.Throw(1f);
            _eyes.Knock(new Vector3(-3.5f, 2.5f, -3f), new Vector3(0f, 0f, -0.18f));
            _eyes.Shake(0.6f);
            Vector3 at = Vector3.Lerp(_enemy.Body.BladeBase.position, _enemy.Body.BladeTip.position, 0.3f);
            _sparks.Fly(at, new Vector3(0f, 0.7f, -0.8f), SteelSpark, 1.6f, 1.3f);
            Hold(StopThrown);
        }

        public void SlashLanded(Slash slash, bool heavy)
        {
            Vector3 way = WayOf(slash);
            Stroke(slash, heavy);
            _enemy.Reel(slash, _open ? ActorClips.Open : ActorClips.Guard, heavy ? 1f : 0.7f);
            float weight = heavy ? 1.7f : 1f;
            _eyes.Knock(new Vector3(-way.y * 1.6f, way.x * 1.9f, -way.x * 1.7f) * weight, new Vector3(way.x * 0.03f, way.y * 0.02f, 0.07f) * weight);
            _eyes.Shake(heavy ? 0.5f : 0.22f);
            Bleed(way, heavy ? 1.5f : 1f);
            Hold(heavy ? StopHeavyCut : StopCut);
        }

        public void SlashMissed(Slash slash)
        {
            Vector3 way = WayOf(slash);
            Stroke(slash, false);
            _eyes.Knock(new Vector3(-way.y * 0.9f, way.x * 1.1f, -way.x * 0.9f), Vector3.zero);
        }

        // Burning ash, not blood: it goes the way the blade went.
        private void Bleed(Vector3 way, float power)
        {
            Vector3 at = _enemy.Body.Chest.position + new Vector3(way.x * 0.08f, way.y * 0.10f - 0.04f, -0.26f);
            _sparks.Fly(at, new Vector3(way.x, way.y * 0.9f + 0.15f, -0.35f) * 1.4f, EmberSpark, power, 0.9f);
            _sparks.Fly(at, new Vector3(way.x * 0.3f, 0.5f, -0.9f), EmberSpark, power * 0.55f, 0f);
        }

        // ── Casting ───────────────────────────────────────────────────────────

        private Vector3 Target => _enemy.Body.Chest.position + Vector3.ProjectOnPlane(_eyes.Head.position - _enemy.Body.Chest.position, Vector3.up).normalized * ChestDepth;

        // For an exchange written before the hands could cast: a stroke is thrown and lands at once.
        private void Stroke(Slash slash, bool heavy)
        {
            if (heavy) _hands.Great(Hand.Both, Target, DemoFlight);
            else       _hands.Shape(slash == Slash.Left ? Hand.Right : Hand.Left, slash, Target, DemoFlight);
        }

        public void HandHolds(Hand hand, string spell) => _hands.Hold(hand, spell);
        public void HandGathers(Hand hand, float charge) => _hands.Gather(hand, charge);
        public void CastFailed(Hand hand) => _hands.Fizzle(hand);
        public void Conjures(Hand hand, bool held) => _hands.Conjure(hand, held);
        public void Shatters(Hand hand) => _hands.Shatter(hand, Target);
        public void EnemyMarked(int marks) => _marks.Show(marks);
        public void Draws(bool on)
        {
            _draws = on;
            _hands.Channel(on, _energy);
        }

        public void CasterIs(float energy, int heat, float heatLeft)
        {
            _hands.Heat(heat, heatLeft);
            _energy = energy;
            if (_draws) _hands.Channel(true, energy);
        }
        private float _energy = 1f;
        private bool _draws;
        private readonly bool[] _pours = new bool[2];

        public void Pours(Hand hand, bool on)
        {
            _sinceCast = 0f;
            if (on) _castFrom = SideOf(hand);
            if (hand != Hand.Right) _pours[0] = on;
            if (hand != Hand.Left)  _pours[1] = on;
            _hands.Stream(hand, on, Target);
        }

        public void CastThrown(Hand hand, CastLook look, Slash way, float untilItLands, string spell)
        {
            _sinceCast = 0f;
            _castFrom  = SideOf(hand);
            untilItLands += _behind - _handsAhead;      // of the hands' own time
            switch (look)
            {
                case CastLook.Bolt:  _hands.Bolt(hand, Target, untilItLands); break;
                case CastLook.Lash:  _hands.Shape(hand, way, Target, untilItLands); break;
                case CastLook.Spell: _hands.Spell(hand, spell ?? "", Target, untilItLands); break;
                case CastLook.Great: _hands.Great(hand, Target, untilItLands); break;
                default:             _hands.Cut(hand, way, look == CastLook.Shatter); break;
            }
        }

        public void CastLanded(CastLook look, Slash way, bool open, bool staggers)
        {
            _sinceCast = 0f;
            Vector3 along = look == CastLook.Lash || look == CastLook.Cut ? WayOf(way) : new Vector3(0f, 0.25f, 0f);
            bool great = look == CastLook.Great || look == CastLook.Shatter || look == CastLook.Spell;
            float weight = great ? GreatWeight : look == CastLook.Cut ? CutWeight : look == CastLook.Pour ? PourWeight : LightWeight;
            // Struck from the side the strike came from, or that of the hand that threw it straight.
            int from = along.x > 0f ? -1 : along.x < 0f ? 1 : _castFrom;
            Strikes(along, open ? weight : weight * PushOnGuard);
            if (look == CastLook.Pour) _hands.PourCounts();
            else _hands.Meets(_castFrom < 0 ? 0 : 1, weight);

            if (!open)
            {
                // On its guard: it holds, and gives a little.
                if (staggers) _enemy.Jolt(ActorClips.GuardHit, from, ActorClips.Guard);
                else          _enemy.Flinch(weight * 0.5f);
                _enemy.Knock(-from, Mathf.Lerp(KnockLight, KnockHard, weight * KnockOnGuard));
                Vector3 at = Vector3.Lerp(_enemy.Body.BladeBase.position, _enemy.Body.Chest.position, 0.6f);
                _sparks.Fly(at, new Vector3(along.x * 0.8f, 0.6f, -0.7f), EmberSpark, 0.5f + weight * 0.7f, 0.7f);
                _eyes.Shake(0.15f * weight);
                Freeze(great ? FreezeGreat : FreezeLight);
                return;
            }

            bool shaped = look == CastLook.Lash || look == CastLook.Cut;
            if (staggers) _enemy.Reel(shaped ? way : from < 0 ? Slash.Right : from > 0 ? Slash.Left : Slash.Up, ActorClips.Open, weight);
            else          _enemy.Flinch(weight);
            _enemy.Knock(-from, Mathf.Lerp(KnockLight, KnockHard, weight));
            if (great) _enemy.Drive(DrivenByGreat * 0.7f);     // only a great blow moves it off its place, and it steps
            Bleed(along, look == CastLook.Pour ? 0.7f : 0.5f + weight * 1.3f);
            _eyes.Shake(great ? 0.8f : 0.25f * weight);
            Freeze(great ? FreezeGreat : FreezeLight);
        }
        private const float KnockLight = 0.055f, KnockHard = 0.085f, KnockOnGuard = 0.4f;      // metres at the chest
        private int _castFrom;      // which hand the last cast came from: -1 the left, 1 the right, 0 both
        private static int SideOf(Hand hand) => hand == Hand.Left ? -1 : hand == Hand.Right ? 1 : 0;

        // ── Endings ───────────────────────────────────────────────────────────

        public void Finisher(Slash slash)
        {
            Vector3 way = WayOf(slash);
            if (_sinceCast > CastSeen) Stroke(slash, heavy: true);
            _enemy.React(ActorClips.FinisherHit, ActorClips.Open, 1f);
            _enemy.Drive(DrivenByGreat);
            _eyes.Lean(new Vector3(0f, -0.05f, 0.30f), new Vector3(2f, 0f, 0f));
            _stepLeft = 0.4f;
            _eyes.Knock(new Vector3(-way.y * 4f, way.x * 4f, -way.x * 4f), new Vector3(0f, 0f, 0.12f));
            _eyes.Shake(1f);
            Bleed(way, 2.2f);
            Bleed(-way, 1.4f);
            Hold(StopFinisher);
        }

        public void EnemyDies()
        {
            _enemy.Die();
            _slowLeft   = SlowSeconds;
            _deadFor    = 0f;
            _nextEmbers = DeathEmbersFrom;
            Hold(StopKill);
        }

        private void ShedEmbers(float seconds)
        {
            _deadFor += seconds;
            if (_deadFor > DeathEmbersFor || _deadFor < _nextEmbers) return;
            _nextEmbers += DeathEmbersEvery;
            Vector3 at = _enemy.Body.Chest.position + Vector3.Scale(Random.insideUnitSphere, new Vector3(0.25f, 0.45f, 0.2f));
            _sparks.Fly(at, new Vector3(0f, 1.1f, 0f), EmberSpark, 0.35f, 0f);
        }

        public void PlayerDies()
        {
            _playerFell = true;
            _slowLeft   = SlowSeconds;
            _hands.Drop();
            _eyes.Lean(FallStep, FallLean);
            _eyes.Hurt(1.4f);
            _eyes.Shake(0.8f);
        }

        // ── Directions on the screen ──────────────────────────────────────────

        /// <summary>Which way the enemy's blade travels: a blow from the left goes right.</summary>
        private static Vector3 WayOf(Blow blow) => blow switch
        {
            Blow.Left     => new Vector3(1f, 0f, 0f),
            Blow.Right    => new Vector3(-1f, 0f, 0f),
            Blow.Overhead => new Vector3(0f, -1f, 0f),
            Blow.Heavy    => new Vector3(-0.5f, -0.9f, 0f),
            Blow.Low      => new Vector3(-0.7f, 0.2f, 0f),
            _             => new Vector3(0f, 0.3f, 0f),
        };

        private static Vector3 WayOf(Slash slash) => slash switch
        {
            Slash.Left  => Vector3.left,
            Slash.Right => Vector3.right,
            Slash.Up    => Vector3.up,
            _           => Vector3.down,
        };
    }
}
