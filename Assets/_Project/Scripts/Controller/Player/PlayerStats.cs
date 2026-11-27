using DeadFrequency.Model;
using Unity.Netcode;

namespace DeadFrequency.Controller.Player
{
    /// <summary>Per-player match statistics for the HUD and the end screen. Server-written.</summary>
    public sealed class PlayerStats : NetworkBehaviour, IPersistentPlayerState
    {
        readonly NetworkVariable<int> m_Kills = new();
        readonly NetworkVariable<int> m_Damage = new();

        public int Kills => m_Kills.Value;
        public int DamageDealt => m_Damage.Value;

        float m_DamageRemainder;

        public void ServerRecordDamage(float amount, bool killed)
        {
            // Accumulate fractions so the NetworkVariable only changes by whole numbers.
            m_DamageRemainder += amount;
            int whole = (int)m_DamageRemainder;
            if (whole > 0)
            {
                m_DamageRemainder -= whole;
                m_Damage.Value += whole;
            }
            if (killed) m_Kills.Value++;
        }

        public void SaveTo(PlayerSession session)
        {
            session.Kills = m_Kills.Value;
            session.DamageDealt = m_Damage.Value;
        }

        public void RestoreFrom(PlayerSession session)
        {
            m_Kills.Value = session.Kills;
            m_Damage.Value = session.DamageDealt;
        }
    }
}
