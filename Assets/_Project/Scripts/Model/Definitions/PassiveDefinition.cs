using UnityEngine;

namespace DeadFrequency.Model
{
    public enum PassiveId : byte
    {
        Kevlar = 0,
        Sneakers = 1,
        EnergyDrink = 2,
        Magnet = 3,
        FirstAid = 4,
        Scope = 5,
    }

    /// <summary>A stat-boosting item. Effects are read by <c>PlayerLoadout</c>'s derived stats.</summary>
    [CreateAssetMenu(menuName = "Dead Frequency/Passive")]
    public sealed class PassiveDefinition : ScriptableObject
    {
        public const int MaxLevel = 5;

        public PassiveId Id;
        public string DisplayName;
        [Tooltip("Shown on upgrade cards. {0} is replaced with the per-level value.")]
        public string Description;
        public float ValuePerLevel;

        public string UpgradeText() => string.Format(Description, ValuePerLevel);
    }
}
