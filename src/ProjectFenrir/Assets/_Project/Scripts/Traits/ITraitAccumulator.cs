using Fenrir.Evolution;

namespace Fenrir.Traits
{
    public interface ITraitAccumulator
    {
        void Process(BehaviorEvent evt);
        void ApplyDecay(float daysSinceLastPlay);
        EvolutionCandidate[] CheckEligibility(Config.Element element);
        TraitProfile Profile { get; }
        /// <summary>Points the accumulator at a different profile, e.g. the fresh one of a new run.</summary>
        void Rebind(TraitProfile profile);
    }
}
