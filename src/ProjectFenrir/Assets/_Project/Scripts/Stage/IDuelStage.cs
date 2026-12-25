namespace Fenrir.Stage
{
    /// <summary>The enemy's blows. Sides are the player's: Left comes from the left of the screen.</summary>
    public enum Blow { Left, Right, Overhead, Low, Thrust, Heavy }

    /// <summary>What became of a blow at the instant it was due.</summary>
    public enum BlowEnd
    {
        Hit,                // it landed on the player
        Guarded,            // the player's guard took it
        GuardedPerfectly,   // the guard went up just in time and threw it off
        Missed,             // the player was not there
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

        /// <summary>The blow will not come after all: it was a fake, or something stopped it.</summary>
        void BlowPulled() { }

        /// <summary>A parry: the player's blade meets the blow and throws it back the way it came.</summary>
        void KnockedAside(Blow blow);

        /// <summary>The enemy steps in, or shows contempt, between its blows.</summary>
        void Approaches();
        void Taunts();

        /// <summary>
        /// How far it keeps from the player: 0 where its blows land, more while it stalks. It walks
        /// there in its own time; a blow closes what is left. May be called every frame.
        /// </summary>
        void EnemyRange(float metres) { }

        /// <summary>It leans out of the way of an attack it has seen too often.</summary>
        void EnemySlips() { }

        /// <summary>Something of the player's lands on it, whatever it was and wherever it came from.</summary>
        /// <param name="weight">0..1: how hard.</param>
        /// <param name="staggers">False when it takes the hit and goes on with what it was doing.</param>
        void EnemyStruck(Slash way, float weight, bool staggers) { }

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

        /// <summary>The enemy beats the player's attack aside and is about to answer it.</summary>
        void PlayerThrown() { }

        /// <summary>A cut that lands now. The blade is shown already on its way, so the hit is on the beat.</summary>
        void SlashLanded(Slash slash, bool heavy);

        /// <summary>A cut that meets nothing, or a guard that holds.</summary>
        void SlashMissed(Slash slash);

        // ── Endings ───────────────────────────────────────────────────────────

        /// <summary>The great blow that ends an opening, biting now.</summary>
        void Finisher(Slash slash);
        void EnemyDies();
        void PlayerDies();
    }
}
