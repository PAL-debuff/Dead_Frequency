using DeadFrequency.Controller.Interaction;
using DeadFrequency.Core;
using DeadFrequency.Model;
using DeadFrequency.View;
using TMPro;
using Unity.Netcode;
using UnityEditor;
using UnityEngine;

namespace DeadFrequency.EditorTools
{
    /// <summary>
    /// Builds the objective layer of the Game scene: delivery stations, workbench, dumpster and turrets
    /// inside the camp, item spawners in each zone, and the evac helipad with its helicopter.
    /// Interactables are in-scene NetworkObjects placed at the scene root.
    /// </summary>
    static class ObjectiveBuilder
    {
        static int Obstacle => GameConstants.Layers.Obstacle;

        static Material M(string name, int hex, float smooth = 0.2f, int emissionHex = -1, float emissionBoost = 1f) =>
            ProjectBuilder.GetMat(name, GameColors.Hex(hex), smooth, emissionHex >= 0 ? GameColors.Hex(emissionHex) * emissionBoost : (Color?)null);

        /// <summary>A soft, see-through green column (URP Lit, transparent, additive-ish glow kept low so bloom doesn't white it out).</summary>
        public static Material BeamMaterial()
        {
            var mat = M("EvacBeam", 0x5DD16B, 0f, 0x5DD16B, 0.9f);
            var c = GameColors.Hex(0x5DD16B);
            c.a = 0.22f;
            mat.SetColor("_BaseColor", c);
            mat.SetFloat("_Surface", 1f);           // transparent
            mat.SetFloat("_Blend", 0f);             // alpha
            mat.SetFloat("_ZWrite", 0f);
            mat.SetFloat("_Cull", 0f);              // both sides, so the inside of the column shows too
            mat.SetFloat("_ReceiveShadows", 0f);
            mat.SetOverrideTag("RenderType", "Transparent");
            mat.SetInt("_SrcBlend", (int)UnityEngine.Rendering.BlendMode.SrcAlpha);
            mat.SetInt("_DstBlend", (int)UnityEngine.Rendering.BlendMode.OneMinusSrcAlpha);
            mat.EnableKeyword("_SURFACE_TYPE_TRANSPARENT");
            mat.renderQueue = (int)UnityEngine.Rendering.RenderQueue.Transparent;
            EditorUtility.SetDirty(mat);
            return mat;
        }

        // ------------------------------------------------------------------ prefab

        public static NetworkObject BuildWorldItemPrefab()
        {
            var root = new GameObject("WorldItem") { layer = GameConstants.Layers.Item };
            root.AddComponent<NetworkObject>();
            var item = root.AddComponent<WorldItem>();
            SetFloat(item, "m_Radius", 1.8f);

            var visual = new GameObject("Visual").transform;
            visual.SetParent(root.transform, false);
            var mesh = ProjectBuilder.Prim(PrimitiveType.Cube, "Mesh", visual, Vector3.zero, Vector3.one * 0.4f, M("WorldItem", 0xFFFFFF, 0.4f, 0x000000), false);

            var labelGo = new GameObject("Label");
            labelGo.transform.SetParent(root.transform, false);
            labelGo.transform.localPosition = new Vector3(0f, 1.05f, 0f);
            var label = labelGo.AddComponent<TextMeshPro>();
            label.fontSize = 2.6f;
            label.alignment = TextAlignmentOptions.Center;
            label.fontStyle = FontStyles.Bold;
            label.rectTransform.sizeDelta = new Vector2(5f, 1f);
            labelGo.AddComponent<Billboard>();

            ProjectBuilder.Set(item, "m_Visual", visual);
            ProjectBuilder.Set(item, "m_Renderer", mesh.GetComponent<Renderer>());
            ProjectBuilder.Set(item, "m_Label", label);

            var prefab = PrefabUtility.SaveAsPrefabAsset(root, "Assets/_Project/Prefabs/WorldItem.prefab");
            Object.DestroyImmediate(root);
            return prefab.GetComponent<NetworkObject>();
        }

        // ------------------------------------------------------------------ scene

        public static void BuildSceneObjects()
        {
            // Camp layout (camp ring radius 13, radio tower at (5,5), helipad at (-5,-5)).
            Station(StationType.Radio, new Vector3(5f, 0f, 5f), 2.8f, 3.4f); // the tower from MapBuilder is its body

            var generator = Station(StationType.Generator, new Vector3(-6f, 0f, 6f), 2.3f, 2.4f);
            Block(generator.transform, "Body", new Vector3(0f, 0.55f, 0f), new Vector3(1.9f, 1.1f, 1.1f), M("GeneratorYellow", 0xC9A227));
            Deco(generator.transform, "Exhaust", new Vector3(0.6f, 1.35f, 0f), new Vector3(0.15f, 0.5f, 0.15f), M("Metal", 0x6B6E73, 0.5f));

            var med = Station(StationType.MedTent, new Vector3(6f, 0f, -6f), 2.8f, 3f);
            ArtLibrary.Dress(Block(med.transform, "Tent", new Vector3(0f, 1f, 0f), new Vector3(3f, 2f, 3f), M("TentWhite", 0xD8D4CA)), ArtLibrary.Survival("tent-canvas"));
            // Red cross on the ground in front of the tent so the station reads at a glance.
            Deco(med.transform, "CrossH", new Vector3(0f, 0.03f, -2.1f), new Vector3(1.4f, 0.02f, 0.4f), M("RedCross", 0xD12A22, 0.3f, 0xD12A22, 1.2f));
            Deco(med.transform, "CrossV", new Vector3(0f, 0.03f, -2.1f), new Vector3(0.4f, 0.02f, 1.4f), M("RedCross", 0xD12A22, 0.3f, 0xD12A22, 1.2f));

            var armory = Station(StationType.Armory, new Vector3(1.5f, 0f, -9.5f), 2.3f, 2.2f);
            ArtLibrary.Dress(Block(armory.transform, "Crate", new Vector3(0f, 0.5f, 0f), new Vector3(2f, 1f, 1.2f), M("ArmoryOlive", 0x4E5A2C)), ArtLibrary.Env("Chest_Special"));

            var bench = NetObj("Workbench", new Vector3(-9.5f, 0f, 1.5f));
            var workbench = bench.AddComponent<Workbench>();
            SetFloat(workbench, "m_Radius", 2.3f);
            ArtLibrary.Dress(Block(bench.transform, "Table", new Vector3(0f, 0.45f, 0f), new Vector3(1.2f, 0.9f, 2.2f), M("Wood", 0x6E4A2A)), ArtLibrary.Survival("workbench"), 0f, 1f, true);
            var contents = ProjectBuilder.Prim(PrimitiveType.Cube, "Contents", bench.transform, new Vector3(0f, 1.15f, 0f), Vector3.one * 0.4f, M("BenchItem", 0xFFFFFF, 0.3f, 0x000000), false);
            contents.SetActive(false);
            ProjectBuilder.Set(workbench, "m_ContentsRenderer", contents.GetComponent<Renderer>());
            Label(bench.transform, workbench, 2.2f);

            var dump = NetObj("Dumpster", new Vector3(9.5f, 0f, -1.5f));
            var dumpster = dump.AddComponent<Dumpster>();
            SetFloat(dumpster, "m_Radius", 2.2f);
            Block(dump.transform, "Bin", new Vector3(0f, 0.7f, 0f), new Vector3(1.3f, 1.4f, 2.2f), M("DumpsterGreen", 0x2F4A35));
            Label(dump.transform, dumpster, 2.2f);

            Turret(new Vector3(7.5f, 0f, 7.5f));
            Turret(new Vector3(-7.5f, 0f, -1.5f));
            BuildEvac(new Vector3(-5f, 0f, -5f));

            // Scavenging zones.
            Spawner("Fuel Pumps", new Vector3(-22f, 0f, 39f), new[] { ItemId.FuelCan },
                new[] { new Vector3(-2.5f, 0f, 0f), new Vector3(2.5f, 0f, 0f) }, prop: false);
            Spawner("Wrecked Pickup", new Vector3(-26f, 0f, 8f), new[] { ItemId.Battery, ItemId.SparkPlug },
                new[] { new Vector3(-1.2f, 0f, -1.6f), new Vector3(1.2f, 0f, -1.6f) }, prop: true, propSize: new Vector3(4.4f, 1.2f, 2.1f), propColor: 0x5A3A2A);
            Spawner("Electronics Shelf", new Vector3(38.5f, 0f, 18f), new[] { ItemId.CircuitBoard },
                new[] { new Vector3(0f, 1.05f, -0.7f), new Vector3(0f, 1.05f, 0.7f) }, prop: true, propSize: new Vector3(0.8f, 1f, 2.6f), propColor: 0x3A4A5A);
            Spawner("Pharmacy Shelf", new Vector3(38.5f, 0f, 30f), new[] { ItemId.Bandage, ItemId.Antiseptic },
                new[] { new Vector3(0f, 1.05f, -0.7f), new Vector3(0f, 1.05f, 0.7f) }, prop: true, propSize: new Vector3(0.8f, 1f, 2.6f), propColor: 0x2A6A45);
            Spawner("Hardware Shelf", new Vector3(38.5f, 0f, 6f), new[] { ItemId.ScrapMetal, ItemId.Gunpowder },
                new[] { new Vector3(0f, 1.05f, -0.7f), new Vector3(0f, 1.05f, 0.7f) }, prop: true, propSize: new Vector3(0.8f, 1f, 2.6f), propColor: 0x6A5A3A);
            Spawner("Military Crate", new Vector3(30f, 0f, -40f), new[] { ItemId.Battery, ItemId.CircuitBoard, ItemId.SparkPlug },
                new[] { new Vector3(-0.5f, 0.85f, 0f), new Vector3(0.5f, 0.85f, 0f) }, prop: true, propSize: new Vector3(1.8f, 0.8f, 1.1f), propColor: 0x4E5A2C);
            Spawner("First Aid Locker", new Vector3(-24f, 0f, -34f), new[] { ItemId.Bandage, ItemId.Antiseptic, ItemId.Gunpowder },
                new[] { new Vector3(-0.6f, 0f, -1.1f), new Vector3(0.6f, 0f, -1.1f) }, prop: true, propSize: new Vector3(1.6f, 1.8f, 0.6f), propColor: 0xB8B4AA);
        }

        // ------------------------------------------------------------------ pieces

        static GameObject Station(StationType type, Vector3 position, float radius, float labelHeight)
        {
            var go = NetObj($"Station_{type}", position);
            var station = go.AddComponent<DeliveryStation>();
            var so = new SerializedObject(station);
            so.FindProperty("m_Station").enumValueIndex = (int)type;
            so.FindProperty("m_Radius").floatValue = radius;
            so.ApplyModifiedPropertiesWithoutUndo();
            Label(go.transform, station, labelHeight);
            return go;
        }

        static void Turret(Vector3 position)
        {
            var go = new GameObject("CampTurret");
            go.transform.position = position;
            var turret = go.AddComponent<CampTurret>();
            ProjectBuilder.Prim(PrimitiveType.Cylinder, "Base", go.transform, new Vector3(0f, 0.45f, 0f), new Vector3(0.8f, 0.45f, 0.8f), M("Metal", 0x6B6E73, 0.5f), true, Obstacle);
            var head = new GameObject("Head").transform;
            head.SetParent(go.transform, false);
            head.localPosition = new Vector3(0f, 1.1f, 0f);
            Deco(head, "Gun", new Vector3(0f, 0f, 0.25f), new Vector3(0.45f, 0.3f, 0.9f), M("Gunmetal", 0x222428, 0.6f));
            var lamp = Deco(head, "Lamp", new Vector3(0f, 0.22f, -0.1f), new Vector3(0.2f, 0.12f, 0.2f), M("TurretLamp", 0xFFFFFF, 0.5f, 0x000000));
            ProjectBuilder.Set(turret, "m_Head", head);
            ProjectBuilder.Set(turret, "m_Lamp", lamp.GetComponent<Renderer>());
        }

        static void BuildEvac(Vector3 position)
        {
            var go = new GameObject("EvacZone");
            go.transform.position = position;
            var zone = go.AddComponent<EvacZone>();

            var beam = ProjectBuilder.Prim(PrimitiveType.Cylinder, "Beam", go.transform, new Vector3(0f, 25f, 0f), new Vector3(0.7f, 25f, 0.7f),
                BeamMaterial(), false);
            beam.GetComponent<Renderer>().shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            beam.SetActive(false);

            var heli = new GameObject("Helicopter").transform;
            heli.SetParent(go.transform, false);
            heli.localPosition = new Vector3(0f, 45f, 0f);
            var olive = M("HeliOlive", 0x3E4A2E, 0.4f);
            Deco(heli, "Body", new Vector3(0f, 0f, 0f), new Vector3(2.4f, 1.8f, 5f), olive);
            Deco(heli, "Cockpit", new Vector3(0f, 0.1f, 2.2f), new Vector3(2f, 1.3f, 1.4f), M("GlassDark", 0x1B2630, 0.9f));
            Deco(heli, "Tail", new Vector3(0f, 0.3f, -4.5f), new Vector3(0.45f, 0.45f, 4.5f), olive);
            Deco(heli, "TailFin", new Vector3(0f, 1f, -6.6f), new Vector3(0.15f, 1.4f, 0.8f), olive);
            Deco(heli, "SkidL", new Vector3(-1f, -1.25f, 0f), new Vector3(0.15f, 0.15f, 4.5f), M("Metal", 0x6B6E73, 0.5f));
            Deco(heli, "SkidR", new Vector3(1f, -1.25f, 0f), new Vector3(0.15f, 0.15f, 4.5f), M("Metal", 0x6B6E73, 0.5f));
            var rotor = new GameObject("Rotor").transform;
            rotor.SetParent(heli, false);
            rotor.localPosition = new Vector3(0f, 1.2f, 0f);
            Deco(rotor, "BladeA", Vector3.zero, new Vector3(10f, 0.06f, 0.4f), M("Gunmetal", 0x222428, 0.6f));
            Deco(rotor, "BladeB", Vector3.zero, new Vector3(0.4f, 0.06f, 10f), M("Gunmetal", 0x222428, 0.6f));
            heli.gameObject.SetActive(false);

            ProjectBuilder.Set(zone, "m_Beam", beam);
            ProjectBuilder.Set(zone, "m_Helicopter", heli);
            ProjectBuilder.Set(zone, "m_Rotor", rotor);
        }

        static void Spawner(string name, Vector3 position, ItemId[] items, Vector3[] slots, bool prop,
            Vector3 propSize = default, int propColor = 0x555555)
        {
            var go = NetObj($"Spawner_{name.Replace(' ', '_')}", position);
            var spawner = go.AddComponent<ItemSpawner>();
            if (prop)
            {
                var block = Block(go.transform, "Prop", new Vector3(0f, propSize.y * 0.5f, 0f), propSize, M($"Prop_{propColor:X6}", propColor));
                if (name == "Wrecked Pickup") ArtLibrary.Dress(block, ArtLibrary.Vehicle("Vehicle_Pickup"));
                else if (name == "Military Crate") ArtLibrary.Dress(block, ArtLibrary.Env("Chest"));
            }

            var slotTransforms = new Object[slots.Length];
            for (int i = 0; i < slots.Length; i++)
            {
                var slot = new GameObject($"Slot {i}").transform;
                slot.SetParent(go.transform, false);
                slot.localPosition = slots[i];
                slotTransforms[i] = slot;
            }

            var so = new SerializedObject(spawner);
            so.FindProperty("m_DisplayName").stringValue = name;
            var itemsProp = so.FindProperty("m_Items");
            itemsProp.arraySize = items.Length;
            for (int i = 0; i < items.Length; i++) itemsProp.GetArrayElementAtIndex(i).enumValueIndex = (int)items[i];
            so.ApplyModifiedPropertiesWithoutUndo();
            ProjectBuilder.SetArray(spawner, "m_Slots", slotTransforms);

            // Ground label so players learn where supplies come from.
            var labelGo = new GameObject("ZoneLabel");
            labelGo.transform.SetParent(go.transform, false);
            labelGo.transform.localPosition = new Vector3(0f, 2.4f, 0f);
            var text = labelGo.AddComponent<TextMeshPro>();
            text.text = name.ToUpperInvariant();
            text.fontSize = 3f;
            text.fontStyle = FontStyles.Bold;
            text.alignment = TextAlignmentOptions.Center;
            text.color = new Color(1f, 0.75f, 0.4f, 0.9f);
            text.rectTransform.sizeDelta = new Vector2(8f, 1.2f);
            labelGo.AddComponent<Billboard>();
        }

        static GameObject NetObj(string name, Vector3 position)
        {
            var go = new GameObject(name);
            go.transform.position = position;
            go.AddComponent<NetworkObject>();
            return go;
        }

        static void Label(Transform parent, Interactable source, float height)
        {
            var go = new GameObject("WorldLabel");
            go.transform.SetParent(parent, false);
            go.transform.localPosition = new Vector3(0f, height, 0f);
            var text = go.AddComponent<TextMeshPro>();
            text.fontSize = 3.4f;
            text.alignment = TextAlignmentOptions.Center;
            text.rectTransform.sizeDelta = new Vector2(9f, 2.5f);
            text.richText = true;
            var view = go.AddComponent<WorldLabelView>();
            ProjectBuilder.Set(view, "m_Source", source);
            ProjectBuilder.Set(view, "m_Text", text);
        }

        static GameObject Block(Transform parent, string name, Vector3 localPosition, Vector3 size, Material mat) =>
            ProjectBuilder.Prim(PrimitiveType.Cube, name, parent, localPosition, size, mat, true, Obstacle);

        static GameObject Deco(Transform parent, string name, Vector3 localPosition, Vector3 size, Material mat) =>
            ProjectBuilder.Prim(PrimitiveType.Cube, name, parent, localPosition, size, mat, false);

        static void SetFloat(Object target, string property, float value)
        {
            var so = new SerializedObject(target);
            so.FindProperty(property).floatValue = value;
            so.ApplyModifiedPropertiesWithoutUndo();
        }
    }
}
