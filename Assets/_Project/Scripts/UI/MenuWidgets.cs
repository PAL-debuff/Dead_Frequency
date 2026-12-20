using System;
using DeadFrequency.Core;
using TMPro;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.UI;

namespace DeadFrequency.UI
{
    /// <summary>Building blocks for the main menu: list rows, the signal waveform, the logo glitch, film grain and the radio ticker.</summary>
    public static class MenuWidgets
    {
        /// <summary>Taller rows on phones: an easy thumb target (84 canvas units is about 9 mm on a typical phone).</summary>
        public static float RowHeight => PlatformInfo.IsMobile ? 84f : 76f;

        /// <summary>
        /// A left-aligned menu row: icon, big title and a one-line hint that fades in while the row is selected.
        /// Mouse hover selects the row, so mouse and keyboard/gamepad share one highlight.
        /// </summary>
        public static Button Row(Transform parent, string title, string hint, string icon, Action onClick, bool featured = false)
        {
            var root = UIFactory.Panel(parent, "Row " + title, Color.white, false);
            root.sprite = UIFactory.HorizontalFade;
            root.color = new Color(1f, 1f, 1f, 0f);
            UIFactory.Size(root, RowHeight);
            var button = root.gameObject.AddComponent<Button>();
            button.transition = Selectable.Transition.None;
            button.onClick.AddListener(() => View.Audio.AudioService.Play(View.Audio.Sfx.Click, 0.8f, 0f));
            if (onClick != null) button.onClick.AddListener(() => onClick());

            var bar = UIFactory.Panel(root.transform, "Bar", GameColors.Accent, false);
            bar.raycastTarget = false;
            UIFactory.Place(bar.rectTransform, new Vector2(0f, 0.5f), Vector2.zero, new Vector2(5f, 0f), new Vector2(0f, 0.5f));
            bar.rectTransform.anchorMin = new Vector2(0f, 0.12f);
            bar.rectTransform.anchorMax = new Vector2(0f, 0.88f);

            var content = UIFactory.Rect("Content", root.transform);
            UIFactory.Stretch(content);
            var iconImage = HudWidgets.Icon(content, UIIcons.Get(icon), featured ? GameColors.Accent : GameColors.TextDim, 34f);
            UIFactory.Place(iconImage.rectTransform, new Vector2(0f, 0.5f), new Vector2(26f, 0f), new Vector2(34f, 34f), new Vector2(0f, 0.5f));

            var label = UIFactory.Text(content, title, 38, featured ? GameColors.Accent : GameColors.Text, TextAlignmentOptions.BottomLeft, FontStyles.Bold).AsDisplay();
            label.characterSpacing = 3f;
            label.textWrappingMode = TextWrappingModes.NoWrap;
            UIFactory.Place(label.rectTransform, new Vector2(0f, 0.5f), new Vector2(80f, -6f), new Vector2(520f, 44f), new Vector2(0f, 0f));
            var hintText = UIFactory.Text(content, hint, 18, GameColors.TextDim, TextAlignmentOptions.TopLeft, FontStyles.Bold);
            hintText.textWrappingMode = TextWrappingModes.NoWrap;
            UIFactory.Place(hintText.rectTransform, new Vector2(0f, 0.5f), new Vector2(82f, -8f), new Vector2(520f, 26f), new Vector2(0f, 1f));

            var fx = root.gameObject.AddComponent<MenuRowFx>();
            fx.Init(root, bar.rectTransform, content, iconImage, label, hintText, featured);
            return button;
        }

        /// <summary>A small framed key cap followed by a label, for the bottom hint bar.</summary>
        public static void KeyHint(Transform parent, string key, string label)
        {
            var group = UIFactory.Rect("Hint " + label, parent);
            var h = UIFactory.Horizontal(group, 8f, null, TextAnchor.MiddleLeft);
            h.childForceExpandWidth = false;
            h.childForceExpandHeight = false;
            var fit = group.gameObject.AddComponent<ContentSizeFitter>();
            fit.horizontalFit = ContentSizeFitter.FitMode.PreferredSize;
            HudWidgets.KeyCap(group, key, 28f);
            var text = UIFactory.Text(group, label, 17, GameColors.TextDim, TextAlignmentOptions.Left, FontStyles.Bold);
            text.characterSpacing = 3f;
            text.textWrappingMode = TextWrappingModes.NoWrap;
            var le = UIFactory.Size(text, 28f);
            le.preferredWidth = text.GetPreferredValues(label).x + 4f;
        }
    }

    /// <summary>Hover / selection animation for a <see cref="MenuWidgets.Row"/>.</summary>
    public sealed class MenuRowFx : MonoBehaviour, IPointerEnterHandler, ISelectHandler, IDeselectHandler, IPointerDownHandler, IPointerUpHandler
    {
        Image m_Back;
        RectTransform m_Bar;
        RectTransform m_Content;
        Image m_Icon;
        TextMeshProUGUI m_Label;
        TextMeshProUGUI m_Hint;
        Color m_LabelColor;
        Color m_IconColor;
        Selectable m_Selectable;
        bool m_Selected;
        bool m_Pressed;
        float m_T;
        float m_Press;

        public void Init(Image back, RectTransform bar, RectTransform content, Image icon, TextMeshProUGUI label, TextMeshProUGUI hint, bool featured)
        {
            m_Back = back;
            m_Bar = bar;
            m_Content = content;
            m_Icon = icon;
            m_Label = label;
            m_Hint = hint;
            m_LabelColor = label.color;
            m_IconColor = icon.color;
            m_Selectable = GetComponent<Selectable>();
            Apply();
        }

        public void OnPointerEnter(PointerEventData eventData)
        {
            if (m_Selectable != null && m_Selectable.IsInteractable() && EventSystem.current != null)
                EventSystem.current.SetSelectedGameObject(gameObject);
        }

        public void OnSelect(BaseEventData eventData)
        {
            if (!m_Selected) View.Audio.AudioService.Play(View.Audio.Sfx.Click, 0.18f, 0.08f);
            m_Selected = true;
        }

        public void OnDeselect(BaseEventData eventData) => m_Selected = false;
        public void OnPointerDown(PointerEventData eventData) => m_Pressed = true;
        public void OnPointerUp(PointerEventData eventData) => m_Pressed = false;

        void OnDisable()
        {
            m_Selected = m_Pressed = false;
            m_T = m_Press = 0f;
            Apply();
        }

        void Update()
        {
            float target = m_Selected ? 1f : 0f;
            float press = m_Pressed && m_Selected ? 1f : 0f;
            if (Mathf.Approximately(m_T, target) && Mathf.Approximately(m_Press, press)) return;
            m_T = Mathf.MoveTowards(m_T, target, Time.unscaledDeltaTime * 7f);
            m_Press = Mathf.MoveTowards(m_Press, press, Time.unscaledDeltaTime * 18f);
            Apply();
        }

        void Apply()
        {
            float e = 1f - Mathf.Pow(1f - m_T, 3f);
            m_Back.color = new Color(1f, 1f, 1f, 0.07f * e);
            m_Bar.sizeDelta = new Vector2(5f * e, 0f);
            m_Content.anchoredPosition = new Vector2(18f * e - 4f * m_Press, 0f);
            m_Content.localScale = Vector3.one * (1f - 0.02f * m_Press);
            m_Label.color = Color.Lerp(m_LabelColor, Color.white, e * 0.85f);
            m_Icon.color = Color.Lerp(m_IconColor, GameColors.Accent, e);
            var c = m_Hint.color;
            c.a = e;
            m_Hint.color = c;
        }
    }

    /// <summary>A row of thin bars that move like a live radio signal.</summary>
    public sealed class SignalWave : MonoBehaviour
    {
        RectTransform[] m_Bars;
        float m_Seed;

        public static SignalWave Create(Transform parent, int bars, float width, float height, Color color)
        {
            var root = UIFactory.Rect("SignalWave", parent);
            root.sizeDelta = new Vector2(width, height);
            var wave = root.gameObject.AddComponent<SignalWave>();
            wave.m_Bars = new RectTransform[bars];
            wave.m_Seed = UnityEngine.Random.value * 100f;
            float step = width / bars;
            for (int i = 0; i < bars; i++)
            {
                var bar = UIFactory.Panel(root, "Bar", color, false);
                bar.raycastTarget = false;
                var rt = bar.rectTransform;
                rt.anchorMin = rt.anchorMax = new Vector2(0f, 0.5f);
                rt.pivot = new Vector2(0f, 0.5f);
                rt.anchoredPosition = new Vector2(i * step, 0f);
                rt.sizeDelta = new Vector2(Mathf.Max(2f, step * 0.55f), 4f);
                // Fade the ends so the line trails off.
                float edge = Mathf.Min(i, bars - 1 - i) / (bars * 0.2f);
                bar.color = new Color(color.r, color.g, color.b, color.a * Mathf.Clamp01(edge));
                wave.m_Bars[i] = rt;
            }
            return wave;
        }

        void Update()
        {
            if (m_Bars == null) return;
            float t = Time.unscaledTime;
            float h = ((RectTransform)transform).sizeDelta.y;
            for (int i = 0; i < m_Bars.Length; i++)
            {
                float x = i * 0.18f;
                float n = Mathf.PerlinNoise(x + t * 1.4f, m_Seed) * 0.7f + 0.3f * Mathf.Abs(Mathf.Sin(x * 2.1f + t * 3.2f));
                m_Bars[i].sizeDelta = new Vector2(m_Bars[i].sizeDelta.x, Mathf.Max(3f, h * n));
            }
        }
    }

    /// <summary>Every few seconds the word briefly loses signal: red/cyan split copies, a jitter and a flicker.</summary>
    public sealed class LogoGlitch : MonoBehaviour
    {
        TextMeshProUGUI m_Main;
        TextMeshProUGUI m_Red;
        TextMeshProUGUI m_Cyan;
        Vector2 m_Home;
        float m_Next;
        float m_Until;

        public static void Attach(TextMeshProUGUI text)
        {
            var g = text.gameObject.AddComponent<LogoGlitch>();
            g.m_Main = text;
            g.m_Home = text.rectTransform.anchoredPosition;
            g.m_Red = Copy(text, new Color(1f, 0.15f, 0.2f, 0.75f));
            g.m_Cyan = Copy(text, new Color(0.2f, 0.9f, 1f, 0.6f));
            g.m_Next = Time.unscaledTime + 2.5f;
        }

        static TextMeshProUGUI Copy(TextMeshProUGUI source, Color color)
        {
            var copy = Instantiate(source, source.transform.parent);
            Destroy(copy.GetComponent<LogoGlitch>());
            copy.name = source.name + " Split";
            copy.color = color;
            copy.raycastTarget = false;
            copy.transform.SetSiblingIndex(source.transform.GetSiblingIndex());
            copy.gameObject.SetActive(false);
            return copy;
        }

        void Update()
        {
            float now = Time.unscaledTime;
            if (now >= m_Next)
            {
                m_Until = now + UnityEngine.Random.Range(0.12f, 0.28f);
                m_Next = now + UnityEngine.Random.Range(3.5f, 7f);
            }
            bool on = now < m_Until;
            m_Red.gameObject.SetActive(on);
            m_Cyan.gameObject.SetActive(on);
            var rt = m_Main.rectTransform;
            if (on)
            {
                float j = UnityEngine.Random.Range(-1f, 1f);
                rt.anchoredPosition = m_Home + new Vector2(j * 5f, 0f);
                m_Red.rectTransform.anchoredPosition = m_Home + new Vector2(-6f - j * 3f, 1f);
                m_Cyan.rectTransform.anchoredPosition = m_Home + new Vector2(6f + j * 3f, -1f);
                var c = m_Main.color;
                c.a = UnityEngine.Random.value < 0.3f ? 0.55f : 1f;
                m_Main.color = c;
            }
            else if (rt.anchoredPosition != m_Home)
            {
                rt.anchoredPosition = m_Home;
                var c = m_Main.color;
                c.a = 1f;
                m_Main.color = c;
            }
        }
    }

    /// <summary>Cinematic overlay for the menu backdrop: vignette, moving film grain with scanlines, and drifting embers.</summary>
    public sealed class MenuAtmosphere : MonoBehaviour
    {
        RawImage m_Grain;
        RectTransform[] m_Embers;
        Vector2[] m_Velocity;
        float[] m_Phase;

        public static MenuAtmosphere Create(Transform canvas)
        {
            var root = UIFactory.Rect("Atmosphere", canvas);
            UIFactory.Stretch(root);
            var atmo = root.gameObject.AddComponent<MenuAtmosphere>();

            // Embers rising through the scene, behind the menu panels.
            const int count = 26;
            atmo.m_Embers = new RectTransform[count];
            atmo.m_Velocity = new Vector2[count];
            atmo.m_Phase = new float[count];
            for (int i = 0; i < count; i++)
            {
                var e = UIFactory.Panel(root, "Ember", Color.white, false);
                e.sprite = UIFactory.CircleSprite;
                e.raycastTarget = false;
                bool ember = i % 3 != 0;
                float size = ember ? UnityEngine.Random.Range(3f, 7f) : UnityEngine.Random.Range(2f, 4f);
                e.color = ember ? new Color(1f, UnityEngine.Random.Range(0.45f, 0.7f), 0.15f, UnityEngine.Random.Range(0.35f, 0.8f))
                    : new Color(1f, 1f, 1f, UnityEngine.Random.Range(0.12f, 0.25f));
                var rt = e.rectTransform;
                rt.anchorMin = rt.anchorMax = Vector2.zero;
                rt.sizeDelta = new Vector2(size, size);
                rt.anchoredPosition = new Vector2(UnityEngine.Random.Range(700f, 1920f), UnityEngine.Random.Range(0f, 1080f));
                atmo.m_Embers[i] = rt;
                atmo.m_Velocity[i] = new Vector2(UnityEngine.Random.Range(-12f, 6f), UnityEngine.Random.Range(14f, 42f));
                atmo.m_Phase[i] = UnityEngine.Random.value * 10f;
            }

            var vignette = new GameObject("Vignette", typeof(RectTransform), typeof(RawImage)).GetComponent<RawImage>();
            vignette.transform.SetParent(root, false);
            vignette.texture = VignetteTexture();
            vignette.raycastTarget = false;
            UIFactory.Stretch(vignette.rectTransform);

            atmo.m_Grain = new GameObject("Grain", typeof(RectTransform), typeof(RawImage)).GetComponent<RawImage>();
            atmo.m_Grain.transform.SetParent(root, false);
            atmo.m_Grain.texture = GrainTexture();
            atmo.m_Grain.raycastTarget = false;
            atmo.m_Grain.color = new Color(1f, 1f, 1f, 0.05f);
            UIFactory.Stretch(atmo.m_Grain.rectTransform);
            atmo.m_Grain.uvRect = new Rect(0f, 0f, 1920f / 256f, 1080f / 256f);
            return atmo;
        }

        static Texture2D VignetteTexture()
        {
            const int w = 128, h = 72;
            var tex = new Texture2D(w, h, TextureFormat.RGBA32, false) { wrapMode = TextureWrapMode.Clamp };
            var px = new Color32[w * h];
            for (int y = 0; y < h; y++)
            for (int x = 0; x < w; x++)
            {
                float dx = (x + 0.5f) / w * 2f - 1f, dy = (y + 0.5f) / h * 2f - 1f;
                float d = Mathf.Sqrt(dx * dx * 0.8f + dy * dy * 1.1f);
                float a = Mathf.SmoothStep(0f, 1f, Mathf.InverseLerp(0.55f, 1.35f, d)) * 0.75f;
                px[y * w + x] = new Color32(0, 0, 0, (byte)(a * 255f));
            }
            tex.SetPixels32(px);
            tex.Apply();
            return tex;
        }

        static Texture2D GrainTexture()
        {
            const int n = 256;
            var tex = new Texture2D(n, n, TextureFormat.RGBA32, false) { wrapMode = TextureWrapMode.Repeat, filterMode = FilterMode.Point };
            var px = new Color32[n * n];
            var rng = new System.Random(7);
            for (int y = 0; y < n; y++)
            for (int x = 0; x < n; x++)
            {
                byte v = (byte)rng.Next(0, 256);
                byte a = (byte)(y % 4 == 0 ? 255 : 150); // faint scanlines every 4 px
                px[y * n + x] = new Color32(v, v, v, a);
            }
            tex.SetPixels32(px);
            tex.Apply();
            return tex;
        }

        void Update()
        {
            float dt = Time.unscaledDeltaTime, t = Time.unscaledTime;
            // Jump the grain a little every frame: it reads as film noise rather than a pattern.
            var r = m_Grain.uvRect;
            r.x = UnityEngine.Random.value;
            r.y = UnityEngine.Random.value;
            m_Grain.uvRect = r;

            for (int i = 0; i < m_Embers.Length; i++)
            {
                var rt = m_Embers[i];
                var p = rt.anchoredPosition + (m_Velocity[i] + new Vector2(Mathf.Sin(t * 0.8f + m_Phase[i]) * 10f, 0f)) * dt;
                if (p.y > 1100f)
                {
                    p = new Vector2(UnityEngine.Random.Range(700f, 1920f), -20f);
                }
                rt.anchoredPosition = p;
            }
        }
    }

    /// <summary>Bottom "radio" bar: pulsing wave icon, frequency and rotating messages typed out a letter at a time.</summary>
    public sealed class RadioTicker : MonoBehaviour
    {
        string[] m_Messages;
        TextMeshProUGUI m_Text;
        Image m_Icon;
        int m_Index = -1;
        float m_Started;
        const float Hold = 6.5f, Speed = 55f;

        public static RadioTicker Create(Transform parent, string[] messages)
        {
            var root = UIFactory.Rect("RadioTicker", parent);
            var ticker = root.gameObject.AddComponent<RadioTicker>();
            ticker.m_Messages = messages;

            ticker.m_Icon = HudWidgets.Icon(root, UIIcons.Get("menu_waves"), GameColors.Accent, 30f);
            UIFactory.Place(ticker.m_Icon.rectTransform, new Vector2(0f, 0.5f), Vector2.zero, new Vector2(30f, 30f), new Vector2(0f, 0.5f));
            var freq = UIFactory.Text(root, "104.7", 22, GameColors.Accent, TextAlignmentOptions.Left, FontStyles.Bold).AsDisplay();
            UIFactory.Place(freq.rectTransform, new Vector2(0f, 0.5f), new Vector2(42f, 0f), new Vector2(70f, 30f), new Vector2(0f, 0.5f));
            var divider = UIFactory.Panel(root, "Divider", new Color(1f, 1f, 1f, 0.15f), false);
            UIFactory.Place(divider.rectTransform, new Vector2(0f, 0.5f), new Vector2(112f, 0f), new Vector2(2f, 24f), new Vector2(0f, 0.5f));
            ticker.m_Text = UIFactory.Text(root, string.Empty, 20, GameColors.Text, TextAlignmentOptions.Left, FontStyles.Bold);
            ticker.m_Text.textWrappingMode = TextWrappingModes.NoWrap;
            UIFactory.Place(ticker.m_Text.rectTransform, new Vector2(0f, 0.5f), new Vector2(128f, 0f), new Vector2(1000f, 30f), new Vector2(0f, 0.5f));
            return ticker;
        }

        void Update()
        {
            float now = Time.unscaledTime;
            if (m_Index < 0 || now - m_Started > Hold)
            {
                m_Index = (m_Index + 1) % m_Messages.Length;
                m_Started = now;
            }
            string msg = m_Messages[m_Index];
            int shown = Mathf.Min(msg.Length, Mathf.FloorToInt((now - m_Started) * Speed));
            bool typing = shown < msg.Length;
            bool caret = typing || Mathf.Repeat(now, 0.9f) < 0.45f;
            m_Text.text = msg.Substring(0, shown) + (caret ? "<color=#FF7A1A>_</color>" : " ");
            // Fade out at the end of each message.
            float fade = Mathf.Clamp01((Hold - (now - m_Started)) / 0.4f);
            m_Text.alpha = fade;
            var c = m_Icon.color;
            c.a = 0.55f + 0.45f * Mathf.Abs(Mathf.Sin(now * 2.4f));
            m_Icon.color = c;
        }
    }
}
