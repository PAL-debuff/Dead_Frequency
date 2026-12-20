using System.IO;
using DeadFrequency.Controller;
using DeadFrequency.Controller.Player;
using DeadFrequency.Core;
using DeadFrequency.Model;
using Unity.Netcode;
using UnityEngine;
using UnityEngine.SceneManagement;

namespace DeadFrequency.Network
{
    /// <summary>
    /// Development-only helper for automated multi-instance tests. Active only with the -bot flag:
    /// <list type="bullet">
    /// <item>-autostart -minplayers N : the host starts the match once N players are ready</item>
    /// <item>-quitafter S             : quit after S seconds</item>
    /// <item>logs network state every 2 s and saves screenshots during the match</item>
    /// </list>
    /// </summary>
    public sealed class DevTestHarness : MonoBehaviour
    {
        float m_NextLog;
        float m_NextPick;
        float m_GameSceneTime = -1f;
        int m_ShotIndex;
        float m_QuitAt = -1f;
        int m_MinPlayers;
        string m_Tag;

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
        static void Install()
        {
            if ((!NetDebug.BotInput && !CommandLineArgs.Has("-menushot")) || CommandLineArgs.IsDedicatedServer) return;
            var go = new GameObject("DevTestHarness");
            DontDestroyOnLoad(go);
            go.AddComponent<DevTestHarness>();
        }

        void Awake()
        {
            m_Tag = CommandLineArgs.Get("-name", "bot");
            m_MinPlayers = int.TryParse(CommandLineArgs.Get("-minplayers", "1"), out var n) ? n : 1;
            if (float.TryParse(CommandLineArgs.Get("-quitafter", ""), out var q)) m_QuitAt = q;
            SceneManager.sceneLoaded += (scene, _) =>
            {
                Debug.Log($"[Test:{m_Tag}] Scene loaded: {scene.name}");
                m_GameSceneTime = scene.name == GameConstants.Scenes.Game ? Time.realtimeSinceStartup : -1f;
            };
        }

        float m_GameOverAt = -1f;
        float m_LobbyAt = -1f;
        bool m_LobbyShotTaken;
        bool m_CardsShotTaken;
        bool m_EndShotTaken;
        int m_MenuShot;

        /// <summary>-menushot: screenshots of the main menu, then of the settings window, then quit.</summary>
        void CaptureMenuShots()
        {
            if (!CommandLineArgs.Has("-menushot") || NetworkManager.Singleton == null || NetworkManager.Singleton.IsListening) return;
            float t = Time.realtimeSinceStartup;
            if (m_MenuShot == 0 && t > 6f) { Capture("shot_menu.png"); m_MenuShot = 1; }
            else if (m_MenuShot == 1 && t > 7f)
            {
                var settings = FindAnyObjectByType<UI.SettingsPanel>();
                if (settings != null) settings.Open();
                m_MenuShot = 2;
            }
            else if (m_MenuShot == 2 && t > 8f) { Capture("shot_settings.png"); m_MenuShot = 3; }
            else if (m_MenuShot == 3 && t > 9f)
            {
                var settings = FindAnyObjectByType<UI.SettingsPanel>();
                if (settings != null) settings.Close();
                ClickNamed("Row JOIN GAME");
                m_MenuShot = 4;
            }
            else if (m_MenuShot == 4 && t > 10.5f) { Capture("shot_join.png"); m_MenuShot = 5; }
            else if (m_MenuShot == 5 && t > 11f) { ClickNamed("Row HOW TO PLAY"); m_MenuShot = 6; }
            else if (m_MenuShot == 6 && t > 12f) { Capture("shot_guide.png"); m_MenuShot = 7; }
            else if (m_MenuShot == 7 && t > 13f) Application.Quit();
        }

        string m_TutorialStep;
        float m_TutorialShotAt = -1f;

        /// <summary>-tutorial: a screenshot of each tutorial step, 1.5 s after it appears.</summary>
        void CaptureTutorialShots()
        {
            if (!CommandLineArgs.Has("-tutorial")) return;
            string step = UI.TutorialCoach.CurrentStep;
            if (step != m_TutorialStep)
            {
                m_TutorialStep = step;
                m_TutorialShotAt = step != null ? Time.realtimeSinceStartup + 1.5f : -1f;
            }
            if (m_TutorialShotAt > 0f && Time.realtimeSinceStartup > m_TutorialShotAt)
            {
                m_TutorialShotAt = -1f;
                Capture($"shot_tutorial_{step}.png");
            }
        }

        static void ClickNamed(string name)
        {
            var go = GameObject.Find(name);
            if (go != null && go.TryGetComponent(out UnityEngine.UI.Button b)) b.onClick.Invoke();
        }

        void Capture(string file)
        {
            string path = Path.Combine(Application.dataPath, "..", file);
            ScreenCapture.CaptureScreenshot(path);
            Debug.Log($"[Test:{m_Tag}] Screenshot {path}");
        }

        int m_PauseStep;
        int m_PauseCheck;
        float m_PauseRemaining;

        /// <summary>-testpause (solo host): pauses for 5 s; the match timer must read the same afterwards.</summary>
        void RunPauseTest()
        {
            var flow = GameFlowController.Instance;
            if (flow == null || flow.State != GameState.Playing) return;
            float t = Time.realtimeSinceStartup - m_GameSceneTime;
            if (m_PauseStep == 0 && t > 25f)
            {
                m_PauseRemaining = flow.SecondsRemaining;
                FindAnyObjectByType<UI.GameHudView>()?.SetPauseMenu(true); // the real path: the HUD pauses when its menu opens
                Debug.Log($"[Test:{m_Tag}] Paused: {m_PauseRemaining:0.0}s left, timeScale={Time.timeScale}, paused={flow.IsPaused}");
                m_PauseStep = 1;
            }
            else if (m_PauseStep == 1 && t > 26f && m_PauseCheck == 0)
            {
                Debug.Log($"[Test:{m_Tag}] One second into the pause: timeScale={Time.timeScale}, paused={flow.IsPaused}, {flow.SecondsRemaining:0.0}s left");
                m_PauseCheck = 1;
            }
            else if (m_PauseStep == 1 && t > 30f)
            {
                FindAnyObjectByType<UI.GameHudView>()?.SetPauseMenu(false);
                m_PauseStep = 2;
            }
            else if (m_PauseStep == 2 && t > 30.5f)
            {
                Debug.Log($"[Test:{m_Tag}] Resumed after 5s: {flow.SecondsRemaining:0.0}s left (was {m_PauseRemaining:0.0}), timeScale={Time.timeScale}");
                m_PauseStep = 3;
            }
        }

        float m_NextObjectiveStep;
        bool m_RejectTestDone;
        bool m_WrongItemTested;

        /// <summary>
        /// -testobjectives (host): completes orders through the real server delivery path (including a
        /// wrong-item rejection). All bots: walk to the helipad once evac is called. Client bot: requests
        /// a far-away pickup to exercise the server's range check and the prediction rollback.
        /// </summary>
        void RunObjectiveTests(NetworkManager net)
        {
            var flow = GameFlowController.Instance;
            var me = PlayerIdentity.Local;
            if (flow == null || flow.State != Model.GameState.Playing || me == null) return;
            float t = Time.realtimeSinceStartup - m_GameSceneTime;

            if (flow.EvacCalled && Controller.Interaction.EvacZone.Instance != null)
                NetDebug.BotTarget = Controller.Interaction.EvacZone.Instance.transform.position;

            var interactor = me.GetComponent<PlayerInteractor>();
            if (!net.IsServer && !m_RejectTestDone && t > 15f)
            {
                Controller.Interaction.WorldItem far = null;
                float best = 0f;
                foreach (var it in Controller.Interaction.Interactable.All)
                {
                    if (it is not Controller.Interaction.WorldItem w) continue;
                    float d = Controller.Interaction.Interactable.FlatDistance(w.transform.position, me.transform.position);
                    if (d > best) { best = d; far = w; }
                }
                if (far != null)
                {
                    m_RejectTestDone = true;
                    interactor.InteractRejected += r =>
                        Debug.Log($"[Test:{m_Tag}] Server rejected interaction: {r}. Prediction rolled back, hands now: {interactor.DisplayHeld}");
                    interactor.DevRequestInteract(far);
                    Debug.Log($"[Test:{m_Tag}] Requested pickup of {far.Item} {best:0}m away; predicted hands immediately: {interactor.DisplayHeld}");
                }
            }

            if (!net.IsHost || !CommandLineArgs.Has("-testobjectives") || t < 10f || Time.realtimeSinceStartup < m_NextObjectiveStep) return;
            m_NextObjectiveStep = Time.realtimeSinceStartup + 4f;
            var orders = Controller.Interaction.OrderManager.Instance;
            if (orders == null || orders.Orders.Count == 0) return;

            // Radio first, otherwise the first side order.
            var pending = new System.Collections.Generic.List<Model.OrderState>();
            foreach (var o in orders.Orders) pending.Add(o);
            var order = pending.Find(o => o.Station == Model.StationType.Radio);
            if (order.Station != Model.StationType.Radio || !pending.Exists(o => o.Station == Model.StationType.Radio)) order = pending[0];

            if (!m_WrongItemTested)
            {
                m_WrongItemTested = true;
                interactor.ServerSetHeld(Model.ItemId.FuelCan);
                Debug.Log($"[Test:{m_Tag}] Deliver Fuel Can to {order.Station}: {orders.ServerDeliver(order.Station, interactor)} (expected WrongItem unless needed)");
                interactor.ServerSetHeld(Model.ItemId.None);
            }

            var recipe = Model.GameDatabase.Instance.GetRecipe(order.Recipe);
            foreach (var item in recipe.Items)
            {
                interactor.ServerSetHeld(item);
                var result = orders.ServerDeliver(order.Station, interactor);
                Debug.Log($"[Test:{m_Tag}] Deliver {item} to {order.Station}: {result}");
            }
            Debug.Log($"[Test:{m_Tag}] Signals={orders.Signals} evac={flow.EvacCalled} orders={orders.Orders.Count} turrets={orders.TurretsActive}");
        }

        void Update()
        {
            if (m_QuitAt > 0f && Time.realtimeSinceStartup > m_QuitAt)
            {
                Debug.Log($"[Test:{m_Tag}] Quitting after {m_QuitAt} s");
                m_QuitAt = -1f;
                Application.Quit();
            }

            CaptureMenuShots();
            CaptureTutorialShots();
            var net = NetworkManager.Singleton;
            if (net == null || !net.IsListening) return;

            // Host auto-start once enough players are ready.
            var lobby = LobbyController.Instance;
            if (net.IsHost && CommandLineArgs.Has("-autostart") && lobby != null && lobby.enabled &&
                lobby.Players.Count >= m_MinPlayers && lobby.AllReady)
            {
                Debug.Log($"[Test:{m_Tag}] All {lobby.Players.Count} players ready, starting match");
                lobby.RequestStartRpc();
                lobby.enabled = false;
            }

            // Screenshots of the lobby and of the first upgrade cards (for layout checks).
            if (!m_LobbyShotTaken && SceneManager.GetActiveScene().name == GameConstants.Scenes.Lobby)
            {
                if (m_LobbyAt < 0f) m_LobbyAt = Time.realtimeSinceStartup;
                else if (Time.realtimeSinceStartup - m_LobbyAt > 1.5f) { m_LobbyShotTaken = true; Capture($"shot_{m_Tag}_lobby.png"); }
            }
            if (!m_CardsShotTaken && PlayerIdentity.Local != null && PlayerIdentity.Local.TryGetComponent(out PlayerLoadout cardsLoadout) &&
                cardsLoadout.PendingUpgrades > 0 && cardsLoadout.ClientOffers.Count > 0)
            {
                m_CardsShotTaken = true;
                Capture($"shot_{m_Tag}_cards.png");
                m_NextPick = Time.realtimeSinceStartup + 1.5f; // let the capture finish before the bot picks
            }

            // Bots pick a random upgrade a moment after cards appear.
            if (PlayerIdentity.Local != null && PlayerIdentity.Local.TryGetComponent(out PlayerLoadout loadout) &&
                loadout.PendingUpgrades > 0 && loadout.ClientOffers.Count > 0 && Time.realtimeSinceStartup > m_NextPick)
            {
                m_NextPick = Time.realtimeSinceStartup + 1.2f;
                loadout.ChooseUpgradeRpc(loadout.ClientOffers.Serial, (byte)Random.Range(0, loadout.ClientOffers.Count));
            }

            if (m_GameSceneTime > 0f) RunObjectiveTests(net);
            if (m_GameSceneTime > 0f && CommandLineArgs.Has("-testpause")) RunPauseTest();

            if (!m_EndShotTaken && GameFlowController.Instance != null && GameFlowController.Instance.State == GameState.GameOver)
            {
                if (m_GameOverAt < 0f) m_GameOverAt = Time.realtimeSinceStartup;
                else if (Time.realtimeSinceStartup - m_GameOverAt > 2f)
                {
                    m_EndShotTaken = true;
                    Capture($"shot_{m_Tag}_end.png");
                }
            }

            if (m_GameSceneTime > 0f)
            {
                float t = Time.realtimeSinceStartup - m_GameSceneTime;
                if ((m_ShotIndex == 0 && t > 20f) || (m_ShotIndex == 1 && t > 50f) || (m_ShotIndex == 2 && t > 100f))
                {
                    string path = Path.Combine(Application.dataPath, "..", $"shot_{m_Tag}_{m_ShotIndex}.png");
                    ScreenCapture.CaptureScreenshot(path);
                    Debug.Log($"[Test:{m_Tag}] Screenshot {path}");
                    m_ShotIndex++;
                }
            }

            if (Time.realtimeSinceStartup < m_NextLog) return;
            m_NextLog = Time.realtimeSinceStartup + 2f;

            string flow = GameFlowController.Instance != null
                ? $"{GameFlowController.Instance.State} {GameFlowController.Instance.SecondsRemaining:0}s"
                : "-";
            string local = PlayerIdentity.Local != null ? PlayerIdentity.Local.transform.position.ToString("F2") : "none";
            string others = string.Empty;
            foreach (var p in PlayerIdentity.All)
                if (p != PlayerIdentity.Local)
                    others += $" {p.DisplayName.Value}@{(p.TryGetComponent(out PlayerMovementController m) ? m.VisualRoot.position.ToString("F1") : "?")}";
            string combat = string.Empty;
            if (PlayerIdentity.Local != null)
            {
                var me = PlayerIdentity.Local;
                var hp = me.GetComponent<PlayerHealth>();
                var lo = me.GetComponent<PlayerLoadout>();
                var st = me.GetComponent<PlayerStats>();
                string weapons = string.Empty;
                foreach (var w in lo.Weapons) weapons += $"{w.Id}{w.Level} ";
                combat = $" hp={hp.Health}/{hp.MaxHealth} life={hp.Life} kills={st.Kills} weapons=[{weapons.Trim()}] passives={lo.Passives.Count} pending={lo.PendingUpgrades}";
            }
            var team = Controller.Combat.TeamProgression.Instance;
            int zombies = Object.FindObjectsByType<Controller.Combat.ZombieController>(FindObjectsSortMode.None).Length;
            Debug.Log($"[Test:{m_Tag}] role={(net.IsHost ? "host" : net.IsServer ? "server" : "client")} scene={SceneManager.GetActiveScene().name} " +
                      $"flow={flow} result={(GameFlowController.Instance != null ? GameFlowController.Instance.Result.ToString() : "-")} " +
                      $"players={PlayerIdentity.All.Count} zombies={zombies} teamLv={(team != null ? team.Level : 0)} rtt={NetDebug.RttMs} " +
                      $"corrections={NetDebug.Corrections} local={local}{combat}");
        }
    }
}
