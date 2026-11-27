using DeadFrequency.Core;
using TMPro;
using UnityEngine;

namespace DeadFrequency.EditorTools
{
    /// <summary>
    /// Lays out the placeholder Halden Crossing map (120 x 120 m) with primitives:
    /// a crossroads, a central camp, and the four scavenging zones from the design doc.
    /// Obstacles are on the Obstacle layer so they block players (and later zombies and NavMesh).
    /// </summary>
    static class MapBuilder
    {
        const float Half = 60f;
        static readonly System.Random s_Random = new(1337);

        static Material Concrete => ProjectBuilder.GetMat("Concrete", GameColors.Hex(0x4A4A4C));
        static Material Asphalt => ProjectBuilder.GetMat("Asphalt", GameColors.Hex(0x26272A), 0.25f);
        static Material Sidewalk => ProjectBuilder.GetMat("Sidewalk", GameColors.Hex(0x5E5C58));
        static Material LaneWhite => ProjectBuilder.GetMat("LaneWhite", GameColors.Hex(0xC9C6BC));
        static Material LaneYellow => ProjectBuilder.GetMat("LaneYellow", GameColors.Hex(0xD9A62B));
        static Material Barrier => ProjectBuilder.GetMat("BarrierConcrete", GameColors.Hex(0x8C8A84));
        static Material Orange => ProjectBuilder.GetMat("SafetyOrange", GameColors.Hex(0xE8641C));
        static Material Building => ProjectBuilder.GetMat("Building", GameColors.Hex(0x3A3D42));
        static Material BuildingTrim => ProjectBuilder.GetMat("BuildingTrim", GameColors.Hex(0x55585E));
        static Material Sandbag => ProjectBuilder.GetMat("Sandbag", GameColors.Hex(0x8A7A55));
        static Material Container => ProjectBuilder.GetMat("ContainerRust", GameColors.Hex(0x8E3B26));
        static Material ContainerBlue => ProjectBuilder.GetMat("ContainerBlue", GameColors.Hex(0x2E5A7A));
        static Material Metal => ProjectBuilder.GetMat("Metal", GameColors.Hex(0x6B6E73), 0.5f);
        static Material Glass => ProjectBuilder.GetMat("GlassDark", GameColors.Hex(0x1B2630), 0.9f);
        static Material Lamp => ProjectBuilder.GetMat("LampGlow", Color.white, 0.5f, GameColors.Hex(0xFFD08A) * 2f);
        static Material RedLight => ProjectBuilder.GetMat("RedBeacon", GameColors.Hex(0xFF2A1A), 0.5f, GameColors.Hex(0xFF2A1A) * 3f);
        static Material Helipad => ProjectBuilder.GetMat("Helipad", GameColors.Hex(0x2F3A2F));
        static Material SchoolBus => ProjectBuilder.GetMat("SchoolBus", GameColors.Hex(0xE0A21F));

        static readonly string[] s_CarModels = { "Vehicle_Sports", "Vehicle_Pickup", "Vehicle_Sports_Armored", "Vehicle_Pickup_Armored" };

        static readonly Color[] s_CarColors =
        {
            GameColors.Hex(0x8C2B25), GameColors.Hex(0x2D4E73), GameColors.Hex(0xBEBBB3),
            GameColors.Hex(0x2F3133), GameColors.Hex(0x4F6B3A), GameColors.Hex(0x9A8A6A),
        };

        public static void Build(Transform root)
        {
            BuildGround(root);
            BuildBoundary(root);
            BuildCamp(Group(root, "Camp", Vector3.zero));
            BuildGasStation(Group(root, "Zone_GasStation", new Vector3(-22f, 0f, 40f)));
            BuildStripMall(Group(root, "Zone_StripMall", new Vector3(44f, 0f, 18f)));
            BuildHighwayCrash(Group(root, "Zone_HighwayCrash", new Vector3(-38f, 0f, -4f)));
            BuildContainerYard(Group(root, "Zone_ContainerYard", new Vector3(30f, 0f, -40f)));
            BuildSchoolBusLot(Group(root, "Zone_BusLot", new Vector3(-30f, 0f, -42f)));
            BuildStreetProps(Group(root, "StreetProps", Vector3.zero));
            BuildClutter(Group(root, "Clutter", Vector3.zero));
        }

        // ------------------------------------------------------------------ base

        static void BuildGround(Transform root)
        {
            var g = Group(root, "Ground", Vector3.zero);
            ProjectBuilder.Prim(PrimitiveType.Plane, "Ground", g, Vector3.zero, new Vector3(14f, 1f, 14f), Concrete, true, GameConstants.Layers.Ground);

            // Crossroads: an east-west and a north-south road, 14 m wide, with sidewalks.
            Decal(g, "Road_EW", new Vector3(0f, 0.01f, 0f), new Vector3(Half * 2f, 14f), Asphalt);
            Decal(g, "Road_NS", new Vector3(0f, 0.012f, 0f), new Vector3(14f, Half * 2f), Asphalt);
            Decal(g, "Sidewalk_N", new Vector3(0f, 0.008f, 8.5f), new Vector3(Half * 2f, 3f), Sidewalk);
            Decal(g, "Sidewalk_S", new Vector3(0f, 0.008f, -8.5f), new Vector3(Half * 2f, 3f), Sidewalk);
            Decal(g, "Sidewalk_E", new Vector3(8.5f, 0.009f, 0f), new Vector3(3f, Half * 2f), Sidewalk);
            Decal(g, "Sidewalk_W", new Vector3(-8.5f, 0.009f, 0f), new Vector3(3f, Half * 2f), Sidewalk);

            for (float x = -Half + 2f; x < Half; x += 6f)
                if (Mathf.Abs(x) > 9f) Decal(g, "Lane", new Vector3(x, 0.02f, 0f), new Vector3(3f, 0.25f), LaneYellow);
            for (float z = -Half + 2f; z < Half; z += 6f)
                if (Mathf.Abs(z) > 9f) Decal(g, "Lane", new Vector3(0f, 0.02f, z), new Vector3(0.25f, 3f), LaneYellow);

            // Crosswalk stripes around the intersection.
            for (int i = -3; i <= 3; i++)
            {
                Decal(g, "Crosswalk", new Vector3(i * 1.6f, 0.02f, 11f), new Vector3(0.8f, 3f), LaneWhite);
                Decal(g, "Crosswalk", new Vector3(i * 1.6f, 0.02f, -11f), new Vector3(0.8f, 3f), LaneWhite);
                Decal(g, "Crosswalk", new Vector3(11f, 0.02f, i * 1.6f), new Vector3(3f, 0.8f), LaneWhite);
                Decal(g, "Crosswalk", new Vector3(-11f, 0.02f, i * 1.6f), new Vector3(3f, 0.8f), LaneWhite);
            }
        }

        static void BuildBoundary(Transform root)
        {
            var g = Group(root, "Boundary", Vector3.zero);
            const float h = 3f, t = 2f;
            Block(g, "Wall_N", new Vector3(0f, h / 2f, Half + t / 2f), new Vector3(Half * 2f + t * 2f, h, t), Barrier);
            Block(g, "Wall_S", new Vector3(0f, h / 2f, -Half - t / 2f), new Vector3(Half * 2f + t * 2f, h, t), Barrier);
            Block(g, "Wall_E", new Vector3(Half + t / 2f, h / 2f, 0f), new Vector3(t, h, Half * 2f), Barrier);
            Block(g, "Wall_W", new Vector3(-Half - t / 2f, h / 2f, 0f), new Vector3(t, h, Half * 2f), Barrier);

            // Hazard stripes along the top of the military wall.
            for (float x = -Half; x <= Half; x += 4f)
            {
                Deco(g, "Stripe", new Vector3(x, h + 0.05f, Half + t / 2f), new Vector3(2f, 0.1f, t + 0.02f), Orange);
                Deco(g, "Stripe", new Vector3(x, h + 0.05f, -Half - t / 2f), new Vector3(2f, 0.1f, t + 0.02f), Orange);
            }
        }

        // ------------------------------------------------------------------ zones

        static void BuildCamp(Transform g)
        {
            Label(g, "SURVIVOR CAMP", new Vector3(0f, 0.05f, -15f), 4f);

            // Sandbag ring (radius ~13) with four openings along the roads.
            const float radius = 13f;
            for (int i = 0; i < 24; i++)
            {
                float angle = i * 15f;
                float mod = Mathf.Repeat(angle, 90f);
                if (mod < 16f || mod > 74f) continue; // gaps on the roads
                float r = angle * Mathf.Deg2Rad;
                var pos = new Vector3(Mathf.Sin(r) * radius, 0.45f, Mathf.Cos(r) * radius);
                Block(g, "Sandbags", pos, new Vector3(3.2f, 0.9f, 1f), Sandbag, angle);
            }

            // Radio tower (main objective placeholder) and helipad (evac zone placeholder).
            var tower = Group(g, "RadioTower", new Vector3(5f, 0f, 5f));
            Block(tower, "Base", new Vector3(0f, 0.5f, 0f), new Vector3(2.2f, 1f, 2.2f), Metal);
            Deco(tower, "Mast", new Vector3(0f, 7f, 0f), new Vector3(0.35f, 12f, 0.35f), Metal);
            Deco(tower, "Dish", new Vector3(0.6f, 9f, 0f), new Vector3(0.2f, 1.6f, 1.6f), BuildingTrim);
            Deco(tower, "Beacon", new Vector3(0f, 13.2f, 0f), new Vector3(0.5f, 0.5f, 0.5f), RedLight);

            var pad = Group(g, "Helipad", new Vector3(-5f, 0f, -5f));
            ProjectBuilder.Prim(PrimitiveType.Cylinder, "Pad", pad, new Vector3(0f, 0.03f, 0f), new Vector3(7f, 0.03f, 7f), Helipad, false);
            Deco(pad, "H_Left", new Vector3(-1.1f, 0.07f, 0f), new Vector3(0.5f, 0.02f, 3f), LaneWhite);
            Deco(pad, "H_Right", new Vector3(1.1f, 0.07f, 0f), new Vector3(0.5f, 0.02f, 3f), LaneWhite);
            Deco(pad, "H_Mid", new Vector3(0f, 0.07f, 0f), new Vector3(2.2f, 0.02f, 0.5f), LaneWhite);

        }

        static void BuildGasStation(Transform g)
        {
            Label(g, "GAS STATION", new Vector3(0f, 0.05f, -9f), 3.5f);
            // Canopy on four pillars, two fuel pumps underneath, shop behind.
            Deco(g, "Canopy", new Vector3(0f, 4.6f, 0f), new Vector3(14f, 0.5f, 9f), BuildingTrim);
            Deco(g, "CanopyStripe", new Vector3(0f, 4.6f, -4.52f), new Vector3(14f, 0.5f, 0.05f), Orange);
            foreach (var p in new[] { new Vector3(-6f, 0f, -3.5f), new Vector3(6f, 0f, -3.5f), new Vector3(-6f, 0f, 3.5f), new Vector3(6f, 0f, 3.5f) })
                Block(g, "Pillar", p + Vector3.up * 2.2f, new Vector3(0.5f, 4.4f, 0.5f), Metal);
            Block(g, "FuelPump", new Vector3(-2.5f, 0.8f, 0f), new Vector3(1f, 1.6f, 0.7f), Orange);
            Block(g, "FuelPump", new Vector3(2.5f, 0.8f, 0f), new Vector3(1f, 1.6f, 0.7f), Orange);
            var shop = Block(g, "Shop", new Vector3(0f, 2.5f, 11f), new Vector3(16f, 5f, 8f), Building);
            DressRow(g, shop, new[] { "building-d", "building-a" }, 2, 180f);
            Car(g, new Vector3(-9f, 0f, -1f), 80f);
            ArtLibrary.Dress(Block(g, "TankerTruck", new Vector3(11f, 1.4f, 4f), new Vector3(3f, 2.8f, 10f), Metal, 8f), ArtLibrary.Vehicle("Vehicle_Truck"));
        }

        static void BuildStripMall(Transform g)
        {
            Label(g, "STRIP MALL", new Vector3(-12f, 0.05f, -10f), 3.5f);
            // One long building facing west, split into three shops.
            var mall = Block(g, "Building", new Vector3(6f, 3f, 0f), new Vector3(10f, 6f, 36f), Building);
            DressRow(g, mall, new[] { "building-c", "building-h", "building-k" }, 3, -90f);
            string[] shops = { "PHARMACY", "ELECTRONICS", "HARDWARE" };
            for (int i = 0; i < 3; i++)
            {
                float z = 12f - i * 12f;
                Deco(g, "Sign", new Vector3(0.95f, 4.6f, z), new Vector3(0.1f, 1f, 7f), i == 0 ? ProjectBuilder.GetMat("PharmacyGreen", GameColors.Hex(0x1E7F45), 0.4f, GameColors.Hex(0x2AFF7A)) : BuildingTrim);
                Label(g, shops[i], new Vector3(-3f, 0.05f, z), 2.2f);
            }
            Block(g, "ShoppingCart", new Vector3(-4f, 0.5f, 3f), new Vector3(0.7f, 1f, 1f), Metal, 30f);
            Block(g, "Dumpster", new Vector3(-1.5f, 0.75f, -17f), new Vector3(2.4f, 1.5f, 1.4f), ProjectBuilder.GetMat("DumpsterGreen", GameColors.Hex(0x2F4A35)));
            Car(g, new Vector3(-8f, 0f, -4f), 0f);
            Car(g, new Vector3(-8f, 0f, 8f), 5f);
        }

        static void BuildHighwayCrash(Transform g)
        {
            Label(g, "HIGHWAY PILE-UP", new Vector3(4f, 0.05f, -10f), 3.5f);
            for (int i = 0; i < 9; i++)
                Car(g, new Vector3(-14f + i * 3.6f + Rand(-1f, 1f), 0f, Rand(-5f, 5f)), Rand(0f, 360f));
            ArtLibrary.Dress(Block(g, "OverturnedBus", new Vector3(-2f, 1.5f, 9f), new Vector3(11f, 3f, 3f), SchoolBus, 18f), ArtLibrary.Vehicle("Vehicle_Truck_Armored"));
            for (int i = 0; i < 4; i++)
                JerseyBarrier(g, new Vector3(10f, 0f, -6f + i * 2.4f), 90f);
            PoliceCar(g, new Vector3(12f, 0f, 4f), 120f);
        }

        static void BuildContainerYard(Transform g)
        {
            Label(g, "CONTAINER YARD", new Vector3(-10f, 0.05f, 8f), 3.5f);
            for (int row = 0; row < 3; row++)
            for (int col = 0; col < 3; col++)
            {
                if (row == 1 && col == 1) continue; // walkway in the middle
                var pos = new Vector3(col * 9f - 9f, 1.3f, row * 6f - 6f);
                var mat = (row + col) % 2 == 0 ? Container : ContainerBlue;
                var c = Block(g, "Container", pos, new Vector3(6f, 2.6f, 2.5f), mat, Rand(-4f, 4f));
                ArtLibrary.Dress(c, ArtLibrary.Env(mat == Container ? "Container_Red" : "Container_Green"), 0f, 1f, true);
                if ((row + col) % 3 == 0)
                {
                    var top = Block(g, "ContainerStacked", pos + Vector3.up * 2.6f, new Vector3(6f, 2.6f, 2.5f), mat == Container ? ContainerBlue : Container, Rand(-6f, 6f));
                    ArtLibrary.Dress(top, ArtLibrary.Env(mat == Container ? "Container_Green" : "Container_Red"), 0f, 1f, true);
                }
            }
        }

        static void BuildSchoolBusLot(Transform g)
        {
            Label(g, "BUS DEPOT", new Vector3(8f, 0.05f, 8f), 3.5f);
            ArtLibrary.Dress(Block(g, "SchoolBus", new Vector3(0f, 1.6f, 0f), new Vector3(3f, 3.2f, 11f), SchoolBus, 75f), ArtLibrary.Vehicle("Vehicle_Truck"));
            ArtLibrary.Dress(Block(g, "SchoolBus", new Vector3(-6f, 1.6f, -7f), new Vector3(3f, 3.2f, 11f), SchoolBus, 90f), ArtLibrary.Vehicle("Vehicle_Truck_Armored"));
            ArtLibrary.PropToHeight(ArtLibrary.Env("WaterTower"), g, new Vector3(-12f, 0f, 6f), 9f, 20f);
            Block(g, "Shelter", new Vector3(9f, 1.4f, -6f), new Vector3(4f, 2.8f, 1.5f), Glass);
            Car(g, new Vector3(6f, 0f, 2f), 200f);
        }

        static void BuildStreetProps(Transform g)
        {
            // Street lights and cones lining the roads.
            for (float x = -50f; x <= 50f; x += 16f)
            {
                if (Mathf.Abs(x) < 14f) continue;
                StreetLight(g, new Vector3(x, 0f, 10.5f));
                StreetLight(g, new Vector3(x + 8f, 0f, -10.5f));
            }
            for (float z = -50f; z <= 50f; z += 16f)
            {
                if (Mathf.Abs(z) < 14f) continue;
                StreetLight(g, new Vector3(10.5f, 0f, z));
                StreetLight(g, new Vector3(-10.5f, 0f, z + 8f));
            }

            for (int i = 0; i < 18; i++)
            {
                var p = new Vector3(Rand(-50f, 50f), 0f, Rand(-50f, 50f));
                if (p.magnitude < 16f) continue;
                Cone(g, p);
            }

            JerseyBarrier(g, new Vector3(0f, 0f, 30f), 90f);
            JerseyBarrier(g, new Vector3(2.4f, 0f, 30f), 90f);
            JerseyBarrier(g, new Vector3(25f, 0f, -2f), 0f);
            JerseyBarrier(g, new Vector3(25f, 0f, 0.4f), 0f);
            Car(g, new Vector3(3f, 0f, -24f), 170f);
            Car(g, new Vector3(-3f, 0f, 22f), 350f);
            Ambulance(g, new Vector3(20f, 0f, 4f), 95f);
        }

        /// <summary>
        /// Small props (no colliders, so pathing is unchanged) scattered through the zones, kept out of
        /// the camp and off the driving lanes so they never hide objectives.
        /// </summary>
        static void BuildClutter(Transform g)
        {
            Physics.SyncTransforms();
            string[] props = { "TrashBag_1", "TrashBag_2", "Barrel", "Wheels_Stack", "Pallet", "Pallet_Broken", "CinderBlock", "Wheels_Stack", "Couch", "FireHydrant" };
            float[] heights = { 0.6f, 0.6f, 1.1f, 0.9f, 0.25f, 0.3f, 0.3f, 0.8f, 1f, 0.9f };
            int placed = 0;
            for (int attempt = 0; attempt < 400 && placed < 70; attempt++)
            {
                var p = new Vector3(Rand(-56f, 56f), 0f, Rand(-56f, 56f));
                if (p.magnitude < 17f) continue;                           // camp
                if (Mathf.Abs(p.x) < 6f || Mathf.Abs(p.z) < 6f) continue; // driving lanes
                if (Physics.CheckSphere(p + Vector3.up, 1.2f, 1 << GameConstants.Layers.Obstacle)) continue;
                int i = s_Random.Next(props.Length);
                ArtLibrary.PropToHeight(ArtLibrary.Env(props[i]), g, p, heights[i], Rand(0f, 360f));
                placed++;
            }
            float bloodScale = ArtLibrary.WidthScale(ArtLibrary.Env("Blood_1"), 1f);
            for (int i = 0; i < 16; i++)
            {
                var p = new Vector3(Rand(-55f, 55f), 0.02f, Rand(-55f, 55f));
                if (p.magnitude < 16f) continue;
                var blood = ArtLibrary.Prop(ArtLibrary.Env("Blood_" + (1 + s_Random.Next(3))), g, p, Rand(0f, 360f), 1f);
                if (blood != null) blood.transform.localScale *= bloodScale * Rand(1.2f, 2.4f);
            }
            ArtLibrary.PropToHeight(ArtLibrary.Env("TownSign"), g, new Vector3(16f, 0f, 52f), 5f, 180f);
        }

        /// <summary>Hides a long block and fills it with <paramref name="count"/> building models side by side.</summary>
        static void DressRow(Transform parent, GameObject block, string[] buildings, int count, float yaw)
        {
            var t = block.transform;
            Vector3 size = t.localScale;
            bool alongZ = size.z >= size.x;
            float length = alongZ ? size.z : size.x;
            float step = length / count;
            bool sideways = Mathf.Abs(Mathf.Repeat(yaw, 180f) - 90f) < 1f;
            for (int i = 0; i < count; i++)
            {
                float offset = -length / 2f + step * (i + 0.5f);
                var local = t.localPosition + (alongZ ? new Vector3(0f, 0f, offset) : new Vector3(offset, 0f, 0f));
                var segSize = alongZ ? new Vector3(size.x, size.y, step) : new Vector3(step, size.y, size.z);
                // The segment is rotated to face its street; swap its footprint so it still covers the same area.
                var seg = Deco(parent, "Segment", local, sideways ? new Vector3(segSize.z, segSize.y, segSize.x) : segSize, Building);
                seg.transform.localRotation = Quaternion.Euler(0f, yaw, 0f);
                ArtLibrary.Dress(seg, ArtLibrary.Commercial(buildings[i % buildings.Length]), 0f, 1f, true);
                Object.DestroyImmediate(seg);
            }
            block.GetComponent<Renderer>().enabled = false;
        }

        // ------------------------------------------------------------------ prop helpers

        static void Car(Transform parent, Vector3 position, float yaw)
        {
            var car = Group(parent, "Car", position);
            car.localRotation = Quaternion.Euler(0f, yaw, 0f);
            int colorIndex = s_Random.Next(s_CarColors.Length);
            var paint = ProjectBuilder.GetMat($"CarPaint{colorIndex}", s_CarColors[colorIndex], 0.55f);
            var body = Block(car, "Body", new Vector3(0f, 0.5f, 0f), new Vector3(2f, 1f, 4.4f), paint);
            ArtLibrary.Dress(body, ArtLibrary.Vehicle(s_CarModels[s_Random.Next(s_CarModels.Length)]));
            body.transform.localPosition = new Vector3(0f, 0.7f, 0f);
        }

        static void PoliceCar(Transform parent, Vector3 position, float yaw)
        {
            var car = Group(parent, "PoliceCar", position);
            car.localRotation = Quaternion.Euler(0f, yaw, 0f);
            var body = Block(car, "Body", new Vector3(0f, 0.5f, 0f), new Vector3(2f, 1f, 4.6f), ProjectBuilder.GetMat("PoliceBlack", GameColors.Hex(0x1C1D20), 0.6f));
            var model = ArtLibrary.Dress(body, ArtLibrary.Vehicle("Vehicle_Sports_Armored"));
            body.transform.localPosition = new Vector3(0f, 0.7f, 0f);
            float top = model != null ? ArtLibrary.RenderBounds(model).max.y - car.position.y : 1.9f;
            Deco(car, "LightRed", new Vector3(-0.4f, top + 0.05f, -0.2f), new Vector3(0.6f, 0.15f, 0.3f), RedLight);
            Deco(car, "LightBlue", new Vector3(0.4f, top + 0.05f, -0.2f), new Vector3(0.6f, 0.15f, 0.3f), ProjectBuilder.GetMat("BlueBeacon", GameColors.Hex(0x1A4CFF), 0.5f, GameColors.Hex(0x2A6AFF) * 3f));
        }

        static void Ambulance(Transform parent, Vector3 position, float yaw)
        {
            var car = Group(parent, "Ambulance", position);
            car.localRotation = Quaternion.Euler(0f, yaw, 0f);
            var box = Block(car, "Box", new Vector3(0f, 1.4f, -0.8f), new Vector3(2.3f, 2.4f, 3.6f), LaneWhite);
            var cab = Block(car, "Cab", new Vector3(0f, 1f, 1.9f), new Vector3(2.2f, 1.6f, 1.8f), LaneWhite);
            // One model over both boxes: a temporary footprint covering the whole vehicle.
            var footprint = Deco(car, "Footprint", new Vector3(0f, 1.25f, 0.1f), new Vector3(2.3f, 2.5f, 5.6f), LaneWhite);
            ArtLibrary.Dress(footprint, ArtLibrary.Vehicle("Vehicle_Truck"));
            Object.DestroyImmediate(footprint);
            box.GetComponent<Renderer>().enabled = false;
            cab.GetComponent<Renderer>().enabled = false;
        }

        static void JerseyBarrier(Transform parent, Vector3 position, float yaw)
        {
            var b = Group(parent, "JerseyBarrier", position);
            b.localRotation = Quaternion.Euler(0f, yaw, 0f);
            var block = Block(b, "Barrier", new Vector3(0f, 0.45f, 0f), new Vector3(2.2f, 0.9f, 0.6f), Barrier);
            ArtLibrary.Dress(block, ArtLibrary.Env("PlasticBarrier"));
        }

        static void StreetLight(Transform parent, Vector3 position)
        {
            var l = Group(parent, "StreetLight", position);
            var pole = Block(l, "Pole", new Vector3(0f, 3f, 0f), new Vector3(0.25f, 6f, 0.25f), Metal);
            pole.GetComponent<Renderer>().enabled = false;
            // Lamp arm over the nearest road (road centre lines are x = 0 and z = 0).
            float yaw = Mathf.Abs(position.x) < Mathf.Abs(position.z) ? (position.x > 0f ? -90f : 90f) : (position.z > 0f ? 180f : 0f);
            ArtLibrary.PropToHeight(ArtLibrary.Env("StreetLights"), l, Vector3.zero, 3.5f, yaw);
        }

        static void Cone(Transform parent, Vector3 position)
        {
            ArtLibrary.PropToHeight(ArtLibrary.Env(s_Random.Next(2) == 0 ? "TrafficCone_1" : "TrafficCone_2"), parent, position, 0.75f, Rand(0f, 360f));
        }

        // ------------------------------------------------------------------ primitives

        static Transform Group(Transform parent, string name, Vector3 localPosition)
        {
            var t = new GameObject(name).transform;
            t.SetParent(parent, false);
            t.localPosition = localPosition;
            return t;
        }

        /// <summary>Solid obstacle with a collider (blocks movement).</summary>
        static GameObject Block(Transform parent, string name, Vector3 localPosition, Vector3 size, Material mat, float yaw = 0f) =>
            ProjectBuilder.Prim(PrimitiveType.Cube, name, parent, localPosition, size, mat, true, GameConstants.Layers.Obstacle, yaw);

        /// <summary>Decoration without a collider.</summary>
        static GameObject Deco(Transform parent, string name, Vector3 localPosition, Vector3 size, Material mat) =>
            ProjectBuilder.Prim(PrimitiveType.Cube, name, parent, localPosition, size, mat, false);

        /// <summary>Flat ground marking (quad facing up), size in metres (x, z).</summary>
        static void Decal(Transform parent, string name, Vector3 position, Vector2 size, Material mat)
        {
            var q = GameObject.CreatePrimitive(PrimitiveType.Quad);
            q.name = name;
            Object.DestroyImmediate(q.GetComponent<Collider>());
            q.transform.SetParent(parent, false);
            q.transform.localPosition = position;
            q.transform.localRotation = Quaternion.Euler(90f, 0f, 0f);
            q.transform.localScale = new Vector3(size.x, size.y, 1f);
            q.GetComponent<Renderer>().sharedMaterial = mat;
        }

        static void Label(Transform parent, string text, Vector3 localPosition, float size)
        {
            var go = new GameObject($"Label {text}");
            go.transform.SetParent(parent, false);
            go.transform.localPosition = localPosition;
            go.transform.localRotation = Quaternion.Euler(90f, 0f, 0f);
            var tmp = go.AddComponent<TextMeshPro>();
            tmp.text = text;
            tmp.fontSize = size * 4f;
            tmp.fontStyle = FontStyles.Bold;
            tmp.alignment = TextAlignmentOptions.Center;
            tmp.color = new Color(0.93f, 0.91f, 0.88f, 0.55f);
            tmp.rectTransform.sizeDelta = new Vector2(30f, 5f);
        }

        static float Rand(float min, float max) => (float)(min + s_Random.NextDouble() * (max - min));
    }
}
