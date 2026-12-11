using System.Collections.Generic;
using System.Linq;
using UnityEditor;
using UnityEditor.Animations;
using UnityEngine;

namespace DeadFrequency.EditorTools
{
    /// <summary>
    /// Imports and wires the CC0 art (Quaternius Zombie Apocalypse Kit, Kenney city and survival kits):
    /// URP materials, model import settings (rig, looping clips, material remaps), generated animator
    /// controllers, and helpers that fit a model inside an existing primitive so gameplay colliders and
    /// the NavMesh stay exactly as they were.
    /// </summary>
    static class ArtLibrary
    {
        public const string Root = "Assets/_Project/Art";
        const string Quaternius = Root + "/Quaternius";
        const string Generated = Root + "/Generated";

        public static string Character(string name) => $"{Quaternius}/Characters/{name}.fbx";
        public static string Env(string name) => $"{Quaternius}/Environment/{name}.fbx";
        public static string Vehicle(string name) => $"{Quaternius}/Vehicles/{name}.fbx";
        public static string Commercial(string name) => $"{Root}/Kenney/Commercial/{name}.fbx";
        public static string Suburban(string name) => $"{Root}/Kenney/Suburban/{name}.fbx";
        public static string Survival(string name) => $"{Root}/Kenney/Survival/{name}.fbx";

        static readonly string[] s_LoopClips = { "Idle", "Idle_Gun", "Walk", "Walk_Gun", "Run", "Run_Gun", "Run_Arms", "Crawl" };

        // ------------------------------------------------------------------ import setup

        public static void Configure()
        {
            System.IO.Directory.CreateDirectory(Generated);
            var atlas = TexturedMaterial("Quaternius_Atlas", $"{Quaternius}/Characters/Zombie_Atlas.png", true);

            foreach (var path in Models($"{Quaternius}/Characters")) ConfigureModel(path, atlas, true, "Atlas");
            foreach (var path in Models($"{Quaternius}/Environment").Concat(Models($"{Quaternius}/Vehicles"))) ConfigureModel(path, atlas, false, "Atlas");
            foreach (var kit in new[] { "Commercial", "Suburban", "Survival" })
            {
                var mat = TexturedMaterial($"Kenney_{kit}", $"{Root}/Kenney/{kit}/Textures/variation-a.png", false);
                foreach (var path in Models($"{Root}/Kenney/{kit}")) ConfigureModel(path, mat, false, null);
            }
            AssetDatabase.SaveAssets();
        }

        static IEnumerable<string> Models(string folder) =>
            AssetDatabase.FindAssets("t:Model", new[] { folder }).Select(AssetDatabase.GUIDToAssetPath).Where(p => p.EndsWith(".fbx"));

        static Material TexturedMaterial(string name, string texturePath, bool emissive)
        {
            string path = $"{Generated}/{name}.mat";
            var mat = AssetDatabase.LoadAssetAtPath<Material>(path);
            if (mat == null)
            {
                mat = new Material(Shader.Find("Universal Render Pipeline/Lit"));
                AssetDatabase.CreateAsset(mat, path);
            }
            var tex = AssetDatabase.LoadAssetAtPath<Texture2D>(texturePath);
            mat.SetTexture("_BaseMap", tex);
            mat.SetColor("_BaseColor", Color.white);
            mat.SetFloat("_Smoothness", 0.1f);
            mat.SetFloat("_Metallic", 0f);
            if (emissive)
            {
                // Emission on (near-black, since URP's material validation strips the _EMISSION keyword
                // from pure black), so views can flash hits through a MaterialPropertyBlock.
                mat.EnableKeyword("_EMISSION");
                mat.SetColor("_EmissionColor", new Color(0.004f, 0.004f, 0.004f));
                mat.globalIlluminationFlags = MaterialGlobalIlluminationFlags.None;
            }
            mat.enableInstancing = true;
            EditorUtility.SetDirty(mat);
            return mat;
        }

        /// <summary>Rig, clips and material remap for one FBX. <paramref name="onlyMaterial"/> null = remap every material.</summary>
        static void ConfigureModel(string path, Material material, bool animated, string onlyMaterial)
        {
            var importer = (ModelImporter)AssetImporter.GetAtPath(path);
            bool changed = false;

            var embedded = AssetDatabase.LoadAllAssetsAtPath(path).OfType<Material>().Select(m => m.name).Distinct().ToList();
            var map = importer.GetExternalObjectMap();
            foreach (var name in embedded)
            {
                if (onlyMaterial != null && name != onlyMaterial) continue;
                var id = new AssetImporter.SourceAssetIdentifier(typeof(Material), name);
                if (map.TryGetValue(id, out var existing) && existing == material) continue;
                importer.AddRemap(id, material);
                changed = true;
            }

            if (animated)
            {
                if (importer.animationType != ModelImporterAnimationType.Generic)
                {
                    importer.animationType = ModelImporterAnimationType.Generic;
                    importer.avatarSetup = ModelImporterAvatarSetup.CreateFromThisModel;
                    changed = true;
                }
                var clips = importer.defaultClipAnimations;
                foreach (var c in clips)
                {
                    c.name = c.takeName.Contains("|") ? c.takeName.Substring(c.takeName.LastIndexOf('|') + 1) : c.takeName;
                    c.loopTime = s_LoopClips.Contains(c.name);
                    c.lockRootPositionXZ = true;
                    c.keepOriginalPositionXZ = true;
                    c.lockRootHeightY = true;
                    c.keepOriginalPositionY = true;
                }
                if (importer.clipAnimations.Length != clips.Length) { importer.clipAnimations = clips; changed = true; }
            }
            else if (importer.importAnimation || importer.animationType != ModelImporterAnimationType.None)
            {
                importer.importAnimation = false;
                importer.animationType = ModelImporterAnimationType.None;
                changed = true;
            }

            if (importer.importCameras || importer.importLights)
            {
                importer.importCameras = false;
                importer.importLights = false;
                changed = true;
            }
            if (changed) importer.SaveAndReimport();
        }

        // ------------------------------------------------------------------ animators

        public static AnimationClip Clip(string modelPath, string clip, string fallback = "Idle")
        {
            var clips = AssetDatabase.LoadAllAssetsAtPath(modelPath).OfType<AnimationClip>().Where(c => !c.name.StartsWith("__preview")).ToList();
            return clips.FirstOrDefault(c => c.name == clip) ?? clips.FirstOrDefault(c => c.name == fallback);
        }

        /// <summary>
        /// Locomotion blend (Speed: idle → move clip) plus an optional Down state (Death pose, holds its last
        /// frame) entered while the Down bool is true.
        /// </summary>
        public static AnimatorController Controller(string name, string modelPath, string idle, string move, float moveSpeed, bool withDown)
        {
            string path = $"{Generated}/{name}.controller";
            if (System.IO.File.Exists(path))
            {
                // Avoid AssetDatabase.DeleteAsset (it can prompt); remove the files and let the import forget it.
                System.IO.File.Delete(path);
                System.IO.File.Delete(path + ".meta");
                AssetDatabase.Refresh();
            }
            var controller = AnimatorController.CreateAnimatorControllerAtPath(path);
            controller.AddParameter("Speed", AnimatorControllerParameterType.Float);
            if (withDown) controller.AddParameter("Down", AnimatorControllerParameterType.Bool);

            var sm = controller.layers[0].stateMachine;
            var locomotion = controller.CreateBlendTreeInController("Locomotion", out var tree, 0);
            tree.blendParameter = "Speed";
            tree.useAutomaticThresholds = false;
            tree.AddChild(Clip(modelPath, idle), 0f);
            tree.AddChild(Clip(modelPath, move, "Walk"), moveSpeed);
            sm.defaultState = locomotion;

            if (withDown)
            {
                var down = sm.AddState("Down");
                down.motion = Clip(modelPath, "Death");
                var toDown = sm.AddAnyStateTransition(down);
                toDown.AddCondition(AnimatorConditionMode.If, 0f, "Down");
                toDown.duration = 0.1f;
                toDown.canTransitionToSelf = false;
                var up = down.AddTransition(locomotion);
                up.AddCondition(AnimatorConditionMode.IfNot, 0f, "Down");
                up.duration = 0.25f;
            }
            EditorUtility.SetDirty(controller);
            return controller;
        }

        // ------------------------------------------------------------------ instancing

        public static GameObject Spawn(string modelPath, Transform parent)
        {
            var asset = AssetDatabase.LoadAssetAtPath<GameObject>(modelPath);
            if (asset == null)
            {
                Debug.LogWarning($"[Art] Missing model {modelPath}");
                return null;
            }
            var go = (GameObject)PrefabUtility.InstantiatePrefab(asset, parent);
            foreach (var r in go.GetComponentsInChildren<Renderer>(true))
            {
                r.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.On;
                r.receiveShadows = true;
            }
            return go;
        }

        /// <summary>World-space bounds of all renderers under <paramref name="go"/>.</summary>
        public static Bounds RenderBounds(GameObject go)
        {
            // Only what is actually shown: hidden bundled weapons must not inflate the size.
            var renderers = go.GetComponentsInChildren<Renderer>(false);
            if (renderers.Length == 0) return new Bounds(go.transform.position, Vector3.zero);
            var b = renderers[0].bounds;
            foreach (var r in renderers) b.Encapsulate(r.bounds);
            return b;
        }

        /// <summary>Animated character, scaled to <paramref name="height"/> metres, feet at the parent's origin.</summary>
        /// <summary>Weapon meshes bundled inside every Quaternius survivor; all but the chosen one are hidden.</summary>
        static readonly string[] s_BundledWeapons = { "Axe", "Guitar", "Knife", "Pistol", "Rifle", "Shotgun", "SMG", "Spear", "WoodenBat_Barbed", "WoodenBat_Saw" };

        public static GameObject Character(string modelPath, Transform parent, float height, RuntimeAnimatorController controller, string weapon = null)
        {
            var go = Spawn(modelPath, parent);
            if (go == null) return null;
            foreach (var r in go.GetComponentsInChildren<Renderer>(true))
                if (System.Array.IndexOf(s_BundledWeapons, r.name) >= 0 && r.name != weapon) r.gameObject.SetActive(false);
            go.transform.localPosition = Vector3.zero;
            var b = RenderBounds(go);
            float scale = height / Mathf.Max(0.01f, b.size.y);
            go.transform.localScale *= scale;
            b = RenderBounds(go);
            go.transform.position += Vector3.up * (parent.position.y - b.min.y);

            if (!go.TryGetComponent(out Animator animator)) animator = go.AddComponent<Animator>();
            animator.runtimeAnimatorController = controller;
            animator.applyRootMotion = false;
            animator.cullingMode = AnimatorCullingMode.CullUpdateTransforms;
            foreach (var smr in go.GetComponentsInChildren<SkinnedMeshRenderer>(true))
            {
                smr.updateWhenOffscreen = false;
                smr.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.On;
            }
            return go;
        }

        /// <summary>
        /// Replaces the look of a primitive with a model: the model is fitted to the primitive's footprint
        /// (rotated 90° if that matches the long axis better), stands on its base, and the primitive's
        /// renderer is hidden while its collider keeps doing the gameplay work.
        /// </summary>
        public static GameObject Dress(GameObject primitive, string modelPath, float yawOffset = 0f, float heightScale = 1f, bool fitHeight = false)
        {
            if (primitive == null) return null;
            var t = primitive.transform;
            var go = Spawn(modelPath, t.parent);
            if (go == null) return null;
            go.name = primitive.name + "_Model";

            Vector3 size = Vector3.Scale(t.localScale, Vector3.one); // primitives are unit cubes scaled to size
            Vector3 basePos = t.localPosition - new Vector3(0f, size.y * 0.5f, 0f);
            // Keep the FBX root's own rotation (Blender exports often carry -90° X) and add the yaw on top.
            var native = go.transform.localRotation;
            go.transform.rotation = native; // world-upright, no parent yaw, for an axis-aligned measurement
            go.transform.localPosition = basePos;

            // Measure the model upright, before yawing it into place.
            var b = RenderBounds(go);
            go.transform.localRotation = t.localRotation * Quaternion.Euler(0f, yawOffset, 0f) * native;
            Vector3 m = b.size;
            if ((size.x > size.z) != (m.x > m.z))
            {
                go.transform.localRotation = t.localRotation * Quaternion.Euler(0f, yawOffset + 90f, 0f) * native;
                m = new Vector3(m.z, m.y, m.x);
            }
            float scale = Mathf.Min(size.x / Mathf.Max(m.x, 0.01f), size.z / Mathf.Max(m.z, 0.01f));
            if (fitHeight) scale = Mathf.Min(scale, size.y / Mathf.Max(m.y, 0.01f));
            // Multiply into the FBX root's own scale (Quaternius roots are 100x for centimetre units).
            go.transform.localScale = Vector3.Scale(go.transform.localScale, new Vector3(scale, scale * heightScale, scale));

            // Centre on the primitive and sit on the ground.
            b = RenderBounds(go);
            Vector3 worldBase = t.parent != null ? t.parent.TransformPoint(basePos) : basePos;
            go.transform.position += new Vector3(worldBase.x - b.center.x, worldBase.y - b.min.y, worldBase.z - b.center.z);

            if (primitive.TryGetComponent(out Renderer r)) r.enabled = false;
            foreach (Transform child in t) if (child.TryGetComponent(out Renderer cr)) cr.enabled = false;
            return go;
        }

        /// <summary>Decoration model (no collider) at a position, uniform scale, optional yaw.</summary>
        public static GameObject Prop(string modelPath, Transform parent, Vector3 localPosition, float yaw = 0f, float scale = 1f)
        {
            var go = Spawn(modelPath, parent);
            if (go == null) return null;
            go.transform.localPosition = localPosition;
            go.transform.localRotation = Quaternion.Euler(0f, yaw, 0f) * go.transform.localRotation; // keep the FBX root rotation
            go.transform.localScale *= scale;
            var b = RenderBounds(go);
            go.transform.position += Vector3.up * ((parent != null ? parent.TransformPoint(localPosition).y : localPosition.y) - b.min.y);
            return go;
        }

        /// <summary>Decoration model scaled so it is <paramref name="height"/> metres tall.</summary>
        public static GameObject PropToHeight(string modelPath, Transform parent, Vector3 localPosition, float height, float yaw = 0f)
        {
            var go = Prop(modelPath, parent, localPosition, yaw);
            if (go == null) return null;
            var b = RenderBounds(go);
            go.transform.localScale *= height / Mathf.Max(0.01f, b.size.y);
            b = RenderBounds(go);
            go.transform.position += Vector3.up * ((parent != null ? parent.TransformPoint(localPosition).y : localPosition.y) - b.min.y);
            return go;
        }

        /// <summary>Uniform scale that makes the model <paramref name="width"/> metres across its widest side.</summary>
        public static float WidthScale(string modelPath, float width)
        {
            var go = Spawn(modelPath, null);
            if (go == null) return 1f;
            var b = RenderBounds(go);
            Object.DestroyImmediate(go);
            return width / Mathf.Max(0.01f, Mathf.Max(b.size.x, b.size.z));
        }
    }
}
