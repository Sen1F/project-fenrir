#if DEVELOPMENT_BUILD || UNITY_EDITOR
using Fenrir.Casting;

namespace Fenrir.Stage
{
    using CastingHand = Fenrir.Casting.Hand;

    /// <summary>One strike of a combination, as if the right hand led it.</summary>
    public readonly struct PlayPart
    {
        public readonly PlayMove    Move;
        public readonly CastingHand Hand;
        /// <summary>Seconds after this strike begins at which the next one may. The hand itself may need longer.</summary>
        public readonly float Next;

        public PlayPart(PlayMove move, CastingHand hand, float next)
        {
            Move = move;
            Hand = hand;
            Next = next;
        }
    }

    /// <summary>
    /// Strikes that belong together: each ends where the next begins. The one place that says what the
    /// player strings together; when to use which is up to the mind.
    /// </summary>
    public sealed class PlayCombination
    {
        private const CastingHand Lead = CastingHand.Right, Other = CastingHand.Left;
        private const float Changing = 0.26f, Turning = 0.30f, Same = 0.48f, Last = 0.18f;     // to the other hand after a tap, after a flick, with one hand twice, and until a last one has left the hand

        public string Name;
        public PlayPart[] Parts;
        /// <summary>Ends in the hand's paid spell.</summary>
        public bool Pours;
        /// <summary>Goes on from a parry, with the hand that made it.</summary>
        public bool FromParry;

        /// <summary>For the right hand, left on the screen is inward.</summary>
        public static readonly PlayCombination[] Table =
        {
            new() { Name = "one, two", Parts = new[]
                { new PlayPart(PlayMove.Tap, Lead, Changing), new PlayPart(PlayMove.FlickRight, Other, Last) } },
            new() { Name = "break the door", Parts = new[]
                { new PlayPart(PlayMove.Tap, Lead, Changing), new PlayPart(PlayMove.Tap, Other, Changing), new PlayPart(PlayMove.Tap, Lead, Last) } },
            new() { Name = "close and open", Parts = new[]
                { new PlayPart(PlayMove.FlickLeft, Lead, Same), new PlayPart(PlayMove.FlickRight, Lead, Turning), new PlayPart(PlayMove.Tap, Other, Last) } },
            new() { Name = "knock and tear", Parts = new[]
                { new PlayPart(PlayMove.Tap, Lead, Changing), new PlayPart(PlayMove.Tap, Other, Same), new PlayPart(PlayMove.FlickLeft, Other, Last) } },
            new() { Name = "lift and burn", Pours = true, FromParry = true, Parts = new[]
                { new PlayPart(PlayMove.FlickUp, Lead, Same), new PlayPart(PlayMove.FlickDown, Lead, Same), new PlayPart(PlayMove.Hold, Lead, 0.75f) } },
            new() { Name = "knock and burn", Pours = true, Parts = new[]
                { new PlayPart(PlayMove.Tap, Other, Changing), new PlayPart(PlayMove.Hold, Lead, 0.75f) } },
            new() { Name = "take and burn", Pours = true, FromParry = true, Parts = new[]
                { new PlayPart(PlayMove.FlickUp, Lead, Same), new PlayPart(PlayMove.Hold, Lead, 0.75f) } },
        };

        /// <summary>Seconds from its first strike until its last has landed, or has poured long enough to be worth it.</summary>
        public float Seconds
        {
            get
            {
                float all = 0f;
                foreach (PlayPart part in Parts) all += part.Next;
                return all;
            }
        }

        /// <summary>One strike, by whichever hand it falls to when this hand leads.</summary>
        public PlayPart Part(int index, CastingHand lead) => lead == CastingHand.Right ? Parts[index] : Mirror(Parts[index]);

        public static CastingHand OtherThan(CastingHand hand) => hand == CastingHand.Left ? CastingHand.Right : CastingHand.Left;

        private static PlayPart Mirror(in PlayPart part) => new(part.Move switch
        {
            PlayMove.FlickLeft  => PlayMove.FlickRight,
            PlayMove.FlickRight => PlayMove.FlickLeft,
            _                   => part.Move,
        }, OtherThan(part.Hand), part.Next);
    }
}
#endif
