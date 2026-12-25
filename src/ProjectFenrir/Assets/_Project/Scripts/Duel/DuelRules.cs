namespace Fenrir.Duel
{
    /// <summary>
    /// Which answer meets which blow (COMBAT_MODEL.md §3). Kept in one place so the engine, the
    /// lesson, the screen and the bots all read a blow the same way.
    /// </summary>
    public static class DuelRules
    {
        /// <summary>
        /// A side cut is ducked, backed away from, or stepped away from (never toward). An overhead
        /// and a thrust are stepped around, to either side. A low sweep is only backed away from.
        /// </summary>
        public static bool Avoids(Evasion evasion, StrikeSide blow) => blow switch
        {
            StrikeSide.Left   => evasion != Evasion.Left,
            StrikeSide.Right  => evasion != Evasion.Right,
            StrikeSide.Low    => evasion == Evasion.Back,
            _                 => evasion == Evasion.Left || evasion == Evasion.Right,   // overhead, thrust
        };

        /// <summary>A swipe against the blow: toward a side cut, up at an overhead, down at a sweep, either side at a thrust.</summary>
        public static bool Parries(SlashDirection slash, StrikeSide blow) => blow switch
        {
            StrikeSide.Left   => slash == SlashDirection.Left,
            StrikeSide.Right  => slash == SlashDirection.Right,
            StrikeSide.Low    => slash == SlashDirection.Down,
            StrikeSide.Thrust => slash == SlashDirection.Left || slash == SlashDirection.Right,
            _                 => slash == SlashDirection.Up,
        };

        /// <summary>One evasion that avoids the blow; the simplest to read for each.</summary>
        public static Evasion EvasionFor(StrikeSide blow) => blow switch
        {
            StrikeSide.Left  => Evasion.Right,
            StrikeSide.Right => Evasion.Left,
            StrikeSide.Low   => Evasion.Back,
            _                => Evasion.Left,
        };

        /// <summary>A swipe that parries the blow.</summary>
        public static SlashDirection ParryFor(StrikeSide blow) => blow switch
        {
            StrikeSide.Left   => SlashDirection.Left,
            StrikeSide.Right  => SlashDirection.Right,
            StrikeSide.Low    => SlashDirection.Down,
            StrikeSide.Thrust => SlashDirection.Left,
            _                 => SlashDirection.Up,
        };

        public static AnswerKind AnswerOf(Evasion evasion) => evasion switch
        {
            Evasion.Duck => AnswerKind.Duck,
            Evasion.Back => AnswerKind.Back,
            _            => AnswerKind.Sidestep,
        };
    }
}
