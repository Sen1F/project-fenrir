using System;
using System.Collections.Generic;
using Fenrir.Run;

namespace Fenrir.Tests.PlayMode
{
    /// <summary>What a run is meant to exercise.</summary>
    internal enum Route
    {
        /// <summary>Takes every fight on offer, and hunts.</summary>
        Fights,
        /// <summary>Reads, spares and rests wherever there is a choice.</summary>
        Quiet,
    }

    /// <summary>
    /// Decides what a player would tap next. Knows the current path node's own words, and
    /// otherwise prefers whatever moves the game forward to whatever leaves, resets or configures it.
    /// </summary>
    internal sealed class Chooser
    {
        private const int Wanted  = 100;
        private const int Forward = 50;
        private const int Button  = 10;
        private const int Catcher = 0;
        private const int Aside   = -100;
        private const int Harmful = -1000;

        private static readonly string[] ForwardWords =
        {
            "continue", "begin", "start", "speak", "accept", "next", "done", "got it", "understood", "ready",
            "resume", "return", "rest", "touch", "wake", "new run", "ok",
        };
        private static readonly string[] AsideWords =
        {
            "settings", "options", "pause", "menu", "journal", "forms", "codex", "credits", "ask", "back",
            "sound", "music", "haptic", "vibration", "skip", "hint", "tutorial", "3d stage", "full screen",
        };
        private static readonly string[] HarmfulWords =
        {
            "quit", "delete", "erase", "reset", "abandon", "surrender", "give it up", "leave the run",
        };
        public static readonly string[] LeaveWords = { "back", "close", "return", "done", "resume" };

        public Route Route;

        /// <summary>
        /// The best thing to tap, or null to wait. <paramref name="patient"/> is false once waiting has
        /// not helped, and lets it try a control it would rather leave alone, but never a harmful one.
        /// </summary>
        public Target? Choose(List<Target> targets, RunStage stage, RunNode node, bool patient, int skip)
        {
            var ranked = new List<(int Score, Target Target)>();
            foreach (Target target in targets)
            {
                int score = Score(target, stage, node);
                if (score <= Harmful || (patient && score <= Aside)) continue;
                ranked.Add((score, target));
            }
            if (ranked.Count == 0) return null;
            ranked.Sort((a, b) => b.Score.CompareTo(a.Score));
            return ranked[skip % ranked.Count].Target;
        }

        private int Score(Target target, RunStage stage, RunNode node)
        {
            string wanted = WantedWords(stage, node);
            if (wanted.Length > 0 && target.Caption.IndexOf(wanted, StringComparison.Ordinal) >= 0) return Wanted;
            if (target.Says(HarmfulWords)) return Harmful;
            if (target.Says(AsideWords))   return Aside;
            if (target.Says("continue"))   return Forward + 1;   // resuming a run beats starting over
            if (target.Says(ForwardWords)) return Forward;
            return target.Caption.Length > 0 ? Button : Catcher;
        }

        /// <summary>The caption this route is after: a fork's option, or a node's own answer.</summary>
        private string WantedWords(RunStage stage, RunNode node)
        {
            if (node == null)
            {
                RunNode option = stage != null && stage.IsFork ? Prefer(stage.Options) : null;
                return option != null ? option.Title : "";
            }
            bool hunt = node.Kind == NodeKind.Creature && Route == Route.Fights;
            return (hunt ? node.DeclineLabel : node.AcceptLabel) ?? "";
        }

        private RunNode Prefer(RunNode[] options)
        {
            RunNode best = options[0];
            foreach (RunNode option in options)
                if (Appeal(option) > Appeal(best)) best = option;
            return best;
        }

        private int Appeal(RunNode node)
        {
            int fighting = node.Kind == NodeKind.Fight || node.Kind == NodeKind.Boss ? 2 + node.EnemyIds.Length
                         : node.Kind == NodeKind.Creature ? 2 : 0;
            if (Route == Route.Fights) return fighting;
            // Quiet: a creature to spare first, then something to read, then a rest.
            return node.Kind == NodeKind.Creature ? 3 : node.Kind == NodeKind.Lore ? 2 : fighting > 0 ? 0 : 1;
        }
    }
}
