namespace DeadFrequency.Model
{
    public enum CharacterId : byte
    {
        Firefighter = 0,
        Police = 1,
        Medic = 2,
        Engineer = 3,
    }

    public readonly struct CharacterInfo
    {
        public readonly string Name;
        public readonly string Role;
        public readonly string StartingWeapon;
        public readonly string Perk;

        public CharacterInfo(string name, string role, string startingWeapon, string perk)
        {
            Name = name;
            Role = role;
            StartingWeapon = startingWeapon;
            Perk = perk;
        }
    }

    /// <summary>
    /// Static character data for the lobby. Gameplay stats move to ScriptableObjects once weapons exist.
    /// </summary>
    public static class CharacterCatalog
    {
        public const int Count = 4;

        static readonly CharacterInfo[] s_Infos =
        {
            new CharacterInfo("HANK", "Firefighter", "Fire Axe", "+20 max HP. Carries heavy supplies without slowing down."),
            new CharacterInfo("REYES", "Police Officer", "9mm Pistol", "+10% crit chance. Bullets pierce one extra zombie."),
            new CharacterInfo("MEI", "Paramedic", "Defib Taser", "Heals nearby allies 1 HP/s. Revives twice as fast."),
            new CharacterInfo("DEX", "Engineer", "Sentry Turret", "Crafts at the workbench twice as fast."),
        };

        public static CharacterInfo Get(CharacterId id) => s_Infos[(int)id % Count];

        public static CharacterId Cycle(CharacterId id, int direction)
        {
            int next = ((int)id + direction) % Count;
            if (next < 0) next += Count;
            return (CharacterId)next;
        }
    }
}
