using System;
using System.Text;
using UnityEngine;

namespace DeadFrequency.Model
{
    /// <summary>
    /// Data a client sends with its connection request. The server validates it in the approval callback.
    /// <see cref="PlayerToken"/> identifies the player across reconnects (the transport client id changes).
    /// </summary>
    [Serializable]
    public sealed class ConnectionPayload
    {
        public string GameVersion;
        public string PlayerName;
        public string PlayerToken;

        public byte[] ToBytes() => Encoding.UTF8.GetBytes(JsonUtility.ToJson(this));

        public static bool TryParse(byte[] bytes, out ConnectionPayload payload)
        {
            payload = null;
            if (bytes == null || bytes.Length == 0 || bytes.Length > 1024) return false;
            try
            {
                payload = JsonUtility.FromJson<ConnectionPayload>(Encoding.UTF8.GetString(bytes));
                return payload != null && !string.IsNullOrEmpty(payload.PlayerToken);
            }
            catch (Exception)
            {
                return false;
            }
        }
    }
}
