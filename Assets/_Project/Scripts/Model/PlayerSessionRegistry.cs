using System.Collections.Generic;

namespace DeadFrequency.Model
{
    /// <summary>
    /// Server-only lookup of player sessions by reconnect token and by transport client id.
    /// Plain C# (no Unity or Netcode types) so it can be unit tested.
    /// </summary>
    public sealed class PlayerSessionRegistry
    {
        readonly Dictionary<string, PlayerSession> m_ByToken = new();
        readonly Dictionary<ulong, PlayerSession> m_ByClient = new();
        readonly List<PlayerSession> m_ExpiredBuffer = new();

        public IEnumerable<PlayerSession> All => m_ByToken.Values;

        public int ConnectedCount
        {
            get
            {
                int n = 0;
                foreach (var s in m_ByToken.Values)
                    if (s.IsConnected) n++;
                return n;
            }
        }

        public PlayerSession GetByToken(string token) =>
            token != null && m_ByToken.TryGetValue(token, out var s) ? s : null;

        public PlayerSession GetByClient(ulong clientId) =>
            m_ByClient.TryGetValue(clientId, out var s) ? s : null;

        /// <summary>Creates a session, or re-binds an existing one to a new client id (reconnect).</summary>
        public PlayerSession Bind(string token, ulong clientId, string playerName)
        {
            if (!m_ByToken.TryGetValue(token, out var session))
            {
                session = new PlayerSession { Token = token, ColorIndex = LowestFreeColor() };
                m_ByToken.Add(token, session);
            }
            else
            {
                m_ByClient.Remove(session.ClientId);
            }

            session.ClientId = clientId;
            session.PlayerName = playerName;
            session.IsConnected = true;
            m_ByClient[clientId] = session;
            return session;
        }

        public PlayerSession MarkDisconnected(ulong clientId, float time)
        {
            if (!m_ByClient.TryGetValue(clientId, out var session)) return null;
            m_ByClient.Remove(clientId);
            session.IsConnected = false;
            session.DisconnectedAt = time;
            return session;
        }

        public void Remove(PlayerSession session)
        {
            if (session == null) return;
            m_ByToken.Remove(session.Token);
            if (m_ByClient.TryGetValue(session.ClientId, out var bound) && bound == session)
                m_ByClient.Remove(session.ClientId);
        }

        /// <summary>Removes disconnected sessions older than <paramref name="graceSeconds"/>.</summary>
        public List<PlayerSession> RemoveExpired(float now, float graceSeconds)
        {
            m_ExpiredBuffer.Clear();
            foreach (var s in m_ByToken.Values)
                if (!s.IsConnected && now - s.DisconnectedAt > graceSeconds)
                    m_ExpiredBuffer.Add(s);
            foreach (var s in m_ExpiredBuffer) m_ByToken.Remove(s.Token);
            return m_ExpiredBuffer;
        }

        public void Clear()
        {
            m_ByToken.Clear();
            m_ByClient.Clear();
        }

        int LowestFreeColor()
        {
            for (int c = 0; c < 16; c++)
            {
                bool used = false;
                foreach (var s in m_ByToken.Values)
                    if (s.ColorIndex == c) { used = true; break; }
                if (!used) return c;
            }
            return 0;
        }
    }
}
