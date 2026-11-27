using System.Collections.Generic;
using DeadFrequency.Controller;
using DeadFrequency.Controller.Player;
using DeadFrequency.Core;
using DeadFrequency.Network;
using DeadFrequency.UI;
using DeadFrequency.View;
using TMPro;
using Unity.Netcode;
using Unity.Netcode.Transports.UTP;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.Rendering;

namespace DeadFrequency.EditorTools
{
    /// <summary>
    /// Generates the project's prefabs, materials and scenes from code (menu: Dead Frequency).
    /// Rebuilding is repeatable, so the whole setup is reviewable in git and can be recreated on any
    /// machine. Placeholder primitives are swapped for real art later without touching gameplay code.
    /// </summary>
    public static class ProjectBuilder
    {
        const string Root = "Assets/_Project";
        const string PrefabFolder = Root + "/Prefabs";
        const string MaterialFolder = Root + "/Materials";
        const string SceneFolder = Root + "/Scenes";
        const string NetworkPrefabListPath = "Assets/DefaultNetworkPrefabs.asset";

        public const string MainMenuScenePath = SceneFolder + "/MainMenu.unity";
        public const string LobbyScenePath = SceneFolder + "/Lobby.unity";
        public const string GameScenePath = SceneFolder + "/Game.unity";

        static readonly Dictionary<string, Material> s_Materials = new();

        [MenuItem("Dead Frequency/Rebuild Generated Content")]
        public static void BuildAll()
        {
            ConfigureLayers();

            var player = BuildPlayerPrefab();
            var lobby = BuildControllerPrefab<LobbyController>("LobbyController", null);
            var flow = BuildControllerPrefab<GameFlowController>("GameFlowController", c => Set(c, "m_PlayerPrefab", player));
            RegisterNetworkPrefabs(player, lobby, flow);

            BuildMainMenuScene(lobby, flow);
            BuildLobbyScene();
            BuildGameScene();

            ConfigureBuildSettings();
            ConfigurePlayerSettings();
            AssetDatabase.SaveAssets();

            EditorSceneManager.OpenScene(MainMenuScenePath);
            PlayModeStartScene.Apply();
            Debug.Log("[Dead Frequency] Generated content rebuilt.");
        }

        // ------------------------------------------------------------------ project settings

        static void ConfigureLayers()
        {
            var tagManager = new SerializedObject(AssetDatabase.LoadAllAssetsAtPath("ProjectSettings/TagManager.asset")[0]);
            var layers = tagManager.FindProperty("layers");
            layers.GetArrayElementAtIndex(GameConstants.Layers.Ground).stringValue = "Ground";
            layers.GetArrayElementAtIndex(GameConstants.Layers.Obstacle).stringValue = "Obstacle";
            layers.GetArrayElementAtIndex(GameConstants.Layers.Player).stringValue = "Player";
            layers.GetArrayElementAtIndex(GameConstants.Layers.Zombie).stringValue = "Zombie";
            layers.GetArrayElementAtIndex(GameConstants.Layers.Item).stringValue = "Item";
            tagManager.ApplyModifiedPropertiesWithoutUndo();
        }

        static void ConfigureBuildSettings()
        {
            EditorBuildSettings.scenes = new[]
            {
                new EditorBuildSettingsScene(MainMenuScenePath, true),
                new EditorBuildSettingsScene(LobbyScenePath, true),
                new EditorBuildSettingsScene(GameScenePath, true),
            };
        }

        static void ConfigurePlayerSettings()
        {
            PlayerSettings.productName = "Dead Frequency";
            PlayerSettings.companyName = "CMD3833";
            PlayerSettings.runInBackground = true; // essential: unfocused instances must keep networking
            PlayerSettings.visibleInBackground = true;
            PlayerSettings.defaultScreenWidth = 1920;
            PlayerSettings.defaultScreenHeight = 1080;
            PlayerSettings.fullScreenMode = FullScreenMode.FullScreenWindow;
            PlayerSettings.resizableWindow = true;
            PlayerSettings.forceSingleInstance = false;
        }

        // ------------------------------------------------------------------ materials

        static Material Mat(string name, Color color, float smoothness = 0.15f, Color? emission = null)
        {
            if (s_Materials.TryGetValue(name, out var cached) && cached != null) return cached;

            string path = $"{MaterialFolder}/{name}.mat";
            var mat = AssetDatabase.LoadAssetAtPath<Material>(path);
            if (mat == null)
            {
                mat = new Material(Shader.Find("Universal Render Pipeline/Lit"));
                AssetDatabase.CreateAsset(mat, path);
            }

            mat.SetColor("_BaseColor", color);
            mat.SetFloat("_Smoothness", smoothness);
            if (emission.HasValue)
            {
                mat.EnableKeyword("_EMISSION");
                mat.SetColor("_EmissionColor", emission.Value);
                mat.globalIlluminationFlags = MaterialGlobalIlluminationFlags.RealtimeEmissive;
            }
            else
            {
                mat.DisableKeyword("_EMISSION");
            }

            EditorUtility.SetDirty(mat);
            s_Materials[name] = mat;
            return mat;
        }

        // ------------------------------------------------------------------ prefabs

        static NetworkObject BuildPlayerPrefab()
        {
            var root = new GameObject("Player") { layer = GameConstants.Layers.Player };
            var controller = root.AddComponent<CharacterController>();
            controller.center = new Vector3(0f, 0.9f, 0f);
            controller.height = 1.8f;
            controller.radius = 0.4f;
            controller.skinWidth = 0.05f;
            controller.stepOffset = 0.3f;
            controller.minMoveDistance = 0f;

            root.AddComponent<NetworkObject>();
            root.AddComponent<PlayerInputReader>();
            var identity = root.AddComponent<PlayerIdentity>();
            var movement = root.AddComponent<PlayerMovementController>();

            var visual = new GameObject("Visual").transform;
            visual.SetParent(root.transform, false);
            var body = new GameObject("Body").transform;
            body.SetParent(visual, false);

            var torso = Prim(PrimitiveType.Capsule, "Torso", body, new Vector3(0f, 0.9f, 0f), new Vector3(0.8f, 0.9f, 0.8f), Mat("PlayerBody", Color.white), false);
            Prim(PrimitiveType.Cube, "Visor", body, new Vector3(0f, 1.45f, 0.33f), new Vector3(0.5f, 0.14f, 0.16f), Mat("Visor", GameColors.Hex(0x1A1C1F), 0.8f, GameColors.Hex(0x2A6A80)), false);
            Prim(PrimitiveType.Cube, "Backpack", body, new Vector3(0f, 1.05f, -0.38f), new Vector3(0.55f, 0.6f, 0.25f), Mat("Backpack", GameColors.Hex(0x3B3F2E)), false);
            Prim(PrimitiveType.Cube, "Gun", body, new Vector3(0.36f, 1.0f, 0.45f), new Vector3(0.12f, 0.14f, 0.65f), Mat("Gunmetal", GameColors.Hex(0x222428), 0.6f), false);
            var ring = Prim(PrimitiveType.Cylinder, "Ring", visual, new Vector3(0f, 0.03f, 0f), new Vector3(1.4f, 0.015f, 1.4f), Mat("PlayerRing", Color.white, 0.2f, Color.white), false);

            var tagGo = new GameObject("NameTag");
            tagGo.transform.SetParent(visual, false);
            tagGo.transform.localPosition = new Vector3(0f, 2.55f, 0f);
            var tag = tagGo.AddComponent<TextMeshPro>();
            tag.text = "Survivor";
            tag.fontSize = 5f;
            tag.fontStyle = FontStyles.Bold;
            tag.alignment = TextAlignmentOptions.Center;
            tag.rectTransform.sizeDelta = new Vector2(8f, 1.5f);
            tagGo.AddComponent<Billboard>();

            var view = visual.gameObject.AddComponent<PlayerVisual>();
            Set(view, "m_Identity", identity);
            Set(view, "m_BodyPivot", body);
            Set(view, "m_BodyRenderer", torso.GetComponent<Renderer>());
            Set(view, "m_RingRenderer", ring.GetComponent<Renderer>());
            Set(view, "m_NameTag", tag);
            Set(movement, "m_VisualRoot", visual);
            Set(identity, "m_CameraTarget", visual);

            return SavePrefab(root, "Player").GetComponent<NetworkObject>();
        }

        static NetworkObject BuildControllerPrefab<T>(string name, System.Action<T> configure) where T : Component
        {
            var go = new GameObject(name);
            go.AddComponent<NetworkObject>();
            var component = go.AddComponent<T>();
            configure?.Invoke(component);
            return SavePrefab(go, name).GetComponent<NetworkObject>();
        }

        static GameObject SavePrefab(GameObject instance, string name)
        {
            string path = $"{PrefabFolder}/{name}.prefab";
            var prefab = PrefabUtility.SaveAsPrefabAsset(instance, path);
            Object.DestroyImmediate(instance);
            return prefab;
        }

        static void RegisterNetworkPrefabs(params NetworkObject[] prefabs)
        {
            var list = AssetDatabase.LoadAssetAtPath<NetworkPrefabsList>(NetworkPrefabListPath);
            if (list == null)
            {
                list = ScriptableObject.CreateInstance<NetworkPrefabsList>();
                AssetDatabase.CreateAsset(list, NetworkPrefabListPath);
            }
            foreach (var p in prefabs)
                if (!list.Contains(p.gameObject)) list.Add(new NetworkPrefab { Prefab = p.gameObject });
            EditorUtility.SetDirty(list);
        }

        // ------------------------------------------------------------------ scenes

        static void BuildMainMenuScene(NetworkObject lobbyPrefab, NetworkObject flowPrefab)
        {
            var scene = EditorSceneManager.NewScene(NewSceneSetup.EmptyScene, NewSceneMode.Single);
            CreateUiCamera();

            var netGo = new GameObject("NetworkManager");
            var net = netGo.AddComponent<NetworkManager>();
            var transport = netGo.AddComponent<UnityTransport>();
            net.NetworkConfig ??= new NetworkConfig();
            net.NetworkConfig.NetworkTransport = transport;
            net.NetworkConfig.TickRate = GameConstants.TickRate;
            net.NetworkConfig.ConnectionApproval = true;
            net.NetworkConfig.EnableSceneManagement = true;
            net.NetworkConfig.ClientConnectionBufferTimeout = 10;
            net.NetworkConfig.PlayerPrefab = null;
            net.NetworkConfig.Prefabs.NetworkPrefabsLists.Clear();
            net.NetworkConfig.Prefabs.NetworkPrefabsLists.Add(AssetDatabase.LoadAssetAtPath<NetworkPrefabsList>(NetworkPrefabListPath));

            netGo.AddComponent<ConnectionManager>();
            var director = netGo.AddComponent<NetworkSceneDirector>();
            Set(director, "m_LobbyControllerPrefab", lobbyPrefab);
            Set(director, "m_GameFlowPrefab", flowPrefab);

            new GameObject("MainMenu").AddComponent<MainMenuView>();
            EditorSceneManager.SaveScene(scene, MainMenuScenePath);
        }

        static void BuildLobbyScene()
        {
            var scene = EditorSceneManager.NewScene(NewSceneSetup.EmptyScene, NewSceneMode.Single);
            CreateUiCamera();
            new GameObject("Lobby").AddComponent<LobbyView>();
            EditorSceneManager.SaveScene(scene, LobbyScenePath);
        }

        static void CreateUiCamera()
        {
            var cam = new GameObject("Main Camera") { tag = "MainCamera" }.AddComponent<Camera>();
            cam.clearFlags = CameraClearFlags.SolidColor;
            cam.backgroundColor = GameColors.Background;
        }

        static void BuildGameScene()
        {
            var scene = EditorSceneManager.NewScene(NewSceneSetup.EmptyScene, NewSceneMode.Single);

            // Dusk lighting: warm low sun, cool ambient.
            var sun = new GameObject("Sun").AddComponent<Light>();
            sun.type = LightType.Directional;
            sun.color = new Color(1f, 0.84f, 0.68f);
            sun.intensity = 1.25f;
            sun.shadows = LightShadows.Soft;
            sun.transform.rotation = Quaternion.Euler(48f, -35f, 0f);
            RenderSettings.ambientMode = AmbientMode.Trilight;
            RenderSettings.ambientSkyColor = new Color(0.42f, 0.45f, 0.55f);
            RenderSettings.ambientEquatorColor = new Color(0.33f, 0.31f, 0.30f);
            RenderSettings.ambientGroundColor = new Color(0.16f, 0.15f, 0.14f);
            RenderSettings.fog = true;
            RenderSettings.fogMode = FogMode.Linear;
            RenderSettings.fogColor = new Color(0.12f, 0.11f, 0.12f);
            RenderSettings.fogStartDistance = 45f;
            RenderSettings.fogEndDistance = 140f;

            var camGo = new GameObject("Main Camera") { tag = "MainCamera" };
            var cam = camGo.AddComponent<Camera>();
            cam.clearFlags = CameraClearFlags.SolidColor;
            cam.backgroundColor = new Color(0.12f, 0.11f, 0.12f);
            cam.fieldOfView = 40f;
            cam.farClipPlane = 300f;
            camGo.AddComponent<AudioListener>();
            camGo.AddComponent<TopDownCamera>();
            camGo.transform.SetPositionAndRotation(new Vector3(0f, 78f, -55f), Quaternion.Euler(55f, 0f, 0f));

            MapBuilder.Build(new GameObject("Environment").transform);

            var spawns = new GameObject("PlayerSpawnPoints");
            spawns.AddComponent<PlayerSpawnPoints>();
            Vector3[] points = { new(-2.5f, 0f, 2.5f), new(2.5f, 0f, 2.5f), new(-2.5f, 0f, -2.5f), new(2.5f, 0f, -2.5f) };
            for (int i = 0; i < points.Length; i++)
            {
                var p = new GameObject($"Spawn {i}").transform;
                p.SetParent(spawns.transform, false);
                p.localPosition = points[i];
            }

            new GameObject("GameHud").AddComponent<GameHudView>();
            EditorSceneManager.SaveScene(scene, GameScenePath);
        }

        // ------------------------------------------------------------------ helpers

        internal static GameObject Prim(PrimitiveType type, string name, Transform parent, Vector3 localPosition,
            Vector3 localScale, Material material, bool keepCollider, int layer = 0, float yaw = 0f)
        {
            var go = GameObject.CreatePrimitive(type);
            go.name = name;
            go.layer = layer;
            go.transform.SetParent(parent, false);
            go.transform.localPosition = localPosition;
            go.transform.localRotation = Quaternion.Euler(0f, yaw, 0f);
            go.transform.localScale = localScale;
            go.GetComponent<Renderer>().sharedMaterial = material;
            if (!keepCollider) Object.DestroyImmediate(go.GetComponent<Collider>());
            return go;
        }

        internal static Material GetMat(string name, Color color, float smoothness = 0.15f, Color? emission = null) =>
            Mat(name, color, smoothness, emission);

        static void Set(Object target, string property, Object value)
        {
            var so = new SerializedObject(target);
            var prop = so.FindProperty(property);
            if (prop == null)
            {
                Debug.LogError($"[ProjectBuilder] {target.GetType().Name} has no serialized field '{property}'");
                return;
            }
            prop.objectReferenceValue = value;
            so.ApplyModifiedPropertiesWithoutUndo();
        }
    }
}
