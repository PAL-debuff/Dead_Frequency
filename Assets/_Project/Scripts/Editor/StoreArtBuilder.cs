using System.IO;
using System.Linq;
using TMPro;
using UnityEditor;
using UnityEditor.Build;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.Rendering.Universal;
using UnityEngine.UI;

namespace DeadFrequency.EditorTools
{
    /// <summary>
    /// Renders the store art from the game's own models: the app icon (1024 and 512 for Google Play), set as
    /// the player icon, and the 1024x500 Play Store feature graphic from the main-menu street scene.
    /// Output goes to Assets/_Project/Art/Store.
    /// </summary>
    public static class StoreArtBuilder
    {
        const string Folder = ArtLibrary.Root + "/Store";
        static readonly Color Orange = new Color(1f, 0.478f, 0.102f);
        static readonly Color Night = new Color(0.07f, 0.075f, 0.09f);

        [MenuItem("Dead Frequency/Build/Store Art (icon + feature graphic)", priority = 130)]
        public static void BuildAll()
        {
            Directory.CreateDirectory(Folder);
            BuildIcon();
            BuildFeatureGraphic();
            AssetDatabase.Refresh();
            ApplyIcon();
        }

        // ------------------------------------------------------------------ icon

        public static void BuildIcon()
        {
            var scene = EditorSceneManager.NewPreviewScene();
            try
            {
                var light = new GameObject("Key").AddComponent<Light>();
                light.type = LightType.Directional;
                light.intensity = 1.4f;
                light.transform.rotation = Quaternion.Euler(25f, 150f, 0f);
                var rim = new GameObject("Rim").AddComponent<Light>();
                rim.type = LightType.Directional;
                rim.color = Orange;
                rim.intensity = 1.6f;
                rim.transform.rotation = Quaternion.Euler(10f, -30f, 0f);
                SceneManager(scene, light.gameObject, rim.gameObject);

                // The zombie, posed mid-lunge and framed on its head and shoulders.
                var holder = new GameObject("Zombie").transform;
                SceneManager(scene, holder.gameObject);
                // Normalised to 1.8 m like in game, so the framing below is in known units.
                var model = ArtLibrary.Character(ArtLibrary.Character("Zombie_Basic"), holder, 1.8f, null);
                SceneManager(scene, model);
                var clip = ArtLibrary.Clip(ArtLibrary.Character("Zombie_Basic"), "Idle_Attack", "Idle");
                if (clip != null) clip.SampleAnimation(model, clip.length * 0.25f);
                holder.rotation = Quaternion.Euler(0f, 200f, 0f);
                // Skinned bounds are stale in edit mode: bake the posed mesh and measure the real geometry.
                var b = PosedBounds(model);
                // Size from the posed mesh, centre on the head bone (the bounds centre drifts with outstretched arms).
                var headBone = model.GetComponentsInChildren<Transform>().FirstOrDefault(t => t.name == "Head");
                Vector3 head = headBone != null ? headBone.position + Vector3.up * b.size.y * 0.06f
                                                : new Vector3(b.center.x, b.max.y - b.size.y * 0.2f, b.center.z);
                float frame = b.size.y * 0.82f; // head, shoulders and reaching hands

                var cam = MakeCamera(scene, Night);
                cam.fieldOfView = 34f;
                float distance = frame * 0.5f / Mathf.Tan(cam.fieldOfView * 0.5f * Mathf.Deg2Rad);
                Vector3 dir = (holder.forward + holder.right * 0.25f + Vector3.up * 0.12f).normalized;
                cam.transform.position = head + dir * distance;
                cam.transform.LookAt(head - Vector3.up * frame * 0.08f);
                cam.farClipPlane = distance * 4f;
                cam.nearClipPlane = distance * 0.02f;

                var tex = Render(cam, 1024, 1024, true);
                PaintIconOverlay(tex);
                Save(tex, "icon_1024.png");
                Save(Downscale(tex, 512), "icon_512_playstore.png");
                Object.DestroyImmediate(tex);
            }
            finally
            {
                EditorSceneManager.ClosePreviewScene(scene);
            }
        }

        /// <summary>World bounds of a character's current (sampled) pose, from baked skinned meshes.</summary>
        static Bounds PosedBounds(GameObject model)
        {
            bool any = false;
            var bounds = new Bounds();
            foreach (var smr in model.GetComponentsInChildren<SkinnedMeshRenderer>())
            {
                var baked = new UnityEngine.Mesh();
                smr.BakeMesh(baked, true); // (measured: with useScale + TransformPoint the result is in metres)
                foreach (var v in baked.vertices)
                {
                    Vector3 w = smr.transform.TransformPoint(v);
                    if (!any) { bounds = new Bounds(w, Vector3.zero); any = true; }
                    else bounds.Encapsulate(w);
                }
                Object.DestroyImmediate(baked);
            }
            return any ? bounds : new Bounds(model.transform.position + Vector3.up, Vector3.one * 2f);
        }

        static void SceneManager(UnityEngine.SceneManagement.Scene scene, params GameObject[] objects)
        {
            foreach (var go in objects)
                if (go.transform.parent == null) UnityEngine.SceneManagement.SceneManager.MoveGameObjectToScene(go, scene);
        }

        /// <summary>Orange disc behind the subject, radio-wave arcs, and a soft vignette, painted onto the render.</summary>
        static void PaintIconOverlay(Texture2D tex)
        {
            int n = tex.width;
            var px = tex.GetPixels();
            Vector2 c = new Vector2(n * 0.5f, n * 0.47f);
            Vector2 waveCentre = new Vector2(n * 0.78f, n * 0.80f);
            for (int y = 0; y < n; y++)
            for (int x = 0; x < n; x++)
            {
                int i = y * n + x;
                var p = new Vector2(x, y);
                Color src = px[i];
                bool background = src.a < 0.5f;

                Color col = background ? Night : src;
                if (background)
                {
                    float d = Vector2.Distance(p, c) / n;
                    col = Color.Lerp(Orange, Night, Mathf.SmoothStep(0.30f, 0.42f, d));
                    // Radio-wave arcs in the top-right corner.
                    float r = Vector2.Distance(p, waveCentre) / n;
                    float angle = Mathf.Atan2(p.y - waveCentre.y, p.x - waveCentre.x) * Mathf.Rad2Deg;
                    if (angle > -20f && angle < 110f)
                        for (int k = 0; k < 3; k++)
                        {
                            float ring = 0.06f + k * 0.055f;
                            if (Mathf.Abs(r - ring) < 0.011f) col = Color.Lerp(col, Color.white, 0.9f);
                        }
                }
                // Vignette.
                float v = Vector2.Distance(p, new Vector2(n * 0.5f, n * 0.5f)) / (n * 0.72f);
                col = Color.Lerp(col, col * 0.55f, Mathf.Clamp01((v - 0.6f) * 2f));
                col.a = 1f;
                px[i] = col;
            }
            tex.SetPixels(px);
            tex.Apply();
        }

        // ------------------------------------------------------------------ feature graphic

        public static void BuildFeatureGraphic()
        {
            var setup = EditorSceneManager.GetSceneManagerSetup();
            var scene = EditorSceneManager.OpenScene("Assets/_Project/Scenes/MainMenu.unity", OpenSceneMode.Single);
            try
            {
                // Pose the actors (animations don't play in edit mode).
                var diorama = Object.FindAnyObjectByType<View.MenuDiorama>();
                var so = new SerializedObject(diorama);
                PoseAll(so.FindProperty("m_Walkers"), "Walk", 0.1f);
                PoseAll(so.FindProperty("m_Survivors"), "Idle_Gun", 0.2f);
                var cam = (Camera)so.FindProperty("m_Camera").objectReferenceValue;

                // Title over a dark gradient on the left, like the menu.
                var canvasGo = new GameObject("FeatureCanvas", typeof(Canvas), typeof(CanvasScaler));
                var canvas = canvasGo.GetComponent<Canvas>();
                canvas.renderMode = RenderMode.ScreenSpaceCamera;
                canvas.worldCamera = cam;
                canvas.planeDistance = 1f;
                var scaler = canvasGo.GetComponent<CanvasScaler>();
                scaler.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize;
                scaler.referenceResolution = new Vector2(1024f, 500f);
                var fade = new GameObject("Fade", typeof(RectTransform), typeof(Image)).GetComponent<Image>();
                fade.transform.SetParent(canvas.transform, false);
                fade.sprite = HorizontalFadeSprite();
                fade.color = new Color(0.04f, 0.045f, 0.055f, 0.95f);
                var fr = fade.rectTransform;
                fr.anchorMin = Vector2.zero; fr.anchorMax = new Vector2(0.7f, 1f); fr.offsetMin = fr.offsetMax = Vector2.zero;
                var title = Text(canvas.transform, "DEAD\n<color=#FF7A1A>FREQUENCY</color>", 76, new Vector2(56f, 40f), new Vector2(600f, 200f));
                title.lineSpacing = -20f;
                Text(canvas.transform, "CO-OP ZOMBIE SURVIVAL  ·  1-4 PLAYERS", 20, new Vector2(60f, -92f), new Vector2(600f, 40f)).color = new Color(0.85f, 0.83f, 0.8f);

                var tex = Render(cam, 1024, 500, false);
                Save(tex, "feature_graphic_1024x500.png");
                Object.DestroyImmediate(tex);
            }
            finally
            {
                // Throw away the posing and the canvas: reload the saved scene.
                EditorSceneManager.OpenScene("Assets/_Project/Scenes/MainMenu.unity", OpenSceneMode.Single);
                if (setup != null && setup.Length > 0) EditorSceneManager.RestoreSceneManagerSetup(setup);
            }
        }

        static void PoseAll(SerializedProperty animators, string clipName, float phase)
        {
            for (int i = 0; i < animators.arraySize; i++)
            {
                var animator = animators.GetArrayElementAtIndex(i).objectReferenceValue as Animator;
                if (animator == null) continue;
                var clips = animator.runtimeAnimatorController.animationClips;
                var clip = clips.FirstOrDefault(c => c.name == clipName) ?? clips.FirstOrDefault(c => c.name == "Walk") ?? clips.FirstOrDefault();
                if (clip != null) clip.SampleAnimation(animator.gameObject, clip.length * ((phase + i * 0.23f) % 1f));
            }
        }

        static TextMeshProUGUI Text(Transform parent, string text, float size, Vector2 pos, Vector2 box)
        {
            var go = new GameObject("Text", typeof(RectTransform));
            go.transform.SetParent(parent, false);
            var t = go.AddComponent<TextMeshProUGUI>();
            t.text = text;
            t.fontSize = size;
            t.fontStyle = FontStyles.Bold;
            t.alignment = TextAlignmentOptions.Left;
            t.textWrappingMode = TextWrappingModes.NoWrap;
            t.color = new Color(0.93f, 0.91f, 0.88f);
            var rt = t.rectTransform;
            rt.anchorMin = rt.anchorMax = new Vector2(0f, 0.5f);
            rt.pivot = new Vector2(0f, 0.5f);
            rt.anchoredPosition = pos;
            rt.sizeDelta = box;
            return t;
        }

        static Sprite HorizontalFadeSprite()
        {
            const int w = 256;
            var tex = new Texture2D(w, 1, TextureFormat.RGBA32, false) { wrapMode = TextureWrapMode.Clamp };
            for (int i = 0; i < w; i++) tex.SetPixel(i, 0, new Color(1f, 1f, 1f, 1f - Mathf.SmoothStep(0f, 1f, i / (w - 1f))));
            tex.Apply();
            return Sprite.Create(tex, new Rect(0, 0, w, 1), new Vector2(0.5f, 0.5f));
        }

        // ------------------------------------------------------------------ helpers

        static Camera MakeCamera(UnityEngine.SceneManagement.Scene scene, Color background)
        {
            var go = new GameObject("StoreCamera");
            UnityEngine.SceneManagement.SceneManager.MoveGameObjectToScene(go, scene);
            var cam = go.AddComponent<Camera>();
            cam.scene = scene;
            cam.clearFlags = CameraClearFlags.SolidColor;
            cam.backgroundColor = new Color(background.r, background.g, background.b, 0f); // alpha 0 marks "background" for the overlay
            cam.nearClipPlane = 0.01f;
            cam.farClipPlane = 50f;
            var data = go.AddComponent<UniversalAdditionalCameraData>();
            data.renderPostProcessing = false;
            return cam;
        }

        static Texture2D Render(Camera cam, int width, int height, bool keepAlpha)
        {
            var rt = new RenderTexture(width, height, 24, RenderTextureFormat.ARGB32) { antiAliasing = 8 };
            var previous = cam.targetTexture;
            float previousAspect = cam.aspect;
            cam.targetTexture = rt;
            cam.aspect = width / (float)height;
            cam.Render();
            RenderTexture.active = rt;
            var tex = new Texture2D(width, height, TextureFormat.RGBA32, false);
            tex.ReadPixels(new Rect(0, 0, width, height), 0, 0);
            tex.Apply();
            RenderTexture.active = null;
            cam.targetTexture = previous;
            cam.aspect = previousAspect;
            rt.Release();
            Object.DestroyImmediate(rt);
            if (!keepAlpha)
            {
                var px = tex.GetPixels();
                for (int i = 0; i < px.Length; i++) px[i].a = 1f;
                tex.SetPixels(px);
                tex.Apply();
            }
            return tex;
        }

        static Texture2D Downscale(Texture2D src, int size)
        {
            var rt = RenderTexture.GetTemporary(size, size, 0, RenderTextureFormat.ARGB32);
            Graphics.Blit(src, rt);
            RenderTexture.active = rt;
            var tex = new Texture2D(size, size, TextureFormat.RGBA32, false);
            tex.ReadPixels(new Rect(0, 0, size, size), 0, 0);
            tex.Apply();
            RenderTexture.active = null;
            RenderTexture.ReleaseTemporary(rt);
            return tex;
        }

        static void Save(Texture2D tex, string file)
        {
            File.WriteAllBytes(Path.Combine(Folder, file), tex.EncodeToPNG());
            Debug.Log($"[Store] Wrote {Folder}/{file}");
        }

        /// <summary>The 1024 icon becomes the app icon on every platform (Android legacy and round icons included).</summary>
        public static void ApplyIcon()
        {
            string path = $"{Folder}/icon_1024.png";
            AssetDatabase.ImportAsset(path, ImportAssetOptions.ForceSynchronousImport);
            if (AssetImporter.GetAtPath(path) is TextureImporter importer)
            {
                importer.textureType = TextureImporterType.Default;
                importer.mipmapEnabled = false;
                importer.textureCompression = TextureImporterCompression.Uncompressed;
                importer.SaveAndReimport();
            }
            var icon = AssetDatabase.LoadAssetAtPath<Texture2D>(path);
            PlayerSettings.SetIcons(NamedBuildTarget.Unknown, new[] { icon }, IconKind.Any);
            Debug.Log("[Store] App icon set");
        }
    }
}
