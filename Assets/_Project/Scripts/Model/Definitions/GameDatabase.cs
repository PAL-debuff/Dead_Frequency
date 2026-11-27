using UnityEngine;

namespace DeadFrequency.Model
{
    /// <summary>
    /// Index of all gameplay data assets, loaded from Resources so server and clients share one source of truth.
    /// Only ids travel over the network, never the data itself.
    /// </summary>
    [CreateAssetMenu(menuName = "Dead Frequency/Game Database")]
    public sealed class GameDatabase : ScriptableObject
    {
        public WeaponDefinition[] Weapons;
        public PassiveDefinition[] Passives;
        public ZombieDefinition[] Zombies;

        static GameDatabase s_Instance;

        public static GameDatabase Instance
        {
            get
            {
                if (s_Instance == null) s_Instance = Resources.Load<GameDatabase>("GameDatabase");
                return s_Instance;
            }
        }

        public WeaponDefinition GetWeapon(WeaponId id)
        {
            foreach (var w in Weapons)
                if (w.Id == id) return w;
            return null;
        }

        public PassiveDefinition GetPassive(PassiveId id)
        {
            foreach (var p in Passives)
                if (p.Id == id) return p;
            return null;
        }

        public ZombieDefinition GetZombie(ZombieType type)
        {
            foreach (var z in Zombies)
                if (z.Type == type) return z;
            return Zombies[0];
        }

        public static WeaponId StartingWeapon(CharacterId character) => character switch
        {
            CharacterId.Firefighter => WeaponId.FireAxe,
            CharacterId.Police => WeaponId.Pistol,
            CharacterId.Medic => WeaponId.Taser,
            _ => WeaponId.NailGun,
        };
    }
}
