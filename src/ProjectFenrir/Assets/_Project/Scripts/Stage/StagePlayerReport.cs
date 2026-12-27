#if DEVELOPMENT_BUILD || UNITY_EDITOR
using System;
using System.Collections.Generic;
using System.Globalization;
using System.Text;

namespace Fenrir.Stage
{
    public enum PlayEnding { Won, Lost, GivenUp, Left }

    public sealed class PlayedFight
    {
        public PlayEnding Ending;
        public float Seconds;           // of real time
        public float Health, EnemyHealth;   // 0..1, at the end
        public string Element = "";
        public int    Breaks;
        public StagePlayerStrings Strings = new();
    }

    /// <summary>What a run must not exceed. Milliseconds unless it says otherwise.</summary>
    public static class PlayLimits
    {
        // The frame goal: sixty a second, and never two frames late more than once in a hundred.
        public const double FrameAverage = 17.2;
        public const double FrameWorst   = 33.4;  // the average of the worst one percent
        public const double FrameLongest = 150;
        public const double Contact      = 50;    // a blade seen to arrive this far from when it lands is felt
        public const double InputAverage = 34;    // two frames
        public const double Again        = 2.0;   // seconds from "again" to the first thing the player can do
        public const double StrayEnergy  = 0.01;  // of a full bar
        public const double GrowthMb     = 250;   // over the fights
        public const double WildRate     = 3;     // inputs a second of fight: the frantic player sends seven or more, and is to die soon
    }

    /// <summary>All that a run measured, the verdict on it, and the two files it is written to.</summary>
    public sealed class StagePlayerReport
    {
        public PlayRequest Request;
        public string Build = "", Machine = "", Screen = "", Started = "";
        public float  Seconds;

        public readonly StagePlayerLedger   Inputs   = new();
        public readonly StagePlayerContacts Contacts = new();
        public readonly StagePlayerEnergy   Energy   = new();
        public readonly StagePlayerBrief    Brief    = new();
        public StagePlayerEdges Edges;               // null unless they were tried
        public readonly List<double> Agains = new(); // seconds from asking for another try to being able to act
        public string Quality = "";
        public readonly PlaySpread WalkFrames = new(), FightFrames = new();
        public readonly List<PlayedFight> Fights = new();
        public readonly List<string> Errors   = new();      // from the game's log, one of each
        public int ErrorCount;
        public readonly List<string> Pictures = new();
        public readonly List<string> Notes    = new();
        /// <summary>Everything practice teaches was done or passed over.</summary>
        public bool Practised;
        /// <summary>Presses on the way to the fight that nothing came of.</summary>
        public readonly List<string> Ignored  = new();
        public double MemoryStart, MemoryFight, MemoryMost, MemoryEnd;      // megabytes
        public int    LeftWith;                                           // what the app gave back to whoever started it
        public int    PluggedIn;                                          // times the Mac's own keyboard or mouse came back and was unplugged again
        public float  Unfocused;                                          // seconds
        /// <summary>Why the run could not be carried through; empty if it was.</summary>
        public string Stopped = "";

        // ── Verdict ───────────────────────────────────────────────────────────

        public bool Passed => Reasons().Count == 0;

        public List<string> Reasons()
        {
            var reasons = new List<string>();
            void Fail(bool failed, string why) { if (failed) reasons.Add(why); }
            PlayStyle style = Request.Style;

            Fail(Request.Trouble.Length > 0, Request.Trouble);
            Fail(Stopped.Length > 0, Stopped);
            Fail(ErrorCount > 0, $"The game logged {ErrorCount} errors or exceptions.");
            Fail(Fights.Count == 0 && Stopped.Length == 0, "No fight was fought.");
            foreach (string broken in Brief.Broken) reasons.Add("Against the brief: " + broken);
            foreach (string press in Ignored) reasons.Add($"Nothing came of {press}.");

            if (Fights.Count > 0)
            {
                PlayedFight last = Fights[Fights.Count - 1];
                Fail(style.MustWin && last.Ending != PlayEnding.Won, $"The {style.Name} player did not win.");
                Fail(style.MustLose && Fights[0].Ending != PlayEnding.Lost, $"The {style.Name} player should have lost the first fight.");
                Fail(style.Frantic && Fights.Exists(f => f.Ending == PlayEnding.Won), "Pressing everything at random won a fight.");
                Fail(style.Finishes && last.Ending == PlayEnding.GivenUp, "The fight did not come to an end.");
                Fail(style.Practises && !Practised, "Practice did not come to the end of what it teaches.");
                Fail(style.MustRetry && Fights.Count < 2, "No second try followed the defeat.");
                Fail(style.Frantic && Inputs.All.Count < PlayLimits.WildRate * Fought, $"Only {Inputs.All.Count} inputs were sent in {N(Fought)} s of fighting.");
                Fail(!style.Idle && Inputs.CountOf(i => i.Answered) == 0, "The game answered no input at all.");
                for (int i = 0; i < Fights.Count; i++)
                    if (Fights[i].Strings.Fault() is { Length: > 0 } fault) reasons.Add($"The enemy repeats itself in fight {i + 1}: {fault}.");
                Fail(Contacts.Gaps.Count + Contacts.Unseen + Contacts.NeverCame == 0, "No blow of the enemy's was seen to land or miss.");
            }

            // Pressing two things in the same instant leaves room for doubt about which was answered.
            if (style.Orderly)
            {
                Fail(Inputs.Count(PlayFate.Lost) > 0, $"{Inputs.Count(PlayFate.Lost)} inputs were lost.");
                Fail(Inputs.Repeated > 0, $"{Inputs.Repeated} things happened that no input asked for.");
            }
            if (Edges != null)
                foreach (PlayEdge edge in Edges.All)
                    if (edge.Judged && !edge.Right) reasons.Add($"Misread: {edge.Name} was taken for {Said(edge.Taken)}, not {Said(edge.Means)}.");
            Fail(Edges != null && Fights.Count > 0 && !Edges.All.Exists(e => e.Judged), "No gesture at the edge between two meanings could be judged.");
            Over(reasons, "Energy came back without being drawn, in full bars:", Energy.Stray, PlayLimits.StrayEnergy, "");
            foreach (double again in Agains) Over(reasons, "From asking for another try to being able to act took", again, PlayLimits.Again, "s");
            Over(reasons, "Inputs are answered late: on average", Inputs.Lateness().Average, PlayLimits.InputAverage, "ms");
            Over(reasons, "The picture's contact is off the rules' by up to", Contacts.Gaps.Longest, PlayLimits.Contact, "ms");
            Fail(Contacts.NeverCame > 0, $"{Contacts.NeverCame} throws landed that were not seen to arrive.");
            Fail(Contacts.Unseen > 0, $"{Contacts.Unseen} blows landed that the picture did not show.");
            if (Request.FramesCount)
            {
                Over(reasons, "The average frame of the fight takes", FightFrames.Average, PlayLimits.FrameAverage, "ms");
                Over(reasons, "The worst one percent of its frames take", FightFrames.Worst, PlayLimits.FrameWorst, "ms");
                Over(reasons, "Its longest frame took", FightFrames.Longest, PlayLimits.FrameLongest, "ms");
            }
            Over(reasons, "Memory grew over the fights by", Growth, PlayLimits.GrowthMb, "MB");
            return reasons;
        }

        private double Fought
        {
            get
            {
                double seconds = 0;
                foreach (PlayedFight fight in Fights) seconds += fight.Seconds;
                return seconds;
            }
        }

        private string Power => Request.Power.Length > 0 ? Request.Power : "not known";

        private double Growth => MemoryFight > 0 ? MemoryEnd - MemoryFight : 0;

        private static void Over(List<string> reasons, string what, double value, double limit, string unit)
        {
            if (value > limit) reasons.Add($"{what} {Exact(value)} {unit} (limit {Exact(limit)}).");
        }

        // ── Plain text ────────────────────────────────────────────────────────

        public string Text()
        {
            var text = new StringBuilder();
            void Line(string line = "") => text.Append(line).Append('\n');
            List<string> reasons = Reasons();

            Line($"RESULT  {(reasons.Count == 0 ? "pass" : "FAIL")}");
            foreach (string reason in reasons) Line($"  - {reason}");
            if (!Request.FramesCount) Line($"  ? frame times were NOT judged: that takes mains power without low power mode, and this was {Power}");
            Line();
            Line($"player  {Request.Style.Name}, by {Request.Rig.ToString().ToLowerInvariant()}, seed {Request.Seed}, {N(Seconds)} s");
            Line($"build   {Build}, {Started}");
            Line($"on      {Machine}, {Screen}, {Quality}");
            Line($"power   {Power}");
            Line($"hands   {(Brief.InHands.Count > 0 ? string.Join(", ", Brief.InHands) : "nothing seen in them")}");
            Line();

            Line("FIGHTS");
            if (Fights.Count == 0) Line("  none");
            for (int i = 0; i < Fights.Count; i++)
            {
                PlayedFight f = Fights[i];
                Line($"  {i + 1}. {Said(f.Ending)} after {N(f.Seconds)} s with {f.Element}, {f.Breaks} guard breaks, health {Percent(f.Health)}, the enemy's {Percent(f.EnemyHealth)}");
                Line($"     {f.Strings}");
            }
            foreach (double again in Agains) Line($"  {N(again)} s from asking for another try to being able to act");
            Line();

            Line("INPUTS");
            Line($"  {Inputs.All.Count} sent: {Inputs.Count(PlayFate.Done)} done at once, {Inputs.Count(PlayFate.Kept)} kept and done, "
               + $"{Inputs.Count(PlayFate.Replaced)} replaced by a newer one, {Inputs.Count(PlayFate.Refused)} refused by the rules, "
               + $"{Inputs.Count(PlayFate.Interrupted)} interrupted, {Inputs.Count(PlayFate.Lost)} LOST, {Inputs.Repeated} doubled or unasked");
            PlaySpread late = Inputs.Lateness();
            Line($"  from input to the rules, when free: {N(late.Average)} ms on average, {N(late.Longest)} ms at most");
            if (Inputs.Count(PlayFate.Unwatched) > 0) Line($"  {Inputs.Count(PlayFate.Unwatched)} could not be checked: the rules have no event for them");
            Line($"  {"move",-12}{"sent",6}{"done",6}{"kept",6}{"lost",6}{"twice",7}{"ms",7}{"worst",7}");
            foreach (PlayRow row in StagePlayerMoves.Table)
            {
                int sent = Inputs.CountOf(i => i.Move == row.Move);
                if (sent == 0) continue;
                PlaySpread own = Inputs.Lateness(row.Move);
                Line($"  {row.Move,-12}{sent,6}{Of(row.Move, PlayFate.Done),6}{Of(row.Move, PlayFate.Kept),6}{Of(row.Move, PlayFate.Lost),6}"
                   + $"{Twice(row.Move),7}{N(own.Average),7}{N(own.Longest),7}");
            }
            foreach (PlayInput lost in Inputs.All)
                if (lost.Fate == PlayFate.Lost) Line($"  lost: {lost.Move} {lost.Hand} at {N(lost.Begun)} s");
            foreach (string unasked in Inputs.Unasked) Line($"  unasked: {unasked}");
            if (PluggedIn > 0) Line($"  the Mac's own keyboard or mouse came back {PluggedIn} times and was unplugged again");
            Line();

            if (Edges != null)
            {
                Line("EDGES BETWEEN TAP, FLICK AND HOLD");
                foreach (PlayEdge edge in Edges.All)
                    Line($"  {(edge.Right ? "right" : edge.Judged ? "WRONG" : "  ?  ")}  {edge.Name}: {(edge.Judged ? "taken for " + Said(edge.Taken) : $"not judged in {edge.Tries} tries")}, meant {Said(edge.Means)}");
                Line();
            }

            Line("ENERGY, 0 to 9 for each half second");
            for (int i = 0; i < Energy.Fights; i++) Line($"  {i + 1}. {Energy.Row(i)}");
            Line($"  {N(Energy.Spent)} bars spent, {Exact(Energy.Stray)} came back without being drawn");
            Line($"  drawn {Energy.Draws.Count} times: {Energy.Count(d => d.End == PlayDrawEnd.Enough)} finished, {Energy.Count(d => d.End == PlayDrawEnd.ForABlow)} let go for a blow, {Energy.Count(d => d.Broken)} broken");
            foreach (PlayDrawEnd end in (PlayDrawEnd[])Enum.GetValues(typeof(PlayDrawEnd)))
            {
                int n = Energy.Count(d => d.End == end && d.Broken);
                if (n > 0) Line($"    {n} by {Said(end)}");
            }
            Line($"  {"casts",-10}{"left",6}{"right",6}{"both",6}");
            Line(Casts("light", Energy.Light));
            Line(Casts("paid", Energy.Paid));
            Line(Casts("cuts", Energy.Cuts));
            Line($"  heat rose to flame {Energy.Heat[1]} times, to white {Energy.Heat[2]}, flared out {Energy.FlaredOut}");
            Line($"  weapon conjured {Energy.Conjured} times, shattered {Energy.Shattered}, ran out {Energy.RanOut}");
            Line();

            Line("BLOWS, PICTURE AGAINST RULES");
            Line($"  {Contacts.Gaps.Count} compared: {N(Contacts.Gaps.Average)} ms apart on average, {N(Contacts.Gaps.Longest)} ms at most; {Contacts.Unseen} not shown, {Contacts.Thrown} of them thrown, {Contacts.NeverCame} thrown and never seen to arrive");
            if (Contacts.Furthest.Length > 0) Line($"  furthest off: {Contacts.Furthest}");
            Line();

            Line("FRAMES, in milliseconds");
            Line(Frames("walk", WalkFrames));
            Line(Frames("fight", FightFrames));
            if (Unfocused > 0f) Line($"  the window was not in front for {N(Unfocused)} s, which can slow it down");
            Line();
            Line($"MEMORY  {N(MemoryStart)} MB at the title, {N(MemoryFight)} as the first fight began, {N(MemoryMost)} at most, {N(MemoryEnd)} at the end");
            Line();

            Line($"LOG     {ErrorCount} errors or exceptions");
            foreach (string error in Errors) Line($"  {error}");
            foreach (string note in Notes) Line($"note: {note}");
            if (Pictures.Count > 0) Line($"pictures: {string.Join(", ", Pictures)}");
            return text.ToString();
        }

        private int Of(PlayMove move, PlayFate fate) => Inputs.CountOf(i => i.Move == move && i.Fate == fate);

        private int Twice(PlayMove move)
        {
            int n = 0;
            foreach (PlayInput input in Inputs.All) if (input.Move == move) n += input.Repeats;
            return n;
        }

        private static string Frames(string name, PlaySpread f)
            => $"  {name,-6} {f.Count} frames: {N(f.Average)} on average, {N(f.Worst)} over the worst one percent, {N(f.Longest)} the longest";

        private static string Casts(string name, int[] n) => $"  {name,-10}{n[0],6}{n[1],6}{n[2],6}";

        private static string Said(PlayReading reading)
            => reading == PlayReading.Nothing ? "nothing" : reading.ToString().ToLowerInvariant().Replace("twotaps", "two taps").Replace(",", " and");

        private static string Said(PlayDrawEnd end) => end switch
        {
            PlayDrawEnd.Hit     => "a hit",
            PlayDrawEnd.Evasion => "an evasion",
            PlayDrawEnd.Guard   => "the guard",
            PlayDrawEnd.Cast    => "a cast",
            _                   => "nothing that could be seen",
        };

        private static string Said(PlayEnding ending) => ending switch
        {
            PlayEnding.Won     => "won",
            PlayEnding.Lost    => "lost",
            PlayEnding.GivenUp => "stopped by the player",
            _                  => "left",
        };

        private static string Exact(double value) => value.ToString("0.##", CultureInfo.InvariantCulture);
        private static string N(double value) => value.ToString("0.0", CultureInfo.InvariantCulture);
        private static string Percent(float share) => Math.Round(share * 100f).ToString(CultureInfo.InvariantCulture) + "%";

        // ── JSON ──────────────────────────────────────────────────────────────

        public string Json()
        {
            PlaySpread late = Inputs.Lateness();
            var json = new PlayJson();
            json.Open();
            json.Put("passed", Passed);
            json.Put("reasons", Reasons());
            json.Put("style", Request.Style.Name);
            json.Put("hands", Request.Rig.ToString().ToLowerInvariant());
            json.Put("seed", Request.Seed);
            json.Put("seconds", Seconds);
            json.Put("build", Build);
            json.Put("started", Started);
            json.Put("machine", Machine);
            json.Put("screen", Screen);
            json.Put("quality", Quality);
            json.Put("againstTheBrief", Brief.Broken);
            json.Put("inHands", Brief.InHands);

            json.OpenList("fights");
            foreach (PlayedFight fight in Fights)
            {
                json.Open();
                json.Put("ending", Said(fight.Ending));
                json.Put("seconds", fight.Seconds);
                json.Put("element", fight.Element);
                json.Put("guardBreaks", fight.Breaks);
                json.Put("health", fight.Health);
                json.Put("enemyHealth", fight.EnemyHealth);
                json.Open("strings");
                foreach (KeyValuePair<string, int> one in fight.Strings.Sorted()) json.Put(one.Key, one.Value);
                json.Close();
                json.Close();
            }
            json.CloseList();

            json.Open("inputs");
            json.Put("sent", Inputs.All.Count);
            foreach (PlayFate fate in (PlayFate[])Enum.GetValues(typeof(PlayFate)))
                if (fate != PlayFate.Waiting) json.Put(char.ToLowerInvariant(fate.ToString()[0]) + fate.ToString().Substring(1), Inputs.Count(fate));
            json.Put("doubled", Inputs.Repeated);
            json.Put("lateAverageMs", late.Average);
            json.Put("lateMostMs", late.Longest);
            json.Close();

            json.OpenList("againSeconds");
            foreach (double again in Agains) json.Put(null, again);
            json.CloseList();

            if (Edges != null)
            {
                json.OpenList("edges");
                foreach (PlayEdge edge in Edges.All)
                {
                    json.Open();
                    json.Put("name", edge.Name);
                    json.Put("tries", edge.Tries);
                    json.Put("judged", edge.Judged);
                    json.Put("right", edge.Right);
                    json.Put("means", Said(edge.Means));
                    json.Put("taken", Said(edge.Taken));
                    json.Close();
                }
                json.CloseList();
            }

            json.Open("energy");
            var rows = new List<string>();
            for (int i = 0; i < Energy.Fights; i++) rows.Add(Energy.Row(i));
            json.Put("eachHalfSecond", rows);
            json.Put("spentBars", Energy.Spent);
            json.Put("strayBars", Energy.Stray);
            json.OpenList("drawings");
            foreach (PlayDraw draw in Energy.Draws)
            {
                json.Open();
                json.Put("begun", draw.Begun);
                json.Put("seconds", draw.Seconds);
                json.Put("gained", draw.Gained);
                json.Put("end", draw.End.ToString());
                json.Put("broken", draw.Broken);
                json.Close();
            }
            json.CloseList();
            json.Put("heatToFlame", Energy.Heat[1]);
            json.Put("heatToWhite", Energy.Heat[2]);
            json.Put("flaredOut", Energy.FlaredOut);
            json.Put("weaponsConjured", Energy.Conjured);
            json.Put("weaponsShattered", Energy.Shattered);
            json.Put("weaponsRanOut", Energy.RanOut);
            json.Close();

            json.Open("casts");
            foreach ((string name, int[] n) in new[] { ("light", Energy.Light), ("paid", Energy.Paid), ("cuts", Energy.Cuts) })
            {
                json.Open(name);
                json.Put("left", n[0]);
                json.Put("right", n[1]);
                json.Put("both", n[2]);
                json.Close();
            }
            json.Close();

            json.Put("leftWith", LeftWith);
            json.Put("power", Power);
            json.Put("framesJudged", Request.FramesCount);
            json.Open("contacts");
            json.Put("compared", Contacts.Gaps.Count);
            json.Put("averageMs", Contacts.Gaps.Average);
            json.Put("mostMs", Contacts.Gaps.Longest);
            json.Put("notShown", Contacts.Unseen);
            json.Put("thrown", Contacts.Thrown);
            json.Put("neverCame", Contacts.NeverCame);
            json.Put("furthest", Contacts.Furthest);
            json.Close();

            Put(json, "walkFrames", WalkFrames);
            Put(json, "fightFrames", FightFrames);

            json.Open("memoryMb");
            json.Put("title", MemoryStart);
            json.Put("firstFight", MemoryFight);
            json.Put("most", MemoryMost);
            json.Put("end", MemoryEnd);
            json.Close();

            json.Put("unfocusedSeconds", Unfocused);
            json.Put("errorCount", ErrorCount);
            json.Put("errors", Errors);
            json.Put("notes", Notes);
            json.Put("pictures", Pictures);
            json.Close();
            return json.ToString();
        }

        private static void Put(PlayJson json, string name, PlaySpread frames)
        {
            json.Open(name);
            json.Put("count", frames.Count);
            json.Put("averageMs", frames.Average);
            json.Put("worstOnePercentMs", frames.Worst);
            json.Put("longestMs", frames.Longest);
            json.Close();
        }
    }

    /// <summary>Just enough JSON to write a report: JsonUtility writes no lists of numbers by name.</summary>
    internal sealed class PlayJson
    {
        private readonly StringBuilder _text = new();
        private bool _first = true;

        private void Next(string name)
        {
            if (!_first) _text.Append(',');
            _first = false;
            if (name != null) { Quote(name); _text.Append(':'); }
        }

        public void Open(string name = null)     { Next(name); _text.Append('{'); _first = true; }
        public void OpenList(string name)        { Next(name); _text.Append('['); _first = true; }
        public void Close()                      { _text.Append('}'); _first = false; }
        public void CloseList()                  { _text.Append(']'); _first = false; }
        public void Put(string name, bool value) { Next(name); _text.Append(value ? "true" : "false"); }
        public void Put(string name, string value) { Next(name); Quote(value); }

        public void Put(string name, double value)
        {
            Next(name);
            bool real = !double.IsNaN(value) && !double.IsInfinity(value);
            _text.Append(real ? Math.Round(value, 3).ToString(CultureInfo.InvariantCulture) : "null");
        }

        public void Put(string name, List<string> values)
        {
            OpenList(name);
            foreach (string value in values) { Next(null); Quote(value); }
            CloseList();
        }

        private void Quote(string value)
        {
            _text.Append('"');
            foreach (char c in value ?? "")
            {
                if (c == '"' || c == '\\') _text.Append('\\').Append(c);
                else if (c == '\n') _text.Append("\\n");
                else if (c < ' ') _text.Append("\\u").Append(((int)c).ToString("x4", CultureInfo.InvariantCulture));
                else _text.Append(c);
            }
            _text.Append('"');
        }

        public override string ToString() => _text.ToString();
    }
}
#endif
