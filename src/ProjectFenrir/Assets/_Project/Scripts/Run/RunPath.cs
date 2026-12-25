using System;
using Fenrir.Traits;

namespace Fenrir.Run
{
    public enum NodeKind
    {
        Fight,      // a duel
        Lore,       // read it or walk on
        Creature,   // leave it be or hunt it
        Waystone,   // rest: heal and checkpoint
        Shrine,     // evolution check
        Boss,
    }

    /// <summary>One thing the player can meet on the path.</summary>
    public sealed class RunNode
    {
        public string   Id          = "";
        public NodeKind Kind;
        public string   Title       = "";
        /// <summary>Shown when the node is offered or entered.</summary>
        public string   Prompt      = "";
        /// <summary>Lore: the text revealed on reading. Creature: the line shown after leaving it be.</summary>
        public string   Reveal      = "";
        public string   AcceptLabel = "";
        public string   DeclineLabel = "";
        public string[] EnemyIds    = Array.Empty<string>();
        /// <summary>Level the enemies fight at here; 0 uses each definition's own level.</summary>
        public int      EnemyLevel;
        /// <summary>Image name (without suffix) under Resources/Art for the presentation layer.</summary>
        public string   Art         = "";
        public bool     IsNight;
        /// <summary>Trait signals fired the moment the player commits to this node.</summary>
        public Func<BehaviorEvent>[] OnChosen = Array.Empty<Func<BehaviorEvent>>();
        /// <summary>Lore: further signals fired when it is read, beside the read itself.</summary>
        public Func<BehaviorEvent>[] OnRead = Array.Empty<Func<BehaviorEvent>>();
        /// <summary>Lore: the read signal is among the entry signals, so reading does not repeat it.</summary>
        public bool ReadOnEntry;
    }

    /// <summary>A step on the path. One option is a fixed encounter; two is a fork.</summary>
    public sealed class RunStage
    {
        public string    Zone = "";
        public string    ForkPrompt = "";
        public RunNode[] Options = Array.Empty<RunNode>();

        public bool IsFork => Options.Length > 1;
    }

    /// <summary>
    /// The Ember Forest path (SLICE_DESIGN.md, Run structure). Lore text is taken from
    /// WORLD_DESIGN.md; nothing here invents canon.
    /// </summary>
    public static class RunPath
    {
        public const string ZoneThreshold  = "The Threshold";
        public const string ZoneAshwood    = "The Ashwood";
        public const string ZoneEmberFields = "The Ember Fields";
        public const string ZoneRavine     = "Char Ravine";
        public const string ZoneSanctum    = "The Sanctum";

        public const string WolfId     = "ash_wolf";
        public const string SpriteId   = "flame_sprite";
        public const string StagId     = "ember_stag";
        public const string RevenantId = "ash_revenant";
        public const string WispId     = "inferno_wisp";
        public const string BossId     = "emberlord";

        /// <summary>COMBAT_MODEL.md §7: the wolf pack at the Ember Fields fights at level 1, a single wolf's own.</summary>
        public const int FieldsPackLevel = 1;

        public static RunStage[] Build() => new[]
        {
            Fixed(ZoneThreshold, Fight("threshold_wolf", "An Ash Wolf",
                "It has already seen you.", WolfId)),

            Fork(ZoneThreshold, "A dead tree stands off the path. Ahead, two shapes circle.",
                new RunNode
                {
                    Id = "lore_tree", Kind = NodeKind.Lore, Title = "The scratch-marked tree", Art = "lore_tree",
                    Prompt = "Claw marks run the height of the trunk.",
                    Reveal = "The marks are too large for any creature you know.",
                    AcceptLabel = "Examine it", DeclineLabel = "Walk on",
                    OnChosen = new Func<BehaviorEvent>[]
                    {
                        () => new FightAvoidedEvent(),
                        () => new PathLeftEvent(),
                    },
                },
                Sought(Fight("threshold_pack", "Ash Wolf pack", "Two of them. They split to either side.", WolfId, WolfId))),

            Fixed(ZoneAshwood, Fight("ashwood_sprite", "A Flame Sprite",
                "It hangs in the air between the trunks, spitting.", SpriteId)),

            Fork(ZoneAshwood, "Something large moves through the ash. To your left, a cold fire pit.",
                new RunNode
                {
                    Id = "creature_stag", Kind = NodeKind.Creature, Title = "An Ember Stag", Art = StagId,
                    Prompt = "It lifts its head and watches you. It does not run.",
                    Reveal = "You watch until it turns away. It never looked afraid.",
                    AcceptLabel = "Watch, then leave it", DeclineLabel = "Hunt it",
                    EnemyIds = new[] { StagId },
                },
                new RunNode
                {
                    Id = "lore_camp", Kind = NodeKind.Lore, Title = "The abandoned camp", Art = "lore_camp",
                    Prompt = "A dead fire. Things left where they fell.",
                    Reveal = "Others came this way before you. They left in a hurry, or did not leave.",
                    AcceptLabel = "Read the camp", DeclineLabel = "Walk on",
                    OnRead = new Func<BehaviorEvent>[] { () => new CampReadEvent() },
                }),

            Fixed(ZoneAshwood, Waystone("waystone_ashwood")),

            Fixed(ZoneAshwood, Shrine("shrine_ashwood", "The Ashwood Shrine")),

            Fork(ZoneEmberFields, "The light is going. Something bright drifts across the fields.",
                new RunNode
                {
                    Id = "night_wisp", Kind = NodeKind.Fight, Title = "Press on through the night", Art = WispId,
                    Prompt = "An Inferno Wisp. They only come out after dark.",
                    EnemyIds = new[] { WispId }, IsNight = true,
                    OnChosen = new Func<BehaviorEvent>[]
                    {
                        () => new FightSoughtEvent(),
                        () => new NightExplorationEvent(),
                        () => new ExtendedDangerZoneEvent(),
                    },
                },
                new RunNode
                {
                    Id = "wait_for_dawn", Kind = NodeKind.Waystone, Title = "Wait for dawn", Art = "waystone",
                    Prompt = "You put your back to the stone and wait for the light.",
                    AcceptLabel = "Rest",
                    OnChosen = new Func<BehaviorEvent>[] { () => new FightAvoidedEvent() },
                }),

            Fixed(ZoneEmberFields, Fight("fields_revenant", "An Ash Revenant",
                "It was standing so still you took it for a burnt trunk.", RevenantId)),

            Fork(ZoneEmberFields, "A trail slips behind a cluster of rocks. The main path runs on, and it is not empty.",
                new RunNode
                {
                    Id = "lore_doctrine", Kind = NodeKind.Lore, Title = "The hidden path", Art = "lore_doctrine",
                    Prompt = "A stone shrine, older than the others, and cared for.",
                    Reveal = "\"...the element does not choose the worthy. It becomes what you make it. "
                           + "This is what they erased. This is what we preserve. If you are reading this, "
                           + "you found us before we found you.\"",
                    AcceptLabel = "Read the fragment", DeclineLabel = "Leave it",
                    // SLICE_DESIGN.md, Node types: taking the hidden path is both a discovery and a read.
                    OnChosen = new Func<BehaviorEvent>[]
                    {
                        () => new FightAvoidedEvent(),
                        () => new SecretAreaDiscoveredEvent(),
                        () => new LoreObjectReadEvent(),
                    },
                    ReadOnEntry = true,
                },
                Sought(FightAtLevel(FieldsPackLevel, "fields_pack", "The direct path",
                      "Three Ash Wolves hold the way through.", WolfId, WolfId, WolfId))),

            Fixed(ZoneRavine, Shrine("shrine_ravine", "The Ravine Shrine")),

            Fixed(ZoneRavine, Waystone("waystone_sanctum")),

            Fixed(ZoneSanctum, new RunNode
            {
                Id = "boss_emberlord", Kind = NodeKind.Boss, Title = "The Emberlord", Art = BossId,
                Prompt = "The air is hot. There is no running from this.",
                EnemyIds = new[] { BossId },
            }),
        };

        private static RunStage Fixed(string zone, RunNode node)
            => new RunStage { Zone = zone, Options = new[] { node } };

        private static RunStage Fork(string zone, string prompt, RunNode first, RunNode second)
            => new RunStage { Zone = zone, ForkPrompt = prompt, Options = new[] { first, second } };

        private static RunNode Fight(string id, string title, string prompt, params string[] enemyIds)
            => new RunNode
            {
                Id = id, Kind = NodeKind.Fight, Title = title, Prompt = prompt,
                EnemyIds = enemyIds, Art = enemyIds[0],
            };

        /// <summary>A fight the fork offered a way around.</summary>
        private static RunNode Sought(RunNode fight)
        {
            fight.OnChosen = new Func<BehaviorEvent>[] { () => new FightSoughtEvent() };
            return fight;
        }

        private static RunNode FightAtLevel(int level, string id, string title, string prompt, params string[] enemyIds)
        {
            RunNode node = Fight(id, title, prompt, enemyIds);
            node.EnemyLevel = level;
            return node;
        }

        private static RunNode Waystone(string id)
            => new RunNode
            {
                Id = id, Kind = NodeKind.Waystone, Title = "A waystone", Art = "waystone",
                Prompt = "The rune on the stone is warm. Nothing comes near it.",
                AcceptLabel = "Rest",
            };

        private static RunNode Shrine(string id, string title)
            => new RunNode
            {
                Id = id, Kind = NodeKind.Shrine, Title = title, Art = "shrine",
                Prompt = "The stone waits.", AcceptLabel = "Touch the stone",
            };
    }
}
