using System;
using System.IO;
using Fenrir.Casting;
using Fenrir.Config;
using Fenrir.Core;
using Fenrir.Duel;
using Fenrir.Presentation;
using UnityEngine;

namespace Fenrir.Stage
{
    /// <summary>
    /// The real duel in a 3D place: a duel screen of its own over the screen that shows the place, and
    /// the only thing that moves the place while it lasts. Switched off, it stands still, silent and with
    /// no key held, until it is switched on again. Belongs to no run: it reads no save, writes none, and
    /// leaves what the run has taught the player alone.
    /// </summary>
    public sealed class StageFight : MonoBehaviour, IStageFight
    {
        // Until the owner decides how the first duel is entered: an even fight for the build it was made for.
        private const int PlayerLevel = 4;
        private const string CastingFile = "Config/Casting.json";

        private PlaceView _view;
        private DuelScreen _screen;
        private Action<bool> _onEnded;
        private readonly StageDuelFlowRecord _record = new();
        private DuelTally _tally;
        private PracticeHud _hud;
        private static int _begun;

        /// <summary>Set by a run that wants the same rules every time. Each further fight is still another one.</summary>
        internal static int? Seed;

        /// <summary>A test plays: keys, mouse and touch do nothing in the fight.</summary>
        internal bool HandsOff { set => _screen.HandsOff = value; }

        /// <summary>
        /// Set before it begins: the enemy is slower, nobody falls, and nothing of it is remembered.
        /// </summary>
        public bool Practising { private get; set; }
        /// <summary>What is being practised; null in a real fight.</summary>
        public PracticeLesson Practice { get; private set; }

        /// <summary>After a defeat: the blow that hurt most and what beats it.</summary>
        public string Lesson => _tally?.Lesson ?? "";
        /// <summary>After a win: how it was fought.</summary>
        public string Tally  => _tally?.Summary ?? "";

        public DuelEngine Engine { get; private set; }

        /// <param name="over">Where the duel's bars and controls go.</param>
        public static StageFight Create(SliceApp app, RectTransform over, PlaceView view)
        {
            RectTransform root = Ui.Rect(over, "Duel");
            var screen = root.gameObject.AddComponent<DuelScreen>();
            screen.Init(app);
            var fight = root.gameObject.AddComponent<StageFight>();
            fight._view   = view;
            fight._screen = screen;
            if (ServiceLocator.TryGet(out SoundPlayer sound))
            {
                DuelActor enemy = view.Duel.Enemy;
                enemy.Walked = (clip, from, to) => sound.Stage.Walks(clip, from, to, 1f - enemy.Distance / StageDuel.StalkMetres);
            }
            return fight;
        }

        /// <param name="early">Has listened since the two came face to face; null to begin with nothing asked for.</param>
        public void Begin(Element element, bool withLesson, Action<bool> onEnded, DuelCasterInput early = null)
        {
            Abandon();
            _onEnded = onEnded;
            OnboardingProgress.Paused = true;
            float entrance = _view.Duel.Begin(StageDuel.StalkMetres);
            DuelSetup setup = Setup(element, _view.Duel.Creature);
            _view.Duel.PourStep = setup.Kit.Stream.Interval;
            _screen.BeginOnStage(setup, null, new Seen(_view),
                                 ElementPalette.ColourOf(element), entrance, !Practising && _record.Tries <= 1, won => End(won), early);
            Engine = _screen.Engine;
            _tally = new DuelTally(Engine);
            Engine.OnEvent += Remember;
            if (!Practising) return;
            Practice = new PracticeLesson(Engine);
            _hud = new PracticeHud(transform);
        }

        private void Update()
        {
            if (Practice == null || Engine == null) return;
            Practice.Tick(Time.deltaTime);
            _hud.Draw(Practice, Time.deltaTime);
        }

        private void Remember(DuelEvent e)
        {
            if (e.Type == DuelEventType.GuardBroken && !Practising) _record.NoteBreak();
        }

        /// <summary>The place moves with the fight, not beside it: its camera and walker keep the same time.</summary>
        private sealed class Seen : IDuelView
        {
            private readonly PlaceView _view;
            public Seen(PlaceView view) => _view = view;
            public IDuelStage Stage => _view.Duel;
            public float Advance(float seconds) => _view.Advance(seconds);
        }

        public void Abandon()
        {
            if (Engine == null) return;
            Engine.OnEvent -= Remember;
            Engine   = null;
            _onEnded = null;
            _screen.LeaveStage();
            OnboardingProgress.Paused = false;
        }

        private void End(bool won)
        {
            Action<bool> callback = _onEnded;
            Abandon();
            if (won) _view.Duel.Lower();
            else if (!Practising) _record.NoteDefeat();
            callback?.Invoke(won);
        }

        private void OnEnable()  { if (_screen != null) _screen.HoldStill(false); }
        private void OnDisable() { if (_screen != null) _screen.HoldStill(true); }
        private void OnDestroy() => Abandon();

        private DuelSetup Setup(Element element, string creature)
        {
            EnemyDefinition enemy = ServiceLocator.Get<EnemyRoster>().Get(creature);
            float health = PlayerBuild.MaxHp(PlayerLevel);
            var setup = new DuelSetup
            {
                PlayerElement = element,
                PlayerLevel   = PlayerLevel,
                PlayerHp      = health,
                PlayerMaxHp   = health,
                ScaleToBuild  = true,
                // Another try is not the same fight again.
                Seed          = Seed.HasValue ? Seed.Value + _begun++ : Environment.TickCount,
                Kit           = KitFor(element),
                EnemyGuardStart = Practising ? 1f : _record.EnemyGuardStart,
                EnemySlowness   = Practising ? GameConfig.PracticeSlowness : 1f,
                Practice        = Practising,
            };
            setup.AddEnemy(enemy, enemy.Level, DifficultyScale.DefaultRank(enemy, 1));
            if (ServiceLocator.TryGet(out SpellBook spells)) setup.Spells.AddRange(spells.ForElement(element, setup.PlayerForm));
            return setup;
        }

        private static ElementKit KitFor(Element element)
        {
            // Without it the rules fall back to the sword, which must never pass unnoticed.
            ElementKit kit = CastingBook.Parse(File.ReadAllText(Path.Combine(Application.streamingAssetsPath, CastingFile))).KitFor(element);
            if (kit == null) throw new InvalidOperationException($"{CastingFile} has nothing for {element}.");
            // A weapon nobody can see would only look broken: none can be conjured until there is a model of it.
            kit.Weapon = null;
            Debug.Log($"[StageFight] The player casts {element}.");
            return kit;
        }
    }
}
