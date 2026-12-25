using System;
using System.IO;
using System.Threading.Tasks;
using Fenrir.Analytics;
using Fenrir.Awakening;
using Fenrir.Config;
using Fenrir.Duel;
using Fenrir.Evolution;
using Fenrir.Presentation;
using Fenrir.Save;
using Fenrir.StateMachine;
using Fenrir.Traits;
using UnityEngine;

namespace Fenrir.Core
{
    /// <summary>
    /// Scene index 0. Registers every service, loads the configs and the save, then starts
    /// the slice. Lives for the whole session.
    /// </summary>
    [RequireComponent(typeof(AppStateMachine))]
    [RequireComponent(typeof(GameLoop))]
    public class Bootstrap : MonoBehaviour
    {
        private const string ConfigFolder          = "Config";
        private const string TraitWeightsFile      = "TraitWeights.json";
        private const string EvolutionSignaturesFile = "EvolutionSignatures.json";
        private const string EnemyDefinitionsFile  = "EnemyDefinitions.json";
        private const string SpellsFile            = "Spells.json";

        // Only one bootstrap may run: a second one would register a second set of services and
        // build a second SliceApp, with two canvases and two writers racing on one save file.
        private static bool _claimed;

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        private static void ResetClaim() => _claimed = false;

        private bool _owner;

        private void Awake()
        {
            if (_claimed)
            {
                Debug.LogError($"[Bootstrap] A second Bootstrap on '{name}' was removed; the scene should hold only one.");
                Destroy(gameObject);
                return;
            }
            _claimed = true;
            _owner = true;
        }

        // Lets the app be torn down and started again in one session.
        private void OnDestroy()
        {
            if (_owner) _claimed = false;
        }

        private async void Start()
        {
            if (!_owner) return;
            DontDestroyOnLoad(gameObject);
            RegisterServices();
            await LoadSaveData();
            gameObject.AddComponent<SliceApp>();
        }

        // ── Service registration ──────────────────────────────────────────────

        private void RegisterServices()
        {
            ServiceLocator.Register<AppStateMachine>(GetComponent<AppStateMachine>());
            ServiceLocator.Register<GameLoop>(GetComponent<GameLoop>());
            ServiceLocator.Register<ISaveManager>(new SaveManager());
            ServiceLocator.Register<ElementSeedService>(new ElementSeedService());

            // A broken weights file falls back to the C# defaults. Signatures and enemies have
            // no defaults: without them no form can be reached and no fight can start, so the
            // failure is logged as an error rather than hidden.
            TraitWeightsConfig weights = LoadConfig(TraitWeightsFile, ConfigLoader.ParseTraitWeights)
                                         ?? new TraitWeightsConfig();
            EvolutionSignaturesConfig signatures = LoadConfig(EvolutionSignaturesFile, ConfigLoader.ParseEvolutionSignatures)
                                                   ?? new EvolutionSignaturesConfig();
            EnemyRoster roster = LoadConfig(EnemyDefinitionsFile, EnemyRoster.Parse) ?? new EnemyRoster();
            // Without spells a duel is still playable, so an empty book is a safe fallback.
            SpellBook spells = LoadConfig(SpellsFile, SpellBook.Parse) ?? new SpellBook();

            ServiceLocator.Register<TraitWeightsConfig>(weights);
            ServiceLocator.Register<IEvolutionChecker>(new EvolutionChecker(signatures));
            ServiceLocator.Register<EnemyRoster>(roster);
            ServiceLocator.Register<SpellBook>(spells);
            ServiceLocator.Register<EventLogger>(new EventLogger(verbose: Debug.isDebugBuild));

            Debug.Log($"[Bootstrap] Services registered: {weights.Weights.Count} weighted events, "
                    + $"{signatures.Signatures.Count} forms, {roster.Count} enemies, "
                    + $"{spells.SpellCount} spells and {spells.UltimateCount} ultimates.");
        }

        // ── Save loading ──────────────────────────────────────────────────────

        private static async Task LoadSaveData()
        {
            ISaveManager save = ServiceLocator.Get<ISaveManager>();
            bool loaded = await save.LoadAsync();

            // Always created: a first-time player has no save yet but still needs their
            // behaviour recorded from the first fight.
            ServiceLocator.Register<ITraitAccumulator>(new TraitAccumulator(
                save.Current.Character.Traits,
                ServiceLocator.Get<TraitWeightsConfig>(),
                ServiceLocator.Get<IEvolutionChecker>()));

            Debug.Log($"[Bootstrap] Save loaded: {loaded}");
        }

        // ── Config loading ────────────────────────────────────────────────────

        private static T LoadConfig<T>(string fileName, Func<string, T> parse) where T : class
        {
            string path = Path.Combine(Application.streamingAssetsPath, ConfigFolder, fileName);

            try
            {
                return parse(File.ReadAllText(path));
            }
            catch (Exception ex)
            {
                Debug.LogError($"[Bootstrap] Could not load {fileName} from {path}: {ex.Message}");
                return null;
            }
        }
    }
}
