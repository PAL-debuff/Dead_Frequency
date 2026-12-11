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
