using System;
using System.Threading.Tasks;
using DeadFrequency.Core;
using Unity.Netcode.Transports.UTP;
using Unity.Services.Authentication;
using Unity.Services.Core;
using Unity.Services.Relay;
using Unity.Services.Relay.Models;
using UnityEngine;

namespace DeadFrequency.Network
{
    /// <summary>
    /// Online play through Unity Relay: the host gets a short join code, friends type it in, and all
    /// traffic goes through Unity's relay servers, so it works on mobile data and behind home routers
    /// (no IP addresses or port forwarding). Players sign in anonymously; nothing else is collected.
    /// </summary>
    public static class RelayConnector
    {
        /// <summary>Encrypted UDP. ("wss" would be needed for WebGL builds.)</summary>
        const string Protocol = "dtls";

        static Task s_SignIn;

        /// <summary>Initialises Unity Gaming Services and signs in anonymously (once per run).</summary>
        public static Task EnsureSignedInAsync() => s_SignIn ??= SignInAsync();

        static async Task SignInAsync()
        {
            try
            {
                if (UnityServices.State == ServicesInitializationState.Uninitialized)
                {
                    var options = new InitializationOptions();
                    // Several copies on one PC (testing) need separate identities; a phone uses the default one.
                    string profile = CommandLineArgs.Get("-name", null);
                    if (!string.IsNullOrEmpty(profile)) options.SetProfile(SanitizeProfile(profile));
                    await UnityServices.InitializeAsync(options);
                }
                if (!AuthenticationService.Instance.IsSignedIn)
                    await AuthenticationService.Instance.SignInAnonymouslyAsync();
                Debug.Log($"[Relay] Signed in as {AuthenticationService.Instance.PlayerId}");
            }
            catch
            {
                s_SignIn = null; // allow a retry after a failure (e.g. no internet)
                throw;
            }
        }

        /// <summary>Host: reserves a relay slot for up to <paramref name="maxClients"/> guests and returns its join code.</summary>
        public static async Task<string> CreateRoomAsync(UnityTransport transport, int maxClients)
        {
            await EnsureSignedInAsync();
            Allocation allocation = await RelayService.Instance.CreateAllocationAsync(maxClients);
            string code = await RelayService.Instance.GetJoinCodeAsync(allocation.AllocationId);
            transport.SetRelayServerData(allocation.ToRelayServerData(Protocol));
            Debug.Log($"[Relay] Room created, join code {code} (region {allocation.Region})");
            return code;
        }

        /// <summary>Client: looks up a join code and points the transport at that room.</summary>
        public static async Task JoinRoomAsync(UnityTransport transport, string joinCode)
        {
            await EnsureSignedInAsync();
            JoinAllocation allocation = await RelayService.Instance.JoinAllocationAsync(joinCode);
            transport.SetRelayServerData(allocation.ToRelayServerData(Protocol));
            Debug.Log($"[Relay] Joined room {joinCode} (region {allocation.Region})");
        }

        /// <summary>Codes are 6 letters/digits; accept lower case and stray spaces.</summary>
        public static string NormalizeCode(string code) => (code ?? string.Empty).Trim().Replace(" ", string.Empty).ToUpperInvariant();

        /// <summary>Turns service exceptions into something a player can act on.</summary>
        public static string Explain(Exception e)
        {
            if (e is RelayServiceException relay)
            {
                if (relay.Reason == RelayExceptionReason.JoinCodeNotFound || relay.Reason == RelayExceptionReason.InvalidRequest)
                    return "That join code doesn't exist (or the room has closed). Check it and try again.";
                if (relay.Reason == RelayExceptionReason.AllocationNotFound)
                    return "That room has closed.";
                if (relay.Reason == RelayExceptionReason.RateLimited)
                    return "Too many attempts. Wait a few seconds and try again.";
            }
            if (e is AuthenticationException || e is RequestFailedException)
                return "Couldn't reach the online service. Check your internet connection and try again.";
            return "Online play is unavailable right now. Check your internet connection.";
        }

        static string SanitizeProfile(string name)
        {
            var chars = name.ToCharArray();
            var sb = new System.Text.StringBuilder();
            foreach (var c in chars)
                if (char.IsLetterOrDigit(c) || c == '-' || c == '_') sb.Append(c);
            if (sb.Length == 0) sb.Append("player");
            return sb.Length > 30 ? sb.ToString(0, 30) : sb.ToString();
        }
    }
}
