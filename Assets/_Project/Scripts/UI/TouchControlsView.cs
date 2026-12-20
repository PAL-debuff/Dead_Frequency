using DeadFrequency.Controller;
using DeadFrequency.Controller.Player;
using DeadFrequency.Core;
using DeadFrequency.Model;
using TMPro;
using UnityEngine;
using UnityEngine.InputSystem.OnScreen;
using UnityEngine.UI;

namespace DeadFrequency.UI
{
    /// <summary>
    /// Phone controls: a floating joystick on the left and DASH / GRAB / HOLD / DROP buttons on the right.
    /// The controls drive a virtual gamepad (the same bindings a controller uses), so the player code is
    /// unchanged. Only built on mobile (or with -mobile on PC, where the mouse can press them).
    /// </summary>
    public sealed class TouchControlsView : MonoBehaviour
    {
        sealed class ActionButton
        {
            public Image Face;
            public Image Coach;
            public TextMeshProUGUI Label;
            public Color Idle;
        }

        GameObject m_Root;
        ActionButton m_Dash, m_Grab, m_Hold, m_Drop;
        Image m_DashCooldown;
        Image m_StickBase;
        Image m_StickCoach;
        GameObject m_PauseMenu;

        public static TouchControlsView Create(GameObject pauseMenu)
        {
            var go = new GameObject("TouchControls");
            var view = go.AddComponent<TouchControlsView>();
            view.m_PauseMenu = pauseMenu;
            view.Build();
            return view;
        }

        void Build()
        {
            // Below the HUD canvases, so upgrade cards and menus stay tappable over the joystick area.
            var canvas = UIFactory.CreateCanvas("TouchCanvas", 4).transform;
            m_Root = UIFactory.Rect("Controls", canvas).gameObject;
            UIFactory.Stretch((RectTransform)m_Root.transform);
            m_Root.AddComponent<SafeAreaRect>(); // buttons stay clear of a camera hole on either side
            var root = m_Root.transform;

            // Joystick area: the lower-left of the screen. Pivot at its corner so touch points map to anchoredPosition.
            var area = UIFactory.Panel(root, "StickArea", new Color(0f, 0f, 0f, 0f), false);
            var areaRt = area.rectTransform;
            areaRt.anchorMin = Vector2.zero;
            areaRt.anchorMax = new Vector2(0.42f, 0.72f);
            areaRt.pivot = Vector2.zero;
            areaRt.offsetMin = areaRt.offsetMax = Vector2.zero;

            var baseImg = UIFactory.Panel(area.transform, "Base", Color.white, false);
            baseImg.sprite = UIFactory.CircleSprite;
            baseImg.raycastTarget = false;
            var baseRt = baseImg.rectTransform;
            baseRt.anchorMin = baseRt.anchorMax = Vector2.zero;
            baseRt.sizeDelta = new Vector2(250f, 250f);
            baseRt.anchoredPosition = new Vector2(230f, 210f);

            var knob = UIFactory.Panel(baseImg.transform, "Knob", new Color(1f, 1f, 1f, 0.85f), false);
            knob.sprite = UIFactory.CircleSprite;
            knob.raycastTarget = false;
            knob.rectTransform.sizeDelta = new Vector2(110f, 110f);

            area.gameObject.SetActive(false); // configure the control before it registers its virtual device
            var stick = area.gameObject.AddComponent<TouchStick>();
            stick.Base = baseRt;
            stick.Knob = knob.rectTransform;
            stick.BaseGraphic = baseImg;
            m_StickBase = baseImg;
            m_StickCoach = CoachRing(baseImg.rectTransform, false);
            area.gameObject.SetActive(true);

            // Action buttons: big DASH in the corner, the item actions in an arc around it.
            m_Dash = Button(root, "DASH", "<Gamepad>/buttonSouth", new Vector2(-150f, 140f), 170f, GameColors.Accent);
            m_DashCooldown = UIFactory.Panel(m_Dash.Face.transform, "Cooldown", new Color(0f, 0f, 0f, 0.55f), false);
            m_DashCooldown.sprite = UIFactory.CircleSprite;
            m_DashCooldown.type = Image.Type.Filled;
            m_DashCooldown.fillMethod = Image.FillMethod.Radial360;
            m_DashCooldown.fillOrigin = (int)Image.Origin360.Top;
            m_DashCooldown.raycastTarget = false;
            UIFactory.Stretch(m_DashCooldown.rectTransform);
            m_DashCooldown.fillAmount = 0f;

            m_Grab = Button(root, ControlHints.Interact, "<Gamepad>/buttonWest", new Vector2(-345f, 120f), 128f, new Color(0.2f, 0.22f, 0.25f, 0.85f));
            m_Hold = Button(root, ControlHints.Use, "<Gamepad>/buttonNorth", new Vector2(-300f, 300f), 128f, new Color(0.2f, 0.22f, 0.25f, 0.85f));
            m_Drop = Button(root, ControlHints.Drop, "<Gamepad>/buttonEast", new Vector2(-120f, 340f), 104f, new Color(0.2f, 0.22f, 0.25f, 0.85f));
        }

        static ActionButton Button(Transform parent, string label, string controlPath, Vector2 fromBottomRight, float size, Color color)
        {
            var face = UIFactory.Panel(parent, $"Touch {label}", color, false);
            face.sprite = UIFactory.CircleSprite;
            UIFactory.Place(face.rectTransform, new Vector2(1f, 0f), fromBottomRight, new Vector2(size, size), new Vector2(0.5f, 0.5f));
            var text = UIFactory.Text(face.transform, label, size * 0.2f, GameColors.Text, TextAlignmentOptions.Center, FontStyles.Bold);
            text.characterSpacing = 4f;
            UIFactory.Stretch(text.rectTransform);

            var coach = CoachRing(face.rectTransform, true);
            face.gameObject.SetActive(false);
            var button = face.gameObject.AddComponent<OnScreenButton>();
            button.controlPath = controlPath;
            face.gameObject.SetActive(true);
            return new ActionButton { Face = face, Label = text, Idle = color, Coach = coach };
        }

        /// <summary>An orange halo behind a control that the tutorial wants pressed.</summary>
        static Image CoachRing(RectTransform target, bool behind)
        {
            // Behind a button: a sibling drawn first. On the stick (which moves with the thumb): a child.
            var ring = UIFactory.Panel(behind ? target.parent : target, "CoachRing", GameColors.Accent, false);
            ring.sprite = UIFactory.CircleSprite;
            ring.raycastTarget = false;
            var rt = ring.rectTransform;
            if (behind)
            {
                rt.anchorMin = target.anchorMin;
                rt.anchorMax = target.anchorMax;
                rt.pivot = target.pivot;
                rt.anchoredPosition = target.anchoredPosition;
                rt.sizeDelta = target.sizeDelta + new Vector2(44f, 44f);
                rt.SetSiblingIndex(target.GetSiblingIndex());
            }
            else UIFactory.Stretch(rt, -22f);
            ring.gameObject.SetActive(false);
            return ring;
        }

        static void Coach(Image ring, bool on)
        {
            if (ring.gameObject.activeSelf != on) ring.gameObject.SetActive(on);
            if (!on) return;
            float t = Mathf.Repeat(Time.unscaledTime * 1.4f, 1f);
            ring.color = new Color(GameColors.Accent.r, GameColors.Accent.g, GameColors.Accent.b, 0.55f * (1f - t));
            ring.rectTransform.localScale = Vector3.one * (0.9f + 0.35f * t);
        }

        void Update()
        {
            var flow = GameFlowController.Instance;
            var local = PlayerIdentity.Local;
            bool alive = local != null && local.TryGetComponent(out PlayerHealth health) && health.IsAlive;
            bool show = flow != null && (flow.State == GameState.Playing || flow.State == GameState.Countdown)
                        && alive && (m_PauseMenu == null || !m_PauseMenu.activeSelf);
            if (m_Root.activeSelf != show) m_Root.SetActive(show); // disabling also releases any held virtual input
            if (!show || local == null) return;

            if (local.TryGetComponent(out PlayerMovementController movement))
                m_DashCooldown.fillAmount = movement.DashCooldownTotal > 0f ? Mathf.Clamp01(movement.DashCooldownRemaining / movement.DashCooldownTotal) : 0f;

            // Light up the buttons that would do something right now.
            if (local.TryGetComponent(out PlayerInteractor interactor))
            {
                Highlight(m_Grab, interactor.FocusPrompt != null);
                Highlight(m_Hold, interactor.FocusHoldPrompt != null);
                Highlight(m_Drop, interactor.DisplayHeld != ItemId.None);
            }

            string coach = TutorialCoach.CoachButton;
            Coach(m_Dash.Coach, coach == m_Dash.Label.text);
            Coach(m_Grab.Coach, coach == m_Grab.Label.text);
            Coach(m_Hold.Coach, coach == m_Hold.Label.text);
            Coach(m_Drop.Coach, coach == m_Drop.Label.text);
            Coach(m_StickCoach, coach == "STICK");
        }

        static void Highlight(ActionButton button, bool active)
        {
            button.Face.color = active ? GameColors.Accent : button.Idle;
            button.Label.color = active ? GameColors.Background : GameColors.Text;
        }
    }
}
