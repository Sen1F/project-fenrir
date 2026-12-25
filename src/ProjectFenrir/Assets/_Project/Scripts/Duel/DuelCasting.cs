using System;
using Fenrir.Casting;
using Fenrir.Config;

namespace Fenrir.Duel
{
    /// <summary>
    /// The caster's side of a duel (SPELLCASTING.md): the intents of the two hands and what the
    /// fight shows of them. Present when <see cref="DuelSetup.Kit"/> is set.
    /// </summary>
    public sealed partial class DuelEngine
    {
        private Caster _caster;

        /// <summary>The player is a caster: every attack has a gather, a flight and a landing.</summary>
        public bool IsCaster => _caster != null;
        /// <summary>The two hands: what each holds and does, the casts in flight. Null without a kit.</summary>
        public Caster Hands => _caster;
        public bool IsChannelling => _caster != null && _caster.Channelling;
        public bool IsArmed       => _caster != null && _caster.Armed;
        public bool IsStreaming   => _caster != null && _caster.Streaming;

        // ── Intents of the hands ──────────────────────────────────────────────

        /// <summary>The press on a hand went down: it casts what it holds. Never lost: if the hand is busy it begins when it is free.</summary>
        public void HandPress(Hand hand) => throw new NotImplementedException();

        /// <summary>The press moved far enough to be a flick: a sweep that way, and the deflection of a blow it meets.</summary>
        public void HandFlick(Hand hand, CastWay way) => throw new NotImplementedException();

        /// <summary>The press was let go: a tap is a bolt, a stream stops, the great cast is released.</summary>
        public void HandRelease(Hand hand) => throw new NotImplementedException();

        /// <summary>A bolt in one go, as a key gives it. True if it happened or is kept for the first instant it can.</summary>
        public bool Bolt(Hand hand = Hand.Right) => throw new NotImplementedException();

        /// <summary>A sweep in one go, as an arrow key gives it. True if it happened or is kept.</summary>
        public bool Sweep(CastWay way, Hand hand = Hand.Right) => throw new NotImplementedException();

        /// <summary>Changes what a hand holds, without a pause: Caster.ChoiceElement, a spell (1 to 3), Caster.ChoiceWard.</summary>
        public bool Choose(Hand hand, int choice) => throw new NotImplementedException();

        /// <summary>The next thing this hand may hold, skipping spells not yet unlocked.</summary>
        public bool ChooseNext(Hand hand) => throw new NotImplementedException();

        /// <summary>Conjures the weapon into a hand, or lets go of the one held.</summary>
        public bool Conjure(Hand hand = Hand.Right) => throw new NotImplementedException();

        /// <summary>Channelling: hold to draw energy in, standing still. False if it could not begin.</summary>
        public bool Channel(bool held) => throw new NotImplementedException();
    }
}
