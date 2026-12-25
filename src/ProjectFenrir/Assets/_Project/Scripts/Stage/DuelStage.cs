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
        private const float StopGuarded = 0.045f, StopHit = 0.075f, StopParry = 0.10f, StopCut = 0.040f, StopHeavyCut = 0.085f;
        private const float StopWorn = 0.035f, StopBroken = 0.13f, StopFinisher = 0.17f;
        private const float CreepInStop = 0.05f;      // the picture never freezes outright

        // ── The player's steps: metres off the line, degrees of lean ──────────
        private static readonly Vector3 SideStep = new Vector3(0.88f, -0.07f, 0.04f), SideLean = new Vector3(0.5f, 0f, 6.5f);
        private static readonly Vector3 DuckStep = new Vector3(0f, -0.74f, 0.05f),    DuckLean = new Vector3(-7f, 0f, 1.5f);
        private static readonly Vector3 BackStep = new Vector3(0f, -0.05f, -1.05f),   BackLean = new Vector3(1.8f, 0f, 0f);
        private static readonly Vector3 GuardStep = new Vector3(0f, -0.05f, -0.06f),  GuardLean = new Vector3(0.6f, 0f, 0f);
        private static readonly Vector3 FallStep = new Vector3(0.18f, -1.22f, -0.35f), FallLean = new Vector3(-14f, 6f, 27f);

        private const float FinisherWait = 0.46f;
        private const float DeathEmbersEvery = 0.22f, DeathEmbersFor = 2.8f, DeathEmbersFrom = 0.9f;

        private const float EnemyTrailStrength = 1.35f;
        private const float EnemyTrailNear     = 1.5f;    // metres: nearer than this it would curtain the view
        private static readonly Color SteelSpark  = new Color(1.00f, 0.72f, 0.36f);
        private static readonly Color EmberSpark  = new Color(1.00f, 0.36f, 0.08f);
        private static readonly Color BlowTrail   = new Color(1.00f, 0.40f, 0.12f);

        private DuelActor _enemy;
        private PlayerHands _hands;
        private StageCamera _eyes;
        private ContactSparks _sparks;
        private BladeTrail _enemyTrail;
        private Transform _trailBase, _trailTip;

        private float _stop, _stepLeft, _finisherIn = -1f, _deadFor = -1f, _nextEmbers;
        private Slash _finisher;
        private Blow _blow;
        private bool _guarding, _open, _enemyFalls, _playerFell;

        public DuelActor Enemy => _enemy;
        public PlayerHands Hands => _hands;

        /// <summary>The enemy stands here, waiting, from the moment the place is built.</summary>
        public static DuelStage Create(PlaceStage place, StageCamera eyes, PlacePoint point, Color accent)
        {
            var root = new GameObject("Duel");
            root.transform.SetParent(place.transform, false);
            var duel = root.AddComponent<DuelStage>();
            Vector3 at = place.Terrain.OnGround(point.EnemyAt);
            duel._eyes   = eyes;
            duel._enemy  = DuelActor.Create(root.transform, point.Enemy, place.Materials, at);
            duel._hands  = PlayerHands.Create(eyes, place.Materials, accent);
            duel._sparks = ContactSparks.Create(root.transform, place.Materials, place.Quality, at.y);
            Material trail = place.Materials.Glow(StageMaterials.GlowShape.Trail, BlowTrail, EnemyTrailStrength);
            trail.SetFloat(StageMaterials.Id.Near, EnemyTrailNear);
            duel._enemyTrail = BladeTrail.Create(root.transform, duel._enemy.Body.BladeBase, duel._enemy.Body.BladeTip, trail);
            return duel;
        }

        /// <summary>The two face each other: the enemy lifts its sword.</summary>
        public void Begin()
        {
            _hands.Ready(true);
            _enemy.React(ActorClips.Approach, ActorClips.Guard);
        }

        // ── Time ──────────────────────────────────────────────────────────────

        public float Advance(float seconds)
        {
            float held   = Mathf.Min(_stop, seconds);
            _stop       -= held;
            float played = seconds - held * (1f - CreepInStop);

            if (_stepLeft > 0f && !_playerFell)
            {
                _stepLeft -= played;
                if (_stepLeft <= 0f) StandUpright();
            }
            if (_finisherIn >= 0f)
            {
                _finisherIn -= played;
                if (_finisherIn < 0f) FinisherBites();
            }
            if (_deadFor >= 0f) ShedEmbers(played);

            _enemy.Advance(played);
            _eyes.Advance(played, seconds);
            _hands.Advance(played, seconds, _eyes);
            _enemyTrail.Advance(played, _enemy.Swinging);
            _sparks.Advance(played, _eyes.Head);
            return played;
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
            _enemy.Strike(blow, untilContact, canBeGuarded);
        }

        public void BlowEnded(BlowEnd end)
        {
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
                    _hands.TakeOnGuard(1f);
                    _eyes.Knock(new Vector3(-way.y * 2.4f + 1f, way.x * 2.6f, -way.x * 2f), new Vector3(way.x * 0.03f, way.y * 0.03f, -0.10f));
                    _eyes.Shake(0.45f);
                    _sparks.Fly(_hands.BladeMiddle.position, _eyes.Head.rotation * new Vector3(way.x * 0.7f, 0.6f, -0.2f), SteelSpark, 0.9f);
                    Hold(StopGuarded);
                    break;

                default:
                    _eyes.Shake(0.10f);     // the wind of it
                    break;
            }
        }

        public void KnockedAside(Blow blow)
        {
            Vector3 way = WayOf(blow);
            _hands.Parry(blow);
            _enemy.React(ActorClips.Aside(blow), ActorClips.Guard);
            _eyes.Knock(new Vector3(way.y * 2f + 0.6f, -way.x * 3.4f, way.x * 4f), new Vector3(-way.x * 0.05f, 0f, 0.11f));
            _eyes.Shake(0.55f);
            Vector3 clash = _eyes.Head.TransformPoint(new Vector3(-way.x * 0.30f, -way.y * 0.16f + 0.06f, 1.15f));
            _sparks.Fly(clash, _eyes.Head.rotation * new Vector3(-way.x * 0.9f, 0.55f, 0.35f), SteelSpark, 1.7f, 1.4f);
            _sparks.Fly(clash, _eyes.Head.rotation * new Vector3(-way.x * 0.2f, 1.0f, -0.2f), SteelSpark, 0.8f, 0f);
            Hold(StopParry);
        }

        public void Approaches() => _enemy.Gesture(ActorClips.Approach);
        public void Taunts()     => _enemy.Gesture(ActorClips.Taunt);

        // ── Guards ────────────────────────────────────────────────────────────

        public void GuardWorn(Fighter whose, float left)
        {
            if (whose == Fighter.Player)
            {
                _hands.TakeOnGuard(1.3f - left * 0.5f);
                return;
            }
            _enemy.React(ActorClips.GuardHit, ActorClips.Guard);
            Vector3 at = Vector3.Lerp(_enemy.Body.BladeBase.position, _enemy.Body.BladeTip.position, 0.3f);
            _sparks.Fly(at, new Vector3(0f, 0.7f, -0.8f), SteelSpark, 0.7f + 0.6f * (1f - left), 0.8f);
            Hold(StopWorn);
        }

        public void GuardBroken(Fighter whose)
        {
            _eyes.Shake(0.8f);
            if (whose == Fighter.Player)
            {
                _guarding = false;
                _hands.Guard(false);
                _hands.Throw(1f);
                _eyes.Knock(new Vector3(-6f, 0f, 3f), new Vector3(0f, -0.05f, -0.25f));
                _sparks.Fly(_hands.BladeMiddle.position, _eyes.Head.up, SteelSpark, 1.6f, 1.3f);
            }
            else
            {
                _open = true;
                _enemy.React(ActorClips.GuardBreak, ActorClips.Open, 0.6f);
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
            if (_deadFor < 0f && !_enemyFalls) _enemy.React(ActorClips.Recover, ActorClips.Guard);
        }

        // ── The player ────────────────────────────────────────────────────────

        public void PlayerSteps(Step step, float seconds)
        {
            (Vector3 offset, Vector3 lean) = step switch
            {
                Step.Left  => (new Vector3(-SideStep.x, SideStep.y, SideStep.z), SideLean),
                Step.Right => (SideStep, new Vector3(SideLean.x, SideLean.y, -SideLean.z)),
                Step.Duck  => (DuckStep, DuckLean),
                _          => (BackStep, BackLean),
            };
            _eyes.Lean(offset, lean);
            _hands.Tuck(seconds);
            _stepLeft = seconds;
        }

        public void PlayerGuards(bool up)
        {
            _guarding = up;
            _hands.Guard(up);
            if (_stepLeft <= 0f) StandUpright();
        }

        public void SlashLanded(Slash slash, bool heavy)
        {
            Vector3 way = WayOf(slash);
            _hands.Cut(slash, heavy);
            _enemy.React(ActorClips.For(slash), _open ? ActorClips.Open : ActorClips.Guard, heavy ? 1f : 0.7f);
            float weight = heavy ? 1.7f : 1f;
            _eyes.Knock(new Vector3(-way.y * 1.6f, way.x * 1.9f, -way.x * 1.7f) * weight, new Vector3(way.x * 0.03f, way.y * 0.02f, 0.07f) * weight);
            _eyes.Shake(heavy ? 0.5f : 0.22f);
            Bleed(way, heavy ? 1.5f : 1f);
            Hold(heavy ? StopHeavyCut : StopCut);
        }

        public void SlashMissed(Slash slash)
        {
            Vector3 way = WayOf(slash);
            _hands.Cut(slash, false);
            _eyes.Knock(new Vector3(-way.y * 0.9f, way.x * 1.1f, -way.x * 0.9f), Vector3.zero);
        }

        // Burning ash, not blood: it goes the way the blade went.
        private void Bleed(Vector3 way, float power)
        {
            Vector3 at = _enemy.Body.Chest.position + new Vector3(way.x * 0.08f, way.y * 0.10f - 0.04f, -0.26f);
            _sparks.Fly(at, new Vector3(way.x, way.y * 0.9f + 0.15f, -0.35f) * 1.4f, EmberSpark, power, 0.9f);
            _sparks.Fly(at, new Vector3(way.x * 0.3f, 0.5f, -0.9f), EmberSpark, power * 0.55f, 0f);
        }

        // ── Endings ───────────────────────────────────────────────────────────

        public void Finisher(Slash slash)
        {
            _finisher   = slash;
            _finisherIn = FinisherWait;
            _hands.GreatCut(slash, FinisherWait);
            _eyes.Lean(new Vector3(0f, 0.04f, -0.16f), new Vector3(-2f, 0f, 0f));
            _stepLeft = FinisherWait;
        }

        private void FinisherBites()
        {
            Vector3 way = WayOf(_finisher);
            _enemy.React(ActorClips.FinisherHit, _open ? ActorClips.Open : ActorClips.Guard, 1f);
            _eyes.Lean(new Vector3(0f, -0.05f, 0.30f), new Vector3(2f, 0f, 0f));
            _stepLeft = 0.4f;
            _eyes.Knock(new Vector3(-way.y * 4f, way.x * 4f, -way.x * 4f), new Vector3(0f, 0f, 0.12f));
            _eyes.Shake(1f);
            Bleed(way, 2.2f);
            Bleed(-way, 1.4f);
            Hold(StopFinisher);
            if (_enemyFalls) Fall();
        }

        public void EnemyDies()
        {
            _enemyFalls = true;
            if (_finisherIn < 0f) Fall();
        }

        private void Fall()
        {
            _enemy.Die();
            _deadFor    = 0f;
            _nextEmbers = DeathEmbersFrom;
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
