#if DEVELOPMENT_BUILD || UNITY_EDITOR
using System;
using System.Collections.Generic;
using System.Globalization;
using Fenrir.Config;

namespace Fenrir.Stage
{
    /// <summary>
    /// What was asked for on the command line: "-stagePlayer folder" and, if wanted, the rest; or
    /// "-watchDuel" alone, for somebody who wants to look on.
    /// </summary>
    public sealed class PlayRequest
    {
        private const string FolderWord = "-stagePlayer", StyleWord = "-stagePlayerStyle", ElementWord = "-stagePlayerElement";
        private const string SeedWord = "-stagePlayerSeed", SecondsWord = "-stagePlayerSeconds", HandsWord = "-stagePlayerHands", ToTheEndWord = "-stagePlayerToTheEnd";
        private const string PowerWord = "-stagePlayerPower", Mains = "mains";
        private const string WatchWord = "-watchDuel";
        private const float  UsualSeconds = 260f;

        public string    Folder;        // empty when only watched: the app then finds a place of its own
        public PlayStyle Style   = PlayStyle.Good;
        public PlayRig   Rig     = PlayRig.Mouse;
        public Element   Element = Element.Fire;
        public int       Seed    = 1;
        public float     Seconds = UsualSeconds;     // the whole run, whatever state it is in
        /// <summary>What the machine ran on, as the script that started this found it; empty if nobody said.</summary>
        public string    Power   = "";
        /// <summary>On a battery or saving power, a Mac halves its frames whatever the game does.</summary>
        public bool      FramesCount => Power == Mains;
        /// <summary>What could not be understood; empty when all is well.</summary>
        public string    Trouble = "";

        /// <summary>Null when this is not a run by the scripted player.</summary>
        public static PlayRequest Read(string[] words)
        {
            string folder = After(words, FolderWord);
            if (string.IsNullOrEmpty(folder))
                return Array.IndexOf(words, WatchWord) < 0 ? null
                     : new PlayRequest { Folder = "", Style = PlayStyle.Watch, Seed = Environment.TickCount & 0xffff, Seconds = float.PositiveInfinity };
            var request = new PlayRequest { Folder = folder };

            if (After(words, StyleWord) is string style)
            {
                request.Style = PlayStyle.Named(style.ToLowerInvariant());
                if (request.Style == null) { request.Style = PlayStyle.Good; request.Trouble = $"There is no style called '{style}'."; }
            }
            if (After(words, HandsWord) is string hands && !Enum.TryParse(hands, true, out request.Rig))
                request.Trouble = $"There is no way of playing called '{hands}'.";
            if (Array.IndexOf(words, ToTheEndWord) >= 0)
            {
                request.Style   = request.Style.ToTheEnd();
                request.Seconds = PlayStyle.EndlessSeconds + UsualSeconds;
            }
            request.Power = After(words, PowerWord) ?? "";
            if (After(words, ElementWord) is string element)
            {
                if (Enum.TryParse(element, true, out Element known) && Enum.IsDefined(typeof(Element), known)) request.Element = known;
                else request.Trouble = $"There is no element called '{element}'.";
            }
            if (After(words, SeedWord) is string seed && !int.TryParse(seed, NumberStyles.Integer, CultureInfo.InvariantCulture, out request.Seed))
                request.Trouble = $"The seed '{seed}' is not a whole number.";
            if (After(words, SecondsWord) is string seconds
                && (!float.TryParse(seconds, NumberStyles.Float, CultureInfo.InvariantCulture, out request.Seconds) || request.Seconds <= 0f))
            {
                request.Seconds = UsualSeconds;
                request.Trouble = $"'{seconds}' is not a number of seconds.";
            }
            return request;
        }

        private static string After(string[] words, string word)
        {
            int at = Array.IndexOf(words, word);
            return at >= 0 && at + 1 < words.Length ? words[at + 1] : null;
        }
    }

    /// <summary>
    /// What the player may be shown, from what the owner decided. A run that sees any of it broken
    /// fails, however well it was played.
    /// </summary>
    public sealed class StagePlayerBrief
    {
        private static readonly string[] Steel = { "sword", "blade", "steel" };
        private const string Conjured = "conjur";

        public readonly List<string> Broken = new();
        /// <summary>What was in the player's hands, by the names of the parts that were drawn.</summary>
        public readonly List<string> InHands = new();
        private bool _looked;

        private void Break(string what) { if (!Broken.Contains(what)) Broken.Add(what); }

        public void ElementAsked() => Break("The player was asked to choose an element: it is given and locked.");

        public void Fight(Element element, bool casts)
        {
            if (!casts) Break("The fight has no casting: the player fights with the old sword's rules.");
            if (element != Element.Fire) Break($"The first duel is locked to Fire, but it was fought with {element}.");
        }

        /// <param name="parts">The path of every part drawn in the player's hands, from the camera down.</param>
        public void Hands(IReadOnlyList<string> parts)
        {
            _looked = true;
            foreach (string part in parts)
            {
                if (!InHands.Contains(part)) InHands.Add(part);
                if (IsSteel(part)) Break($"A steel sword is in the player's hands ({part}).");
            }
        }

        /// <summary>A weapon of the element is made of it, and is named for that.</summary>
        public static bool IsSteel(string part)
            => part.IndexOf(Conjured, StringComparison.OrdinalIgnoreCase) < 0
               && Array.Exists(Steel, word => part.IndexOf(word, StringComparison.OrdinalIgnoreCase) >= 0);

        public void Quality(string used, string best)
        {
            if (used != best) Break($"The picture is of {used} quality on a machine that is owed {best}.");
        }

        /// <summary>Call as the run ends.</summary>
        public void Close(bool fought)
        {
            if (fought && _looked && InHands.Count == 0) Break("Nothing was to be seen of the player's hands in the fight.");
        }
    }

    /// <summary>The buttons on the way to the fight, for where a key would not do.</summary>
    public static class StagePlayerRoute
    {
        // Earliest first. Nothing that leaves, turns back or starts the other game is on it.
        private static readonly string[] Onward = { "Go on", "Stage", "Enter the ravine", "Again" };

        /// <summary>The way into practice, on the title.</summary>
        public const string Practice = "Practise";

        /// <summary>How soon to press this button, lowest first; negative for never.</summary>
        public static int Rank(string name, string caption)
        {
            for (int i = 0; i < Onward.Length; i++)
                if (Same(name, Onward[i]) || Same(caption, Onward[i])) return i;
            return -1;
        }

        private static bool Same(string a, string b) => string.Equals(a?.Trim(), b, StringComparison.OrdinalIgnoreCase);
    }
}
#endif
