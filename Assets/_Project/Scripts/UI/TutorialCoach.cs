using DeadFrequency.Controller;
using DeadFrequency.Controller.Interaction;
using DeadFrequency.Controller.Player;
using DeadFrequency.Core;
using DeadFrequency.Model;
using DeadFrequency.Network;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

namespace DeadFrequency.UI
{
    /// <summary>
    /// Interactive tutorial for a player's first match: one short instruction at a time, each finished by actually
    /// doing it (move, dash, pick up, deliver). A marker in the world points at the next target and, on phones, the
    /// touch button to press pulses. Runs only on this client, once per device (SKIP ends it early);
    /// <c>-tutorial</c> forces it, e.g. for bot test runs.
    /// </summary>
    public sealed class TutorialCoach : MonoBehaviour
    {
        const string DoneKey = "df_tutorial_done";

        /// <summary>Touch button label to pulse (GRAB, DASH...), "STICK" for the joystick, or null.</summary>
        public static string CoachButton { get; private set; }

        /// <summary>Name of the step on screen (for test screenshots), or null when no tutorial is running.</summary>
        public static string CurrentStep { get; private set; }

        enum Step { Move, Fight, Dash, Orders, Grab, Deliver, Finale, Done }

        Step m_Step = Step.Move;
        float m_StepStarted;
        float m_Moved;
        Vector3 m_LastPos;
        bool m_HasLastPos;
        int m_KillsAtStep;
        ItemId m_LastHeld;
        bool m_DroppedSinceHeld;
        float m_NextTargetScan;
        Transform m_Target;
        PlayerInteractor m_Watched;
        Vector3 m_TargetPoint;

        RectTransform m_Canvas;
        CanvasGroup m_CardGroup;
        Image m_CardShadow;
        RectTransform m_Card;
        TextMeshProUGUI m_StepLabel;
        TextMeshProUGUI m_Text;
        Image m_Icon;
        RectTransform m_Marker;
        Image m_MarkerArrow;
        RectTransform m_BoardPointer;

        static bool Mobile => PlatformInfo.IsMobile;

        public static void TryCreate()
        {
            bool forced = CommandLineArgs.Has("-tutorial");
            if (!forced)
            {
                if (NetDebug.BotInput || CommandLineArgs.IsDedicatedServer) return; // automated runs
                try { if (PlayerPrefs.GetInt(DoneKey, 0) == 1) return; } catch { return; }
            }
            new GameObject("TutorialCoach").AddComponent<TutorialCoach>();
        }

        void Awake() => Build();

        void HandleDrop() => m_DroppedSinceHeld = true;

        void OnDestroy()
        {
            if (m_Watched != null) m_Watched.DropSent -= HandleDrop;
            CoachButton = null;
            CurrentStep = null;
        }

        // ------------------------------------------------------------------ flow

        void Update()
        {
            var flow = GameFlowController.Instance;
            var local = PlayerIdentity.Local;
            bool alive = local != null && local.TryGetComponent(out PlayerHealth health) && health.IsAlive;
            bool playing = flow != null && flow.State == GameState.Playing && !flow.IsPaused;
            if (flow != null && flow.State == GameState.GameOver) { Finish(false); return; }

            // Upgrade cards use the same space: step aside, and hold the step's timer until one is picked.
            bool choosing = UpgradeCardsView.IsOpen;
            if (choosing) m_StepStarted += Time.deltaTime;
            float targetAlpha = playing && alive && !choosing ? 1f : 0f;
            m_CardGroup.alpha = Mathf.MoveTowards(m_CardGroup.alpha, targetAlpha, Time.unscaledDeltaTime * 4f);
            m_CardGroup.blocksRaycasts = targetAlpha > 0f; // a hidden SKIP must not catch taps
            m_CardShadow.canvasRenderer.SetAlpha(m_CardGroup.alpha); // a sibling of the card, so its group doesn't cover it
            if (!playing || !alive)
            {
                m_Marker.gameObject.SetActive(false);
                CoachButton = null;
                return;
            }
            if (m_StepStarted <= 0f) Enter(Step.Move);

            local.TryGetComponent(out PlayerInteractor interactor);
            if (interactor != m_Watched)
            {
                // Pressing DROP puts the item on the ground: that's not a delivery.
                if (m_Watched != null) m_Watched.DropSent -= HandleDrop;
                m_Watched = interactor;
                if (m_Watched != null) m_Watched.DropSent += HandleDrop;
            }
            local.TryGetComponent(out PlayerMovementController movement);
            local.TryGetComponent(out PlayerStats stats);
            float inStep = Time.time - m_StepStarted;

            // Track movement and what the player carries.
            Vector3 pos = local.transform.position;
            if (m_HasLastPos) m_Moved += Vector3.Distance(new Vector3(pos.x, 0f, pos.z), new Vector3(m_LastPos.x, 0f, m_LastPos.z));
            m_LastPos = pos;
            m_HasLastPos = true;
            ItemId held = interactor != null ? interactor.Held : ItemId.None;

            switch (m_Step)
            {
                case Step.Move:
                    if (m_Moved > 5f) Enter(Step.Fight);
                    break;
                case Step.Fight:
                    if ((stats != null && stats.Kills - m_KillsAtStep >= 2 && inStep > 3f) || inStep > 7f) Enter(Step.Dash);
                    break;
                case Step.Dash:
                    if ((movement != null && movement.DashCooldownRemaining > 0f) || inStep > 15f) Enter(Step.Orders);
                    break;
                case Step.Orders:
                    if (inStep > 6f) Enter(held != ItemId.None ? Step.Deliver : Step.Grab);
                    break;
                case Step.Grab:
                    if (held != ItemId.None) Enter(Step.Deliver);
                    break;
                case Step.Deliver:
                    if (held == ItemId.None)
                    {
                        // Dropped it on the ground: try again. Delivered (or put on the workbench): done.
                        Enter(m_DroppedSinceHeld ? Step.Grab : Step.Finale);
                    }
                    break;
                case Step.Finale:
                    if (inStep > 7f) Finish(true);
                    break;
            }
            if (held != m_LastHeld) m_DroppedSinceHeld = false;
            m_LastHeld = held;

            UpdateTarget(held);
            UpdateMarker();
            if (m_BoardPointer != null)
                m_BoardPointer.anchoredPosition = new Vector2(-540f - Mathf.Abs(Mathf.Sin(Time.unscaledTime * 4f)) * 14f, -150f);
        }

        void Enter(Step step)
        {
            m_Step = step;
            CurrentStep = step.ToString();
            m_StepStarted = Time.time;
            m_Target = null;
            m_NextTargetScan = 0f;
            var stats = PlayerIdentity.Local != null ? PlayerIdentity.Local.GetComponent<PlayerStats>() : null;
            m_KillsAtStep = stats != null ? stats.Kills : 0;
            if (step == Step.Deliver) m_DroppedSinceHeld = false;

            string move = Mobile ? "Drag on the <b>left side</b> of the screen to move." : "Move with <b>WASD</b>.";
            string dash = Mobile ? "Tap <color=#FF7A1A>DASH</color> to burst out of danger." : "Press <color=#FF7A1A>SPACE</color> to dash out of danger.";
            string grab = Mobile ? "<color=#FF7A1A>GRAB</color>" : "<color=#FF7A1A>E</color>";
            (string text, string icon, string button) = step switch
            {
                Step.Move => (move, "hud_person", "STICK"),
                Step.Fight => ("Your weapons <b>fire on their own</b>. Keep moving and let zombies come to you.", "weapon_pistol", null),
                Step.Dash => (dash, "hud_dash", ControlHints.Dash),
                Step.Orders => ("The <b>order board</b> shows what the camp stations need.", "station_radio", null),
                Step.Grab => ($"Walk up to a supply item and press {grab} to carry it.", "item_fuel", ControlHints.Interact),
                Step.Deliver => ($"Bring it to the station that needs it and press {grab}. Parts it can't use go to the <b>workbench</b>.", "station_generator", ControlHints.Interact),
                Step.Finale => ("Finish <color=#FF7A1A>3 radio orders</color> to call the helicopter, then hold the helipad. Good luck!", "hud_helipad", null),
                _ => (string.Empty, "hud_person", null),
            };
            CoachButton = button;
            int index = Mathf.Min((int)step, (int)Step.Finale) + 1;
            m_StepLabel.text = step == Step.Finale ? "TUTORIAL COMPLETE" : $"TUTORIAL  {index} / {(int)Step.Finale}";
            m_Text.text = text;
            m_Icon.sprite = UIIcons.Get(icon);
            m_BoardPointer.gameObject.SetActive(step == Step.Orders);
            UITween.Punch(m_Card, 0.05f, 0.3f);
            View.Audio.AudioService.Play(step == Step.Finale ? View.Audio.Sfx.LevelUp : View.Audio.Sfx.Click, step == Step.Finale ? 0.5f : 0.4f, 0f);
        }

        void Finish(bool completed)
        {
            if (m_Step == Step.Done) return;
            // The match ended before the player learned to scavenge: show the tutorial again next time.
            bool learned = completed || m_Step >= Step.Deliver;
            m_Step = Step.Done;
            if (learned)
            {
                try { PlayerPrefs.SetInt(DoneKey, 1); PlayerPrefs.Save(); } catch { /* convenience only */ }
            }
            CoachButton = null;
            if (m_Canvas != null) Destroy(m_Canvas.gameObject);
            Destroy(gameObject);
        }

        void Skip() => Finish(true);

        // ------------------------------------------------------------------ world marker

        void UpdateTarget(ItemId held)
        {
            if (m_Step != Step.Grab && m_Step != Step.Deliver) { m_Target = null; return; }
            if (Time.time < m_NextTargetScan && m_Target != null) return;
            m_NextTargetScan = Time.time + 0.5f;
            m_Target = null;
            var local = PlayerIdentity.Local;
            if (local == null) return;
            Vector3 from = local.transform.position;

            if (m_Step == Step.Grab)
            {
                float best = float.MaxValue;
                foreach (var item in FindObjectsByType<WorldItem>(FindObjectsSortMode.None))
                {
                    if (!item.isActiveAndEnabled || item.Item == ItemId.None) continue;
                    float d = (item.transform.position - from).sqrMagnitude;
                    if (d < best) { best = d; m_Target = item.transform; m_TargetPoint = item.transform.position; }
                }
                return;
            }

            // Deliver: the station whose open order still needs the carried item, else the workbench.
            var orders = OrderManager.Instance;
            var db = GameDatabase.Instance;
            if (orders != null && db != null)
            {
                foreach (var order in orders.Orders)
                {
                    var recipe = db.GetRecipe(order.Recipe);
                    if (recipe == null) continue;
                    for (int j = 0; j < recipe.Items.Length; j++)
                    {
                        if (recipe.Items[j] != held || (order.FilledMask & (1 << j)) != 0) continue;
                        var station = DeliveryStation.Find(order.Station);
                        if (station != null) { m_Target = station.transform; m_TargetPoint = station.InteractPoint; return; }
                    }
                }
            }
            var bench = FindAnyObjectByType<Workbench>();
            if (bench != null) { m_Target = bench.transform; m_TargetPoint = bench.InteractPoint; }
        }

        void UpdateMarker()
        {
            var cam = Camera.main;
            if (m_Target == null || cam == null) { m_Marker.gameObject.SetActive(false); return; }
            if (m_Step == Step.Grab && m_Target != null) m_TargetPoint = m_Target.position; // items can be moved
            m_Marker.gameObject.SetActive(true);

            Vector2 size = m_Canvas.rect.size;
            Vector2 ToCanvas(Vector3 world, out bool behind)
            {
                Vector3 vp = cam.WorldToViewportPoint(world);
                behind = vp.z < 0f;
                return new Vector2((vp.x - 0.5f) * size.x, (vp.y - 0.5f) * size.y);
            }

            Vector2 p = ToCanvas(m_TargetPoint + Vector3.up * 2.2f, out bool targetBehind);
            // On screen (clear of the HUD bands at the top and bottom): float over the target.
            Vector2 half = new Vector2(size.x * 0.5f - 160f, size.y * 0.5f - (p.y > 0f ? 200f : 280f));
            bool onScreen = !targetBehind && Mathf.Abs(p.x) < half.x && Mathf.Abs(p.y) < half.y;
            float bob = Mathf.Sin(Time.unscaledTime * 5f) * 10f;
            if (onScreen)
            {
                m_Marker.anchoredPosition = p + new Vector2(0f, 30f + bob);
                m_Marker.localRotation = Quaternion.identity; // arrow points down at the target
                return;
            }
            // Off screen: orbit the player, pointing the way (never sits on top of the HUD).
            var local = PlayerIdentity.Local;
            Vector2 me = local != null ? ToCanvas(local.transform.position + Vector3.up, out _) : Vector2.zero;
            Vector3 flat = m_TargetPoint - (local != null ? local.transform.position : cam.transform.position);
            Vector2 dir = ToCanvas((local != null ? local.transform.position : m_TargetPoint) + new Vector3(flat.x, 0f, flat.z).normalized, out _) - ToCanvas(local != null ? local.transform.position : m_TargetPoint, out _);
            if (dir.sqrMagnitude < 1e-4f) dir = Vector2.up;
            dir.Normalize();
            m_Marker.anchoredPosition = me + dir * (150f + bob * 0.6f);
            m_Marker.localRotation = Quaternion.Euler(0f, 0f, Mathf.Atan2(dir.y, dir.x) * Mathf.Rad2Deg + 90f); // sprite points down by default
        }

        // ------------------------------------------------------------------ layout

        void Build()
        {
            var canvas = UIFactory.CreateCanvas("TutorialCanvas", 8);
            m_Canvas = (RectTransform)canvas.transform;
            transform.SetParent(canvas.transform, false);

            // Instruction card: bottom centre, above the carried item and the GRAB / HOLD prompts (toasts use the top centre).
            var card = UIFactory.Panel(canvas.transform, "TutorialCard", new Color(0.05f, 0.055f, 0.065f, 0.9f));
            m_Card = card.rectTransform;
            UIFactory.Place(m_Card, new Vector2(0.5f, 0f), new Vector2(0f, 274f), new Vector2(760f, 104f), new Vector2(0.5f, 0f));
            m_CardShadow = UIFactory.Shadow(m_Card, 10f, 0.35f);
            m_CardShadow.canvasRenderer.SetAlpha(0f);
            m_CardGroup = card.gameObject.AddComponent<CanvasGroup>();
            m_CardGroup.alpha = 0f;
            var accent = UIFactory.Panel(card.transform, "Accent", GameColors.Accent, false);
            accent.raycastTarget = false;
            UIFactory.Place(accent.rectTransform, new Vector2(0f, 0.5f), Vector2.zero, new Vector2(5f, 80f), new Vector2(0f, 0.5f));

            var tile = UIFactory.Panel(card.transform, "IconTile", new Color(1f, 0.48f, 0.1f, 0.14f));
            tile.raycastTarget = false;
            UIFactory.Place(tile.rectTransform, new Vector2(0f, 0.5f), new Vector2(22f, 0f), new Vector2(64f, 64f), new Vector2(0f, 0.5f));
            m_Icon = HudWidgets.Icon(tile.transform, UIIcons.Get("hud_person"), GameColors.Accent, 38f);
            UIFactory.Place(m_Icon.rectTransform, new Vector2(0.5f, 0.5f), Vector2.zero, new Vector2(38f, 38f));

            m_StepLabel = UIFactory.Text(card.transform, "TUTORIAL", 16, GameColors.Accent, TextAlignmentOptions.TopLeft, FontStyles.Bold);
            m_StepLabel.characterSpacing = 5f;
            UIFactory.Place(m_StepLabel.rectTransform, new Vector2(0f, 1f), new Vector2(104f, -14f), new Vector2(480f, 22f), new Vector2(0f, 1f));
            m_Text = UIFactory.Text(card.transform, string.Empty, 22, GameColors.Text, TextAlignmentOptions.TopLeft);
            m_Text.lineSpacing = -6f;
            UIFactory.Place(m_Text.rectTransform, new Vector2(0f, 1f), new Vector2(104f, -38f), new Vector2(520f, 60f), new Vector2(0f, 1f));

            var skip = UIFactory.Button(card.transform, "SKIP", Skip, new Color(1f, 1f, 1f, 0.06f), 17);
            UIFactory.Place((RectTransform)skip.transform, new Vector2(1f, 0.5f), new Vector2(-18f, 0f), new Vector2(104f, 50f), new Vector2(1f, 0.5f));

            // Marker that floats over the next target (or sits on the screen edge pointing at it).
            m_Marker = UIFactory.Rect("Marker", canvas.transform);
            m_Marker.sizeDelta = new Vector2(56f, 56f);
            var ring = UIFactory.Panel(m_Marker, "Glow", new Color(1f, 0.48f, 0.1f, 0.25f), false);
            ring.sprite = UIFactory.CircleSprite;
            ring.raycastTarget = false;
            UIFactory.Stretch(ring.rectTransform, -10f);
            ring.gameObject.AddComponent<UIPulse>().Speed = 3f;
            m_MarkerArrow = HudWidgets.Icon(m_Marker, UIIcons.Get("hud_arrow"), GameColors.Accent, 46f);
            m_MarkerArrow.rectTransform.localRotation = Quaternion.Euler(0f, 0f, 180f); // the arrow sprite points up
            UIFactory.Place(m_MarkerArrow.rectTransform, new Vector2(0.5f, 0.5f), Vector2.zero, new Vector2(46f, 46f));
            m_Marker.gameObject.SetActive(false);

            // Pointer at the order board (top right) during the Orders step.
            m_BoardPointer = UIFactory.Rect("BoardPointer", canvas.transform);
            UIFactory.Place(m_BoardPointer, new Vector2(1f, 1f), new Vector2(-540f, -150f), new Vector2(48f, 48f));
            var pointer = HudWidgets.Icon(m_BoardPointer, UIIcons.Get("hud_arrow"), GameColors.Accent, 48f);
            pointer.rectTransform.localRotation = Quaternion.Euler(0f, 0f, -90f); // points right, at the board
            UIFactory.Stretch(pointer.rectTransform);
            m_BoardPointer.gameObject.SetActive(false);
        }
    }
}
