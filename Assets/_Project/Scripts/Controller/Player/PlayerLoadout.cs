using System;
using System.Collections.Generic;
using DeadFrequency.Controller.Combat;
using DeadFrequency.Model;
using Unity.Netcode;
using UnityEngine;

namespace DeadFrequency.Controller.Player
{
    /// <summary>
    /// The player's weapons, passive items and pending level-up choices.
    ///
    /// Weapons fire automatically on the server; clients never send "shoot".
    /// Level-ups: the server generates three offers and sends them only to the owning client
    /// (<c>SendTo.Owner</c>). The client answers with an index and the offer serial. The server checks
    /// both, so a client can't pick something it wasn't offered or apply the same choice twice.
    /// Loadout lists are NetworkLists: every client needs them for the HUD and drone visuals, and
    /// derived stats (e.g. move speed) are computed identically on server and client for prediction.
    /// </summary>
    public sealed class PlayerLoadout : NetworkBehaviour, IPersistentPlayerState
    {
        public const int MaxWeapons = 4;
        public const int MaxPassives = 4;

        public event Action OffersChanged;
        public event Action LoadoutChanged;

        NetworkList<WeaponSlot> m_Weapons;
        NetworkList<PassiveSlot> m_Passives;
        readonly NetworkVariable<byte> m_PendingUpgrades = new();

        PlayerHealth m_Health;
        PlayerIdentity m_Identity;
        readonly float[] m_Cooldowns = new float[MaxWeapons];
        readonly Dictionary<ZombieController, float> m_OrbitHits = new();
        UpgradeOfferSet m_ServerOffers;
        int m_OfferSerial;

        public NetworkList<WeaponSlot> Weapons => m_Weapons;
        public NetworkList<PassiveSlot> Passives => m_Passives;
        public int PendingUpgrades => m_PendingUpgrades.Value;
        public PlayerStats Stats { get; private set; }
        public int ColorIndex => m_Identity.ColorIndex.Value;

        /// <summary>Owner client: the offers currently shown on the level-up cards.</summary>
        public UpgradeOfferSet ClientOffers { get; private set; }

        // ---- Derived stats (same result on every machine).
        public float MoveSpeedMultiplier => 1f + 0.08f * PassiveLevel(PassiveId.Sneakers);
        public float CooldownMultiplier => 1f - 0.07f * PassiveLevel(PassiveId.EnergyDrink);
        public float DamageTakenMultiplier => 1f - 0.08f * PassiveLevel(PassiveId.Kevlar);
        public float PickupRadius => 2.4f * (1f + 0.3f * PassiveLevel(PassiveId.Magnet));
        public float RegenPerSecond => 0.5f * PassiveLevel(PassiveId.FirstAid);

        public float CritChance =>
            0.05f + 0.05f * PassiveLevel(PassiveId.Scope) + (m_Identity.Character.Value == CharacterId.Police ? 0.10f : 0f);

        void Awake()
        {
            m_Weapons = new NetworkList<WeaponSlot>();
            m_Passives = new NetworkList<PassiveSlot>();
            m_Health = GetComponent<PlayerHealth>();
            m_Identity = GetComponent<PlayerIdentity>();
            Stats = GetComponent<PlayerStats>();
        }

        public override void OnNetworkSpawn()
        {
            m_Weapons.OnListChanged += HandleWeaponsChanged;
            m_Passives.OnListChanged += HandlePassivesChanged;

            if (IsServer && m_Weapons.Count == 0)
                m_Weapons.Add(new WeaponSlot { Id = GameDatabase.StartingWeapon(m_Identity.Character.Value), Level = 1 });
        }

        public override void OnNetworkDespawn()
        {
            m_Weapons.OnListChanged -= HandleWeaponsChanged;
            m_Passives.OnListChanged -= HandlePassivesChanged;
        }

        public override void OnDestroy()
        {
            m_Weapons?.Dispose();
            m_Passives?.Dispose();
            base.OnDestroy();
        }

        public int WeaponLevel(WeaponId id)
        {
            foreach (var w in m_Weapons)
                if (w.Id == id) return w.Level;
            return 0;
        }

        public int PassiveLevel(PassiveId id)
        {
            if (m_Passives == null) return 0;
            foreach (var p in m_Passives)
                if (p.Id == id) return p.Level;
            return 0;
        }

        // ------------------------------------------------------------------ server: firing

        void Update()
        {
            if (!IsServer || !IsSpawned || Time.timeScale == 0f) return; // solo pause
            var flow = GameFlowController.Instance;
            if (flow == null || flow.State != GameState.Playing || !m_Health.IsAlive) return;

            var db = GameDatabase.Instance;
            for (int i = 0; i < m_Weapons.Count; i++)
            {
                var slot = m_Weapons[i];
                var weapon = db.GetWeapon(slot.Id);
                if (weapon == null) continue;

                if (weapon.Kind == WeaponKind.Orbit)
                {
                    WeaponLogic.TickOrbit(this, weapon, slot.Level, NetworkManager.ServerTime.Time, m_OrbitHits);
                    continue;
                }

                m_Cooldowns[i] -= Time.deltaTime;
                if (m_Cooldowns[i] > 0f) continue;
                m_Cooldowns[i] = weapon.CooldownAt(slot.Level) * CooldownMultiplier;
                WeaponLogic.Fire(this, weapon, slot.Level);
            }
        }

        // ------------------------------------------------------------------ server: upgrades

        public void ServerGrantUpgrade()
        {
            if (m_PendingUpgrades.Value < byte.MaxValue) m_PendingUpgrades.Value++;
            if (m_ServerOffers.Count == 0) ServerGenerateOffers();
        }

        void ServerGenerateOffers()
        {
            var db = GameDatabase.Instance;
            var candidates = new List<UpgradeOffer>();

            foreach (var w in db.Weapons)
            {
                int level = WeaponLevel(w.Id);
                if (level >= WeaponDefinition.MaxLevel) continue;
                if (level == 0 && m_Weapons.Count >= MaxWeapons) continue;
                candidates.Add(new UpgradeOffer { Kind = UpgradeKind.Weapon, Id = (byte)w.Id, NextLevel = (byte)(level + 1) });
            }

            foreach (var p in db.Passives)
            {
                int level = PassiveLevel(p.Id);
                if (level >= PassiveDefinition.MaxLevel) continue;
                if (level == 0 && m_Passives.Count >= MaxPassives) continue;
                candidates.Add(new UpgradeOffer { Kind = UpgradeKind.Passive, Id = (byte)p.Id, NextLevel = (byte)(level + 1) });
            }

            // Fisher-Yates shuffle, then take three.
            for (int i = candidates.Count - 1; i > 0; i--)
            {
                int j = UnityEngine.Random.Range(0, i + 1);
                (candidates[i], candidates[j]) = (candidates[j], candidates[i]);
            }

            var set = new UpgradeOfferSet { Serial = ++m_OfferSerial };
            int count = Mathf.Min(3, candidates.Count);
            for (int i = 0; i < count; i++) set.Set(i, candidates[i]);
            if (count == 0)
            {
                set.Set(0, new UpgradeOffer { Kind = UpgradeKind.Heal });
                count = 1;
            }
            set.Count = (byte)count;

            m_ServerOffers = set;
            ReceiveOffersRpc(set);
        }

        [Rpc(SendTo.Server, InvokePermission = RpcInvokePermission.Owner)]
        public void ChooseUpgradeRpc(int serial, byte index)
        {
            if (m_PendingUpgrades.Value == 0 || serial != m_ServerOffers.Serial || index >= m_ServerOffers.Count) return;

            Apply(m_ServerOffers.Get(index));
            m_PendingUpgrades.Value--;
            m_Health.ServerSetInvulnerable(1f);
            m_ServerOffers = default;

            if (m_PendingUpgrades.Value > 0) ServerGenerateOffers();
            else ReceiveOffersRpc(default);
        }

        void Apply(UpgradeOffer offer)
        {
            switch (offer.Kind)
            {
                case UpgradeKind.Weapon:
                    SetWeaponLevel((WeaponId)offer.Id, offer.NextLevel);
                    break;
                case UpgradeKind.Passive:
                    SetPassiveLevel((PassiveId)offer.Id, offer.NextLevel);
                    break;
                case UpgradeKind.Heal:
                    m_Health.ServerHeal(30);
                    break;
            }
        }

        void SetWeaponLevel(WeaponId id, byte level)
        {
            for (int i = 0; i < m_Weapons.Count; i++)
            {
                if (m_Weapons[i].Id != id) continue;
                m_Weapons[i] = new WeaponSlot { Id = id, Level = level };
                return;
            }
            if (m_Weapons.Count < MaxWeapons) m_Weapons.Add(new WeaponSlot { Id = id, Level = level });
        }

        void SetPassiveLevel(PassiveId id, byte level)
        {
            for (int i = 0; i < m_Passives.Count; i++)
            {
                if (m_Passives[i].Id != id) continue;
                m_Passives[i] = new PassiveSlot { Id = id, Level = level };
                return;
            }
            if (m_Passives.Count < MaxPassives) m_Passives.Add(new PassiveSlot { Id = id, Level = level });
        }

        [Rpc(SendTo.Owner)]
        void ReceiveOffersRpc(UpgradeOfferSet offers)
        {
            ClientOffers = offers;
            OffersChanged?.Invoke();
        }

        // ------------------------------------------------------------------ persistence

        public void SaveTo(PlayerSession session)
        {
            session.Weapons.Clear();
            foreach (var w in m_Weapons) session.Weapons.Add(w);
            session.Passives.Clear();
            foreach (var p in m_Passives) session.Passives.Add(p);
            session.PendingUpgrades = m_PendingUpgrades.Value;
        }

        public void RestoreFrom(PlayerSession session)
        {
            m_Weapons.Clear();
            foreach (var w in session.Weapons) m_Weapons.Add(w);
            m_Passives.Clear();
            foreach (var p in session.Passives) m_Passives.Add(p);
            m_PendingUpgrades.Value = (byte)session.PendingUpgrades;
            m_ServerOffers = default;
            if (m_PendingUpgrades.Value > 0) ServerGenerateOffers();
        }

        void HandleWeaponsChanged(NetworkListEvent<WeaponSlot> change) => LoadoutChanged?.Invoke();
        void HandlePassivesChanged(NetworkListEvent<PassiveSlot> change) => LoadoutChanged?.Invoke();
    }
}
