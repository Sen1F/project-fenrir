using System;
using UnityEngine;
using Object = UnityEngine.Object;

namespace Fenrir.Stage
{
    /// <summary>The materials of the 3D stage. The shaders lie in Resources/Stage, so every build carries them.</summary>
    public sealed class StageMaterials : IDisposable
    {
        private const string Folder = "Stage/";

        public static class Id
        {
            public static readonly int Surface     = Shader.PropertyToID("_StageSurface");
            public static readonly int SunDir      = Shader.PropertyToID("_StageSunDir");
            public static readonly int SunColor    = Shader.PropertyToID("_StageSunColor");
            public static readonly int SkyColor    = Shader.PropertyToID("_StageSkyColor");
            public static readonly int KeyColor    = Shader.PropertyToID("_StageKeyColor");
            public static readonly int FireColor   = Shader.PropertyToID("_StageFireColor");
            public static readonly int EmberColor  = Shader.PropertyToID("_StageEmberColor");
            public static readonly int FogCold     = Shader.PropertyToID("_StageFogCold");
            public static readonly int FogHot      = Shader.PropertyToID("_StageFogHot");
            public static readonly int Fog         = Shader.PropertyToID("_StageFog");
            public static readonly int Pockets     = Shader.PropertyToID("_StagePockets");
            public static readonly int Fill        = Shader.PropertyToID("_Fill");
            public static readonly int Trodden     = Shader.PropertyToID("_Trodden");
            public static readonly int Flicker     = Shader.PropertyToID("_StageFlicker");
            public static readonly int Time        = Shader.PropertyToID("_StageTime");

            public static readonly int OwnSurface  = Shader.PropertyToID("_Surface");
            public static readonly int Rust        = Shader.PropertyToID("_Rust");
            public static readonly int Base        = Shader.PropertyToID("_Base");
            public static readonly int Ash         = Shader.PropertyToID("_Ash");
            public static readonly int AshAmount   = Shader.PropertyToID("_AshAmount");
            public static readonly int Scale       = Shader.PropertyToID("_Scale");
            public static readonly int Stretch     = Shader.PropertyToID("_Stretch");
            public static readonly int Bump        = Shader.PropertyToID("_Bump");
            public static readonly int Near        = Shader.PropertyToID("_Near");
            public static readonly int OwnUv       = Shader.PropertyToID("_OwnUv");
            public static readonly int Gloss       = Shader.PropertyToID("_Gloss");
            public static readonly int Rim         = Shader.PropertyToID("_Rim");
            public static readonly int Ember       = Shader.PropertyToID("_Ember");
            public static readonly int Sheet       = Shader.PropertyToID("_Sheet");
            public static readonly int Shift       = Shader.PropertyToID("_Shift");
            public static readonly int Veins       = Shader.PropertyToID("_Veins");
            public static readonly int Glow        = Shader.PropertyToID("_Glow");
            public static readonly int Edge        = Shader.PropertyToID("_Edge");
            public static readonly int Sway        = Shader.PropertyToID("_Sway");
            public static readonly int Heat        = Shader.PropertyToID("_Heat");
            public static readonly int HeatFlat    = Shader.PropertyToID("_HeatFlat");
            public static readonly int HeatColor   = Shader.PropertyToID("_HeatColor");
            public static readonly int Hurt        = Shader.PropertyToID("_Hurt");
            public static readonly int Burn        = Shader.PropertyToID("_Burn");
            public static readonly int Fogged      = Shader.PropertyToID("_Fogged");
            public static readonly int ShadowAlpha = Shader.PropertyToID("_ShadowAlpha");
            public static readonly int ShadowGround = Shader.PropertyToID("_ShadowGround");
            public static readonly int Cull        = Shader.PropertyToID("_Cull");

            public static readonly int Size        = Shader.PropertyToID("_Size");
            public static readonly int Density     = Shader.PropertyToID("_Density");
            public static readonly int Drift       = Shader.PropertyToID("_Drift");
            public static readonly int Warmth      = Shader.PropertyToID("_Warmth");
            public static readonly int Box         = Shader.PropertyToID("_Box");
            public static readonly int Color       = Shader.PropertyToID("_Color");
            public static readonly int Strength    = Shader.PropertyToID("_Strength");
            public static readonly int Shape       = Shader.PropertyToID("_Shape");
            public static readonly int Phase       = Shader.PropertyToID("_Phase");
            public static readonly int Age         = Shader.PropertyToID("_Age");
            public static readonly int Life        = Shader.PropertyToID("_Life");
            public static readonly int Speed       = Shader.PropertyToID("_Speed");
            public static readonly int Aim         = Shader.PropertyToID("_Aim");
            public static readonly int Ground      = Shader.PropertyToID("_Ground");
        }

        public enum GlowShape { Trail = 0, Flame = 1, Mark = 2, Disc = 3, Fires = 4 }

        private readonly System.Collections.Generic.List<Object> _owned = new();
        private readonly Texture2D _surface;

        public StageMaterials(StageQuality quality)
        {
            _surface = StageNoise.BuildSurface(quality.SurfaceTexture);
            _owned.Add(_surface);
            Shader.SetGlobalTexture(Id.Surface, _surface);
        }

        public Material Make(string shader)
        {
            Shader found = Resources.Load<Shader>(Folder + shader);
            if (found == null) throw new InvalidOperationException($"The shader Resources/{Folder}{shader} is missing.");
            var material = new Material(found) { name = shader };
            if (material.HasTexture(Id.OwnSurface)) material.SetTexture(Id.OwnSurface, _surface);
            _owned.Add(material);
            return material;
        }

        public Material Solid(Color colour, Color ash, float ashAmount, float scale, float stretch, float bump, float rim)
        {
            Material m = Make("StageSolid");
            m.SetColor(Id.Base, colour);
            m.SetColor(Id.Ash, ash);
            m.SetFloat(Id.AshAmount, ashAmount);
            m.SetFloat(Id.Scale, scale);
            m.SetFloat(Id.Stretch, stretch);
            m.SetFloat(Id.Bump, bump);
            m.SetFloat(Id.Rim, rim);
            return m;
        }

        public Material Glow(GlowShape shape, Color colour, float strength, float phase = 0f)
        {
            Material m = Make("StageGlow");
            m.SetFloat(Id.Shape, (float)shape);
            m.SetColor(Id.Color, colour);
            m.SetFloat(Id.Strength, strength);
            m.SetFloat(Id.Phase, phase);
            return m;
        }

        /// <summary>Remembers something made in code, to be destroyed with the stage.</summary>
        public T Own<T>(T thing) where T : Object
        {
            _owned.Add(thing);
            return thing;
        }

        public void Dispose()
        {
            foreach (Object thing in _owned)
                if (thing != null) Object.Destroy(thing);
            _owned.Clear();
        }
    }
}
