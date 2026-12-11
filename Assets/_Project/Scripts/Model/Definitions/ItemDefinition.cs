using UnityEngine;

namespace DeadFrequency.Model
{
    public enum ItemId : byte
    {
        None = 0,
        FuelCan = 1,
        SparkPlug = 2,
        Battery = 3,
        CircuitBoard = 4,
        Bandage = 5,
        Antiseptic = 6,
        ScrapMetal = 7,
        Gunpowder = 8,
        Antenna = 9,
        AmmoBox = 10,
    }

    /// <summary>A scavengeable supply. Some can be processed at the workbench into another item.</summary>
    [CreateAssetMenu(menuName = "Dead Frequency/Item")]
    public sealed class ItemDefinition : ScriptableObject
    {
        public ItemId Id;
        public string DisplayName;
        public Color Color = Color.white;
        public Vector3 Size = new Vector3(0.4f, 0.4f, 0.4f);
        [Tooltip("Heavy items slow the carrier down (except the Firefighter).")]
        public bool IsHeavy;
        [Tooltip("Workbench output, or None if this item can't be processed.")]
        public ItemId ProcessesInto;
        public float ProcessSeconds = 3f;

        public bool CanProcess => ProcessesInto != ItemId.None;
    }
}
