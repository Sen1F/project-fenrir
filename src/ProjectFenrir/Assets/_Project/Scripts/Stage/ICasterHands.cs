using UnityEngine;

namespace Fenrir.Stage
{
    public enum Hand { Left, Right, Both }

    /// <summary>The player's two hands and what they cast. A flight is the seconds until the cast lands.</summary>
    public interface ICasterHands
    {
        void Hold(Hand hand, string spell);
        void Bolt(Hand hand, Vector3 target, float flight);
        void Shape(Hand hand, Slash way, Vector3 target, float flight);
        void Stream(Hand hand, bool on, Vector3 target);
        void Gather(Hand hand, float charge);
        void Great(Hand hand, Vector3 target, float flight);
        void Spell(Hand hand, string id, Vector3 target, float flight);
        void Ward(Hand hand, bool up);
        void WardStruck(float weight, bool perfect);
        /// <summary>The same, met on the side this blow comes from.</summary>
        void WardStruck(float weight, bool perfect, Blow blow);
        void Deflect(Hand hand, Blow blow);
        void Channel(bool on, float energy);
        void Conjure(Hand hand, bool held);
        void Shatter(Hand hand, Vector3 target);
        void Cut(Hand hand, Slash way, bool heavy);
        /// <summary>How hot the element runs, 0 embers, 1 fire, 2 white, and the seconds until that ends by itself. Call it every frame.</summary>
        void Heat(int stage, float left);
        void Fizzle(Hand hand);
        void Throw(float weight);
        void Drop();
        void Advance(float seconds);
    }
}
