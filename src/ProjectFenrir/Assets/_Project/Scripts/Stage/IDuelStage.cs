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

    /// <summary>What the player throws, as far as it looks different.</summary>
    public enum CastLook { Bolt, Lash, Great, Spell, Cut, Shatter, Pour }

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

        /// <summary>It throws something from where it stands, which meets the player this many seconds from now.</summary>
        void EnemyThrows(float untilContact) => BlowStarted(Blow.Thrust, untilContact, true);

        /// <summary>It comes at a run, and its next blow comes out of that. May be said every frame.</summary>
        void EnemyRuns() { }

        /// <summary>It is badly hurt, once in a fight, and burns higher for the rest of it.</summary>
        void EnemyChanges() { }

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
        /// <summary>The blow has passed, or there was none: the player comes up from the evasion now.</summary>
        void PlayerRises() { }
        void PlayerGuards(bool up);

        /// <summary>The enemy beats the player's attack aside and is about to answer it.</summary>
        void PlayerThrown() { }

        /// <summary>A cut that lands now. The blade is shown already on its way, so the hit is on the beat.</summary>
        void SlashLanded(Slash slash, bool heavy);

        /// <summary>A cut that meets nothing, or a guard that holds.</summary>
        void SlashMissed(Slash slash);

        // ── Casting ───────────────────────────────────────────────────────────

        /// <summary>The spell a hand would cast when held.</summary>
        void HandHolds(Hand hand, string spell) { }

        /// <summary>A hand gathers for a cast, 0..1; 0 when it no longer does. May be called every frame.</summary>
        void HandGathers(Hand hand, float charge) { }

        /// <summary>A cast is let go and lands exactly <paramref name="untilItLands"/> seconds of fight from now.</summary>
        /// <param name="spell">The spell it is, or null for a light or great cast.</param>
        void CastThrown(Hand hand, CastLook look, Slash way, float untilItLands, string spell) { }

        /// <summary>It is there.</summary>
        /// <param name="open">The enemy had no guard to put in its way.</param>
        /// <param name="staggers">False when it takes the hit and goes on with what it was doing.</param>
        void CastLanded(CastLook look, Slash way, bool open, bool staggers) { }

        /// <summary>It came to nothing.</summary>
        void CastFailed(Hand hand) { }

        void Pours(Hand hand, bool on) { }

        /// <summary>The player stands still and draws energy in.</summary>
        void Draws(bool on) { }

        void Conjures(Hand hand, bool held) { }

        /// <summary>The weapon bursts on the enemy.</summary>
        void Shatters(Hand hand) { }

        /// <summary>What can be seen of the caster at any moment. Energy is 0..1.</summary>
        /// <param name="heat">The stage the element runs at, from 0.</param>
        /// <param name="heatLeft">Seconds until that stage ends by itself.</param>
        void CasterIs(float energy, int heat, float heatLeft) { }

        /// <summary>How many of the player's marks burn on the enemy.</summary>
        void EnemyMarked(int marks) { }

        // ── Endings ───────────────────────────────────────────────────────────

        /// <summary>The great blow that ends an opening, biting now.</summary>
        void Finisher(Slash slash);
        void EnemyDies();
        void PlayerDies();
    }
}
