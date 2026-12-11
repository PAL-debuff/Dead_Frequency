using System;
using DeadFrequency.Model;
using UnityEngine;

namespace DeadFrequency.Controller.Player
{
    [Serializable]
    public struct MotorSettings
    {
        public float MoveSpeed;
        public float DashDistance;
        public float DashDuration;
        public float DashCooldown;

        public static MotorSettings Default => new MotorSettings
        {
            MoveSpeed = 5f,
            DashDistance = 6f,
            DashDuration = 0.18f,
            DashCooldown = 4f,
        };
    }

    /// <summary>
    /// Pure, deterministic movement step shared by the server (authoritative) and the owning client
    /// (prediction and replay). Given the same state, input and static colliders it gives the same result
    /// on every machine, which is what makes reconciliation work.
    /// </summary>
    public static class PlayerMotor
    {
        public static MotorState Step(MotorState s, in PlayerInputFrame input, float dt,
            CharacterController controller, in MotorSettings settings, float speedMultiplier = 1f)
        {
            Vector2 move = Vector2.ClampMagnitude(input.Move, 1f);
            s.Yaw = input.AimDegrees;
            s.DashCooldown = Mathf.Max(0f, s.DashCooldown - dt);

            if (speedMultiplier <= 0f)
            {
                // Downed / dead: no movement, no dash.
                s.DashTime = 0f;
                return s;
            }

            if (input.Dash && s.DashCooldown <= 0f && s.DashTime <= 0f)
            {
                s.DashTime = settings.DashDuration;
                s.DashCooldown = settings.DashCooldown;
                s.DashDir = move.sqrMagnitude > 0.01f ? move.normalized : YawToDirection(s.Yaw);
            }

            Vector2 velocity;
            if (s.DashTime > 0f)
            {
                velocity = s.DashDir * (settings.DashDistance / settings.DashDuration);
                s.DashTime = Mathf.Max(0f, s.DashTime - dt);
            }
            else
            {
                velocity = move * (settings.MoveSpeed * speedMultiplier);
            }

            Place(controller, s.Position);
            if (velocity.sqrMagnitude > 0f)
                controller.Move(new Vector3(velocity.x, 0f, velocity.y) * dt);

            Vector3 p = controller.transform.position;
            p.y = 0f;
            s.Position = p;
            return s;
        }

        /// <summary>Teleports the controller (used for reconciliation rewinds).</summary>
        public static void Place(CharacterController controller, Vector3 position)
        {
            if ((controller.transform.position - position).sqrMagnitude < 1e-10f) return;
            bool wasEnabled = controller.enabled;
            controller.enabled = false;
            controller.transform.position = position;
            controller.enabled = wasEnabled;
        }

        public static Vector2 YawToDirection(float yawDegrees)
        {
            float r = yawDegrees * Mathf.Deg2Rad;
            return new Vector2(Mathf.Sin(r), Mathf.Cos(r));
        }
    }
}
