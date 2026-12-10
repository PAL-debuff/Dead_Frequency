using DeadFrequency.Model;
using UnityEngine;
using UnityEngine.InputSystem;

namespace DeadFrequency.Controller.Player
{
    /// <summary>
    /// Reads the local player's input (keyboard/mouse or gamepad) and packs it into a
    /// <see cref="PlayerInputFrame"/> once per network tick. Only enabled on the owning client.
    /// </summary>
    public sealed class PlayerInputReader : MonoBehaviour
    {
        InputAction m_Move;
        InputAction m_Dash;
        InputAction m_AimStick;
        bool m_DashQueued;
        float m_LastAim;
        Plane m_Ground = new Plane(Vector3.up, Vector3.zero);

        public InputAction Interact { get; private set; }
        public InputAction Use { get; private set; }
        public InputAction Drop { get; private set; }

        void Awake()
        {
            m_Move = new InputAction("Move", InputActionType.Value);
            m_Move.AddCompositeBinding("2DVector")
                .With("Up", "<Keyboard>/w").With("Down", "<Keyboard>/s")
                .With("Left", "<Keyboard>/a").With("Right", "<Keyboard>/d");
            m_Move.AddCompositeBinding("2DVector")
                .With("Up", "<Keyboard>/upArrow").With("Down", "<Keyboard>/downArrow")
                .With("Left", "<Keyboard>/leftArrow").With("Right", "<Keyboard>/rightArrow");
            m_Move.AddBinding("<Gamepad>/leftStick");

            m_AimStick = new InputAction("AimStick", InputActionType.Value, "<Gamepad>/rightStick");

            m_Dash = new InputAction("Dash", InputActionType.Button, "<Keyboard>/space");
            m_Dash.AddBinding("<Gamepad>/buttonSouth");

            Interact = new InputAction("Interact", InputActionType.Button, "<Keyboard>/e");
            Interact.AddBinding("<Gamepad>/buttonWest");
            Use = new InputAction("Use", InputActionType.Button, "<Keyboard>/f");
            Use.AddBinding("<Gamepad>/buttonNorth");
            Drop = new InputAction("Drop", InputActionType.Button, "<Keyboard>/q");
            Drop.AddBinding("<Gamepad>/buttonEast");

            enabled = false;
        }

        void OnEnable()
        {
            m_Move.Enable();
            m_AimStick.Enable();
            m_Dash.Enable();
            Interact.Enable();
            Use.Enable();
            Drop.Enable();
        }

        void OnDisable()
        {
            m_Move?.Disable();
            m_AimStick?.Disable();
            m_Dash?.Disable();
            Interact?.Disable();
            Use?.Disable();
            Drop?.Disable();
            m_DashQueued = false;
        }

        void OnDestroy()
        {
            m_Move?.Dispose();
            m_AimStick?.Dispose();
            m_Dash?.Dispose();
            Interact?.Dispose();
            Use?.Dispose();
            Drop?.Dispose();
        }

        void Update()
        {
            // Presses happen between ticks; latch them so a quick tap is never lost.
            if (m_Dash.WasPressedThisFrame()) m_DashQueued = true;
        }

        /// <summary>Builds this tick's input frame and clears latched button presses.</summary>
        public PlayerInputFrame Sample(int tick, Vector3 playerPosition)
        {
            if (Time.timeScale == 0f) // solo pause: stand still, drop queued presses
            {
                m_DashQueued = false;
                return PlayerInputFrame.Create(tick, Vector2.zero, m_LastAim, false);
            }
            Vector2 move = enabled ? m_Move.ReadValue<Vector2>() : Vector2.zero;
            if (Network.NetDebug.BotInput && enabled)
            {
                if (Network.NetDebug.BotTarget is Vector3 target)
                {
                    Vector3 d = target - playerPosition;
                    d.y = 0f;
                    move = d.magnitude > 0.8f ? new Vector2(d.x, d.z).normalized : Vector2.zero;
                }
                else
                {
                    float t = tick * 0.04f;
                    move = new Vector2(Mathf.Cos(t), Mathf.Sin(t));
                    if (tick % 150 == 0) m_DashQueued = true;
                }
            }
            float aim = enabled ? ComputeAim(playerPosition, move) : m_LastAim;
            var frame = PlayerInputFrame.Create(tick, move, aim, m_DashQueued);
            m_DashQueued = false;
            return frame;
        }

        float ComputeAim(Vector3 playerPosition, Vector2 move)
        {
            Vector2 stick = m_AimStick.ReadValue<Vector2>();
            if (stick.sqrMagnitude > 0.2f)
                return m_LastAim = Mathf.Atan2(stick.x, stick.y) * Mathf.Rad2Deg;

            var cam = Camera.main;
            var mouse = Mouse.current;
            if (cam != null && mouse != null)
            {
                Ray ray = cam.ScreenPointToRay(mouse.position.ReadValue());
                if (m_Ground.Raycast(ray, out float distance))
                {
                    Vector3 d = ray.GetPoint(distance) - playerPosition;
                    if (d.sqrMagnitude > 0.01f)
                        return m_LastAim = Mathf.Atan2(d.x, d.z) * Mathf.Rad2Deg;
                }
            }

            if (move.sqrMagnitude > 0.01f)
                m_LastAim = Mathf.Atan2(move.x, move.y) * Mathf.Rad2Deg;
            return m_LastAim;
        }
    }
}
