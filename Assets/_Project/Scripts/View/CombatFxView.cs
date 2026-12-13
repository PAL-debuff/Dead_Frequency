using System.Collections.Generic;
using DeadFrequency.Controller.Combat;
using DeadFrequency.Controller.Player;
using DeadFrequency.Model;
using TMPro;
using Unity.Netcode;
using UnityEngine;

namespace DeadFrequency.View
{
    /// <summary>
    /// Plays all combat visuals from the server's <see cref="CombatBatch"/> events: bullet tracers,
    /// melee arcs, chain lightning, hit flashes, damage numbers, blood bursts and level-up bursts.
    /// Everything is pooled and local; nothing here affects gameplay.
    /// </summary>
    public sealed class CombatFxView : MonoBehaviour
    {
        const int MaxNumbers = 48;

        [SerializeField] Material m_LineMaterial;
        [SerializeField] Material m_ParticleMaterial;

        sealed class Line
        {
            public LineRenderer Renderer;
            public float Life;
            public float Duration;
            public Color Color;
        }

        sealed class Number
        {
            public TextMeshPro Text;
            public float Life;
            public float MaxLife = 0.7f;
            public bool Crit;
            public Vector3 Velocity;
            public Color Color;
        }

        readonly List<Line> m_Lines = new();
        readonly List<Number> m_Numbers = new();
        ParticleSystem m_Blood;
        ParticleSystem m_Burst;
        ParticleSystem m_Sparkle;
        int m_LastTeamLevel = 1;
        // Last seen filled slots per station, to spot single parts being delivered.
        readonly Dictionary<StationType, (byte Recipe, byte Mask)> m_LastOrders = new();

        void Awake()
        {
            m_Blood = CreateParticles("BloodBurst", new Color(0.45f, 0.02f, 0.02f), new Color(0.25f, 0.05f, 0.03f), 2f, 5f, 0.12f, 0.28f, 1.8f);
            m_Burst = CreateParticles("LevelBurst", new Color(0.4f, 1f, 0.5f), new Color(1f, 0.9f, 0.4f), 3f, 7f, 0.1f, 0.22f, -0.3f);
            m_Sparkle = CreateParticles("ItemSparkle", new Color(1f, 0.85f, 0.35f), new Color(1f, 1f, 0.85f), 1.5f, 3.5f, 0.06f, 0.14f, -0.6f);
        }

        void OnEnable()
        {
            CombatSystem.BatchReceived += HandleBatch;
            Controller.Interaction.OrderManager.ToastReceived += HandleToast;
            PlayerInteractor.HeldChanged += HandleHeldChanged;
        }

        void OnDisable()
        {
            CombatSystem.BatchReceived -= HandleBatch;
            Controller.Interaction.OrderManager.ToastReceived -= HandleToast;
            PlayerInteractor.HeldChanged -= HandleHeldChanged;
        }

        /// <summary>Picking something up sparkles above the player (seen by everyone, once the server confirms it).</summary>
        void HandleHeldChanged(PlayerInteractor player, ItemId previous, ItemId current)
        {
            if (current == ItemId.None || current == previous || player == null) return;
            Emit(m_Sparkle, player.transform.position + Vector3.up * 1.6f, 18);
        }

        /// <summary>A part delivered into an order slot flashes at its station (completed orders burst in HandleToast).</summary>
        void UpdateDeliveryFx()
        {
            var orders = Controller.Interaction.OrderManager.Instance;
            if (orders == null || !orders.IsSpawned) { m_LastOrders.Clear(); return; }
            foreach (var order in orders.Orders)
            {
                bool known = m_LastOrders.TryGetValue(order.Station, out var last);
                if (known && last.Recipe == order.Recipe && (order.FilledMask & ~last.Mask) != 0)
                {
                    var station = Controller.Interaction.DeliveryStation.Find(order.Station);
                    if (station != null)
                    {
                        Emit(m_Sparkle, station.transform.position + Vector3.up * 1.4f, 35);
                        Ring(station.transform.position + Vector3.up * 0.15f, 2f, new Color(1f, 0.85f, 0.35f));
                    }
                }
                m_LastOrders[order.Station] = (order.Recipe, order.FilledMask);
            }
        }

        /// <summary>Completed orders celebrate at their station; failed ones flash red.</summary>
        void HandleToast(ToastType type, byte argument)
        {
            if (type != ToastType.OrderComplete && type != ToastType.OrderFailed) return;
            var station = Controller.Interaction.DeliveryStation.Find((StationType)argument);
            if (station == null) return;
            Vector3 p = station.transform.position + Vector3.up * 1.5f;
            if (type == ToastType.OrderComplete) Emit(m_Burst, p, 70);
            else Emit(m_Blood, p, 30);
            if (type == ToastType.OrderComplete) Ring(station.transform.position + Vector3.up * 0.15f, 3.5f, new Color(0.4f, 1f, 0.5f));
        }

        /// <summary>A short star of lines at the muzzle.</summary>
        void MuzzleFlash(Vector3 at, Color color)
        {
            var c = Color.Lerp(color, Color.white, 0.5f);
            for (int i = 0; i < 3; i++)
            {
                var dir = Random.onUnitSphere * 0.28f;
                var line = GetLine(2, 0.09f, 0.05f, c);
                line.Renderer.SetPosition(0, at - dir * 0.3f);
                line.Renderer.SetPosition(1, at + dir);
            }
        }

        void Ring(Vector3 center, float radius, Color color)
        {
            const int points = 32;
            var line = GetLine(points + 1, 0.18f, 0.8f, color);
            for (int i = 0; i <= points; i++)
            {
                float a = i / (float)points * Mathf.PI * 2f;
                line.Renderer.SetPosition(i, center + new Vector3(Mathf.Cos(a), 0f, Mathf.Sin(a)) * radius);
            }
        }

        void HandleBatch(CombatBatch batch)
        {
            var db = GameDatabase.Instance;
            for (int i = 0; i < batch.ShotCount; i++)
            {
                var shot = batch.Shots[i];
                var weapon = db.GetWeapon(shot.Weapon);
                if (weapon == null) continue;
                if (shot.Shooter == 255 && !NetworkManager.Singleton.IsServer) Controller.Interaction.CampTurret.AimFromShot(shot.From, shot.To);
                // Guns: start the tracer at the visible muzzle of the shooter's weapon, not the body centre.
                Vector3 from = shot.From;
                if (weapon.Kind != WeaponKind.MeleeArc && shot.Shooter != 255 && PlayerVisual.TryGetMuzzle(shot.Shooter, shot.From, out var muzzle))
                {
                    from = muzzle;
                    MuzzleFlash(muzzle, weapon.FxColor);
                }
                switch (weapon.Kind)
                {
                    case WeaponKind.MeleeArc:
                        Arc(shot.From, shot.To, weapon.ArcDegrees, weapon.FxColor);
                        break;
                    case WeaponKind.Chain:
                        Lightning(from, shot.To, weapon.FxColor);
                        break;
                    default:
                        Tracer(from, shot.To, weapon.FxColor, weapon.Kind == WeaponKind.Spread ? 0.05f : 0.07f);
                        break;
                }
            }

            var spawned = NetworkManager.Singleton != null ? NetworkManager.Singleton.SpawnManager?.SpawnedObjects : null;
            for (int i = 0; i < batch.HitCount; i++)
            {
                var hit = batch.Hits[i];
                var position = new Vector3(hit.X, 1.2f, hit.Z);
                if (spawned != null && spawned.TryGetValue(hit.Target, out var obj) && obj.TryGetComponent(out ZombieController zombie))
                    zombie.Visual?.Flash();
                ShowNumber(position + Vector3.up * 0.6f, hit.Damage, hit.IsCrit);
                if (hit.IsKill) Emit(m_Blood, position, 14);
            }
        }

        void Update()
        {
            float dt = Time.deltaTime;
            UpdateDeliveryFx();

            for (int i = 0; i < m_Lines.Count; i++)
            {
                var line = m_Lines[i];
                if (line.Life <= 0f) continue;
                line.Life -= dt;
                var c = line.Color;
                c.a = Mathf.Clamp01(line.Life / line.Duration);
                line.Renderer.startColor = line.Renderer.endColor = c;
                if (line.Life <= 0f) line.Renderer.enabled = false;
            }

            var cam = Camera.main;
            for (int i = 0; i < m_Numbers.Count; i++)
            {
                var n = m_Numbers[i];
                if (n.Life <= 0f) continue;
                n.Life -= dt;
                // Pop in big, settle, then shrink slightly as it fades.
                float age = n.MaxLife - n.Life;
                float pop = age < 0.1f ? Mathf.Lerp(n.Crit ? 1.9f : 1.5f, 1f, age / 0.1f) : Mathf.Lerp(0.85f, 1f, Mathf.Clamp01(n.Life * 3f));
                n.Text.transform.localScale = Vector3.one * pop;
                n.Text.transform.position += n.Velocity * dt;
                n.Velocity *= 1f - 3f * dt;
                if (cam != null) n.Text.transform.rotation = cam.transform.rotation;
                var c = n.Color;
                c.a = Mathf.Clamp01(n.Life * 2.5f);
                n.Text.color = c;
                if (n.Life <= 0f) n.Text.gameObject.SetActive(false);
            }

            // Level-up burst around every survivor.
            var team = TeamProgression.Instance;
            if (team != null && team.Level != m_LastTeamLevel)
            {
                if (team.Level > m_LastTeamLevel)
                    foreach (var p in PlayerIdentity.All) Emit(m_Burst, p.CameraTarget.position + Vector3.up, 40);
                m_LastTeamLevel = team.Level;
            }
        }

        // ------------------------------------------------------------------ effects

        void Tracer(Vector3 from, Vector3 to, Color color, float width)
        {
            var line = GetLine(2, width, 0.09f, color);
            line.Renderer.SetPosition(0, from);
            line.Renderer.SetPosition(1, to);
        }

        void Lightning(Vector3 from, Vector3 to, Color color)
        {
            const int segments = 6;
            var line = GetLine(segments + 1, 0.09f, 0.16f, color);
            for (int i = 0; i <= segments; i++)
            {
                Vector3 p = Vector3.Lerp(from, to, i / (float)segments);
                if (i > 0 && i < segments) p += Random.insideUnitSphere * 0.35f;
                line.Renderer.SetPosition(i, p);
            }
        }

        void Arc(Vector3 origin, Vector3 tip, float arcDegrees, Color color)
        {
            const int points = 10;
            Vector3 forward = tip - origin;
            float radius = forward.magnitude;
            forward.y = 0f;
            var line = GetLine(points, 0.25f, 0.14f, color);
            for (int i = 0; i < points; i++)
            {
                float angle = Mathf.Lerp(-arcDegrees * 0.5f, arcDegrees * 0.5f, i / (float)(points - 1));
                line.Renderer.SetPosition(i, origin + Quaternion.Euler(0f, angle, 0f) * forward.normalized * radius);
            }
        }

        Line GetLine(int points, float width, float duration, Color color)
        {
            Line line = null;
            foreach (var l in m_Lines)
                if (l.Life <= 0f) { line = l; break; }

            if (line == null)
            {
                var go = new GameObject("FxLine");
                go.transform.SetParent(transform, false);
                var r = go.AddComponent<LineRenderer>();
                r.sharedMaterial = m_LineMaterial;
                r.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
                r.receiveShadows = false;
                r.numCapVertices = 2;
                line = new Line { Renderer = r };
                m_Lines.Add(line);
            }

            line.Renderer.enabled = true;
            line.Renderer.positionCount = points;
            line.Renderer.startWidth = line.Renderer.endWidth = width;
            line.Renderer.startColor = line.Renderer.endColor = color;
            line.Life = line.Duration = duration;
            line.Color = color;
            return line;
        }

        void ShowNumber(Vector3 position, int damage, bool crit)
        {
            Number number = null;
            foreach (var n in m_Numbers)
                if (n.Life <= 0f) { number = n; break; }

            if (number == null)
            {
                if (m_Numbers.Count >= MaxNumbers) return; // too many on screen; skip
                var go = new GameObject("DamageNumber");
                go.transform.SetParent(transform, false);
                var text = go.AddComponent<TextMeshPro>();
                text.alignment = TextAlignmentOptions.Center;
                text.fontStyle = FontStyles.Bold;
                text.rectTransform.sizeDelta = new Vector2(4f, 1.5f);
                text.textWrappingMode = TextWrappingModes.NoWrap;
                text.outlineWidth = 0.22f;
                text.outlineColor = new Color32(20, 12, 8, 230);
                number = new Number { Text = text };
                m_Numbers.Add(number);
            }

            number.Text.gameObject.SetActive(true);
            number.Text.text = crit ? damage + "!" : damage.ToString();
            number.Text.fontSize = crit ? 7f : 4.5f;
            number.Color = crit ? new Color(1f, 0.78f, 0.15f) : new Color(1f, 0.97f, 0.92f);
            number.Crit = crit;
            number.Text.color = number.Color;
            number.Text.transform.position = position + Random.insideUnitSphere * 0.3f;
            number.Velocity = new Vector3(Random.Range(-0.6f, 0.6f), 2.6f, 0f);
            number.Life = number.MaxLife = crit ? 0.9f : 0.7f;
        }

        static void Emit(ParticleSystem system, Vector3 position, int count)
        {
            var p = new ParticleSystem.EmitParams { position = position, applyShapeToPosition = true };
            system.Emit(p, count);
        }

        ParticleSystem CreateParticles(string name, Color a, Color b, float minSpeed, float maxSpeed,
            float minSize, float maxSize, float gravity)
        {
            var go = new GameObject(name);
            go.transform.SetParent(transform, false);
            var ps = go.AddComponent<ParticleSystem>();
            ps.Stop(true, ParticleSystemStopBehavior.StopEmittingAndClear);

            var main = ps.main;
            main.playOnAwake = false;
            main.loop = false;
            main.simulationSpace = ParticleSystemSimulationSpace.World;
            main.startLifetime = new ParticleSystem.MinMaxCurve(0.4f, 0.8f);
            main.startSpeed = new ParticleSystem.MinMaxCurve(minSpeed, maxSpeed);
            main.startSize = new ParticleSystem.MinMaxCurve(minSize, maxSize);
            main.startColor = new ParticleSystem.MinMaxGradient(a, b);
            main.gravityModifier = gravity;
            main.maxParticles = 800;

            var emission = ps.emission;
            emission.enabled = false;
            var shape = ps.shape;
            shape.shapeType = ParticleSystemShapeType.Sphere;
            shape.radius = 0.3f;

            var renderer = go.GetComponent<ParticleSystemRenderer>();
            renderer.sharedMaterial = m_ParticleMaterial;
            renderer.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            return ps;
        }
    }
}
