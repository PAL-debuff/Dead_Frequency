using System.Collections.Generic;
using DeadFrequency.Controller;
using DeadFrequency.Controller.Combat;
using DeadFrequency.Controller.Player;
using Unity.Netcode.Components;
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
            DatabaseBuilder.Build();
            ArtLibrary.Configure();

            var player = BuildPlayerPrefab();
            var zombie = BuildZombiePrefab();
            var orb = BuildXpOrbPrefab();
            var worldItem = ObjectiveBuilder.BuildWorldItemPrefab();
            var lobby = BuildControllerPrefab<LobbyController>("LobbyController", null);
            var flow = BuildControllerPrefab<GameFlowController>("GameFlowController", c =>
            {
                Set(c, "m_PlayerPrefab", player);
                Set(c.gameObject.AddComponent<CombatSystem>(), "m_XpOrbPrefab", orb);
                Set(c.gameObject.AddComponent<WaveDirector>(), "m_ZombiePrefab", zombie);
                c.gameObject.AddComponent<TeamProgression>();
                c.gameObject.AddComponent<Controller.Interaction.OrderManager>();
                c.gameObject.AddComponent<Controller.Interaction.CampDefense>();
            });
            RegisterNetworkPrefabs(player, zombie, orb, worldItem, lobby, flow);

            BuildMainMenuScene(lobby, flow);
            BuildLobbyScene();
            BuildGameScene(zombie, orb, worldItem);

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
            var health = root.AddComponent<PlayerHealth>();
            root.AddComponent<PlayerStats>();
            var loadout = root.AddComponent<PlayerLoadout>();
            var interactor = root.AddComponent<PlayerInteractor>();
            root.AddComponent<PlayerRevive>();
            var movement = root.AddComponent<PlayerMovementController>();

            var visual = new GameObject("Visual").transform;
            visual.SetParent(root.transform, false);
            var body = new GameObject("Body").transform;
            body.SetParent(visual, false);

            // One survivor model per CharacterId (Quaternius Zombie Apocalypse Kit); PlayerVisual enables the chosen one.
            var survivors = new (string model, string idle, string move, string weapon)[]
            {
                ("Characters_Matt", "Idle", "Run", "Axe"),             // Firefighter (fire axe)
                ("Characters_Shaun", "Idle_Gun", "Run_Gun", "Pistol"), // Police (pistol)
                ("Characters_Lis", "Idle_Gun", "Run_Gun", "Pistol"),   // Medic (taser)
                ("Characters_Sam", "Idle_Gun", "Run_Gun", "SMG"),      // Engineer (nail gun)
            };
            var models = new GameObject[survivors.Length];
            var animators = new Object[survivors.Length];
            var weapons = new Object[survivors.Length];
            for (int i = 0; i < survivors.Length; i++)
            {
                var (model, idle, move, weapon) = survivors[i];
                string path = ArtLibrary.Character(model);
                var animController = ArtLibrary.Controller($"Player_{(Model.CharacterId)i}", path, idle, move, 5f, true);
                models[i] = ArtLibrary.Character(path, body, 1.9f, animController, weapon);
                weapons[i] = System.Array.Find(models[i].GetComponentsInChildren<Renderer>(true), r => r.name == weapon);
                models[i].name = ((Model.CharacterId)i).ToString();
                animators[i] = models[i].GetComponent<Animator>();
                models[i].SetActive(i == 0);
            }
            var heldItem = Prim(PrimitiveType.Cube, "HeldItem", body, new Vector3(0f, 1.05f, 0.6f), Vector3.one * 0.4f, Mat("HeldItem", Color.white, 0.3f, Color.black), false);
            heldItem.SetActive(false);
            var heldView = body.gameObject.AddComponent<HeldItemView>();
            Set(heldView, "m_Interactor", interactor);
            Set(heldView, "m_Renderer", heldItem.GetComponent<Renderer>());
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

            // World-space health bar (billboarded): background + fill, unit width.
            var bar = new GameObject("HealthBar").transform;
            bar.SetParent(visual, false);
            bar.localPosition = new Vector3(0f, 2.2f, 0f);
            bar.localScale = new Vector3(1.3f, 0.13f, 1f);
            bar.gameObject.AddComponent<Billboard>();
            Quad("Background", bar, Vector3.zero, Vector3.one, Mat("HealthBarBg", GameColors.Hex(0x111111), 0f, GameColors.Hex(0x080808)));
            var fill = Quad("Fill", bar, new Vector3(0f, 0f, -0.01f), Vector3.one, Mat("HealthBarFill", Color.white, 0f, Color.white));

            // Orbiting blade drones (shown when the player owns the Drone weapon).
            var dronesRoot = new GameObject("Drones").transform;
            dronesRoot.SetParent(visual, false);
            var drones = new Transform[6];
            for (int i = 0; i < drones.Length; i++)
            {
                drones[i] = Prim(PrimitiveType.Cube, $"Drone {i}", dronesRoot, Vector3.zero, new Vector3(0.45f, 0.1f, 0.45f),
                    Mat("DroneBlade", GameColors.Hex(0x2AD4FF), 0.6f, GameColors.Hex(0x2AD4FF) * 1.5f), false).transform;
                drones[i].gameObject.SetActive(false);
            }
            var droneView = dronesRoot.gameObject.AddComponent<DroneOrbitView>();
            Set(droneView, "m_Loadout", loadout);
            SetArray(droneView, "m_Drones", drones);

            var view = visual.gameObject.AddComponent<PlayerVisual>();
            Set(view, "m_Identity", identity);
            Set(view, "m_Health", health);
            Set(view, "m_HealthFill", fill.transform);
            Set(view, "m_HealthFillRenderer", fill.GetComponent<Renderer>());
            Set(view, "m_BodyPivot", body);
            SetArray(view, "m_CharacterModels", models);
            SetArray(view, "m_Animators", animators);
            SetArray(view, "m_Weapons", weapons);
            Set(view, "m_RingRenderer", ring.GetComponent<Renderer>());
            Set(view, "m_NameTag", tag);
            Set(movement, "m_VisualRoot", visual);
            Set(identity, "m_CameraTarget", visual);

            return SavePrefab(root, "Player").GetComponent<NetworkObject>();
        }

        static NetworkObject BuildZombiePrefab()
        {
            var root = new GameObject("Zombie") { layer = GameConstants.Layers.Zombie };
            root.AddComponent<NetworkObject>();

            // Compressed transform sync: half-precision floats, X/Z position and yaw only, interpolated.
            var nt = root.AddComponent<NetworkTransform>();
            nt.SyncPositionY = false;
            nt.SyncRotAngleX = false;
            nt.SyncRotAngleZ = false;
            nt.SyncScaleX = nt.SyncScaleY = nt.SyncScaleZ = false;
            nt.UseHalfFloatPrecision = true;
            nt.Interpolate = true;
            nt.PositionThreshold = 0.02f;
            nt.RotAngleThreshold = 2f;

            var agent = root.AddComponent<UnityEngine.AI.NavMeshAgent>();
            agent.enabled = false;
            agent.baseOffset = 0f;
            agent.height = 1.8f;
            var controller = root.AddComponent<ZombieController>();

            var visual = new GameObject("Visual").transform;
            visual.SetParent(root.transform, false);
            var view = visual.gameObject.AddComponent<ZombieVisual>();

            // One model per ZombieType (enum order); ZombieVisual enables the spawned type.
            var types = new (string model, string move, float speed)[]
            {
                ("Zombie_Basic", "Walk", 2.1f),      // Walker
                ("Zombie_Ribcage", "Run_Arms", 4.6f), // Runner
                ("Zombie_Chubby", "Crawl", 3.4f),    // Crawler
                ("Zombie_Arm", "Walk", 1.6f),        // Riot Brute
            };
            var models = new GameObject[types.Length];
            var animators = new Object[types.Length];
            for (int i = 0; i < types.Length; i++)
            {
                var (model, move, speed) = types[i];
                string path = ArtLibrary.Character(model);
                var animController = ArtLibrary.Controller($"Zombie_{(Model.ZombieType)i}", path, "Idle", move, speed, false);
                models[i] = ArtLibrary.Character(path, visual, 1.3f, animController); // stocky, big-headed models read larger than survivors from above
                models[i].name = ((Model.ZombieType)i).ToString();
                animators[i] = models[i].GetComponent<Animator>();
                models[i].SetActive(i == 0);
            }
            SetArray(view, "m_Models", models);
            SetArray(view, "m_Animators", animators);
            Set(controller, "m_Visual", view);

            return SavePrefab(root, "Zombie").GetComponent<NetworkObject>();
        }

        static NetworkObject BuildXpOrbPrefab()
        {
            var root = new GameObject("XpOrb") { layer = GameConstants.Layers.Item };
            root.AddComponent<NetworkObject>();
            var orb = root.AddComponent<XpOrb>();
            var gem = Prim(PrimitiveType.Cube, "Visual", root.transform, new Vector3(0f, 0.45f, 0f), Vector3.one * 0.3f,
                Mat("XpGem", Color.white, 0.8f, Color.white), false);
            gem.GetComponent<Renderer>().shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            Set(orb, "m_Visual", gem.transform);
            Set(orb, "m_Renderer", gem.GetComponent<Renderer>());
            return SavePrefab(root, "XpOrb").GetComponent<NetworkObject>();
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
            MenuDioramaBuilder.Build(); // 3D backdrop with its own camera and listener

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
            cam.gameObject.AddComponent<AudioListener>(); // menu music and UI clicks need a listener
        }

        static void BuildGameScene(NetworkObject zombiePrefab, NetworkObject orbPrefab, NetworkObject worldItemPrefab)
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

            var environment = new GameObject("Environment").transform;
            MapBuilder.Build(environment);
            ObjectiveBuilder.BuildSceneObjects();
            BakeNavMesh(environment);

            Set(new GameObject("ItemService").AddComponent<Controller.Interaction.ItemService>(), "m_WorldItemPrefab", worldItemPrefab);

            // Pools are registered on every peer when the scene loads, before anything is spawned.
            var pool = new GameObject("NetworkObjectPool").AddComponent<NetworkObjectPool>();
            var poolSo = new SerializedObject(pool);
            var pools = poolSo.FindProperty("m_Pools");
            pools.arraySize = 3;
            pools.GetArrayElementAtIndex(2).FindPropertyRelative("Prefab").objectReferenceValue = worldItemPrefab.gameObject;
            pools.GetArrayElementAtIndex(2).FindPropertyRelative("Prewarm").intValue = 30;
            pools.GetArrayElementAtIndex(0).FindPropertyRelative("Prefab").objectReferenceValue = zombiePrefab.gameObject;
            pools.GetArrayElementAtIndex(0).FindPropertyRelative("Prewarm").intValue = 120;
            pools.GetArrayElementAtIndex(1).FindPropertyRelative("Prefab").objectReferenceValue = orbPrefab.gameObject;
            pools.GetArrayElementAtIndex(1).FindPropertyRelative("Prewarm").intValue = 100;
            poolSo.ApplyModifiedPropertiesWithoutUndo();

            var fx = new GameObject("CombatFx").AddComponent<CombatFxView>();
            var fxMat = Mat("FxAdditive", Color.white);
            fxMat.shader = Shader.Find("Sprites/Default");
            Set(fx, "m_LineMaterial", fxMat);
            Set(fx, "m_ParticleMaterial", fxMat);

            var spawns = new GameObject("PlayerSpawnPoints");
            spawns.AddComponent<PlayerSpawnPoints>();
            Vector3[] points = { new(-2.5f, 0f, 2.5f), new(2.5f, 0f, 2.5f), new(-2.5f, 0f, -2.5f), new(2.5f, 0f, -2.5f) };
            for (int i = 0; i < points.Length; i++)
            {
                var p = new GameObject($"Spawn {i}").transform;
                p.SetParent(spawns.transform, false);
                p.localPosition = points[i];
            }

            var hud = new GameObject("GameHud");
            hud.AddComponent<GameHudView>();
            hud.AddComponent<PlayerHudView>();
            hud.AddComponent<GameOverView>();
            hud.AddComponent<ObjectivesHudView>();
            EditorSceneManager.SaveScene(scene, GameScenePath);

            // Re-open and save once more so Netcode assigns stable ids to in-scene NetworkObjects.
            var reopened = EditorSceneManager.OpenScene(GameScenePath);
            EditorSceneManager.MarkSceneDirty(reopened);
            EditorSceneManager.SaveScene(reopened);
        }

        static void BakeNavMesh(Transform environment)
        {
            var surface = environment.gameObject.AddComponent<Unity.AI.Navigation.NavMeshSurface>();
            surface.collectObjects = Unity.AI.Navigation.CollectObjects.All; // includes stations and spawner props
            surface.useGeometry = UnityEngine.AI.NavMeshCollectGeometry.PhysicsColliders;
            surface.layerMask = (1 << GameConstants.Layers.Ground) | (1 << GameConstants.Layers.Obstacle);
            surface.BuildNavMesh();

            string path = SceneFolder + "/Game_NavMesh.asset";
            var existing = AssetDatabase.LoadAssetAtPath<UnityEngine.AI.NavMeshData>(path);
            if (existing != null)
            {
                // Overwrite in place so the asset keeps its GUID.
                EditorUtility.CopySerialized(surface.navMeshData, existing);
                existing.name = "Game_NavMesh";
                surface.navMeshData = existing;
                EditorUtility.SetDirty(existing);
            }
            else AssetDatabase.CreateAsset(surface.navMeshData, path);
        }

        internal static GameObject Quad(string name, Transform parent, Vector3 localPosition, Vector3 localScale, Material material)
        {
            var q = GameObject.CreatePrimitive(PrimitiveType.Quad);
            q.name = name;
            Object.DestroyImmediate(q.GetComponent<Collider>());
            q.transform.SetParent(parent, false);
            q.transform.localPosition = localPosition;
            q.transform.localScale = localScale;
            var r = q.GetComponent<Renderer>();
            r.sharedMaterial = material;
            r.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            return q;
        }

        internal static void SetArray(Object target, string property, Object[] values)
        {
            var so = new SerializedObject(target);
            var prop = so.FindProperty(property);
            prop.arraySize = values.Length;
            for (int i = 0; i < values.Length; i++) prop.GetArrayElementAtIndex(i).objectReferenceValue = values[i];
            so.ApplyModifiedPropertiesWithoutUndo();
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

        internal static void Set(Object target, string property, Object value)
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
