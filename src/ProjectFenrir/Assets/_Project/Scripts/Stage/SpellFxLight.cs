using UnityEngine;

namespace Fenrir.Stage
{
    /// <summary>
    /// The light a cast throws on the hands, the ground and the enemy: a few points given to every
    /// shader that includes SpellLight.hlsl. Brightness is eased, never switched, so nothing flashes.
    /// </summary>
    internal sealed class SpellFxLight
    {
        public const int Count = 4;                  // as in SpellLight.hlsl
        public const int Left = 0, Right = 1;        // each hand's own; the others go to what is in the air
        private const int FirstLoose = 2;

        private const float Rise = 22f, Fall = 7f;   // per second
        private const float FlickerRate = 9f, FlickerDepth = 0.16f;

        private static readonly int AtId = Shader.PropertyToID("_SpellLightAt"), ColourId = Shader.PropertyToID("_SpellLightColour");

        private struct Lamp { public Vector3 At; public float Range, Power, Wanted, Held; public Color Colour; }

        private readonly Lamp[] _lamps = new Lamp[Count];
        private readonly Vector4[] _at = new Vector4[Count], _colours = new Vector4[Count];
        private int _next = FirstLoose;

        /// <summary>Sets a lamp for this frame. One that is not set again fades.</summary>
        public void Shine(int lamp, Vector3 at, Color colour, float power, float range)
        {
            ref Lamp l = ref _lamps[lamp];
            l.At = at;
            l.Colour = colour;
            l.Range  = range;
            l.Wanted = power;
            l.Held   = 0f;
        }

        /// <summary>Takes a lamp for something in the air.</summary>
        public int Borrow()
        {
            int lamp = _next;
            _next = _next + 1 < Count ? _next + 1 : FirstLoose;
            return lamp;
        }

        /// <summary>A light that keeps its strength this long, then fades: where a cast lands.</summary>
        public void Burst(Vector3 at, Color colour, float power, float range, float seconds)
        {
            int lamp = Borrow();
            Shine(lamp, at, colour, power, range);
            _lamps[lamp].Held = seconds;
        }

        public void Advance(float seconds, float clock)
        {
            for (int i = 0; i < Count; i++)
            {
                ref Lamp l = ref _lamps[i];
                l.Power += (l.Wanted - l.Power) * (1f - Mathf.Exp(-(l.Wanted > l.Power ? Rise : Fall) * seconds));
                l.Held  -= seconds;
                if (l.Held <= 0f) l.Wanted = 0f;
                float flicker = 1f + (StageNoise.Value(clock * FlickerRate, i * 7.3f, 0f) - 0.5f) * 2f * FlickerDepth;
                _at[i] = new Vector4(l.At.x, l.At.y, l.At.z, 1f / Mathf.Max(0.01f, l.Range * l.Range));
                _colours[i] = (Vector4)l.Colour * (l.Power * flicker);
            }
            Shader.SetGlobalVectorArray(AtId, _at);
            Shader.SetGlobalVectorArray(ColourId, _colours);
        }

        public void Dark()
        {
            for (int i = 0; i < Count; i++) { _lamps[i] = default; _colours[i] = Vector4.zero; }
            Shader.SetGlobalVectorArray(ColourId, _colours);
        }
    }
}
