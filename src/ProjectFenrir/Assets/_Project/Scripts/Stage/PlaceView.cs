using UnityEngine;
using UnityEngine.Rendering.Universal;

namespace Fenrir.Stage
{
    /// <summary>
    /// Everything of one place put together: the scenery, the player's eyes and hands, the ways to walk
    /// and the enemy that waits. Whoever owns it calls <see cref="Advance"/> once a frame.
    /// </summary>
    public sealed class PlaceView : MonoBehaviour
    {
        public PlaceStage  Scene  { get; private set; }
        public StageCamera Eyes   { get; private set; }
        public DuelStage   Duel   { get; private set; }
        public PlaceWalker Walker { get; private set; }

        private int   _samplesBefore;
        private float _scaleBefore;

        public static PlaceView Create(Transform host, string placeId, StageQuality quality, Color accent)
        {
            var root = new GameObject("PlaceView");
            root.transform.SetParent(host, false);
            var view = root.AddComponent<PlaceView>();
            view.ApplyPipeline(quality);

            PlaceDefinition place = PlaceStage.Load(placeId);
            view.Scene = PlaceStage.Create(root.transform, place, quality);
            view.Eyes  = StageCamera.Create(root.transform, quality);
            PlacePoint fight = place.Points.Find(point => point.HasEnemy);
            view.Duel   = DuelStage.Create(view.Scene, view.Eyes, fight, accent);
            view.Walker = PlaceWalker.Create(view.Scene, view.Eyes, view.Duel.Hands);
            view.Walker.Stand(place.Start);
            view.Advance(0f);
            return view;
        }

        /// <summary>Ready for another fight at once: building the place again would take seconds.</summary>
        /// <param name="waiting">The two have not met yet: the enemy stands at ease.</param>
        public void Restore(Color accent, bool waiting)
        {
            Duel.Restore(accent, waiting);
            Walker.Hands = Duel.Hands;
        }

        /// <summary>Returns the seconds of fight that passed, less any hit-stop.</summary>
        public float Advance(float seconds)
        {
            Walker.Advance(seconds);
            return Duel.Advance(seconds);
        }

        // The pipeline's settings are shared with the rest of the game, so they are lent, not changed.
        private void ApplyPipeline(StageQuality quality)
        {
            UniversalRenderPipelineAsset pipeline = UniversalRenderPipeline.asset;
            if (pipeline == null) return;
            _samplesBefore = pipeline.msaaSampleCount;
            _scaleBefore   = pipeline.renderScale;
            pipeline.msaaSampleCount = quality.Antialiasing;
            // A finer display is no reason to draw more than the eye can use or the machine can keep up with.
            float pixels = Mathf.Max(1f, (float)Screen.width * Screen.height);
            pipeline.renderScale     = Mathf.Min(quality.RenderScale, Mathf.Sqrt(quality.MostPixels / pixels));
        }

        private void OnDestroy()
        {
            UniversalRenderPipelineAsset pipeline = UniversalRenderPipeline.asset;
            if (pipeline == null || _samplesBefore == 0) return;
            pipeline.msaaSampleCount = _samplesBefore;
            pipeline.renderScale     = _scaleBefore;
        }
    }
}
