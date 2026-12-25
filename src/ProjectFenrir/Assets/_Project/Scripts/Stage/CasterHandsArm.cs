using UnityEngine;

namespace Fenrir.Stage
{
    /// <summary>What a hand is seen to carry. Each is told apart by the shape of the element, not its colour.</summary>
    internal enum Carried { Loose, Stream, Whirl, Kindled }

    /// <summary>One arm of the caster: where it is, what it holds and what it is busy with.</summary>
    internal sealed class CasterHandsArm
    {
        private const float SpeedEasing = 30f, FastestDrag = 2.6f;   // or a snap of the hand would fling its flames across the view

        public readonly int  Index;            // 0 left, 1 right: also its lamp
        public readonly float Side;            // -1 left, 1 right
        public readonly CasterHandsRig Rig;
        public readonly HandMotion Motion = new();

        // What it holds, set by the rules and kept until they say otherwise.
        public Carried Carries;
        public bool    Pours, Wards;
        public Vector3 PourAt;
        public float   Charge;

        // How the element answers.
        public float   Glow, GlowWanted;       // under the skin
        public float   Guttered;               // 1 blown out, back to 0 as it catches again
        public float   Flare;                  // a moment of more fire after a cast
        public float   PourTime, SinceCast = 100f;
        public float   Poured, PourStep;       // seconds of the rules since a pour was called, and between two of its counts
        public int     Counted;                // counts of it that have been shown
        public float   Lean, Kick;             // of a pour: how far the shoulder is thrown in behind it, and how hard it has just pushed back
        public float   Striking;               // seconds until its blow arrives
        public int     Chain = -1;
        public int     Jet = -1, Orb = -1;
        public float   FlameCarry, PalmCarry, PourCarry, OtherCarry;

        /// <summary>Of the palm, in the world, metres a second: what the flames are dragged along by.</summary>
        public Vector3 Speed { get; private set; }
        private Vector3 _before;
        private bool _placed;

        public CasterHandsArm(int index, Transform root, StageMaterials materials, CasterHandsModel model)
        {
            Index = index;
            Side  = index == 0 ? -1f : 1f;
            Rig   = new CasterHandsRig(root, materials, model, index == 0);
        }

        /// <summary>The shield is on this arm now. A cast from it lowers the shield for as long as it lasts.</summary>
        public bool Shielded => Wards && !Motion.Busy;
        public bool Free => !Motion.Busy && !Pours && !Wards && Charge <= 0f;

        public void Track(float seconds)
        {
            Vector3 now = Rig.Palm;
            if (_placed && seconds > 1e-5f) Speed = Vector3.Lerp(Speed, Vector3.ClampMagnitude((now - _before) / seconds, FastestDrag), 1f - Mathf.Exp(-SpeedEasing * seconds));
            _before = now;
            _placed = true;
            SinceCast += seconds;
        }
    }
}
