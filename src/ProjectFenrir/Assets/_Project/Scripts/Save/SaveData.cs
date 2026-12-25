using System;
using System.Collections.Generic;
using Fenrir.Config;
using Fenrir.Traits;

namespace Fenrir.Save
{
    [Serializable]
    public class SaveData
    {
        public const string CurrentVersion = "0.3.0";
        public string       Version        = CurrentVersion;
        /// <summary>Unix timestamp (seconds). JsonUtility cannot serialize DateTime.</summary>
        public long         SavedAtUtc     = DateTimeOffset.UtcNow.ToUnixTimeSeconds();
        public CharacterData Character     = new();
        public WorldState    World         = new();
        public RunData       Run           = new();
        public CodexData     Codex         = new();

        /// <summary>
        /// Brings a loaded save up to <see cref="CurrentVersion"/>. A run in progress is positions on
        /// the path of the version that saved it, so it is dropped; the character, journal and codex stay.
        /// </summary>
        public void Upgrade()
        {
            if (Version == CurrentVersion) return;
            Version = CurrentVersion;
            if (!Run.Active) return;

            Run = new RunData { Number = Run.Number };
            Character.CurrentEvolution = "";
            Character.Traits = TraitProfile.Neutral();
        }
    }

    /// <summary>The run in progress. Reset when a new run starts.</summary>
    [Serializable]
    public class RunData
    {
        public bool   Active     = false;
        public int    Number     = 0;
        public int    Seed       = 0;
        public int    StageIndex = 0;
        /// <summary>Node committed to but not yet resolved; lets a resumed run re-enter it without choosing again.</summary>
        public string PendingNodeId = "";
        /// <summary>The pending node's fight has begun, so resuming goes back to it rather than to the choice before it.</summary>
        public bool   InDuel     = false;
        /// <summary>The run's first fight began as a lesson: a loss in it does not count until it is won or the lesson skipped.</summary>
        public bool   Forgiven   = false;
        public float  PlayerHp   = GameConfig.PlayerMaxHp;
        /// <summary>Level and XP within this run (COMBAT_MODEL.md §6); both reset with the run.</summary>
        public int    Level      = GameConfig.PlayerStartLevel;
        public float  Xp         = 0f;
        public List<EnemyTally> Kills   = new();
        public List<EnemyTally> Deaths  = new();
        /// <summary>Ids of the nodes taken, in order. Read by the run summary.</summary>
        public List<string>     Choices = new();
    }

    [Serializable]
    public class EnemyTally
    {
        public string EnemyId = "";
        public int    Count   = 0;
    }

    /// <summary>What the player has become across all runs.</summary>
    [Serializable]
    public class CodexData
    {
        public List<string> Forms         = new();   // evolution ids, first time reached
        public int          RunsCompleted = 0;
        public int          RunsUnevolved = 0;
    }

    [Serializable]
    public class CharacterData
    {
        public string       Name             = "";
        public string       Gender           = "";
        public int          FacePreset       = 0;
        public int          BodyType         = 0;
        public int          SlotIndex        = 0;
        public Element      CurrentElement   = Element.None;
        public string       CurrentEvolution = "";   // "" = base form
        public int          Level            = 1;
        public float        XP               = 0f;
        public float        Currency         = 0f;
        public bool         RerollUsed       = false;
        public bool         HasAwakened      = false;
        public TraitProfile Traits           = TraitProfile.Neutral();
        public List<string> JournalEntries   = new();
    }

    [Serializable]
    public class WorldState
    {
        public float        TimeOfDay           = 0f;   // 0–1, fraction of DayNightCycle
        public string       LastCheckpointId    = "";
        public List<string> DiscoveredSecrets   = new();
        public List<string> CompletedQuests     = new();
        public List<string> ActivatedShrines    = new();
        public bool         DoctrineShrineFound = false;
        public bool         EmberlordDefeated   = false;
    }
}
