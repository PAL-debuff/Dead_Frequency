using System.Collections.Generic;
using DeadFrequency.Model;
using UnityEngine;

namespace DeadFrequency.UI
{
    /// <summary>
    /// White silhouette icons from Resources/Icons (drawn by tools/make_icons.py). The UI tints them, so one
    /// sprite serves every state colour.
    /// </summary>
    public static class UIIcons
    {
        static readonly Dictionary<string, Sprite> s_Cache = new();

        public static Sprite Get(string name)
        {
            if (s_Cache.TryGetValue(name, out var sprite)) return sprite;
            sprite = Resources.Load<Sprite>("Icons/" + name);
            if (sprite == null)
            {
                // Imported as a plain texture (e.g. a fresh clone before the import settings applied): wrap it.
                var tex = Resources.Load<Texture2D>("Icons/" + name);
                if (tex != null) sprite = Sprite.Create(tex, new Rect(0, 0, tex.width, tex.height), new Vector2(0.5f, 0.5f));
            }
            s_Cache[name] = sprite;
            return sprite;
        }

        public static Sprite Weapon(WeaponId id) => Get(id switch
        {
            WeaponId.Pistol => "weapon_pistol",
            WeaponId.Shotgun => "weapon_shotgun",
            WeaponId.FireAxe => "weapon_axe",
            WeaponId.NailGun => "weapon_nailgun",
            WeaponId.Taser => "weapon_taser",
            _ => "weapon_drone",
        });

        public static Sprite Passive(PassiveId id) => Get(id switch
        {
            PassiveId.Kevlar => "passive_kevlar",
            PassiveId.Sneakers => "passive_sneakers",
            PassiveId.EnergyDrink => "passive_energy",
            PassiveId.Magnet => "passive_magnet",
            PassiveId.FirstAid => "passive_firstaid",
            _ => "passive_scope",
        });

        public static Sprite Item(ItemId id) => Get(id switch
        {
            ItemId.FuelCan => "item_fuel",
            ItemId.SparkPlug => "item_sparkplug",
            ItemId.Battery => "item_battery",
            ItemId.CircuitBoard => "item_circuit",
            ItemId.Bandage => "item_bandage",
            ItemId.Antiseptic => "item_antiseptic",
            ItemId.ScrapMetal => "item_scrap",
            ItemId.Gunpowder => "item_gunpowder",
            ItemId.Antenna => "item_antenna",
            _ => "item_ammo",
        });

        public static Sprite Station(StationType type) => Get(type switch
        {
            StationType.Radio => "station_radio",
            StationType.Generator => "station_generator",
            StationType.MedTent => "station_medtent",
            _ => "station_armory",
        });
    }
}
