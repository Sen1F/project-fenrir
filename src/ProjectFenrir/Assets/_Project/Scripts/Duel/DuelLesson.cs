using System.Collections.Generic;
using Fenrir.Config;

namespace Fenrir.Duel
{
    /// <summary>
    /// What the first fight teaches, in order: stepping out of a blow, slashing, guarding and the
    /// parry. Strike and Heavy are no longer taught (the lesson is short) and count as known; they
    /// keep their places because finished steps are stored as bits.
    /// </summary>
    public enum LessonStep { Dodge, Strike, Slash, Guard, Parry, Heavy, Finished, Pour, Draw }

    /// <summary>What the player should be told right now. The "Now" cues mean a strike is being held for the answer.</summary>
    public enum LessonCue { None, Watch, DodgeNow, Strike, Slash, Guard, GuardNow, Parry, ParryNow, Heavy, Flick, Pour, Draw }

    /// <summary>
    /// Teaches the controls by having the player use them. Fed by duel events: a step is done when
    /// the player has done the thing, whatever step was being shown, so nothing already known is
    /// taught. It changes no rule of the fight; it only suggests how fast the caller should let
    /// time run, and a strike held that way waits for the player's answer.
    /// </summary>
    public sealed class DuelLesson
    {
        private const int AllSteps = (1 << (int)LessonStep.Finished) - 1;
        // A caster's first fight teaches four things: evade, flick, pour, draw. Its flick shares the
        // slash's place; pouring and drawing have places of their own, after the sword's.
        private static readonly LessonStep[] SwordOrder =
            { LessonStep.Dodge, LessonStep.Strike, LessonStep.Slash, LessonStep.Guard, LessonStep.Parry, LessonStep.Heavy };
        private static readonly LessonStep[] CasterOrder = { LessonStep.Dodge, LessonStep.Slash, LessonStep.Pour, LessonStep.Draw };
        private const int CasterSteps = (1 << (int)LessonStep.Dodge) | (1 << (int)LessonStep.Slash)
                                      | (1 << (int)LessonStep.Pour) | (1 << (int)LessonStep.Draw);

        private readonly bool _caster;
        private readonly int  _all;
        private bool _openingCued;
        private const int Untaught = (1 << (int)LessonStep.Strike) | (1 << (int)LessonStep.Heavy);

        // A blow is being held for the answer to this step; and how many each step has had.
        private bool _holding;
        private LessonStep _heldFor;
        private readonly int[] _holds = new int[(int)LessonStep.Draw + 1];

        /// <param name="doneSteps">A previous <see cref="DoneSteps"/>, to carry on where the player left off.</param>
        /// <param name="caster">The player casts: the lesson is evade, flick, pour, draw.</param>
        public DuelLesson(int doneSteps = 0, bool caster = false)
        {
            _caster   = caster;
            _all      = caster ? CasterSteps : AllSteps;
            DoneSteps = (caster ? doneSteps : doneSteps | Untaught) & (AllSteps | CasterSteps);
        }

        /// <summary>One bit per finished step, for storing.</summary>
        public int  DoneSteps { get; private set; }
        public bool Active    => (DoneSteps & _all) != _all;
        public bool Skipped   { get; private set; }

        public LessonStep Current
        {
            get
            {
                foreach (LessonStep step in _caster ? CasterOrder : SwordOrder)
                    if ((DoneSteps & (1 << (int)step)) == 0) return step;
                return LessonStep.Finished;
            }
        }

        /// <summary>Refreshed by <see cref="TimeScale"/>.</summary>
        public LessonCue  Cue      { get; private set; }
        /// <summary>Where the held strike comes from; meaningful with the "Now" cues.</summary>
        public StrikeSide HeldSide { get; private set; }

        public void Skip()
        {
            if (!Active) return;
            Skipped   = true;
            DoneSteps |= _all;
            Cue       = LessonCue.None;
        }

        public void On(DuelEvent e)
        {
            switch (e.Type)
            {
                case DuelEventType.StrikeDodged:
                    if (!e.Flag) Finish(LessonStep.Dodge);   // Flag: a spell avoided it, not the player's dodge
                    break;
                case DuelEventType.PlayerJabHit:
                    Finish(LessonStep.Strike);
                    break;
                case DuelEventType.PlayerSlashHit:
                    Finish(LessonStep.Strike);
                    Finish(LessonStep.Slash);
                    break;
                case DuelEventType.StrikeBlocked:
                case DuelEventType.StrikePerfectBlocked:
                    Finish(LessonStep.Guard);
                    break;
                case DuelEventType.StrikeParried:
                    Finish(LessonStep.Parry);
                    break;
                case DuelEventType.PlayerHeavyHit:
                    Finish(LessonStep.Heavy);
                    break;
                case DuelEventType.CastLanded:
                    if (e.Detail == (int)Fenrir.Casting.CastShape.Sweep) Finish(LessonStep.Slash);
                    break;
                case DuelEventType.SpellLanded:
                    if (e.Flag) Finish(LessonStep.Pour);     // Flag: it landed in an opening
                    break;
                case DuelEventType.ChannelStep:
                    Finish(LessonStep.Draw);
                    break;
                case DuelEventType.OpeningEnded:
                    // An opening shown for pouring or drawing and not used: after a few, the step is left behind.
                    if (_caster && _openingCued && Active)
                    {
                        LessonStep now = Current;
                        if ((now == LessonStep.Pour || now == LessonStep.Draw) && ++_holds[(int)now] >= GameConfig.LessonHoldsPerStep) Finish(now);
                    }
                    _openingCued = false;
                    break;
            }

            // Only the first moments are forgiving: a step that has had its held blows is left
            // behind, learnt or not.
            bool contact = e.Type == DuelEventType.StrikeDodged || e.Type == DuelEventType.StrikeBlocked
                        || e.Type == DuelEventType.StrikePerfectBlocked || e.Type == DuelEventType.StrikeParried
                        || e.Type == DuelEventType.StrikeHitPlayer || e.Type == DuelEventType.StrikeReflected;
            if (contact && _holding)
            {
                _holding = false;
                if (++_holds[(int)_heldFor] >= GameConfig.LessonHoldsPerStep) Finish(_heldFor);
            }
        }

        private void Finish(LessonStep step) => DoneSteps |= 1 << (int)step;

        /// <summary>
        /// How fast to run the fight this frame, as a factor on the time step. Call once per frame.
        /// Time slows only while the player is free to act, so their own recoveries never drag.
        /// </summary>
        public float TimeScale(DuelEngine engine)
        {
            Cue = LessonCue.None;
            if (!Active || engine.Outcome != DuelOutcome.Ongoing) return 1f;

            LessonStep step = Current;
            Cue = CueFor(step);
            if (_caster) return CasterTimeScale(engine, step);

            DuelEnemy striker = SoonestStriker(engine);
            if (striker == null)
            {
                bool opening = step == LessonStep.Strike || step == LessonStep.Slash;
                return opening && engine.Front.IsOpen && engine.CanAct ? GameConfig.LessonOpeningTimeScale : 1f;
            }

            // A fake has no answer to wait for; the blow behind it will be held.
            if (striker.CurrentStrike.Feint) return GameConfig.LessonWindupTimeScale;

            // An answer already under way has to be let through.
            if (engine.IsDodging || engine.IsBlocking) return 1f;

            // A finger resting on the screen counts as charging, and the swipe that parries starts that way.
            bool handsFree = engine.CanAct || engine.IsCharging;
            bool blockable = !striker.CurrentStrike.Unblockable;
            bool parry     = step == LessonStep.Parry && blockable;
            // The second strike of a chain can land before another dodge is ready; the guard still answers it.
            bool guard     = blockable && (step == LessonStep.Guard || (!parry && !engine.CanDodge && handsFree));

            bool  free = guard || parry ? handsFree : engine.CanDodge;
            float hold = guard ? GameConfig.LessonGuardHoldSeconds
                       : parry ? GameConfig.LessonParryHoldSeconds
                       :         GameConfig.LessonDodgeHoldSeconds;
            if (!free) return 1f;
            if (striker.SecondsToImpact > hold) return GameConfig.LessonWindupTimeScale;

            Cue      = guard ? LessonCue.GuardNow : parry ? LessonCue.ParryNow : LessonCue.DodgeNow;
            HeldSide = striker.CurrentStrike.Side;
            _holding = true;
            _heldFor = step == LessonStep.Guard ? LessonStep.Guard : parry ? LessonStep.Parry
                     : guard ? step : LessonStep.Dodge;
            return GameConfig.LessonHoldTimeScale;
        }

        /// <summary>
        /// A caster's lesson: the first blows are held for an evasion, the next come slowly so there
        /// is time to flick into them, and the first broken guards run slowly for pouring and drawing.
        /// </summary>
        private float CasterTimeScale(DuelEngine engine, LessonStep step)
        {
            DuelEnemy striker = SoonestStriker(engine);
            if (striker == null)
            {
                bool opening = (step == LessonStep.Pour || step == LessonStep.Draw) && engine.Front != null && engine.Front.IsOpen;
                if (opening) _openingCued = true;
                return opening ? GameConfig.LessonOpeningTimeScale : 1f;
            }
            if (striker.CurrentStrike.Feint) return GameConfig.LessonWindupTimeScale;
            if (engine.IsDodging || engine.IsBlocking) return 1f;

            if (step == LessonStep.Slash)
            {
                _holding = true;
                _heldFor = LessonStep.Slash;
                return GameConfig.LessonWindupTimeScale;
            }
            if (step != LessonStep.Dodge || !engine.CanDodge) return 1f;
            if (striker.SecondsToImpact > GameConfig.LessonDodgeHoldSeconds) return GameConfig.LessonWindupTimeScale;

            Cue      = LessonCue.DodgeNow;
            HeldSide = striker.CurrentStrike.Side;
            _holding = true;
            _heldFor = LessonStep.Dodge;
            return GameConfig.LessonHoldTimeScale;
        }

        private LessonCue CueFor(LessonStep step) => step switch
        {
            LessonStep.Dodge  => LessonCue.Watch,
            LessonStep.Strike => LessonCue.Strike,
            LessonStep.Slash  => _caster ? LessonCue.Flick : LessonCue.Slash,
            LessonStep.Pour   => LessonCue.Pour,
            LessonStep.Draw   => LessonCue.Draw,
            LessonStep.Guard  => LessonCue.Guard,
            LessonStep.Parry  => LessonCue.Parry,
            LessonStep.Heavy  => LessonCue.Heavy,
            _                 => LessonCue.None,
        };

        private static DuelEnemy SoonestStriker(DuelEngine engine)
        {
            DuelEnemy soonest = null;
            foreach (DuelEnemy enemy in engine.Enemies)
                if (enemy.State == EnemyState.Telegraph
                    && (soonest == null || enemy.SecondsToImpact < soonest.SecondsToImpact))
                    soonest = enemy;
            return soonest;
        }

        /// <summary>
        /// Spells the player has gained since they were last told about any, lowest level first.
        /// </summary>
        /// <param name="toldLevel">The level up to which unlocks have been announced; 0 for none.</param>
        public static List<SpellDefinition> NewSpells(DuelEngine engine, int toldLevel)
        {
            var gained = new List<SpellDefinition>();
            for (int i = 0; i < engine.SpellCount; i++)
                if (engine.IsSpellUnlocked(i) && engine.SpellAt(i).UnlockLevel > toldLevel) gained.Add(engine.SpellAt(i));
            return gained;
        }
    }
}
