using UnityEngine;

namespace DeadFrequency.Model
{
    public enum WeaponId : byte
    {
        Pistol = 0,
        Shotgun = 1,
        FireAxe = 2,
        NailGun = 3,
        Taser = 4,
        Drone = 5,
    }

    public enum WeaponKind : byte
    {
        /// <summary>Instant bullet toward the nearest zombie, optionally piercing.</summary>
        Hitscan,
        /// <summary>Cone of pellets.</summary>
        Spread,
        /// <summary>Melee sweep in front of the player.</summary>
        MeleeArc,
        /// <summary>Lightning that jumps between nearby zombies.</summary>
        Chain,
        /// <summary>Blades orbiting the player; positions derive from server time, so nothing is sent.</summary>
        Orbit,
    }

    /// <summary>Data for one weapon. Behaviour is chosen by <see cref="Kind"/>; numbers scale with level.</summary>
    [CreateAssetMenu(menuName = "Dead Frequency/Weapon")]
    public sealed class WeaponDefinition : ScriptableObject
    {
        public const int MaxLevel = 5;

        public WeaponId Id;
        public string DisplayName;
        [TextArea] public string Description;
        public WeaponKind Kind;

        [Header("Damage")]
        public float Damage = 10f;
        public float DamagePerLevel = 3f;

        [Header("Rate")]
        public float Cooldown = 1f;
        [Tooltip("Cooldown multiplier applied per level above 1.")]
        public float CooldownPerLevel = 0.92f;

        [Header("Shape")]
        public float Range = 12f;
        public int Count = 1;
        [Tooltip("Gain +1 count every N levels (0 = never).")]
        public int CountEveryLevels;
        public int Pierce;
        public float ArcDegrees = 30f;
        public float Knockback = 0.2f;

        [Header("Visuals")]
        public Color FxColor = new Color(1f, 0.85f, 0.4f);

        public float DamageAt(int level) => Damage + DamagePerLevel * (level - 1);
        public float CooldownAt(int level) => Cooldown * Mathf.Pow(CooldownPerLevel, level - 1);
        public int CountAt(int level) => Count + (CountEveryLevels > 0 ? (level - 1) / CountEveryLevels : 0);

        public string UpgradeText(int nextLevel)
        {
            if (nextLevel <= 1) return Description;
            string text = $"+{DamagePerLevel:0.#} damage, {Mathf.RoundToInt((1f - CooldownPerLevel) * 100f)}% faster";
            if (CountEveryLevels > 0 && (nextLevel - 1) % CountEveryLevels == 0) text += ", +1 " + CountNoun;
            return text;
        }

        string CountNoun => Kind switch
        {
            WeaponKind.Spread => "pellet",
            WeaponKind.Chain => "jump",
            WeaponKind.Orbit => "drone",
            _ => "shot",
        };
    }
}
