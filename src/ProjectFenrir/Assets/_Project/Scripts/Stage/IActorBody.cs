using UnityEngine;

namespace Fenrir.Stage
{
    /// <summary>
    /// A body that can strike any of its poses on demand. <see cref="DuelActor"/> decides which clip
    /// and when; a body only knows how to look like a moment of one.
    /// </summary>
    public interface IActorBody
    {
        /// <summary>Every joint a clip moves, for blending from one pose to the next.</summary>
        Transform[] Joints { get; }
        Renderer[] Renderers { get; }
        ActorSkin Skin { get; }
        Transform BladeBase { get; }
        Transform BladeTip { get; }
        /// <summary>About the middle of the chest: where cuts land.</summary>
        Transform Chest { get; }

        bool Has(string clip);
        ClipTiming Timing(string clip);
        void Pose(string clip, float time);
    }
}
