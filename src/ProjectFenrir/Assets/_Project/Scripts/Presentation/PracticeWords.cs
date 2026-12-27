using Fenrir.Duel;
using Fenrir.Stage;

namespace Fenrir.Presentation
{
    /// <summary>What practice says, in plain lines that name the buttons of the device in use.</summary>
    public static class PracticeWords
    {
        /// <summary>What to do now.</summary>
        /// <param name="pad">A pad was used last, not the keys.</param>
        public static string LineFor(PracticeLesson lesson, bool pad)
        {
            switch (lesson.Step)
            {
                case PracticeStep.Evade:
                    return pad ? "Get out of its way. Circle steps to the side the left stick leans, or back. Cross ducks."
                               : "Get out of its way. A and D step aside, S steps back, C ducks.";
                case PracticeStep.Guard:
                    return $"Hold {(pad ? "L1" : "Space")} before the blow lands to guard. Only the heavy blow goes through it.";
                case PracticeStep.Parry:
                    return pad ? "Flick the right stick into the blow just before it lands: towards the side it comes from, up if from above, down if low."
                               : "Press an arrow, or flick the mouse, into the blow just before it lands: towards the side it comes from, up if from above, down if low.";
                case PracticeStep.Break:
                    return pad ? "Break its guard, the pale bar under its health. Parry, and flick the right stick at it."
                               : "Break its guard, the pale bar under its health. Parry, and flick at it with the arrows or the mouse.";
                case PracticeStep.Pour:
                    if (lesson.NeedsEnergy) return $"Pouring needs energy. Stand still and hold {Draw(pad)} to draw some.";
                    return lesson.IsOpen
                        ? $"It is open. Hold {Hand(pad)} to pour your fire in, and let go or flick just as the short bar runs out."
                        : $"Break its guard again. Then hold {Hand(pad)} to pour, and let go or flick just as the short bar runs out.";
                case PracticeStep.Draw:
                    return $"Pouring costs energy. Stand still and hold {Draw(pad)} to draw it back, best while it is open or far off.";
                default:
                    return "";
            }
        }

        /// <summary>For a moment after a hit: which blow it was, and what beats it.</summary>
        public static string HitLineFor(PracticeLesson lesson, bool pad) =>
            lesson.WasHit ? AfterAHit(lesson.HitFrom, lesson.HitHeavy, lesson.HitWasLast, pad) : "";

        /// <summary>Under the line: how far along it is, and the ways past it.</summary>
        public static string NoteFor(PracticeLesson lesson, bool pad)
        {
            string leave = pad ? "Options  the real fight" : "Esc  the real fight";
            return lesson.Step == PracticeStep.Free
                ? $"Practise as long as you like      {leave}"
                : $"{lesson.Done} of {lesson.Needed}      {(pad ? "R1" : "Enter")}  skip      {leave}";
        }

        private static string Hand(bool pad) => pad ? "R2" : "L, or the right mouse button,";
        private static string Draw(bool pad) => pad ? "Square" : "R";

        private static string AfterAHit(StrikeSide side, bool heavy, bool last, bool pad)
        {
            string blow = DuelTally.NameOf(side, heavy) + (last ? " would have ended it. " : ". ");
            string step = side switch
            {
                StrikeSide.Left  => pad ? "Left stick right and Circle" : "D steps out of it",
                StrikeSide.Right => pad ? "Left stick left and Circle"  : "A steps out of it",
                StrikeSide.Low   => pad ? "Circle, with the left stick at rest" : "S steps back from it",
                _                => pad ? "Left stick to either side and Circle" : "A or D steps out of it",
            };
            if (heavy) return blow + step + ".";
            string way = DuelRules.ParryFor(side) switch
            {
                SlashDirection.Left  => "left",
                SlashDirection.Right => "right",
                SlashDirection.Down  => "down",
                _                    => "up",
            };
            return blow + step + (pad ? $", or flick the right stick {way} into it." : $", or the {way} arrow turns it aside.");
        }
    }
}
