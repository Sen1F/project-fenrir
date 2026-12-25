namespace Fenrir.Stage
{
    /// <summary>The enemy's blows. Sides are the player's: Left comes from the left of the screen.</summary>
    public enum Blow { Left, Right, Overhead, Low, Thrust, Heavy }

    /// <summary>What became of a blow at the instant it was due.</summary>
    public enum BlowEnd
    {
        Hit,        // it landed on the player
        Guarded,    // the player's guard took it
        Missed,     // the player was not there
    }

    /// <summary>The way the player's blade travels across the screen.</summary>
    public enum Slash { Left, Right, Up, Down }

    /// <summary>What the player does with their feet.</summary>
    public enum Step { Left, Right, Duck, Back }

    public enum Fighter { Player, Enemy }

    /// <summary>
    /// How the rules of a duel are shown. The rules call this as things happen and never ask it
    /// anything, except how much of a frame to play: a hit-stop holds both sides for the same time,
    /// so the picture cannot drift away from the rules.
    ///
    /// Each frame: <c>float played = stage.Advance(Time.deltaTime); engine.Tick(played);</c>
    /// Calls made by that tick are shown from the next Advance on.
    /// </summary>
    public interface IDuelStage
    {
        /// <summary>Moves the picture on. Returns the seconds of the fight that passed, less any hit-stop.</summary>
        float Advance(float seconds);

        // ── The enemy ─────────────────────────────────────────────────────────

        /// <summary>A blow begins. It will land exactly <paramref name="untilContact"/> seconds of fight from now.</summary>
        void BlowStarted(Blow blow, float untilContact, bool canBeGuarded);

        /// <summary>The blow is due: call at the instant given to <see cref="BlowStarted"/>.</summary>
        void BlowEnded(BlowEnd end);

        /// <summary>A parry: the player's blade meets the blow and throws it back the way it came.</summary>
        void KnockedAside(Blow blow);

        /// <summary>The enemy steps in, or shows contempt, between its blows.</summary>
        void Approaches();
        void Taunts();

        // ── Guards ────────────────────────────────────────────────────────────

        /// <summary>A guard took a hit. <paramref name="left"/> is what remains of it, 0..1.</summary>
        void GuardWorn(Fighter whose, float left);
        void GuardBroken(Fighter whose);

        /// <summary>The enemy is reeling and can be cut, until <see cref="OpeningClosed"/>.</summary>
        void Opened(float seconds);
        void OpeningClosed();

        // ── The player ────────────────────────────────────────────────────────

        /// <summary>The player moves off the line for this long, then comes back to it.</summary>
        void PlayerSteps(Step step, float seconds);
        void PlayerGuards(bool up);

        /// <summary>A cut that lands now. The blade is shown already on its way, so the hit is on the beat.</summary>
        void SlashLanded(Slash slash, bool heavy);

        /// <summary>A cut that meets nothing, or a guard that holds.</summary>
        void SlashMissed(Slash slash);

        // ── Endings ───────────────────────────────────────────────────────────

        /// <summary>The great cut that ends an opening.</summary>
        void Finisher(Slash slash);
        void EnemyDies();
        void PlayerDies();
    }
}
