using Unity.Netcode;

namespace DeadFrequency.Network
{
    /// <summary>
    /// Runtime switches and counters for the network debug overlay (F1). Turning prediction off (F2)
    /// shows the input delay you get without it, which makes a good live demo.
    /// </summary>
    public static class NetDebug
    {
        public static bool PredictionEnabled = true;

        /// <summary>Dev flag (-bot): the local player walks in circles and dashes, for automated network tests.</summary>
        public static bool BotInput = Core.CommandLineArgs.Has("-bot");

        /// <summary>Dev flag: when set, bots walk to this point instead of circling.</summary>
        public static UnityEngine.Vector3? BotTarget;

        /// <summary>Dev flag (-godmode, server only): players take no damage. For automated objective tests.</summary>
        public static bool GodMode = Core.CommandLineArgs.Has("-godmode");
        public static bool OverlayVisible;
        /// <summary>Set when the -lag/-jitter/-loss simulator is active, shown in the F1 overlay.</summary>
        public static string SimulatedConditions;
        /// <summary>Client: real time of the last state update from the server (the host sends one at least every 0.5 s).</summary>
        public static float LastServerStateTime;
        public static int Corrections;
        public static float LastCorrectionDistance;

        public static ulong RttMs
        {
            get
            {
                var net = NetworkManager.Singleton;
                if (net == null || !net.IsClient || net.IsServer) return 0;
                return net.NetworkConfig.NetworkTransport.GetCurrentRtt(NetworkManager.ServerClientId);
            }
        }
    }
}
