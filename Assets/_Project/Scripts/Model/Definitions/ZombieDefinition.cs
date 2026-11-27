using UnityEngine;

namespace DeadFrequency.Model
{
    public enum ZombieType : byte
    {
        Walker = 0,
        Runner = 1,
        Crawler = 2,
        Brute = 3,
    }

    [CreateAssetMenu(menuName = "Dead Frequency/Zombie")]
    public sealed class ZombieDefinition : ScriptableObject
    {
        public ZombieType Type;
        public string DisplayName;
        public float MaxHealth = 20f;
        public float MoveSpeed = 2f;
        public float ContactDamage = 10f;
        public float AttackCooldown = 0.9f;
        public float Radius = 0.4f;
        public float Scale = 1f;
        [Range(0f, 1f)] public float KnockbackResist;
        public int Xp = 1;
        public Color SkinColor = new Color(0.45f, 0.55f, 0.4f);
        public Color ClothesColor = new Color(0.3f, 0.3f, 0.35f);
    }
}
