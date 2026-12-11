using UnityEngine;

namespace DeadFrequency.Model
{
    public enum StationType : byte
    {
        Radio = 0,
        Generator = 1,
        MedTent = 2,
        Armory = 3,
    }

    /// <summary>
    /// A combination of items a delivery station accepts. The station fills one slot per delivered item;
    /// when every slot is filled, the order completes and its reward is granted.
    /// </summary>
    [CreateAssetMenu(menuName = "Dead Frequency/Recipe")]
    public sealed class RecipeDefinition : ScriptableObject
    {
        public const int MaxItems = 4;

        public StationType Station;
        public string OrderName;
        public string RewardText;
        public ItemId[] Items;

        public byte FullMask => (byte)((1 << Items.Length) - 1);
    }
}
