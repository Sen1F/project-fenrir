using System;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Animations;
using UnityEngine.Playables;
using UnityEngine.Rendering;
using Object = UnityEngine.Object;

namespace Fenrir.Stage
{
    /// <summary>
    /// A creature from Resources/Creatures: its model, the clips inside it and the timings written
    /// beside it. The clips are not played but asked for one moment at a time.
    /// </summary>
    public sealed class ModelBody : IActorBody, IDisposable
    {
        private const string Folder = "Creatures/";
        private const float  PlainEdge = 0.35f, PlainSway = 0.15f, PlainEmber = 0f;
        private static readonly Color ArmourColour = new Color(0.12f, 0.12f, 0.14f);
        private const float  BladeBaseShare = 0.25f;

        private readonly Dictionary<string, AnimationClip> _clips = new();
        private readonly Dictionary<string, ClipTiming> _timings;
        private PlayableGraph _graph;
        private AnimationPlayableOutput _output;
        private readonly Dictionary<string, AnimationClipPlayable> _playables = new();
        private string _shown;

        public Transform[] Joints { get; }
        public Renderer[] Renderers { get; }
        public ActorSkin Skin { get; }
        public Transform BladeBase { get; private set; }
        public Transform BladeTip { get; private set; }
        public Transform Chest { get; }

        /// <summary>The creature's model, or null when it has none or it lacks a clip the duel cannot do without.</summary>
        public static ModelBody TryCreate(string creature, Transform root, StageMaterials materials)
        {
            var model  = Resources.Load<GameObject>(Folder + creature);
            var timing = Resources.Load<TextAsset>(Folder + creature);
            if (model == null || timing == null) return null;

            Dictionary<string, ClipTiming> timings;
            try
            {
                timings = ClipTiming.Parse(timing.text);
            }
            catch (FormatException ex)
            {
                Debug.LogError($"[Stage] The timings of '{creature}' cannot be used: {ex.Message}");
                return null;
            }

            var clips = new Dictionary<string, AnimationClip>();
            foreach (AnimationClip clip in Resources.LoadAll<AnimationClip>(Folder + creature)) clips[PlainName(clip.name)] = clip;
            foreach (string needed in ActorClips.All)
            {
                if (clips.ContainsKey(needed) && timings.ContainsKey(needed)) continue;
                Debug.LogError($"[Stage] '{creature}' has no clip or timing called '{needed}', so the stand-in is used.");
                return null;
            }
            return new ModelBody(model, root, materials, clips, timings);
        }

        // Blender writes "Armature|idle".
        private static string PlainName(string name) => name.Substring(name.LastIndexOf('|') + 1);

        private ModelBody(GameObject model, Transform root, StageMaterials materials,
                          Dictionary<string, AnimationClip> clips, Dictionary<string, ClipTiming> timings)
        {
            _clips   = clips;
            _timings = timings;
            Skin     = ActorSkin.Revenant(materials);
            GameObject figure = Object.Instantiate(model, root, false);
            figure.name = model.name;

            Renderers = figure.GetComponentsInChildren<Renderer>();
            // Everything that could move, not only what bends the skin: the hand that holds the sword bends nothing.
            var joints = new List<Transform>(figure.GetComponentsInChildren<Transform>());
            joints.Remove(figure.transform);
            foreach (Renderer renderer in Renderers)
            {
                Dress(renderer);
                if (renderer is SkinnedMeshRenderer skinned) skinned.updateWhenOffscreen = true;
            }
            Joints = joints.ToArray();
            Chest  = Find(joints, "chest", "spine") ?? figure.transform;
            FindBlade(figure);

            var animator = figure.GetComponent<Animator>();
            if (animator == null) animator = figure.AddComponent<Animator>();
            animator.applyRootMotion = false;
            animator.cullingMode     = AnimatorCullingMode.AlwaysAnimate;
            _graph = PlayableGraph.Create(figure.name);
            _graph.SetTimeUpdateMode(DirectorUpdateMode.Manual);
            _output = AnimationPlayableOutput.Create(_graph, "Pose", animator);
            Pose(ActorClips.Idle, 0f);
        }

        private void Dress(Renderer renderer)
        {
            StageParts.Quiet(renderer);
            // The weapon is the one part that is not skinned.
            bool weapon = renderer is not SkinnedMeshRenderer;
            Material[] parts = renderer.sharedMaterials;
            for (int i = 0; i < parts.Length; i++)
            {
                parts[i] = Skin.Named(parts[i] != null ? parts[i].name : "");
                if (weapon && parts[i] == Skin.Metal) parts[i] = Skin.Blade;
            }
            renderer.sharedMaterials = parts;

            Mesh mesh = renderer is SkinnedMeshRenderer skinned ? skinned.sharedMesh : renderer.GetComponent<MeshFilter>()?.sharedMesh;
            if (mesh != null && mesh.HasVertexAttribute(VertexAttribute.Color)) return;
            // Without colours of its own every vertex counts as all ember, all edge and all loose.
            if (weapon)
            {
                Skin.Blade.SetFloat(StageMaterials.Id.Edge, PlainEdge);
                Skin.Blade.SetFloat(StageMaterials.Id.Ember, PlainEmber);
                return;
            }
            foreach (Material m in new[] { Skin.Body, Skin.Cloth, Skin.Metal }) m.SetFloat(StageMaterials.Id.Ember, PlainEmber);
            Skin.Cloth.SetFloat(StageMaterials.Id.Sway, PlainSway);
            // Armour has no cutting edge to catch the light, and is darker than the blade it carries.
            Skin.Metal.SetFloat(StageMaterials.Id.Edge, 0f);
            Skin.Metal.SetColor(StageMaterials.Id.Base, ArmourColour);
        }

        private static Transform Find(List<Transform> joints, params string[] names)
        {
            foreach (string name in names)
                foreach (Transform joint in joints)
                    if (joint.name.ToLowerInvariant().Contains(name)) return joint;
            return null;
        }

        // The sword is the one part that is not skinned: a mesh hung on the hand, longest along the blade.
        private void FindBlade(GameObject figure)
        {
            MeshFilter sword = null;
            float longest = 0f;
            foreach (MeshFilter part in figure.GetComponentsInChildren<MeshFilter>())
            {
                float size = Vector3.Scale(part.sharedMesh.bounds.size, part.transform.lossyScale).magnitude;
                if (size <= longest) continue;
                longest = size;
                sword = part;
            }
            if (sword == null)
            {
                BladeBase = BladeTip = Chest;
                return;
            }

            Bounds bounds = sword.sharedMesh.bounds;
            Vector3 e = bounds.extents;
            Vector3 along = e.x > e.y && e.x > e.z ? new Vector3(e.x, 0f, 0f) : e.y > e.z ? new Vector3(0f, e.y, 0f) : new Vector3(0f, 0f, e.z);
            Vector3 a = bounds.center + along, b = bounds.center - along;
            // The hilt is at the hand, which is where the sword's own origin or its bone lies.
            Vector3 tip = a.sqrMagnitude > b.sqrMagnitude ? a : b, hilt = tip == a ? b : a;
            BladeTip  = Marker(sword.transform, tip);
            BladeBase = Marker(sword.transform, Vector3.Lerp(hilt, tip, BladeBaseShare));
        }

        private static Transform Marker(Transform parent, Vector3 at)
        {
            var marker = new GameObject("Marker").transform;
            marker.SetParent(parent, false);
            marker.localPosition = at;
            return marker;
        }

        public bool Has(string clip) => _clips.ContainsKey(clip) && _timings.ContainsKey(clip);
        public ClipTiming Timing(string clip) => _timings[clip];

        public void Pose(string clip, float time)
        {
            if (!_playables.TryGetValue(clip, out AnimationClipPlayable playable))
            {
                playable = AnimationClipPlayable.Create(_graph, _clips[clip]);
                playable.SetApplyFootIK(false);
                _playables[clip] = playable;
            }
            if (_shown != clip)
            {
                _output.SetSourcePlayable(playable);
                _shown = clip;
            }
            playable.SetTime(time);
            _graph.Evaluate();
        }

        public void Dispose()
        {
            if (_graph.IsValid()) _graph.Destroy();
        }
    }
}
