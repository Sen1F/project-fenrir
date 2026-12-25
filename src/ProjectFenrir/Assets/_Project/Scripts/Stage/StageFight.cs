using System;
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

        private PlaceView _view;
        private DuelScreen _screen;
        private Action<bool> _onEnded;

        public DuelEngine Engine { get; private set; }

        /// <summary>Someone else plays: keys, mouse and touch do nothing in the fight.</summary>
        internal bool HandsOff { set => _screen.HandsOff = value; }

        /// <param name="over">Where the duel's bars and controls go.</param>
        public static StageFight Create(SliceApp app, RectTransform over, PlaceView view)
        {
            RectTransform root = Ui.Rect(over, "Duel");
            var screen = root.gameObject.AddComponent<DuelScreen>();
            screen.Init(app);
            var fight = root.gameObject.AddComponent<StageFight>();
            fight._view   = view;
            fight._screen = screen;
            return fight;
        }

        public void Begin(Element element, bool withLesson, Action<bool> onEnded)
        {
            Abandon();
            _onEnded = onEnded;
            OnboardingProgress.Paused = true;
            float entrance = _view.Duel.Begin(StageDuel.StalkMetres);
            _screen.BeginOnStage(Setup(element, _view.Duel.Creature), withLesson ? new DuelLesson() : null, new Seen(_view),
                                 ElementPalette.ColourOf(element), entrance, won => End(won));
            Engine = _screen.Engine;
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
            callback?.Invoke(won);
        }

        private void OnEnable()  { if (_screen != null) _screen.HoldStill(false); }
        private void OnDisable() { if (_screen != null) _screen.HoldStill(true); }
        private void OnDestroy() => Abandon();

        private static DuelSetup Setup(Element element, string creature)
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
                Seed          = Environment.TickCount,
            };
            setup.AddEnemy(enemy, enemy.Level, DifficultyScale.DefaultRank(enemy, 1));
            if (ServiceLocator.TryGet(out SpellBook spells))
            {
                setup.Spells.AddRange(spells.ForElement(element, setup.PlayerForm));
                setup.Ultimate = spells.UltimateFor(element);
            }
            return setup;
        }
    }
}
