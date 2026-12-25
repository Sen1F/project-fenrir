namespace Fenrir.Stage
{
    /// <summary>One duel on the stage, from the first bow to the last blow.</summary>
    public interface IStageFight
    {
        /// <summary>The rules of the fight under way, or null between fights.</summary>
        Fenrir.Duel.DuelEngine Engine { get; }

        /// <summary>Starts a fresh duel. Calls back once: true for a win, false for a defeat.</summary>
        void Begin(Fenrir.Config.Element element, bool withLesson, System.Action<bool> onEnded, Fenrir.Presentation.DuelCasterInput early = null);

        /// <summary>Drops the fight at once, without calling back.</summary>
        void Abandon();
    }
}
