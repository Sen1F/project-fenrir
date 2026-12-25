using System;
using Fenrir.Config;
using Fenrir.Duel;
using UnityEngine;
using UnityEngine.InputSystem;

namespace Fenrir.Stage
{
    /// <summary>
    /// Holds the place of the real fight: the written exchange, which always ends in a win. It also
    /// ends on request, and in development builds F9 wins it and F10 loses it, so that everything
    /// around a fight can be tried without one.
    /// </summary>
    public sealed class StageDuelFlowStandIn : MonoBehaviour, IStageFight
    {
        private const float LongestFrame = 1f / 20f;

        private PlaceView _view;
        private DemoDuel _demo;
        private Action<bool> _onEnded;

        public DuelEngine Engine => null;

        public static StageDuelFlowStandIn Create(PlaceView view)
        {
            var fight = view.gameObject.AddComponent<StageDuelFlowStandIn>();
            fight._view = view;
            return fight;
        }

        public void Begin(Element element, bool withLesson, Action<bool> onEnded)
        {
            _onEnded = onEnded;
            _demo = DemoDuel.Written();
            _view.Duel.Begin();
        }

        public void Abandon()
        {
            _demo = null;
            _onEnded = null;
        }

        public void End(bool won)
        {
            if (_demo == null) return;
            if (!won) new HeardStage(_view.Duel).PlayerDies();
            Action<bool> callback = _onEnded;
            Abandon();
            callback?.Invoke(won);
        }

        private void Update()
        {
            if (_demo == null) return;
            _demo.Tick(new HeardStage(_view.Duel), _view.Advance(Mathf.Min(Time.unscaledDeltaTime, LongestFrame)));

            Keyboard keys = Debug.isDebugBuild ? Keyboard.current : null;
            if      (_demo.Done || keys != null && keys.f9Key.wasPressedThisFrame) End(true);
            else if (keys != null && keys.f10Key.wasPressedThisFrame)              End(false);
        }
    }
}
