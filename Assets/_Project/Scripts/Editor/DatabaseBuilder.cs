using DeadFrequency.Model;
using UnityEditor;
using UnityEngine;

namespace DeadFrequency.EditorTools
{
    /// <summary>
    /// Creates or updates the gameplay data assets (weapons, passives, zombies) and the GameDatabase.
    /// Balancing values live here in one place; tweak and rebuild, or edit the assets in the Inspector.
    /// </summary>
    static class DatabaseBuilder
    {
        const string Folder = "Assets/_Project/ScriptableObjects";
        const string DatabasePath = "Assets/_Project/Resources/GameDatabase.asset";

        public static GameDatabase Build()
        {
            var db = Load<GameDatabase>(DatabasePath);
            db.Weapons = new[]
            {
                Weapon(WeaponId.Pistol, "9mm Pistol", "Fires at the nearest zombie.", WeaponKind.Hitscan,
                    damage: 12, perLevel: 4, cooldown: 0.85f, range: 14, count: 1, countEvery: 2, pierce: 0, arc: 0, knock: 0.15f, new Color(1f, 0.85f, 0.4f)),
                Weapon(WeaponId.Shotgun, "Shotgun", "A cone of pellets. Brutal up close.", WeaponKind.Spread,
                    damage: 7, perLevel: 2, cooldown: 1.5f, range: 8, count: 5, countEvery: 2, pierce: 0, arc: 40, knock: 0.5f, new Color(1f, 0.6f, 0.25f)),
                Weapon(WeaponId.FireAxe, "Fire Axe", "Wide melee sweep that knocks zombies back.", WeaponKind.MeleeArc,
                    damage: 26, perLevel: 8, cooldown: 1.15f, range: 2.8f, count: 1, countEvery: 0, pierce: 0, arc: 150, knock: 0.8f, new Color(1f, 0.45f, 0.2f)),
                Weapon(WeaponId.NailGun, "Nail Gun", "Rapid nails that pierce through two zombies.", WeaponKind.Hitscan,
                    damage: 8, perLevel: 2.5f, cooldown: 0.4f, range: 12, count: 1, countEvery: 3, pierce: 2, arc: 0, knock: 0.05f, new Color(0.85f, 0.85f, 0.95f)),
                Weapon(WeaponId.Taser, "Defib Taser", "Lightning that jumps between zombies.", WeaponKind.Chain,
                    damage: 14, perLevel: 4, cooldown: 1.8f, range: 10, count: 3, countEvery: 1, pierce: 0, arc: 0, knock: 0.1f, new Color(0.45f, 0.8f, 1f)),
                Weapon(WeaponId.Drone, "Blade Drones", "Drones circle you and slice anything close.", WeaponKind.Orbit,
                    damage: 9, perLevel: 3, cooldown: 0f, range: 2.6f, count: 2, countEvery: 1, pierce: 0, arc: 0, knock: 0.2f, new Color(0.3f, 0.9f, 1f)),
            };
            db.Passives = new[]
            {
                Passive(PassiveId.Kevlar, "Kevlar Vest", "Take {0:P0} less damage.", 0.08f),
                Passive(PassiveId.Sneakers, "Running Shoes", "Move {0:P0} faster.", 0.08f),
                Passive(PassiveId.EnergyDrink, "Energy Drink", "Weapons fire {0:P0} faster.", 0.07f),
                Passive(PassiveId.Magnet, "Magnet", "Pick up XP from {0:P0} further away.", 0.3f),
                Passive(PassiveId.FirstAid, "First Aid Kit", "Regenerate {0} HP per second.", 0.5f),
                Passive(PassiveId.Scope, "Rifle Scope", "+{0:P0} critical hit chance.", 0.05f),
            };
            db.Zombies = new[]
            {
                Zombie(ZombieType.Walker, "Walker", hp: 22, speed: 2.1f, damage: 8, cooldown: 0.9f, radius: 0.4f, scale: 1f, resist: 0f, xp: 1,
                    new Color(0.45f, 0.55f, 0.38f), new Color(0.32f, 0.30f, 0.35f)),
                Zombie(ZombieType.Runner, "Runner", hp: 14, speed: 4.6f, damage: 6, cooldown: 0.7f, radius: 0.35f, scale: 0.9f, resist: 0f, xp: 1,
                    new Color(0.55f, 0.5f, 0.4f), new Color(0.55f, 0.15f, 0.12f)),
                Zombie(ZombieType.Crawler, "Crawler", hp: 9, speed: 3.4f, damage: 5, cooldown: 0.6f, radius: 0.3f, scale: 0.65f, resist: 0f, xp: 1,
                    new Color(0.5f, 0.45f, 0.5f), new Color(0.25f, 0.25f, 0.25f)),
                Zombie(ZombieType.Brute, "Riot Brute", hp: 320, speed: 1.6f, damage: 25, cooldown: 1.4f, radius: 0.8f, scale: 1.8f, resist: 0.85f, xp: 12,
                    new Color(0.38f, 0.48f, 0.35f), new Color(0.15f, 0.2f, 0.3f)),
            };
            db.Items = new[]
            {
                Item(ItemId.FuelCan, "Fuel Can", new Color(0.85f, 0.15f, 0.1f), new Vector3(0.4f, 0.55f, 0.25f), heavy: true),
                Item(ItemId.SparkPlug, "Spark Plug", new Color(0.78f, 0.78f, 0.82f), new Vector3(0.18f, 0.38f, 0.18f)),
                Item(ItemId.Battery, "Car Battery", new Color(0.95f, 0.75f, 0.1f), new Vector3(0.45f, 0.32f, 0.3f), heavy: true),
                Item(ItemId.CircuitBoard, "Circuit Board", new Color(0.1f, 0.65f, 0.25f), new Vector3(0.5f, 0.08f, 0.4f)),
                Item(ItemId.Bandage, "Bandages", new Color(0.95f, 0.95f, 0.92f), new Vector3(0.3f, 0.25f, 0.3f)),
                Item(ItemId.Antiseptic, "Antiseptic", new Color(0.3f, 0.6f, 1f), new Vector3(0.2f, 0.42f, 0.2f)),
                Item(ItemId.ScrapMetal, "Scrap Metal", new Color(0.5f, 0.52f, 0.55f), new Vector3(0.5f, 0.2f, 0.4f), processesInto: ItemId.Antenna),
                Item(ItemId.Gunpowder, "Gunpowder", new Color(0.3f, 0.26f, 0.22f), new Vector3(0.35f, 0.35f, 0.35f), processesInto: ItemId.AmmoBox),
                Item(ItemId.Antenna, "Antenna", new Color(0.88f, 0.88f, 0.95f), new Vector3(0.12f, 0.75f, 0.12f)),
                Item(ItemId.AmmoBox, "Ammo Box", new Color(0.42f, 0.47f, 0.2f), new Vector3(0.5f, 0.3f, 0.3f)),
            };
            db.Recipes = new[]
            {
                Recipe("Radio_Signal", StationType.Radio, "Radio Signal", "sends an evac signal", ItemId.Battery, ItemId.CircuitBoard, ItemId.Antenna),
                Recipe("Generator_A", StationType.Generator, "Power Up", "turrets for 60s", ItemId.FuelCan, ItemId.SparkPlug),
                Recipe("Generator_B", StationType.Generator, "Power Up", "turrets for 60s", ItemId.FuelCan, ItemId.Battery),
                Recipe("MedTent", StationType.MedTent, "Field Medicine", "heal + revive all", ItemId.Bandage, ItemId.Antiseptic),
                Recipe("Armory_A", StationType.Armory, "Ammo Run", "free upgrade for all", ItemId.AmmoBox, ItemId.ScrapMetal),
                Recipe("Armory_B", StationType.Armory, "Ammo Run", "free upgrade for all", ItemId.AmmoBox, ItemId.Gunpowder),
            };
            EditorUtility.SetDirty(db);
            return db;
        }

        static ItemDefinition Item(ItemId id, string name, Color color, Vector3 size, bool heavy = false, ItemId processesInto = ItemId.None)
        {
            var item = Load<ItemDefinition>($"{Folder}/Items/{id}.asset");
            item.Id = id;
            item.DisplayName = name;
            item.Color = color;
            item.Size = size;
            item.IsHeavy = heavy;
            item.ProcessesInto = processesInto;
            item.ProcessSeconds = 3f;
            EditorUtility.SetDirty(item);
            return item;
        }

        static RecipeDefinition Recipe(string file, StationType station, string orderName, string reward, params ItemId[] items)
        {
            var recipe = Load<RecipeDefinition>($"{Folder}/Recipes/{file}.asset");
            recipe.Station = station;
            recipe.OrderName = orderName;
            recipe.RewardText = reward;
            recipe.Items = items;
            EditorUtility.SetDirty(recipe);
            return recipe;
        }

        static WeaponDefinition Weapon(WeaponId id, string name, string description, WeaponKind kind, float damage, float perLevel,
            float cooldown, float range, int count, int countEvery, int pierce, float arc, float knock, Color color)
        {
            var w = Load<WeaponDefinition>($"{Folder}/Weapons/{id}.asset");
            w.Id = id;
            w.DisplayName = name;
            w.Description = description;
            w.Kind = kind;
            w.Damage = damage;
            w.DamagePerLevel = perLevel;
            w.Cooldown = cooldown;
            w.CooldownPerLevel = 0.9f;
            w.Range = range;
            w.Count = count;
            w.CountEveryLevels = countEvery;
            w.Pierce = pierce;
            w.ArcDegrees = arc;
            w.Knockback = knock;
            w.FxColor = color;
            EditorUtility.SetDirty(w);
            return w;
        }

        static PassiveDefinition Passive(PassiveId id, string name, string description, float value)
        {
            var p = Load<PassiveDefinition>($"{Folder}/Passives/{id}.asset");
            p.Id = id;
            p.DisplayName = name;
            p.Description = description;
            p.ValuePerLevel = value;
            EditorUtility.SetDirty(p);
            return p;
        }

        static ZombieDefinition Zombie(ZombieType type, string name, float hp, float speed, float damage, float cooldown,
            float radius, float scale, float resist, int xp, Color skin, Color clothes)
        {
            var z = Load<ZombieDefinition>($"{Folder}/Zombies/{type}.asset");
            z.Type = type;
            z.DisplayName = name;
            z.MaxHealth = hp;
            z.MoveSpeed = speed;
            z.ContactDamage = damage;
            z.AttackCooldown = cooldown;
            z.Radius = radius;
            z.Scale = scale;
            z.KnockbackResist = resist;
            z.Xp = xp;
            z.SkinColor = skin;
            z.ClothesColor = clothes;
            EditorUtility.SetDirty(z);
            return z;
        }

        static T Load<T>(string path) where T : ScriptableObject
        {
            var asset = AssetDatabase.LoadAssetAtPath<T>(path);
            if (asset != null) return asset;
            EnsureFolder(System.IO.Path.GetDirectoryName(path).Replace('\\', '/'));
            asset = ScriptableObject.CreateInstance<T>();
            AssetDatabase.CreateAsset(asset, path);
            return asset;
        }

        public static void EnsureFolder(string folder)
        {
            if (AssetDatabase.IsValidFolder(folder)) return;
            string parent = System.IO.Path.GetDirectoryName(folder).Replace('\\', '/');
            EnsureFolder(parent);
            AssetDatabase.CreateFolder(parent, System.IO.Path.GetFileName(folder));
        }
    }
}
