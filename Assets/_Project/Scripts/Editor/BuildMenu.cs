using System.IO;
using DeadFrequency.Core;
using UnityEditor;
using UnityEditor.Build;
using UnityEditor.Build.Reporting;
using UnityEngine;

namespace DeadFrequency.EditorTools
{
    /// <summary>
    /// One-click builds for the two deliverables: the player client and the dedicated server.
    /// The server uses Unity's Dedicated Server subtarget (no rendering, no audio, UNITY_SERVER defined)
    /// when the "Windows Dedicated Server Build Support" module is installed, and otherwise falls back to
    /// a standard player that always runs headless through its launch script (-batchmode -nographics -server).
    /// </summary>
    public static class BuildMenu
    {
        const string ClientPath = "Builds/Client/DeadFrequency.exe";
        const string ServerPath = "Builds/Server/DeadFrequencyServer.exe";

        static readonly string[] Scenes =
        {
            "Assets/_Project/Scenes/MainMenu.unity",
            "Assets/_Project/Scenes/Lobby.unity",
            "Assets/_Project/Scenes/Game.unity",
        };

        public static bool ServerModuleInstalled =>
            Directory.Exists(Path.Combine(EditorApplication.applicationContentsPath,
                "PlaybackEngines/WindowsStandaloneSupport/Variations/win64_server_nondevelopment_mono"));

        [MenuItem("Dead Frequency/Build/Client", priority = 100)]
        public static void BuildClientMenu() => BuildClient(true);

        [MenuItem("Dead Frequency/Build/Dedicated Server", priority = 101)]
        public static void BuildServerMenu() => BuildServer(true);

        [MenuItem("Dead Frequency/Build/Client + Server", priority = 102)]
        public static void BuildAllMenu()
        {
            if (BuildClient(true)) BuildServer(true);
        }

        // ------------------------------------------------------------------ Android

        /// <summary>Play Store package name. Cannot change after the first upload to Google Play.</summary>
        public const string AndroidPackage = "com.paldebuff.deadfrequency";
        /// <summary>Must increase with every upload to Google Play.</summary>
        public const int AndroidVersionCode = 1;
        const string AndroidApkPath = "Builds/Android/DeadFrequency.apk";
        const string AndroidAabPath = "Builds/Android/DeadFrequency.aab";
        static string AndroidReleaseApkPath => $"Builds/Android/DeadFrequency-{GameConstants.GameVersion}.apk";

        [MenuItem("Dead Frequency/Build/Android Test APK", priority = 120)]
        public static void BuildAndroidApkMenu() => BuildAndroid(true, false);

        [MenuItem("Dead Frequency/Build/Android Release APK (itch.io)", priority = 121)]
        public static void BuildAndroidReleaseApkMenu() => BuildAndroid(false, false);

        [MenuItem("Dead Frequency/Build/Android Release AAB (Play Store)", priority = 122)]
        public static void BuildAndroidAabMenu() => BuildAndroid(false, true);

        /// <summary>
        /// Google Play requirements: 64-bit (IL2CPP + ARM64), target API 36, an App Bundle for upload.
        /// The test APK is signed with the debug key for sideloading; the release AAB needs the upload
        /// keystore set in Player Settings (never commit it, and back it up: it can't be replaced).
        /// </summary>
        public static bool BuildAndroid(bool development, bool appBundle)
        {
            ConfigureAndroid();
            if (!ConfigureSigning(development, allowDebugKey: !appBundle)) return false;
            EditorUserBuildSettings.buildAppBundle = appBundle;
            var options = new BuildPlayerOptions
            {
                scenes = Scenes,
                locationPathName = appBundle ? AndroidAabPath : development ? AndroidApkPath : AndroidReleaseApkPath,
                target = BuildTarget.Android,
                targetGroup = BuildTargetGroup.Android,
                options = development ? BuildOptions.Development : BuildOptions.None,
            };
            Directory.CreateDirectory("Builds/Android");
            return Run(appBundle ? "Android AAB" : "Android APK", options);
        }

        /// <summary>
        /// Release builds are signed with the upload keystore. Its location and passwords come from environment
        /// variables on the developer's machine (DF_KEYSTORE, DF_KEYSTORE_PASS, DF_KEY_ALIAS, DF_KEY_PASS), so they are
        /// never written into the project or committed. Test builds use Unity's debug key.
        /// </summary>
        static bool ConfigureSigning(bool development, bool allowDebugKey)
        {
            if (development)
            {
                PlayerSettings.Android.useCustomKeystore = false;
                return true;
            }
            string keystore = SigningVariable("DF_KEYSTORE");
            string storePass = SigningVariable("DF_KEYSTORE_PASS");
            string alias = SigningVariable("DF_KEY_ALIAS");
            string keyPass = SigningVariable("DF_KEY_PASS");
            if (string.IsNullOrEmpty(keystore) || !File.Exists(keystore) || string.IsNullOrEmpty(storePass) || string.IsNullOrEmpty(alias))
            {
                if (allowDebugKey)
                {
                    // A sideloaded APK runs fine with the debug key, but players can only update it in place if every
                    // version uses the same key: sign the public itch.io build with the upload keystore.
                    Debug.LogWarning("[Build] No upload keystore set: this release APK is signed with Unity's debug key. " +
                                     "Fine for testing; set DF_KEYSTORE etc. (docs/RELEASE_SIGNING.md) before publishing.");
                    PlayerSettings.Android.useCustomKeystore = false;
                    return true;
                }
                Debug.LogError("[Build] Release builds need the upload keystore. Set DF_KEYSTORE (path to the .keystore file), " +
                               "DF_KEYSTORE_PASS, DF_KEY_ALIAS and DF_KEY_PASS, then restart Unity. See docs/RELEASE_SIGNING.md.");
                return false;
            }
            PlayerSettings.Android.useCustomKeystore = true;
            PlayerSettings.Android.keystoreName = keystore;
            PlayerSettings.Android.keystorePass = storePass;
            PlayerSettings.Android.keyaliasName = alias;
            PlayerSettings.Android.keyaliasPass = string.IsNullOrEmpty(keyPass) ? storePass : keyPass;
            return true;
        }

        /// <summary>Also reads the saved user variable, so a key set up while Unity is open works without a restart.</summary>
        static string SigningVariable(string name)
        {
            string value = System.Environment.GetEnvironmentVariable(name);
            return string.IsNullOrEmpty(value)
                ? System.Environment.GetEnvironmentVariable(name, System.EnvironmentVariableTarget.User)
                : value;
        }

        public static void ConfigureAndroid()
        {
            var target = NamedBuildTarget.Android;
            PlayerSettings.SetApplicationIdentifier(target, AndroidPackage);
            PlayerSettings.SetScriptingBackend(target, ScriptingImplementation.IL2CPP);
            PlayerSettings.SetManagedStrippingLevel(target, ManagedStrippingLevel.Minimal); // Netcode uses reflection-free codegen, but stay safe
            PlayerSettings.Android.targetArchitectures = AndroidArchitecture.ARM64;
            PlayerSettings.Android.minSdkVersion = AndroidSdkVersions.AndroidApiLevel26;
            PlayerSettings.Android.targetSdkVersion = (AndroidSdkVersions)36;
            PlayerSettings.Android.forceInternetPermission = true; // Unity Transport uses native sockets Unity can't auto-detect
            PlayerSettings.Android.renderOutsideSafeArea = true;   // edge to edge: the scene fills the screen; SafeAreaFitter keeps the UI clear of notches
            PlayerSettings.Android.bundleVersionCode = AndroidVersionCode;
            PlayerSettings.bundleVersion = GameConstants.GameVersion;

            PlayerSettings.defaultInterfaceOrientation = UIOrientation.AutoRotation;
            PlayerSettings.allowedAutorotateToLandscapeLeft = true;
            PlayerSettings.allowedAutorotateToLandscapeRight = true;
            PlayerSettings.allowedAutorotateToPortrait = false;
            PlayerSettings.allowedAutorotateToPortraitUpsideDown = false;
        }

        public static bool BuildClient(bool development)
        {
            var options = new BuildPlayerOptions
            {
                scenes = Scenes,
                locationPathName = ClientPath,
                target = BuildTarget.StandaloneWindows64,
                subtarget = (int)StandaloneBuildSubtarget.Player,
                options = development ? BuildOptions.Development : BuildOptions.None,
            };
            return Run("Client", options);
        }

        public static bool BuildServer(bool development)
        {
            bool realServer = ServerModuleInstalled;
            var options = new BuildPlayerOptions
            {
                scenes = Scenes,
                locationPathName = ServerPath,
                target = BuildTarget.StandaloneWindows64,
                subtarget = (int)(realServer ? StandaloneBuildSubtarget.Server : StandaloneBuildSubtarget.Player),
                options = development ? BuildOptions.Development : BuildOptions.None,
            };
            if (!Run(realServer ? "Dedicated Server" : "Headless Server (player fallback)", options)) return false;
            WriteServerLauncher(realServer);
            return true;
        }

        static bool Run(string label, BuildPlayerOptions options)
        {
            var report = BuildPipeline.BuildPlayer(options);
            var summary = report.summary;
            double mb = summary.totalSize / (1024.0 * 1024.0);
            if (summary.result == BuildResult.Succeeded)
            {
                Debug.Log($"[Build] {label} succeeded: {options.locationPathName} ({mb:0.0} MB, {summary.totalTime.TotalSeconds:0}s)");
                return true;
            }
            Debug.LogError($"[Build] {label} failed: {summary.result}, {summary.totalErrors} error(s)");
            return false;
        }

        static void WriteServerLauncher(bool realServer)
        {
            string dir = Path.GetDirectoryName(ServerPath);
            string flags = realServer ? "-server" : "-batchmode -nographics -server";
            File.WriteAllText(Path.Combine(dir, "StartServer.bat"),
                "@echo off\r\n" +
                "title Dead Frequency - Dedicated Server\r\n" +
                "set PORT=%1\r\n" +
                $"if \"%PORT%\"==\"\" set PORT={GameConstants.DefaultPort}\r\n" +
                "echo Starting Dead Frequency dedicated server on UDP port %PORT% ...\r\n" +
                "echo Players connect with JOIN and this machine's IP address. Press Ctrl+C to stop.\r\n" +
                $"DeadFrequencyServer.exe {flags} -port %PORT% -logFile -\r\n");
        }
    }
}
