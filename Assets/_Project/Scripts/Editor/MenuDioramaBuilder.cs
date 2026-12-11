using DeadFrequency.Core;
using DeadFrequency.View;
using UnityEditor;
using UnityEngine;
using UnityEngine.Rendering;

namespace DeadFrequency.EditorTools
{
    /// <summary>
    /// Builds the 3D backdrop behind the main menu: a foggy night street where two survivors hold the
    /// line against a shambling horde. Everything sits to the right of frame so the menu on the left
    /// stays readable.
    /// </summary>
    static class MenuDioramaBuilder
    {
        public static void Build()
        {
            var root = new GameObject("MenuDiorama").transform;

            // Night lighting and fog.
            RenderSettings.ambientMode = AmbientMode.Flat;
            RenderSettings.ambientLight = new Color(0.3f, 0.32f, 0.4f);
            RenderSettings.fog = true;
            RenderSettings.fogMode = FogMode.ExponentialSquared;
            RenderSettings.fogColor = new Color(0.09f, 0.1f, 0.14f);
            RenderSettings.fogDensity = 0.028f;
            RenderSettings.skybox = null;

            var moon = new GameObject("Moonlight").AddComponent<Light>();
            moon.type = LightType.Directional;
            moon.color = new Color(0.55f, 0.65f, 0.9f);
            moon.intensity = 0.9f;
            moon.shadows = LightShadows.Soft;
            moon.transform.SetParent(root);
            moon.transform.rotation = Quaternion.Euler(38f, -140f, 0f);

            // Ground: asphalt with a sidewalk and lane markings.
            ProjectBuilder.Prim(PrimitiveType.Plane, "Ground", root, new Vector3(4f, 0f, 10f), new Vector3(6f, 1f, 6f),
                ProjectBuilder.GetMat("Asphalt", GameColors.Hex(0x26272A), 0.25f), false);
            ProjectBuilder.Prim(PrimitiveType.Cube, "Sidewalk", root, new Vector3(4f, 0.05f, 18f), new Vector3(60f, 0.1f, 4f),
                ProjectBuilder.GetMat("Sidewalk", GameColors.Hex(0x5E5C58)), false);
            for (int i = -4; i < 6; i++)
                ProjectBuilder.Prim(PrimitiveType.Cube, "Lane", root, new Vector3(i * 5f, 0.01f, 8f), new Vector3(2.4f, 0.01f, 0.2f),
                    ProjectBuilder.GetMat("LaneYellow", GameColors.Hex(0xD9A62B)), false);

            // Props framing the stand-off.
            ArtLibrary.PropToHeight(ArtLibrary.Vehicle("Vehicle_Pickup_Armored"), root, new Vector3(8.5f, 0f, 4.5f), 2f, -35f);
            ArtLibrary.PropToHeight(ArtLibrary.Vehicle("Vehicle_Sports"), root, new Vector3(-1.5f, 0f, 14f), 1.4f, 70f);
            ArtLibrary.PropToHeight(ArtLibrary.Env("Container_Red"), root, new Vector3(12f, 0f, 15f), 2.6f, 10f);
            ArtLibrary.PropToHeight(ArtLibrary.Env("PlasticBarrier"), root, new Vector3(4.4f, 0f, 6f), 1f, 5f);
            ArtLibrary.PropToHeight(ArtLibrary.Env("TrafficCone_1"), root, new Vector3(1.8f, 0f, 6.2f), 0.75f, 0f);
            ArtLibrary.PropToHeight(ArtLibrary.Env("TrafficCone_2"), root, new Vector3(7.1f, 0f, 7.4f), 0.75f, 40f);
            ArtLibrary.PropToHeight(ArtLibrary.Env("StreetLights"), root, new Vector3(10.5f, 0f, 9f), 4.5f, -90f);
            ArtLibrary.PropToHeight(ArtLibrary.Env("TrashBag_1"), root, new Vector3(3.2f, 0f, 3f), 0.6f, 30f);
            ArtLibrary.PropToHeight(ArtLibrary.Env("Wheels_Stack"), root, new Vector3(9.8f, 0f, 2f), 0.9f, 0f);
            var barrel = ArtLibrary.PropToHeight(ArtLibrary.Env("Barrel"), root, new Vector3(3f, 0f, 4.8f), 1.1f, 0f);

            // Shopfronts across the street fill the skyline.
            string[] shops = { "building-a", "building-c", "building-h", "building-k", "building-d" };
            for (int i = 0; i < shops.Length; i++)
                ArtLibrary.PropToHeight(ArtLibrary.Commercial(shops[i]), root, new Vector3(-2f + i * 6.5f, 0f, 23f), 8f + (i % 2) * 2.5f, 180f);

            // Fire in the barrel and a cold street lamp.
            var fire = new GameObject("FireLight").AddComponent<Light>();
            fire.type = LightType.Point;
            fire.color = new Color(1f, 0.55f, 0.2f);
            fire.range = 9f;
            fire.intensity = 4f;
            fire.shadows = LightShadows.Soft;
            fire.transform.SetParent(root);
            fire.transform.position = (barrel != null ? barrel.transform.position : new Vector3(1.2f, 0f, 3.6f)) + Vector3.up * 1.6f;
            ProjectBuilder.Prim(PrimitiveType.Sphere, "Embers", root, fire.transform.position - Vector3.up * 0.48f, new Vector3(0.5f, 0.1f, 0.5f),
                ProjectBuilder.GetMat("Embers", GameColors.Hex(0xFF5A10), 0.3f, GameColors.Hex(0xFF5A10) * 1.6f), false);

            // A burning wreck far up the street backlights the horde.
            var glow = new GameObject("WreckGlow").AddComponent<Light>();
            glow.type = LightType.Point;
            glow.color = new Color(1f, 0.38f, 0.15f);
            glow.range = 14f;
            glow.intensity = 6f;
            glow.transform.SetParent(root);
            glow.transform.position = new Vector3(9f, 1.5f, 17f);

            var lamp = new GameObject("StreetLamp").AddComponent<Light>();
            lamp.type = LightType.Spot;
            lamp.color = new Color(0.75f, 0.85f, 1f);
            lamp.range = 14f;
            lamp.spotAngle = 70f;
            lamp.intensity = 6f;
            lamp.transform.SetParent(root);
            lamp.transform.SetPositionAndRotation(new Vector3(8.5f, 4.6f, 9f), Quaternion.Euler(90f, 0f, 0f));

            // Survivors holding the line, facing up the street.
            var survivors = new[]
            {
                Actor("Characters_Matt", "Player_Firefighter", root, new Vector3(4.8f, 0f, 4.2f), 15f, 1.85f, "Axe"),
                Actor("Characters_Sam", "Player_Engineer", root, new Vector3(6.6f, 0f, 3.6f), -10f, 1.85f, "SMG"),
            };

            // The horde, spread out up the street and shambling toward them.
            var walkers = new Animator[]
            {
                Actor("Zombie_Basic", "Zombie_Walker", root, new Vector3(5.8f, 0f, 11.5f), 195f, 1.5f),
                Actor("Zombie_Basic", "Zombie_Walker", root, new Vector3(7.6f, 0f, 9.2f), 200f, 1.45f),
                Actor("Zombie_Ribcage", "Zombie_Runner", root, new Vector3(10f, 0f, 10.6f), 215f, 1.4f),
                Actor("Zombie_Chubby", "Zombie_Crawler", root, new Vector3(12.2f, 0f, 8.6f), 225f, 1.3f),
                Actor("Zombie_Arm", "Zombie_Brute", root, new Vector3(8.8f, 0f, 14.5f), 195f, 2.6f),
                Actor("Zombie_Basic", "Zombie_Walker", root, new Vector3(13.4f, 0f, 12.6f), 225f, 1.5f),
            };

            // Camera low and to the left so the scene fills the right of the frame.
            var camGo = new GameObject("Main Camera") { tag = "MainCamera" };
            var cam = camGo.AddComponent<Camera>();
            cam.clearFlags = CameraClearFlags.SolidColor;
            cam.backgroundColor = RenderSettings.fogColor;
            cam.fieldOfView = 38f;
            cam.farClipPlane = 80f;
            camGo.AddComponent<AudioListener>();
            camGo.transform.position = new Vector3(-1.5f, 2f, -3.5f);
            camGo.transform.LookAt(new Vector3(3.5f, 1.9f, 9f));

            var diorama = root.gameObject.AddComponent<MenuDiorama>();
            ProjectBuilder.Set(diorama, "m_Camera", cam);
            ProjectBuilder.Set(diorama, "m_Fire", fire);
            ProjectBuilder.SetArray(diorama, "m_Survivors", survivors);
            ProjectBuilder.SetArray(diorama, "m_Walkers", walkers);
        }

        static Animator Actor(string model, string controller, Transform parent, Vector3 position, float yaw, float height, string weapon = null)
        {
            var holder = new GameObject(model).transform;
            holder.SetParent(parent);
            holder.SetPositionAndRotation(position, Quaternion.Euler(0f, yaw, 0f));
            var ctrl = AssetDatabase.LoadAssetAtPath<RuntimeAnimatorController>($"{ArtLibrary.Root}/Generated/{controller}.controller");
            var go = ArtLibrary.Character(ArtLibrary.Character(model), holder, height, ctrl, weapon);
            if (go == null) return null;
            var animator = go.GetComponent<Animator>();
            animator.cullingMode = AnimatorCullingMode.AlwaysAnimate;
            return animator;
        }
    }
}
