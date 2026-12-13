using DeadFrequency.Controller;
using DeadFrequency.Controller.Combat;
using DeadFrequency.Controller.Player;
using DeadFrequency.Core;
using DeadFrequency.Model;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

namespace DeadFrequency.UI
{
    /// <summary>
    /// Local player HUD: team level and XP, vitals (portrait, health with a damage trail, dash cooldown),
    /// loadout icon slots, teammates, kill counter and the downed/dead overlay. Reads replicated state only.
    /// Level-up cards and off-screen markers live in their own views, created here.
    /// </summary>
    public sealed class PlayerHudView : MonoBehaviour
    {
        public static readonly Color PerkColor = GameColors.Hex(0x5EC8F2);

        sealed class TeamRow
        {
            public RectTransform Root;
            public Image Strip;
            public TextMeshProUGUI Name;
            public TextMeshProUGUI Status;
            public Image StatusBack;
            public TrailBar Bar;
            public PlayerIdentity Shown;
        }

        sealed class Slot
        {
            public HudWidgets.Tile Tile;
            public int Id = -1;
            public int Level;
        }

        // top-left
        RectTransform m_LevelBadge;
        TextMeshProUGUI m_LevelNumber;
        RectTransform m_XpFill;
        RectTransform m_EdgeXpFill;
        TextMeshProUGUI m_XpText;
        Image m_LevelFlash;
        Image m_ScreenFlash;
        readonly TeamRow[] m_Team = new TeamRow[GameConstants.MaxPlayers - 1];
        // top-right
        TextMeshProUGUI m_KillsText;
        RectTransform m_KillsRoot;
        // bottom
        Image m_Portrait;
        TextMeshProUGUI m_NameText;
        TextMeshProUGUI m_RoleText;
        TrailBar m_HealthBar;
        TextMeshProUGUI m_HealthText;
        Image m_HeartIcon;
        Image m_DashRadial;
        Image m_DashIcon;
        TextMeshProUGUI m_DashTime;
        RectTransform m_DashRoot;
        readonly Slot[] m_Weapons = new Slot[PlayerLoadout.MaxWeapons];
        readonly Slot[] m_Passives = new Slot[PlayerLoadout.MaxPassives];
        // overlays
        GameObject m_DownOverlay;
        TextMeshProUGUI m_DownTitle;
        TextMeshProUGUI m_DownText;
        Image m_DamageFlash;
        GameObject m_Root;

        PlayerIdentity m_Player;
        PlayerHealth m_Health;
        PlayerLoadout m_Loadout;
        PlayerStats m_Stats;
        PlayerMovementController m_Movement;
        int m_ShownLevel = -1;
        int m_ShownKills = -1;
        bool m_DashWasReady = true;

        void Start()
        {
            if (CommandLineArgs.IsDedicatedServer) return;
            Build();
            gameObject.AddComponent<UpgradeCardsView>();
            gameObject.AddComponent<OffscreenIndicatorView>();
        }

        void OnDestroy() => Unbind();

        void Update()
        {
            if (m_Root == null) return;
            if (m_Player != PlayerIdentity.Local) Bind(PlayerIdentity.Local);

            var flow = GameFlowController.Instance;
            m_Root.SetActive(m_Player != null && flow != null && flow.State != GameState.GameOver);
            UpdateTeam();
            if (m_Player == null) return;

            UpdateVitals();
            UpdateLevel();
            UpdateKills();
            UpdateDash();
            UpdateLoadout();
            UpdateDownOverlay();

            if (m_DamageFlash.color.a > 0f)
            {
                var c = m_DamageFlash.color;
                c.a = Mathf.Max(0f, c.a - Time.deltaTime * 1.5f);
                m_DamageFlash.color = c;
            }
        }

        // ------------------------------------------------------------------ binding

        void Bind(PlayerIdentity player)
        {
            Unbind();
            m_Player = player;
            if (player == null) return;
            m_Health = player.GetComponent<PlayerHealth>();
            m_Loadout = player.GetComponent<PlayerLoadout>();
            m_Stats = player.GetComponent<PlayerStats>();
            m_Movement = player.GetComponent<PlayerMovementController>();
            m_Health.HealthChanged += HandleHealthChanged;
            m_HealthBar.SetValue(m_Health.Health / (float)m_Health.MaxHealth, true);

            var color = GameColors.Player(player.ColorIndex.Value);
            m_Portrait.color = color;
            m_NameText.text = player.DisplayName.Value.ToString();
            m_NameText.color = color;
            m_RoleText.text = CharacterCatalog.Get(player.Character.Value).Role.ToUpperInvariant();
            foreach (var s in m_Weapons) s.Id = -2; // -2: first fill after binding, no "new slot" pop
            foreach (var s in m_Passives) s.Id = -2;
        }

        void Unbind()
        {
            if (m_Health != null) m_Health.HealthChanged -= HandleHealthChanged;
            m_Player = null;
            m_Health = null;
            m_Loadout = null;
            m_Stats = null;
            m_Movement = null;
        }

        void HandleHealthChanged(int previous, int current)
        {
            if (current >= previous) return;
            var c = m_DamageFlash.color;
            c.a = Mathf.Min(0.4f, c.a + 0.25f);
            m_DamageFlash.color = c;
            View.TopDownCamera.Instance?.Shake(0.35f);
            UITween.Punch(m_HeartIcon.transform, 1.35f, 0.3f);
        }

        // ------------------------------------------------------------------ sections

        void UpdateVitals()
        {
            float ratio = m_Health.Health / (float)m_Health.MaxHealth;
            m_HealthBar.SetValue(ratio);
            m_HealthText.text = $"{m_Health.Health}<size=70%><color=#C9C3B8> / {m_Health.MaxHealth}</color></size>";
            // Low health: the bar throbs.
            var baseColor = ratio < 0.3f ? GameColors.Hex(0xFF3B30) : GameColors.Danger;
            float pulse = ratio < 0.3f && m_Health.IsAlive ? 0.25f * (0.5f + 0.5f * Mathf.Sin(Time.time * 8f)) : 0f;
            m_HealthBar.FillImage.color = Color.Lerp(baseColor, Color.white, pulse);
            m_HeartIcon.color = Color.Lerp(baseColor, Color.white, pulse);
        }

        void UpdateLevel()
        {
            var team = TeamProgression.Instance;
            if (team == null) return;
            m_XpFill.anchorMax = new Vector2(Mathf.Lerp(m_XpFill.anchorMax.x, team.Progress01, Time.deltaTime * 10f), 1f);
            m_EdgeXpFill.anchorMax = m_XpFill.anchorMax;
            m_XpText.text = $"{team.Xp} / {team.XpToNext} XP";
            if (team.Level == m_ShownLevel) return;
            bool levelled = m_ShownLevel > 0 && team.Level > m_ShownLevel;
            m_ShownLevel = team.Level;
            m_LevelNumber.text = team.Level.ToString();
            if (!levelled) return;
            m_XpFill.anchorMax = m_EdgeXpFill.anchorMax = new Vector2(0f, 1f);
            UITween.Punch(m_LevelBadge, 1.3f, 0.6f);
            UITween.Color(m_LevelFlash, new Color(GameColors.Success.r, GameColors.Success.g, GameColors.Success.b, 0.35f), Color.clear, 1.1f);
            UITween.Color(m_ScreenFlash, new Color(0.75f, 1f, 0.78f, 0.3f), Color.clear, 0.75f);
        }

        void UpdateKills()
        {
            int kills = m_Stats.Kills;
            if (kills == m_ShownKills) return;
            if (m_ShownKills >= 0 && kills > m_ShownKills && kills % 10 == 0) UITween.Punch(m_KillsRoot, 1.15f, 0.3f);
            m_ShownKills = kills;
            m_KillsText.text = kills.ToString();
        }

        void UpdateDash()
        {
            if (m_Movement == null) return;
            float remaining = m_Movement.DashCooldownRemaining;
            float total = Mathf.Max(0.01f, m_Movement.DashCooldownTotal);
            bool ready = remaining <= 0.05f;
            m_DashRadial.fillAmount = ready ? 1f : 1f - remaining / total;
            m_DashRadial.color = ready ? GameColors.Accent : new Color(1f, 1f, 1f, 0.25f);
            m_DashIcon.color = ready ? GameColors.Background : GameColors.TextDim;
            m_DashTime.text = ready ? "SPACE" : remaining.ToString("0.0");
            m_DashTime.color = ready ? GameColors.TextDim : GameColors.Text;
            if (ready && !m_DashWasReady) UITween.Punch(m_DashRoot, 1.2f, 0.35f);
            m_DashWasReady = ready;
        }

        void UpdateLoadout()
        {
            var weapons = m_Loadout.Weapons;
            for (int i = 0; i < m_Weapons.Length; i++)
            {
                bool has = i < weapons.Count;
                Refresh(m_Weapons[i], has ? (int)weapons[i].Id : -1, has ? weapons[i].Level : 0, WeaponDefinition.MaxLevel,
                    has ? UIIcons.Weapon(weapons[i].Id) : null, GameColors.Accent);
            }
            var passives = m_Loadout.Passives;
            for (int i = 0; i < m_Passives.Length; i++)
            {
                bool has = i < passives.Count;
                Refresh(m_Passives[i], has ? (int)passives[i].Id : -1, has ? passives[i].Level : 0, PassiveDefinition.MaxLevel,
                    has ? UIIcons.Passive(passives[i].Id) : null, PerkColor);
            }
        }

        static void Refresh(Slot slot, int id, int level, int max, Sprite icon, Color tint)
        {
            if (slot.Id == id && slot.Level == level) return;
            bool upgraded = slot.Id == id ? level > slot.Level : id >= 0 && slot.Id != -2;
            slot.Id = id;
            slot.Level = level;
            var tile = slot.Tile;
            bool has = id >= 0;
            tile.Icon.enabled = has;
            tile.Icon.sprite = icon;
            tile.Icon.color = Color.Lerp(tint, Color.white, 0.3f);
            tile.Border.color = has ? new Color(tint.r, tint.g, tint.b, 0.75f) : new Color(1f, 1f, 1f, 0.1f);
            tile.Back.color = has ? HudWidgets.TileBack : new Color(0f, 0f, 0f, 0.4f);
            tile.Glow.enabled = has;
            tile.SetPips(level, has ? max : 0, tint);
            if (has && upgraded) UITween.Punch(tile.Root, 1.25f, 0.45f);
        }

        void UpdateDownOverlay()
        {
            var life = m_Health.Life;
            bool show = life != PlayerLifeState.Alive;
            if (show && !m_DownOverlay.activeSelf) UITween.Scale(m_DownTitle.transform, Vector3.one * 1.6f, Vector3.one, 0.5f);
            m_DownOverlay.SetActive(show);
            if (life == PlayerLifeState.Downed)
            {
                m_DownTitle.text = "DOWNED";
                m_DownText.text = $"Bleeding out in <color=#EDE8E0>{Mathf.CeilToInt(m_Health.BleedOutRemaining)}s</color>  ·  a teammate can revive you";
            }
            else if (life == PlayerLifeState.Dead)
            {
                m_DownTitle.text = "YOU DIED";
                m_DownText.text = "Your team can bring you back at the medical tent";
            }
        }

        void UpdateTeam()
        {
            int row = 0;
            foreach (var p in PlayerIdentity.All)
            {
                if (row >= m_Team.Length) break;
                if (p == m_Player) continue;
                var r = m_Team[row++];
                var health = p.GetComponent<PlayerHealth>();
                if (!r.Root.gameObject.activeSelf || r.Shown != p)
                {
                    r.Root.gameObject.SetActive(true);
                    r.Shown = p;
                    r.Bar.SetValue(health.Health / (float)health.MaxHealth, true);
                    UITween.Appear(r.Root, r.Root.anchoredPosition, new Vector2(-40f, 0f), 0.35f);
                }
                var color = GameColors.Player(p.ColorIndex.Value);
                r.Strip.color = color;
                r.Name.text = p.DisplayName.Value.ToString();
                r.Bar.FillImage.color = health.IsAlive ? color : GameColors.Danger;
                r.Bar.SetValue(health.Health / (float)health.MaxHealth);
                bool down = health.Life != PlayerLifeState.Alive;
                r.StatusBack.gameObject.SetActive(down);
                if (down)
                {
                    r.Status.text = health.Life == PlayerLifeState.Downed ? $"DOWN {Mathf.CeilToInt(health.BleedOutRemaining)}s" : "DEAD";
                    float pulse = health.Life == PlayerLifeState.Downed ? 0.5f + 0.5f * Mathf.Sin(Time.time * 7f) : 0f;
                    r.StatusBack.color = Color.Lerp(GameColors.Danger, GameColors.Hex(0x7A1A16), pulse);
                }
            }
            for (; row < m_Team.Length; row++)
            {
                m_Team[row].Root.gameObject.SetActive(false);
                m_Team[row].Shown = null;
            }
        }

        // ------------------------------------------------------------------ layout

        void Build()
        {
            var canvas = UIFactory.CreateCanvas("PlayerHudCanvas", 5).transform;
            // Full-screen level-up flash, behind every HUD element.
            m_ScreenFlash = UIFactory.Gradient(canvas, "LevelUpFlash", Color.clear, false);
            m_ScreenFlash.raycastTarget = false;
            m_ScreenFlash.rectTransform.anchorMin = Vector2.zero;
            m_ScreenFlash.rectTransform.anchorMax = Vector2.one;
            m_ScreenFlash.rectTransform.offsetMin = m_ScreenFlash.rectTransform.offsetMax = Vector2.zero;

            m_DamageFlash = UIFactory.Panel(canvas, "DamageFlash", new Color(0.8f, 0f, 0f, 0f), false);
            UIFactory.Stretch(m_DamageFlash.rectTransform);
            m_DamageFlash.raycastTarget = false;

            m_Root = UIFactory.Rect("Hud", canvas).gameObject;
            UIFactory.Stretch((RectTransform)m_Root.transform);
            var root = m_Root.transform;

            BuildLevel(root);
            BuildTeam(root);
            BuildKills(root);
            BuildVitals(root);
            BuildLoadout(root);
            BuildDownOverlay(canvas);
        }

        void BuildLevel(Transform root)
        {
            // Thin XP line along the top edge of the screen.
            var edge = UIFactory.Panel(root, "XpEdge", new Color(0f, 0f, 0f, 0.55f), false);
            UIFactory.Place(edge.rectTransform, new Vector2(0.5f, 1f), Vector2.zero, new Vector2(0f, 6f), new Vector2(0.5f, 1f));
            edge.rectTransform.anchorMin = new Vector2(0f, 1f);
            edge.rectTransform.anchorMax = new Vector2(1f, 1f);
            edge.raycastTarget = false;
            m_EdgeXpFill = UIFactory.Panel(edge.transform, "Fill", GameColors.Success, false).rectTransform;
            m_EdgeXpFill.anchorMin = Vector2.zero;
            m_EdgeXpFill.anchorMax = new Vector2(0f, 1f);
            m_EdgeXpFill.offsetMin = m_EdgeXpFill.offsetMax = Vector2.zero;

            // Level badge + XP bar, top-left.
            var badge = UIFactory.Panel(root, "LevelBadge", GameColors.Success);
            badge.raycastTarget = false;
            UIFactory.Place(badge.rectTransform, new Vector2(0f, 1f), new Vector2(28f, -26f), new Vector2(86f, 86f), new Vector2(0.5f, 0.5f));
            badge.rectTransform.anchoredPosition = new Vector2(28f + 43f, -26f - 43f);
            m_LevelBadge = badge.rectTransform;
            var badgeInner = UIFactory.Panel(badge.transform, "Inner", GameColors.Hex(0x14201A));
            UIFactory.Stretch(badgeInner.rectTransform, 3f);
            badgeInner.raycastTarget = false;
            var lv = UIFactory.Text(badgeInner.transform, "TEAM LV", 13, GameColors.Success, TextAlignmentOptions.Top, FontStyles.Bold);
            lv.characterSpacing = 4f;
            UIFactory.Place(lv.rectTransform, new Vector2(0.5f, 1f), new Vector2(0f, -8f), new Vector2(80f, 18f), new Vector2(0.5f, 1f));
            m_LevelNumber = UIFactory.Text(badgeInner.transform, "1", 50, GameColors.Text, TextAlignmentOptions.Center, FontStyles.Bold);
            UIFactory.Place(m_LevelNumber.rectTransform, new Vector2(0.5f, 0.5f), new Vector2(0f, -8f), new Vector2(80f, 56f));
            m_LevelFlash = UIFactory.Panel(badge.transform, "Flash", Color.clear);
            UIFactory.Stretch(m_LevelFlash.rectTransform, -10f);
            m_LevelFlash.raycastTarget = false;

            var xpBack = UIFactory.Panel(root, "XpBar", new Color(0.03f, 0.03f, 0.035f, 0.8f));
            xpBack.raycastTarget = false;
            UIFactory.Place(xpBack.rectTransform, new Vector2(0f, 1f), new Vector2(126f, -66f), new Vector2(250f, 12f), new Vector2(0f, 1f));
            m_XpFill = UIFactory.Panel(xpBack.transform, "Fill", GameColors.Success).rectTransform;
            m_XpFill.anchorMin = Vector2.zero;
            m_XpFill.anchorMax = new Vector2(0f, 1f);
            m_XpFill.offsetMin = new Vector2(2f, 2f);
            m_XpFill.offsetMax = new Vector2(0f, -2f);
            var xpLabel = UIFactory.Label(root, "EXPERIENCE");
            UIFactory.Place(xpLabel.rectTransform, new Vector2(0f, 1f), new Vector2(126f, -38f), new Vector2(250f, 24f), new Vector2(0f, 1f));
            m_XpText = UIFactory.Text(root, string.Empty, 17, GameColors.TextDim, TextAlignmentOptions.TopLeft, FontStyles.Bold);
            UIFactory.Place(m_XpText.rectTransform, new Vector2(0f, 1f), new Vector2(126f, -84f), new Vector2(250f, 24f), new Vector2(0f, 1f));
        }

        void BuildTeam(Transform root)
        {
            for (int i = 0; i < m_Team.Length; i++)
            {
                var card = UIFactory.Panel(root, "Teammate", new Color(0.05f, 0.055f, 0.06f, 0.78f));
                card.raycastTarget = false;
                UIFactory.Place(card.rectTransform, new Vector2(0f, 1f), new Vector2(28f, -134f - i * 66f), new Vector2(300f, 56f), new Vector2(0f, 1f));
                var strip = UIFactory.Panel(card.transform, "Strip", Color.white);
                strip.raycastTarget = false;
                UIFactory.Place(strip.rectTransform, new Vector2(0f, 0.5f), new Vector2(8f, 0f), new Vector2(6f, 36f), new Vector2(0f, 0.5f));
                var name = UIFactory.Text(card.transform, string.Empty, 21, GameColors.Text, TextAlignmentOptions.TopLeft, FontStyles.Bold);
                UIFactory.Place(name.rectTransform, new Vector2(0f, 1f), new Vector2(24f, -6f), new Vector2(180f, 26f), new Vector2(0f, 1f));
                var bar = TrailBar.Create(card.transform, "Health", new Vector2(256f, 10f), Color.white, 2f);
                UIFactory.Place((RectTransform)bar.transform, new Vector2(0f, 0f), new Vector2(24f, 10f), new Vector2(256f, 10f), new Vector2(0f, 0f));
                var statusBack = UIFactory.Panel(card.transform, "Status", GameColors.Danger);
                statusBack.raycastTarget = false;
                UIFactory.Place(statusBack.rectTransform, new Vector2(1f, 1f), new Vector2(-10f, -7f), new Vector2(84f, 22f), new Vector2(1f, 1f));
                var status = UIFactory.Text(statusBack.transform, string.Empty, 14, GameColors.Text, TextAlignmentOptions.Center, FontStyles.Bold);
                status.characterSpacing = 3f;
                UIFactory.Stretch(status.rectTransform);
                m_Team[i] = new TeamRow { Root = card.rectTransform, Strip = strip, Name = name, Bar = bar, Status = status, StatusBack = statusBack };
                card.gameObject.SetActive(false);
            }
        }

        void BuildKills(Transform root)
        {
            m_KillsRoot = UIFactory.Rect("Kills", root);
            UIFactory.Place(m_KillsRoot, new Vector2(1f, 1f), new Vector2(-28f, -58f), new Vector2(200f, 48f), new Vector2(1f, 1f));
            var icon = HudWidgets.Icon(m_KillsRoot, UIIcons.Get("hud_skull"), GameColors.Text, 34f);
            UIFactory.Place(icon.rectTransform, new Vector2(1f, 0.5f), new Vector2(-96f, 0f), new Vector2(34f, 34f), new Vector2(1f, 0.5f));
            m_KillsText = UIFactory.Text(m_KillsRoot, "0", 44, GameColors.Text, TextAlignmentOptions.Right, FontStyles.Bold);
            UIFactory.Place(m_KillsText.rectTransform, new Vector2(1f, 0.5f), Vector2.zero, new Vector2(90f, 48f), new Vector2(1f, 0.5f));
        }

        void BuildVitals(Transform root)
        {
            var panel = UIFactory.Panel(root, "Vitals", new Color(0.05f, 0.055f, 0.06f, 0.82f));
            panel.raycastTarget = false;
            UIFactory.Place(panel.rectTransform, new Vector2(0.5f, 0f), new Vector2(-40f, 26f), new Vector2(620f, 92f), new Vector2(0.5f, 0f));
            UIFactory.Shadow(panel.rectTransform, 6f, 0.2f);

            m_Portrait = UIFactory.Panel(panel.transform, "Portrait", Color.white, false);
            m_Portrait.sprite = UIFactory.CircleSprite;
            m_Portrait.raycastTarget = false;
            UIFactory.Place(m_Portrait.rectTransform, new Vector2(0f, 0.5f), new Vector2(14f, 0f), new Vector2(66f, 66f), new Vector2(0f, 0.5f));
            var portraitInner = UIFactory.Panel(m_Portrait.transform, "Inner", GameColors.Hex(0x15181B), false);
            portraitInner.sprite = UIFactory.CircleSprite;
            portraitInner.raycastTarget = false;
            UIFactory.Stretch(portraitInner.rectTransform, 4f);
            var person = HudWidgets.Icon(portraitInner.transform, UIIcons.Get("hud_person"), GameColors.Text, 36f);
            UIFactory.Place(person.rectTransform, new Vector2(0.5f, 0.5f), new Vector2(0f, -2f), new Vector2(36f, 36f));

            m_NameText = UIFactory.Text(panel.transform, string.Empty, 24, GameColors.Text, TextAlignmentOptions.BottomLeft, FontStyles.Bold);
            m_NameText.AsDisplay();
            UIFactory.Place(m_NameText.rectTransform, new Vector2(0f, 1f), new Vector2(96f, -8f), new Vector2(240f, 30f), new Vector2(0f, 1f));
            m_RoleText = UIFactory.Text(panel.transform, string.Empty, 14, GameColors.TextDim, TextAlignmentOptions.BottomRight, FontStyles.Bold);
            m_RoleText.characterSpacing = 4f;
            UIFactory.Place(m_RoleText.rectTransform, new Vector2(1f, 1f), new Vector2(-18f, -12f), new Vector2(240f, 22f), new Vector2(1f, 1f));

            m_HeartIcon = HudWidgets.Icon(panel.transform, UIIcons.Get("hud_heart"), GameColors.Danger, 28f);
            UIFactory.Place(m_HeartIcon.rectTransform, new Vector2(0f, 0f), new Vector2(96f, 16f), new Vector2(28f, 28f), new Vector2(0f, 0f));
            m_HealthBar = TrailBar.Create(panel.transform, "Health", new Vector2(482f, 30f), GameColors.Danger);
            UIFactory.Place((RectTransform)m_HealthBar.transform, new Vector2(0f, 0f), new Vector2(132f, 14f), new Vector2(470f, 30f), new Vector2(0f, 0f));
            m_HealthText = UIFactory.Text(m_HealthBar.transform, string.Empty, 22, GameColors.Text, TextAlignmentOptions.Center, FontStyles.Bold);
            m_HealthText.AsDisplay();
            m_HealthText.outlineWidth = 0.18f;
            m_HealthText.outlineColor = new Color32(0, 0, 0, 160);
            UIFactory.Stretch(m_HealthText.rectTransform);

            // Dash: a round cooldown button to the right of the vitals panel.
            m_DashRoot = UIFactory.Rect("Dash", root);
            UIFactory.Place(m_DashRoot, new Vector2(0.5f, 0f), new Vector2(320f, 36f), new Vector2(72f, 72f), new Vector2(0.5f, 0f));
            m_DashRoot.gameObject.SetActive(!PlatformInfo.IsMobile); // phones show the cooldown on the DASH button
            var dashBack = UIFactory.Panel(m_DashRoot, "Back", new Color(0.05f, 0.055f, 0.06f, 0.85f), false);
            dashBack.sprite = UIFactory.CircleSprite;
            dashBack.raycastTarget = false;
            UIFactory.Stretch(dashBack.rectTransform);
            m_DashRadial = HudWidgets.Radial(m_DashRoot, GameColors.Accent, 64f);
            UIFactory.Stretch(m_DashRadial.rectTransform, 4f);
            m_DashIcon = HudWidgets.Icon(m_DashRoot, UIIcons.Get("hud_dash"), GameColors.Background, 34f);
            UIFactory.Place(m_DashIcon.rectTransform, new Vector2(0.5f, 0.5f), Vector2.zero, new Vector2(34f, 34f));
            m_DashTime = UIFactory.Text(m_DashRoot, "SPACE", 14, GameColors.TextDim, TextAlignmentOptions.Top, FontStyles.Bold);
            m_DashTime.characterSpacing = 3f;
            UIFactory.Place(m_DashTime.rectTransform, new Vector2(0.5f, 0f), new Vector2(0f, -4f), new Vector2(90f, 20f), new Vector2(0.5f, 1f));
        }

        void BuildLoadout(Transform root)
        {
            // Phones: the joystick owns the bottom-left corner, so the slots sit top-left under the teammates.
            bool phone = PlatformInfo.IsMobile;
            float weaponSize = phone ? 54f : 70f, itemSize = phone ? 44f : 56f;
            var anchor = phone ? new Vector2(0f, 1f) : Vector2.zero;
            var weapons = UIFactory.Rect("Weapons", root);
            UIFactory.Place(weapons, anchor, phone ? new Vector2(28f, -340f) : new Vector2(28f, 112f), new Vector2(4 * weaponSize + 3 * 8f, weaponSize + 12f), anchor);
            UIFactory.Horizontal(weapons, 8f, null, phone ? TextAnchor.UpperLeft : TextAnchor.LowerLeft).childForceExpandHeight = false;
            for (int i = 0; i < m_Weapons.Length; i++)
                m_Weapons[i] = new Slot { Tile = HudWidgets.IconTile(weapons, weaponSize, null, GameColors.Accent, WeaponDefinition.MaxLevel) };

            var passives = UIFactory.Rect("Items", root);
            UIFactory.Place(passives, anchor, phone ? new Vector2(28f, -414f) : new Vector2(28f, 28f), new Vector2(4 * itemSize + 3 * 8f, itemSize + 12f), anchor);
            UIFactory.Horizontal(passives, 8f, null, phone ? TextAnchor.UpperLeft : TextAnchor.LowerLeft).childForceExpandHeight = false;
            for (int i = 0; i < m_Passives.Length; i++)
                m_Passives[i] = new Slot { Tile = HudWidgets.IconTile(passives, itemSize, null, PerkColor, PassiveDefinition.MaxLevel) };

            // The starting weapon shouldn't "pop" as if it were just earned.
            foreach (var s in m_Weapons) s.Id = -2;
            foreach (var s in m_Passives) s.Id = -2;
        }

        void BuildDownOverlay(Transform canvas)
        {
            m_DownOverlay = UIFactory.Panel(canvas, "DownOverlay", new Color(0.3f, 0f, 0f, 0.28f), false).gameObject;
            UIFactory.Stretch((RectTransform)m_DownOverlay.transform);
            m_DownOverlay.GetComponent<Image>().raycastTarget = false;
            m_DownTitle = UIFactory.Text(m_DownOverlay.transform, string.Empty, 110, GameColors.Danger, TextAlignmentOptions.Center, FontStyles.Bold);
            m_DownTitle.characterSpacing = 14f;
            m_DownTitle.outlineWidth = 0.12f;
            m_DownTitle.outlineColor = new Color32(0, 0, 0, 180);
            UIFactory.Place(m_DownTitle.rectTransform, new Vector2(0.5f, 0.5f), new Vector2(0f, 200f), new Vector2(1400f, 140f));
            m_DownText = UIFactory.Text(m_DownOverlay.transform, string.Empty, 26, GameColors.Text, TextAlignmentOptions.Center, FontStyles.Bold);
            UIFactory.Place(m_DownText.rectTransform, new Vector2(0.5f, 0.5f), new Vector2(0f, 120f), new Vector2(1400f, 40f));
            m_DownOverlay.SetActive(false);
        }
    }
}
