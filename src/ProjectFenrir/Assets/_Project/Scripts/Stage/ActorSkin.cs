using UnityEngine;

namespace Fenrir.Stage
{
    /// <summary>What a creature is made of, by the names its model uses, and its weapon, which alone heats up.</summary>
    public sealed class ActorSkin
    {
        // Which cracks of the surface fall where: here burning ones cross the shoulders as well as the chest.
        private static readonly Vector4 ArmourShift = new(0.860f, 0.790f, 0f, 0f);

        public Material Body, Cloth, Metal, Ember, Blade;

        public Material[] All => new[] { Body, Cloth, Metal, Ember, Blade };

        /// <summary>The material for a name found on a model; anything unknown is taken for armour.</summary>
        public Material Named(string name)
        {
            string lower = name.ToLowerInvariant();
            if (lower.Contains("ember")) return Ember;
            if (lower.Contains("metal")) return Metal;
            if (lower.Contains("cloth")) return Cloth;
            return Body;
        }

        /// <param name="plate">The surface of its armour and sword, packed like the stage's own, which it has without one.</param>
        /// <param name="rust">The colour of the two, given together with the surface.</param>
        public static ActorSkin Revenant(StageMaterials materials, Texture plate = null, Texture rust = null)
        {
            Material body = materials.Make("StageActor");
            Set(body, new Color(0.105f, 0.105f, 0.125f), scale: 1.5f, bump: 0.75f, gloss: 0.36f, rim: 0.75f);
            body.SetFloat(StageMaterials.Id.Ember, 0.55f);

            Material cloth = materials.Make("StageActor");
            Set(cloth, new Color(0.085f, 0.072f, 0.075f), scale: 2.2f, bump: 0.5f, gloss: 0.04f, rim: 0.60f);
            cloth.SetFloat(StageMaterials.Id.Ember, 0.6f);
            cloth.SetFloat(StageMaterials.Id.Sway, 1f);
            cloth.SetFloat(StageMaterials.Id.Sheet, 1f);
            cloth.SetFloat(StageMaterials.Id.Cull, (float)UnityEngine.Rendering.CullMode.Off);

            Material metal = materials.Make("StageActor");
            bool painted = plate != null && rust != null;
            // The painted colour is itself about a fifth, which the material's own makes up for.
            Set(metal, painted ? new Color(0.40f, 0.39f, 0.40f) : new Color(0.18f, 0.18f, 0.19f), scale: 1.1f, bump: 0.55f, gloss: 0.60f, rim: 0.85f);
            metal.SetFloat(StageMaterials.Id.Edge, 1f);
            metal.SetFloat(StageMaterials.Id.Ember, painted ? 1f : 0.25f);
            if (painted)
            {
                metal.SetFloat(StageMaterials.Id.Veins, 1f);
                metal.SetTexture(StageMaterials.Id.OwnSurface, plate);
                metal.SetTexture(StageMaterials.Id.Rust, rust);
            }

            Material blade = materials.Make("StageActor");
            blade.CopyPropertiesFromMaterial(metal);
            if (painted) metal.SetVector(StageMaterials.Id.Shift, ArmourShift);
            // Only the thin edge is marked as one; the rust would swallow the heat of the rest, which is the warning.
            if (painted) blade.SetFloat(StageMaterials.Id.HeatFlat, 1.5f);

            Material ember = materials.Make("StageActor");
            Set(ember, new Color(0.10f, 0.05f, 0.03f), scale: 3f, bump: 0.2f, gloss: 0f, rim: 0.4f);
            ember.SetFloat(StageMaterials.Id.Glow, 1f);
            ember.SetFloat(StageMaterials.Id.Fogged, 0.3f);

            return new ActorSkin { Body = body, Cloth = cloth, Metal = metal, Ember = ember, Blade = blade };
        }

        /// <summary>The player's own gauntlets, sleeve and blade: colder, so they never read as the enemy's.</summary>
        public static ActorSkin Player(StageMaterials materials, Color accent)
        {
            Material plate = materials.Make("StageActor");
            Set(plate, new Color(0.15f, 0.15f, 0.17f), scale: 2.4f, bump: 0.6f, gloss: 0.5f, rim: 0.75f);

            Material cloth = materials.Make("StageActor");
            Set(cloth, new Color(0.11f, 0.095f, 0.09f), scale: 4f, bump: 0.6f, gloss: 0.05f, rim: 0.6f);

            Material metal = materials.Make("StageActor");
            Set(metal, new Color(0.38f, 0.40f, 0.44f), scale: 1.6f, bump: 0.18f, gloss: 0.9f, rim: 1.1f);
            metal.SetFloat(StageMaterials.Id.Edge, 1f);
            metal.SetColor(StageMaterials.Id.HeatColor, accent);

            Material ember = materials.Make("StageActor");
            Set(ember, accent * 0.2f, scale: 3f, bump: 0.2f, gloss: 0f, rim: 0.4f);
            ember.SetFloat(StageMaterials.Id.Glow, 0.6f);

            var skin = new ActorSkin { Body = plate, Cloth = cloth, Metal = metal, Ember = ember, Blade = metal };
            foreach (Material m in skin.All)
            {
                m.SetFloat(StageMaterials.Id.Fogged, 0f);
                m.SetShaderPassEnabled("SRPDefaultUnlit", false);   // no ground shadow from a pair of hands
            }
            return skin;
        }

        private static void Set(Material m, Color colour, float scale, float bump, float gloss, float rim)
        {
            m.SetColor(StageMaterials.Id.Base, colour);
            m.SetFloat(StageMaterials.Id.Scale, scale);
            m.SetFloat(StageMaterials.Id.Bump, bump);
            m.SetFloat(StageMaterials.Id.Gloss, gloss);
            m.SetFloat(StageMaterials.Id.Rim, rim);
        }
    }
}
