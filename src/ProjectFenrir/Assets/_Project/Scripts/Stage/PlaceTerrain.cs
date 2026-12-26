using UnityEngine;

namespace Fenrir.Stage
{
    /// <summary>
    /// The lie of the land in a place, and the light that falls on it. The cold light behind the enemy,
    /// the shade of the walls and the reach of each fire are worked out here once, per vertex, so the
    /// game draws a lit world without a single real light.
    /// </summary>
    public sealed class PlaceTerrain
    {
        // ── Ground ────────────────────────────────────────────────────────────
        private const float DriftHeight    = 0.34f;
        private const float DriftScale     = 0.16f;
        private const float RippleHeight   = 0.05f;
        private const float RippleScale    = 1.1f;
        private const float BankReach      = 3.6f;    // ground climbs towards a wall from this far out
        private const float BankHeight     = 1.5f;
        private const float DropPerMetre   = 0.055f;  // squared: how fast the ground falls away beyond the clearing
        private const float RockSkirt      = 0.5f;
        private const float TrailWidth     = 0.7f, TrailFade = 2.4f;     // trodden this far to either side, and fading over this much more
        private const float TrailStrays    = 0.9f;                       // metres its edge wanders by

        // ── Light ─────────────────────────────────────────────────────────────
        /// <summary>
        /// Towards the brightest part of the night sky, whose cold light is the strongest there is: high, and
        /// behind the enemy, so that it draws the edges of whatever stands.
        /// </summary>
        public static readonly Vector3 SunDirection = new Vector3(-0.22f, 0.95f, 0.80f).normalized;

        private const float ShadowSoftness  = 0.10f;   // widening per metre behind whatever casts it
        private const float ShadowEdge      = 0.18f;
        private const float ContactReach    = 0.8f;
        private const float ContactDepth    = 0.65f;
        private const float WallShade       = 0.55f;
        private const float WallShadeReach  = 5f;
        private const float HeightOpens     = 9f;      // by this height the walls no longer shade anything
        private const float FireLift        = 0.7f;    // a fire lights from this share of its size above the ground
        private const float FireWrap        = 0.35f;

        private readonly PlaceDefinition _place;
        private readonly Vector3 _shift;
        private readonly float[] _trunkFeet, _rockFeet;
        private readonly Vector3[] _fires;
        private readonly Spot[][] _ways;

        public PlaceTerrain(PlaceDefinition place)
        {
            _place = place;
            _ways  = place.Links.ConvertAll(link => place.Route(link, link.From)).ToArray();
            if (place.Trail.Length > 1) _ways = System.Linq.Enumerable.ToArray(System.Linq.Enumerable.Append(_ways, place.Trail));
            _shift = new Vector3(place.Seed % 97, place.Seed % 89, place.Seed % 83);
            // Asked for by every vertex, so worked out once.
            _trunkFeet = place.Trunks.ConvertAll(trunk => OnGround(trunk.At).y).ToArray();
            _rockFeet  = place.Rocks.ConvertAll(rock => OnGround(rock.At).y).ToArray();
            _fires     = place.Fires.ConvertAll(fire => OnGround(fire.At) + Vector3.up * (fire.Size * FireLift)).ToArray();
        }

        public Vector3 Shift => _shift;

        public float Height(float x, float z)
        {
            float drift = StageNoise.Layered(new Vector3(x * DriftScale, 0f, z * DriftScale) + _shift, 3) * DriftHeight;
            drift += StageNoise.Layered(new Vector3(x * RippleScale, 0f, z * RippleScale * 0.5f) + _shift, 2) * RippleHeight;

            float hills = 0f;
            foreach (PlaceHill hill in _place.Hills)
                hills += hill.Height * Bump(Distance(x, z, hill.At) / hill.Radius);

            float bank = 1f - Mathf.Clamp01(WallDistance(x, z) / BankReach);
            float height = drift + hills + bank * bank * BankHeight;

            foreach (PlaceFlat flat in _place.Flats)
            {
                float rough = Mathf.Clamp01((Distance(x, z, flat.At) - flat.Radius) / flat.Fade);
                height *= rough * rough;
            }

            float beyond = Mathf.Max(0f, z - _place.DropZ);
            return height - beyond * beyond * DropPerMetre;
        }

        /// <summary>How trodden the ground is, 0..1: along every way the player can take, and on past the clearing.</summary>
        public float Trodden(float x, float z)
        {
            float nearest = float.MaxValue;
            foreach (Spot[] way in _ways)
                for (int i = 1; i < way.Length; i++) nearest = Mathf.Min(nearest, FromLine(x, z, way[i - 1], way[i]));
            nearest += StageNoise.Layered(new Vector3(x * 0.5f, 0f, z * 0.5f) + _shift, 2) * TrailStrays;
            float trodden = 1f - Mathf.Clamp01((nearest - TrailWidth) / TrailFade);
            return trodden * trodden * (3f - 2f * trodden);
        }

        private static float FromLine(float x, float z, Spot a, Spot b)
        {
            float dx = b.X - a.X, dz = b.Z - a.Z;
            float t = Mathf.Clamp01(((x - a.X) * dx + (z - a.Z) * dz) / Mathf.Max(dx * dx + dz * dz, 1e-4f));
            return Distance(x, z, new Spot(a.X + dx * t, a.Z + dz * t));
        }

        public Vector3 OnGround(Spot spot) => new Vector3(spot.X, Height(spot.X, spot.Z), spot.Z);

        /// <summary>Metres to the foot of the nearest wall; 0 at it and behind it.</summary>
        public float WallDistance(float x, float z)
        {
            float nearest = float.MaxValue;
            foreach (PlaceWall wall in _place.Walls)
            {
                float side = Mathf.Sign(wall.Foot[0].X + wall.Foot[wall.Foot.Length - 1].X);
                nearest = Mathf.Min(nearest, (FootAt(wall, z) - x) * side);
            }
            return Mathf.Max(0f, nearest);
        }

        /// <summary>Where a wall's foot is at a given Z. A wall runs along the place and never doubles back.</summary>
        public static float FootAt(PlaceWall wall, float z)
        {
            Spot[] foot = wall.Foot;
            if (z <= foot[0].Z) return foot[0].X;
            for (int i = 1; i < foot.Length; i++)
            {
                if (z > foot[i].Z) continue;
                float t = Mathf.InverseLerp(foot[i - 1].Z, foot[i].Z, z);
                return Mathf.Lerp(foot[i - 1].X, foot[i].X, t * t * (3f - 2f * t));
            }
            return foot[foot.Length - 1].X;
        }

        // ── Light ─────────────────────────────────────────────────────────────

        /// <summary>How open to the sky a spot is, 0..1.</summary>
        public float Openness(Vector3 p)
        {
            float shade = WallShade * (1f - Mathf.Clamp01(WallDistance(p.x, p.z) / WallShadeReach));
            float open  = 1f - shade * (1f - Mathf.Clamp01(p.y / HeightOpens));
            foreach (PlaceRock rock in _place.Rocks) open *= Contact(p, rock.At, rock.Radius);
            foreach (PlaceTrunk trunk in _place.Trunks)
                if (!trunk.Fallen) open *= Contact(p, trunk.At, trunk.Girth);
            return Mathf.Clamp01(open);
        }

        private static float Contact(Vector3 p, Spot at, float radius)
        {
            float gap = Mathf.Max(0f, Distance(p.x, p.z, at) - radius);
            if (gap > ContactReach || p.y > radius + ContactReach) return 1f;
            float near = 1f - gap / ContactReach;
            return 1f - ContactDepth * near * near;
        }

        /// <summary>How much of the low sun reaches a spot, 0..1: this draws the long shadows across the ash.</summary>
        public float Sun(Vector3 p)
        {
            float light = 1f;
            float run = new Vector2(SunDirection.x, SunDirection.z).magnitude;
            float dx = SunDirection.x / run, dz = SunDirection.z / run, climb = SunDirection.y / run;

            for (int i = 0; i < _trunkFeet.Length; i++)
            {
                PlaceTrunk trunk = _place.Trunks[i];
                float height = trunk.Fallen ? trunk.Girth * 2f : trunk.Height;
                float radius = trunk.Fallen ? trunk.Height * 0.4f : trunk.Girth;
                light *= Shade(p, trunk.At, radius, _trunkFeet[i] + height, dx, dz, climb);
            }
            for (int i = 0; i < _rockFeet.Length; i++)
                light *= Shade(p, _place.Rocks[i].At, _place.Rocks[i].Radius, _rockFeet[i] + _place.Rocks[i].Height, dx, dz, climb);
            return light;
        }

        private static float Shade(Vector3 p, Spot at, float radius, float top, float dx, float dz, float climb)
        {
            float x = at.X - p.x, z = at.Z - p.z;
            float along = x * dx + z * dz;
            if (along <= radius) return 1f;                                  // beside it or beyond it
            float over = top - (p.y + along * climb); // how far the ray passes below the top
            if (over <= 0f) return 1f;
            float aside = Mathf.Abs(x * dz - z * dx);
            float soft  = ShadowEdge + along * ShadowSoftness;
            float cover = 1f - Mathf.SmoothStep(0f, 1f, Mathf.Clamp01((aside - radius) / soft + 0.5f));
            float full  = Mathf.Min(1f, radius * 2f / soft);                 // a thin thing far away casts no full shadow
            return 1f - cover * full * Mathf.Clamp01(over / soft);
        }

        /// <summary>Firelight reaching a surface, 0..1 or a little more.</summary>
        public float Fire(Vector3 p, Vector3 normal)
        {
            float sum = 0f;
            for (int i = 0; i < _fires.Length; i++)
            {
                PlaceFire fire = _place.Fires[i];
                Vector3 to = _fires[i] - p;
                float distance = to.magnitude;
                if (distance >= fire.Reach) continue;
                float fade   = 1f - distance / fire.Reach;
                float facing = Mathf.Clamp01((Vector3.Dot(normal, to / Mathf.Max(distance, 0.01f)) + FireWrap) / (1f + FireWrap));
                sum += fire.Power * fade * fade * facing;
            }
            return sum;
        }

        private static float Bump(float t)
        {
            t = Mathf.Clamp01(1f - t * t);
            return t * t;
        }

        private static float Distance(float x, float z, Spot spot)
            => Mathf.Sqrt((spot.X - x) * (spot.X - x) + (spot.Z - z) * (spot.Z - z));
    }
}
