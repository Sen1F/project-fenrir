#if DEVELOPMENT_BUILD || UNITY_EDITOR
using System;
using System.Collections.Generic;
using Fenrir.Casting;
using Fenrir.Config;
using Fenrir.Duel;

namespace Fenrir.Stage
{
    using CastingHand = Fenrir.Casting.Hand;

    /// <summary>Everything a player can ask for in the duel. The first ones also say with which hand.</summary>
    public enum PlayMove
    {
        Tap, FlickLeft, FlickRight, FlickUp, FlickDown,     // the free light casts
        Hold,                                               // the hand's paid spell
        Change,                                             // the hand's next spell
        Great,                                              // the same spell held in both hands
        Guard, Conjure, Draw, StepLeft, StepRight, StepBack, Duck, Pause,
    }

    /// <summary>What lies under the player's fingers.</summary>
    public enum PlayRig
    {
        Mouse,      // with the mouse wherever it can be
        Trackpad,   // the keyboard, and a pointer whose only button is the left one
    }

    /// <summary>One way to give a move: the key or button for each hand, held or not, with or without a flick.</summary>
    public sealed class PlayGesture
    {
        public const string MouseLeft = "Mouse.Left", MouseRight = "Mouse.Right";

        /// <summary>
        /// Names from the Input System's Key, or a mouse button. The same in both when the move has no
        /// hand. Text, so the table needs no engine.
        /// </summary>
        public string Left = "", Right = "";
        /// <summary>The game picks the hand itself.</summary>
        public bool AnyHand;
        public int  Across, Up;      // the flick's direction

        public bool IsFlick   => Across != 0 || Up != 0;
        public bool UsesMouse => IsMouse(Left) || IsMouse(Right);
        public static bool IsMouse(string touch) => touch == MouseLeft || touch == MouseRight;

        /// <summary>What goes down, first to last.</summary>
        public string[] Touches(CastingHand hand) => hand switch
        {
            CastingHand.Left  => new[] { Left },
            CastingHand.Right => new[] { Right },
            _          => Left == Right ? new[] { Left } : new[] { Left, Right },
        };

        public bool Fits(PlayRig rig, CastingHand hand) => rig == PlayRig.Mouse || Array.IndexOf(Touches(hand), MouseRight) < 0;
    }

    public sealed class PlayRow
    {
        public PlayMove Move;
        public PlayGesture[] Ways;
        /// <summary>The event of the rules that shows the move was done; null when none does.</summary>
        public Func<DuelEvent, bool> Shows;
        /// <summary>Shown by how the player stands rather than by an event.</summary>
        public bool ByState;
        /// <summary>Given by one hand or the other, which the event then names.</summary>
        public bool ByHand;
        /// <summary>Kept for the first instant it can happen if the player is busy.</summary>
        public bool Kept;
        /// <summary>It comes from nothing but this move, so one that no input asked for is a doubled or misread one.</summary>
        public bool Exact;
    }

    /// <summary>
    /// Which keys and buttons give which move, and what the rules answer: the one place to change when
    /// either does. The player's decisions name only moves.
    /// </summary>
    public static class StagePlayerMoves
    {
        public static readonly PlayRow[] Table =
        {
            Light(PlayMove.Tap,        CastWay.None,    Hands()),
            Light(PlayMove.FlickLeft,  CastWay.Left,    Flick(-1, 0), Arrow("LeftArrow")),
            Light(PlayMove.FlickRight, CastWay.Right,   Flick(1, 0),  Arrow("RightArrow")),
            Light(PlayMove.FlickUp,    CastWay.Rising,  Flick(0, 1),  Arrow("UpArrow")),
            Light(PlayMove.FlickDown,  CastWay.Falling, Flick(0, -1), Arrow("DownArrow")),
            new() { Move = PlayMove.Hold,   ByHand = true, Ways = Hands(),
                    Shows = e => e.Type == DuelEventType.StreamStarted || e.Type == DuelEventType.CastGathering },
            new() { Move = PlayMove.Change, ByHand = true, Exact = true, Ways = new[] { new PlayGesture { Left = "Q", Right = "E" } },
                    Shows = e => e.Type == DuelEventType.SpellChosen },
            new() { Move = PlayMove.Great,  ByState = true, Ways = Hands() },
            new() { Move = PlayMove.Guard,  ByState = true, Ways = Key("Space") },
            new() { Move = PlayMove.Conjure, Exact = true, Ways = Key("F"),
                    Shows = e => e.Type == DuelEventType.WeaponConjured || e.Type == DuelEventType.WeaponDropped && !e.Flag && e.Detail == 0 },
            new() { Move = PlayMove.Draw,    Exact = true, Ways = Key("R"), Shows = e => e.Type == DuelEventType.ChannelStarted },
            Step(PlayMove.StepLeft,  Evasion.Left,  "A"),
            Step(PlayMove.StepRight, Evasion.Right, "D"),
            Step(PlayMove.StepBack,  Evasion.Back,  "S"),
            Step(PlayMove.Duck,      Evasion.Duck,  "C"),
            new() { Move = PlayMove.Pause, Ways = Key("Escape") },
        };

        private static readonly Dictionary<PlayMove, PlayRow> ByMove = Index();

        public static PlayRow Of(PlayMove move) => ByMove[move];

        // ── Rows ──────────────────────────────────────────────────────────────

        private static PlayGesture[] Hands() => new[]
        {
            new PlayGesture { Left = PlayGesture.MouseLeft, Right = PlayGesture.MouseRight },
            new PlayGesture { Left = "J", Right = "L" },
        };

        private static PlayGesture Flick(int across, int up)
            => new() { Left = PlayGesture.MouseLeft, Right = PlayGesture.MouseRight, Across = across, Up = up };

        private static PlayGesture   Arrow(string key) => new() { Left = key, Right = key, AnyHand = true };
        private static PlayGesture[] Key(string key)   => new[] { new PlayGesture { Left = key, Right = key } };

        // A cut with the conjured weapon is the same gesture.
        private static PlayRow Light(PlayMove move, CastWay way, params PlayGesture[] ways) => new()
        {
            Move = move, ByHand = true, Kept = true, Exact = true, Ways = ways,
            Shows = e => e.Type == DuelEventType.CastReleased && e.Count == (int)way
                         && (e.Detail == (int)CastShape.Weapon || e.Detail == (int)(way == CastWay.None ? CastShape.Bolt : CastShape.Sweep)),
        };

        private static PlayRow Step(PlayMove move, Evasion way, string key) => new()
        {
            Move = move, Kept = true, Exact = true, Ways = Key(key),
            Shows = e => e.Type == DuelEventType.PlayerDodged && e.Detail == (int)way,
        };

        private static Dictionary<PlayMove, PlayRow> Index()
        {
            var rows = new Dictionary<PlayMove, PlayRow>();
            foreach (PlayRow row in Table) rows.Add(row.Move, row);
            return rows;
        }

        // ── Moves by what they are ────────────────────────────────────────────

        public static PlayMove For(Evasion way) => way switch
        {
            Evasion.Left  => PlayMove.StepLeft,
            Evasion.Right => PlayMove.StepRight,
            Evasion.Duck  => PlayMove.Duck,
            _             => PlayMove.StepBack,
        };

        public static PlayMove For(SlashDirection way) => way switch
        {
            SlashDirection.Left  => PlayMove.FlickLeft,
            SlashDirection.Right => PlayMove.FlickRight,
            SlashDirection.Up    => PlayMove.FlickUp,
            _                    => PlayMove.FlickDown,
        };

        public static bool IsStep(PlayMove move)  => move >= PlayMove.StepLeft && move <= PlayMove.Duck;
        public static bool IsFlick(PlayMove move) => move >= PlayMove.FlickLeft && move <= PlayMove.FlickDown;
        /// <summary>Lasts as long as the order says; everything else is a tap.</summary>
        public static bool IsHeld(PlayMove move)
            => move == PlayMove.Hold || move == PlayMove.Great || move == PlayMove.Guard || move == PlayMove.Draw;

        // ── What the rules would do now ───────────────────────────────────────

        /// <summary>Whether the rules would begin this move at once.</summary>
        public static bool Free(DuelEngine engine, PlayMove move, CastingHand hand, bool anyHand)
        {
            if (engine == null || !engine.IsCaster || engine.Outcome != DuelOutcome.Ongoing) return false;
            Caster hands = engine.Hands;
            if (IsStep(move)) return engine.CanDodge;
            return move switch
            {
                PlayMove.Great   => hands.BothFree && !hands.Armed && hands.ChoiceOf(CastingHand.Left) == hands.ChoiceOf(CastingHand.Right),
                PlayMove.Guard   => !hands.Casting && !engine.IsReeling && !engine.IsDodging,
                PlayMove.Draw    => hands.BothFree && !engine.IsBlocking && !engine.IsReeling && !engine.IsDodging,
                PlayMove.Conjure => !engine.IsReeling && hands.Kit.Weapon != null && hands.IsFree(CastingHand.Right) && (hands.Armed || engine.Energy >= hands.Kit.Weapon.Cost),
                PlayMove.Change  => hands.IsFree(hand) && !hands.IsArmed(hand) && KnownSpells(engine) > 1,
                PlayMove.Pause   => true,
                _                => anyHand ? hands.AnyFree : hands.IsFree(hand),
            };
        }

        public static int KnownSpells(DuelEngine engine)
        {
            int known = 0;
            for (int slot = 0; slot < Math.Min(engine.SpellCount, Caster.Choices); slot++)
                if (engine.IsSpellUnlocked(slot)) known++;
            return known;
        }

        /// <summary>
        /// Seconds the rules themselves take from the first touch before they answer: a cast gathers
        /// first. An answer after that is late; one before it is not early.
        /// </summary>
        public static float Gathers(DuelEngine engine, PlayMove move)
        {
            ElementKit kit = engine?.Hands?.Kit;
            if (kit == null) return 0f;
            return move == PlayMove.Tap ? kit.Bolt.Gather : IsFlick(move) ? kit.Sweep.Gather
                 : move == PlayMove.Hold || move == PlayMove.Great ? GameConfig.StreamAfterSeconds : 0f;
        }
    }
}
#endif
