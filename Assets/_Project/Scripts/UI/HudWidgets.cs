using DeadFrequency.Core;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

namespace DeadFrequency.UI
{
    /// <summary>Small reusable HUD pieces: icon tiles, level pips, key caps, bars with a damage trail.</summary>
    public static class HudWidgets
    {
        public static readonly Color TileBack = new Color(0.07f, 0.075f, 0.085f, 0.86f);
        public static readonly Color Line = new Color(1f, 1f, 1f, 0.08f);

        public sealed class Tile
        {
            public RectTransform Root;
            public Image Back;
            public Image Border;
            public Image Icon;
            public Image Glow;
            public Image[] Pips;
            public CanvasGroup Group;

            public void SetPips(int level, int max, Color on)
            {
                if (Pips == null) return;
                for (int i = 0; i < Pips.Length; i++)
                {
                    Pips[i].gameObject.SetActive(i < max);
                    Pips[i].color = i < level ? on : new Color(1f, 1f, 1f, 0.16f);
                }
            }
        }

        /// <summary>A rounded square with a tinted icon, a thin border and optional level pips underneath.</summary>
        public static Tile IconTile(Transform parent, float size, Sprite icon, Color tint, int pips = 0)
        {
            var root = UIFactory.Rect("Tile", parent);
            root.sizeDelta = new Vector2(size, size + (pips > 0 ? 12f : 0f));
            UIFactory.Size(root, size + (pips > 0 ? 12f : 0f), size);
            var tile = new Tile { Root = root, Group = root.gameObject.AddComponent<CanvasGroup>() };

            tile.Border = UIFactory.Panel(root, "Border", new Color(tint.r, tint.g, tint.b, 0.55f));
            UIFactory.Place(tile.Border.rectTransform, new Vector2(0.5f, 1f), Vector2.zero, new Vector2(size, size), new Vector2(0.5f, 1f));
            tile.Border.raycastTarget = false;
            tile.Back = UIFactory.Panel(tile.Border.transform, "Back", TileBack);
            UIFactory.Stretch(tile.Back.rectTransform, 2f);
            tile.Back.raycastTarget = false;
            var glow = UIFactory.Gradient(tile.Back.transform, "Glow", new Color(tint.r, tint.g, tint.b, 0.16f), false);
            UIFactory.Stretch(glow.rectTransform);
            tile.Glow = glow;

            var iconImage = new GameObject("Icon", typeof(RectTransform), typeof(Image)).GetComponent<Image>();
            iconImage.transform.SetParent(tile.Back.transform, false);
            iconImage.sprite = icon;
            iconImage.color = tint;
            iconImage.preserveAspect = true;
            iconImage.raycastTarget = false;
            UIFactory.Stretch(iconImage.rectTransform, size * 0.17f);
            tile.Icon = iconImage;

            if (pips > 0)
            {
                var row = UIFactory.Rect("Pips", root);
                UIFactory.Place(row, new Vector2(0.5f, 0f), Vector2.zero, new Vector2(size, 6f), new Vector2(0.5f, 0f));
                var layout = UIFactory.Horizontal(row, 3f, null, TextAnchor.MiddleCenter);
                layout.childForceExpandWidth = false;
                tile.Pips = new Image[pips];
                float w = (size - 3f * (pips - 1)) / pips;
                for (int i = 0; i < pips; i++)
                {
                    var pip = UIFactory.Panel(row, "Pip", Color.white, false);
                    UIFactory.Size(pip, 6f, w);
                    pip.raycastTarget = false;
                    tile.Pips[i] = pip;
                }
            }
            return tile;
        }

        /// <summary>A keyboard key cap like [E], for prompts.</summary>
        public static RectTransform KeyCap(Transform parent, string key, float height = 34f)
        {
            var cap = UIFactory.Panel(parent, "Key " + key, GameColors.Text);
            cap.raycastTarget = false;
            float width = Mathf.Max(height, 14f + key.Length * height * 0.42f);
            UIFactory.Size(cap, height, width);
            cap.rectTransform.sizeDelta = new Vector2(width, height);
            var shade = UIFactory.Panel(cap.transform, "Shade", new Color(0f, 0f, 0f, 0.28f));
            shade.raycastTarget = false;
            UIFactory.Place(shade.rectTransform, new Vector2(0.5f, 0f), Vector2.zero, new Vector2(width, 5f), new Vector2(0.5f, 0f));
            shade.rectTransform.anchorMin = new Vector2(0f, 0f);
            shade.rectTransform.anchorMax = new Vector2(1f, 0f);
            shade.rectTransform.sizeDelta = new Vector2(0f, 5f);
            var label = UIFactory.Text(cap.transform, key, height * 0.62f, GameColors.Background, TextAlignmentOptions.Center, FontStyles.Bold).AsDisplay();
            UIFactory.Stretch(label.rectTransform);
            label.rectTransform.offsetMin = new Vector2(0f, 3f);
            return cap.rectTransform;
        }

        /// <summary>Thin rule used to separate sections inside cards.</summary>
        static Sprite s_Dashed;

        /// <summary>A 2 px dashed outline; use with Image.Type.Tiled so the dashes repeat instead of stretching.</summary>
        public static Sprite DashedSprite
        {
            get
            {
                if (s_Dashed != null) return s_Dashed;
                const int n = 32, w = 2;
                var tex = new Texture2D(n, n, TextureFormat.RGBA32, false) { wrapMode = TextureWrapMode.Repeat, filterMode = FilterMode.Point };
                var px = new Color32[n * n];
                for (int y = 0; y < n; y++)
                for (int x = 0; x < n; x++)
                {
                    bool edge = x < w || y < w || x >= n - w || y >= n - w;
                    bool dashX = (x / 6) % 2 == 0, dashY = (y / 6) % 2 == 0;
                    bool on = edge && ((y < w || y >= n - w) ? dashX : dashY);
                    px[y * n + x] = on ? new Color32(255, 255, 255, 255) : new Color32(255, 255, 255, 0);
                }
                tex.SetPixels32(px);
                tex.Apply();
                s_Dashed = Sprite.Create(tex, new Rect(0, 0, n, n), new Vector2(0.5f, 0.5f), 100f, 0, SpriteMeshType.FullRect, new Vector4(w, w, w, w));
                return s_Dashed;
            }
        }

        public static Image Rule(Transform parent, float height = 1f)
        {
            var rule = UIFactory.Panel(parent, "Rule", Line, false);
            rule.raycastTarget = false;
            UIFactory.Size(rule, height);
            return rule;
        }

        public static Image Icon(Transform parent, Sprite sprite, Color tint, float size)
        {
            var image = new GameObject("Icon", typeof(RectTransform), typeof(Image)).GetComponent<Image>();
            image.transform.SetParent(parent, false);
            image.sprite = sprite;
            image.color = tint;
            image.preserveAspect = true;
            image.raycastTarget = false;
            image.rectTransform.sizeDelta = new Vector2(size, size);
            UIFactory.Size(image, size, size);
            return image;
        }

        /// <summary>A circle filled clockwise, for cooldowns and hold progress.</summary>
        public static Image Radial(Transform parent, Color color, float size)
        {
            var image = UIFactory.Panel(parent, "Radial", color, false);
            image.sprite = UIFactory.CircleSprite;
            image.type = Image.Type.Filled;
            image.fillMethod = Image.FillMethod.Radial360;
            image.fillOrigin = (int)Image.Origin360.Top;
            image.fillClockwise = true;
            image.raycastTarget = false;
            image.rectTransform.sizeDelta = new Vector2(size, size);
            return image;
        }
    }

    /// <summary>
    /// A horizontal bar whose fill snaps to the new value while a pale "trail" catches up after a short delay,
    /// so the size of each hit stays readable. Heals sweep the fill up instead.
    /// </summary>
    public sealed class TrailBar : MonoBehaviour
    {
        public RectTransform Fill;
        public RectTransform Trail;
        public Image FillImage;
        public TextMeshProUGUI Label;

        float m_Value = -1f;
        float m_Shown;
        float m_Trail;
        float m_TrailHold;

        public static TrailBar Create(Transform parent, string name, Vector2 size, Color fill, float inset = 3f)
        {
            var back = UIFactory.Panel(parent, name, new Color(0.03f, 0.03f, 0.035f, 0.82f));
            back.rectTransform.sizeDelta = size;
            back.raycastTarget = false;
            var bar = back.gameObject.AddComponent<TrailBar>();

            var area = UIFactory.Rect("Area", back.transform);
            UIFactory.Stretch(area, inset);
            area.gameObject.AddComponent<RectMask2D>();

            var trail = UIFactory.Panel(area, "Trail", new Color(1f, 0.92f, 0.85f, 0.85f), false);
            trail.raycastTarget = false;
            bar.Trail = trail.rectTransform;
            var fillImage = UIFactory.Panel(area, "Fill", fill, false);
            fillImage.raycastTarget = false;
            bar.Fill = fillImage.rectTransform;
            bar.FillImage = fillImage;
            var shine = UIFactory.Gradient(fillImage.transform, "Shine", new Color(1f, 1f, 1f, 0.22f), false);
            shine.rectTransform.anchorMin = new Vector2(0f, 0.5f);
            shine.rectTransform.anchorMax = Vector2.one;
            shine.rectTransform.offsetMin = shine.rectTransform.offsetMax = Vector2.zero;
            shine.rectTransform.localScale = new Vector3(1f, -1f, 1f);
            foreach (var rt in new[] { bar.Trail, bar.Fill })
            {
                rt.anchorMin = Vector2.zero;
                rt.anchorMax = new Vector2(0f, 1f);
                rt.offsetMin = rt.offsetMax = Vector2.zero;
            }
            return bar;
        }

        public void SetValue(float ratio, bool instant = false)
        {
            ratio = Mathf.Clamp01(ratio);
            if (instant || m_Value < 0f)
            {
                m_Value = m_Shown = m_Trail = ratio;
                Apply();
                return;
            }
            if (ratio < m_Value) m_TrailHold = 0.45f;
            m_Value = ratio;
        }

        void Update()
        {
            if (m_Value < 0f) return;
            float dt = Time.unscaledDeltaTime;
            // Damage: fill snaps, trail waits then drains. Heal: fill sweeps up.
            m_Shown = m_Value < m_Shown ? m_Value : Mathf.MoveTowards(m_Shown, m_Value, dt * 1.2f);
            if (m_TrailHold > 0f) m_TrailHold -= dt;
            else m_Trail = Mathf.MoveTowards(m_Trail, m_Shown, dt * 0.9f);
            if (m_Trail < m_Shown) m_Trail = m_Shown;
            Apply();
        }

        void Apply()
        {
            Fill.anchorMax = new Vector2(m_Shown, 1f);
            Trail.anchorMax = new Vector2(m_Trail, 1f);
        }
    }
}
