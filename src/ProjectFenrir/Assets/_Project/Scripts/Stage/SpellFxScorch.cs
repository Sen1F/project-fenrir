using UnityEngine;

namespace Fenrir.Stage
{
    /// <summary>
    /// The marks casts burn into whoever they hit: a ragged edge that glows on and cools from yellow to
    /// deep red. They stay where they were burnt as the body moves. Drawn by SpellLight.hlsl.
    /// </summary>
    internal sealed class SpellFxScorch
    {
        private const int   Count = 4;               // as in SpellLight.hlsl
        private const float CoolsIn = 2.6f, Spreads = 0.30f;

        private static readonly int AtId = Shader.PropertyToID("_SpellScorchAt"), WayId = Shader.PropertyToID("_SpellScorchWay");

        private struct Mark { public Vector3 At, Way; public float Radius, Heat; }

        private readonly Mark[] _marks = new Mark[Count];
        private readonly Vector4[] _at = new Vector4[Count], _way = new Vector4[Count];
        private int _next;

        /// <param name="way">The way the cast flew.</param>
        public void Burn(Transform host, Vector3 at, Vector3 way, float radius)
        {
            _marks[_next] = new Mark
            {
                At     = host != null ? host.InverseTransformPoint(at) : at,
                Way    = host != null ? host.InverseTransformDirection(way) : way,
                Radius = radius,
                Heat   = 1f,
            };
            _next = (_next + 1) % Count;
        }

        public void Advance(float seconds, Transform host)
        {
            for (int i = 0; i < Count; i++)
            {
                ref Mark m = ref _marks[i];
                m.Heat = Mathf.Max(0f, m.Heat - seconds / CoolsIn);
                Vector3 at  = host != null ? host.TransformPoint(m.At) : m.At;
                Vector3 way = host != null ? host.TransformDirection(m.Way) : m.Way;
                _at[i]  = new Vector4(at.x, at.y, at.z, m.Heat > 0f ? m.Radius * (1f + Spreads * (1f - m.Heat)) : 0f);
                _way[i] = new Vector4(way.x, way.y, way.z, m.Heat);
            }
            Shader.SetGlobalVectorArray(AtId, _at);
            Shader.SetGlobalVectorArray(WayId, _way);
        }

        public void Clear()
        {
            System.Array.Clear(_marks, 0, Count);
            Advance(0f, null);
        }
    }
}
