using System;
using UnityEngine;

namespace DeadFrequency.Core
{
    /// <summary>
    /// Reads launch arguments, e.g. <c>DeadFrequencyServer.exe -server -port 7777</c>.
    /// </summary>
    public static class CommandLineArgs
    {
        static string[] s_Args;
        static string[] Args => s_Args ??= Environment.GetCommandLineArgs();

        /// <summary>True for the dedicated server build, or any build started with <c>-server</c>.</summary>
        public static bool IsDedicatedServer
        {
            get
            {
#if UNITY_SERVER
                return true;
#else
                return Has("-server") || (Application.isBatchMode && !Application.isEditor);
#endif
            }
        }

        public static bool Has(string flag)
        {
            foreach (var a in Args)
                if (string.Equals(a, flag, StringComparison.OrdinalIgnoreCase)) return true;
            return false;
        }

        public static string Get(string key, string fallback)
        {
            for (int i = 0; i < Args.Length - 1; i++)
                if (string.Equals(Args[i], key, StringComparison.OrdinalIgnoreCase)) return Args[i + 1];
            return fallback;
        }

        public static ushort GetPort(ushort fallback)
        {
            return ushort.TryParse(Get("-port", null), out var port) ? port : fallback;
        }
    }
}
