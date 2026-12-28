using System;
using DeadFrequency.Core;
using TMPro;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.InputSystem.UI;
using UnityEngine.UI;
using Object = UnityEngine.Object;

namespace DeadFrequency.UI
{
    /// <summary>
    /// Builds uGUI widgets from code. Views stay readable and diffable in git (no large scene YAML),
    /// and every screen shares one look: rounded panels, hover-animated buttons, accent highlights.
    /// Canvases scale from a 1920x1080 reference resolution. Sprites are generated at runtime.
    /// </summary>
    public static class UIFactory
    {
        public static readonly Vector2 ReferenceResolution = new Vector2(1920f, 1080f);

        public static Canvas CreateCanvas(string name, int sortingOrder = 0, bool safeArea = true)
        {
            EnsureEventSystem();
            var go = new GameObject(name, typeof(RectTransform), typeof(Canvas), typeof(CanvasScaler), typeof(GraphicRaycaster));
            var canvas = go.GetComponent<Canvas>();
            canvas.renderMode = RenderMode.ScreenSpaceOverlay;
            canvas.sortingOrder = sortingOrder;
            var scaler = go.GetComponent<CanvasScaler>();
            scaler.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize;
            scaler.referenceResolution = PlatformInfo.IsMobile ? new Vector2(1600f, 900f) : ReferenceResolution;
            // Phones are wider than 16:9, so Expand fits the height; tablets (3:2, 4:3) are narrower, so it fits the width.
            if (PlatformInfo.IsMobile) scaler.screenMatchMode = CanvasScaler.ScreenMatchMode.Expand;
            else scaler.matchWidthOrHeight = 0.5f;
            if (safeArea) SafeAreaFitter.Attach(canvas); // phones: keep UI clear of notches and camera holes
            return canvas;
        }

        public static void EnsureEventSystem()
        {
            if (Object.FindAnyObjectByType<EventSystem>() != null) return;
            new GameObject("EventSystem", typeof(EventSystem), typeof(InputSystemUIInputModule));
        }

        // ------------------------------------------------------------------ generated sprites

        static Sprite s_Rounded;
        static Sprite s_HorizontalFade;
        static Sprite s_VerticalFade;
        static Sprite s_Circle;

        /// <summary>White rounded rectangle, 9-sliced, for panels and buttons.</summary>
        public static Sprite RoundedSprite
        {
            get
            {
                if (s_Rounded != null) return s_Rounded;
                const int size = 48, radius = 14;
                var tex = new Texture2D(size, size, TextureFormat.RGBA32, false) { wrapMode = TextureWrapMode.Clamp, filterMode = FilterMode.Bilinear };
                var px = new Color32[size * size];
                for (int y = 0; y < size; y++)
                for (int x = 0; x < size; x++)
                {
                    float dx = Mathf.Max(0f, Mathf.Max(radius - x - 0.5f, x + 0.5f - (size - radius)));
                    float dy = Mathf.Max(0f, Mathf.Max(radius - y - 0.5f, y + 0.5f - (size - radius)));
                    float d = Mathf.Sqrt(dx * dx + dy * dy);
                    byte a = (byte)(Mathf.Clamp01(radius - d + 0.5f) * 255f);
                    px[y * size + x] = new Color32(255, 255, 255, a);
                }
                tex.SetPixels32(px);
                tex.Apply();
                s_Rounded = Sprite.Create(tex, new Rect(0, 0, size, size), new Vector2(0.5f, 0.5f), 100f, 0,
                    SpriteMeshType.FullRect, new Vector4(radius + 2, radius + 2, radius + 2, radius + 2));
                return s_Rounded;
            }
        }

        public static Sprite HorizontalFade => s_HorizontalFade ??= Fade(true);
        public static Sprite VerticalFade => s_VerticalFade ??= Fade(false);

        /// <summary>Opaque on the left (or bottom), transparent on the right (or top).</summary>
        static Sprite Fade(bool horizontal)
        {
            const int n = 256;
            var tex = new Texture2D(horizontal ? n : 1, horizontal ? 1 : n, TextureFormat.RGBA32, false) { wrapMode = TextureWrapMode.Clamp };
            for (int i = 0; i < n; i++)
            {
                float t = i / (n - 1f);
                float a = 1f - Mathf.SmoothStep(0f, 1f, t);
                var c = new Color(1f, 1f, 1f, a);
                if (horizontal) tex.SetPixel(i, 0, c); else tex.SetPixel(0, i, c);
            }
            tex.Apply();
            return Sprite.Create(tex, new Rect(0, 0, tex.width, tex.height), new Vector2(0.5f, 0.5f));
        }

        public static Sprite CircleSprite
        {
            get
            {
                if (s_Circle != null) return s_Circle;
                const int size = 64;
                var tex = new Texture2D(size, size, TextureFormat.RGBA32, false) { wrapMode = TextureWrapMode.Clamp };
                var px = new Color32[size * size];
                for (int y = 0; y < size; y++)
                for (int x = 0; x < size; x++)
                {
                    float d = Vector2.Distance(new Vector2(x + 0.5f, y + 0.5f), new Vector2(size / 2f, size / 2f));
                    px[y * size + x] = new Color32(255, 255, 255, (byte)(Mathf.Clamp01(size / 2f - d) * 255f));
                }
                tex.SetPixels32(px);
                tex.Apply();
                s_Circle = Sprite.Create(tex, new Rect(0, 0, size, size), new Vector2(0.5f, 0.5f));
                return s_Circle;
            }
        }

        // ------------------------------------------------------------------ layout helpers

        public static RectTransform Rect(string name, Transform parent)
        {
            var go = new GameObject(name, typeof(RectTransform));
            var rt = (RectTransform)go.transform;
            rt.SetParent(parent, false);
            return rt;
        }

        public static RectTransform Stretch(RectTransform rt, float inset = 0f)
        {
            rt.anchorMin = Vector2.zero;
            rt.anchorMax = Vector2.one;
            rt.offsetMin = new Vector2(inset, inset);
            rt.offsetMax = new Vector2(-inset, -inset);
            return rt;
        }

        /// <summary>Anchors at a normalised point; pivot defaults to the anchor.</summary>
        public static RectTransform Place(RectTransform rt, Vector2 anchor, Vector2 position, Vector2 size, Vector2? pivot = null)
        {
            rt.anchorMin = rt.anchorMax = anchor;
            rt.pivot = pivot ?? anchor;
            rt.anchoredPosition = position;
            rt.sizeDelta = size;
            return rt;
        }

        /// <summary>Rounded panel. Pass <paramref name="rounded"/> false for flat fills (full-screen dims, bars).</summary>
        public static Image Panel(Transform parent, string name, Color color, bool rounded = true)
        {
            var rt = Rect(name, parent);
            var image = rt.gameObject.AddComponent<Image>();
            image.color = color;
            if (rounded)
            {
                image.sprite = RoundedSprite;
                image.type = Image.Type.Sliced;
                image.pixelsPerUnitMultiplier = 1.4f;
            }
            return image;
        }

        /// <summary>A soft drop shadow behind a rect (a larger, blurred-looking dark rounded panel).</summary>
        public static Image Shadow(RectTransform target, float spread = 18f, float alpha = 0.45f)
        {
            var shadow = Panel(target.parent, target.name + " Shadow", new Color(0f, 0f, 0f, alpha));
            shadow.raycastTarget = false;
            shadow.pixelsPerUnitMultiplier = 0.5f;
            var rt = shadow.rectTransform;
            rt.anchorMin = target.anchorMin;
            rt.anchorMax = target.anchorMax;
            rt.pivot = target.pivot;
            rt.anchoredPosition = target.anchoredPosition + new Vector2(0f, -8f);
            rt.sizeDelta = target.sizeDelta + Vector2.one * spread * 2f;
            rt.SetSiblingIndex(target.GetSiblingIndex());
            return shadow;
        }

        public static Image Gradient(Transform parent, string name, Color color, bool horizontal)
        {
            var image = Panel(parent, name, color, false);
            image.sprite = horizontal ? HorizontalFade : VerticalFade;
            image.raycastTarget = false;
            return image;
        }

        public static VerticalLayoutGroup Vertical(Component target, float spacing, RectOffset padding = null,
            TextAnchor align = TextAnchor.UpperLeft)
        {
            var group = target.gameObject.AddComponent<VerticalLayoutGroup>();
            group.spacing = spacing;
            group.padding = padding ?? new RectOffset(0, 0, 0, 0);
            group.childAlignment = align;
            group.childControlWidth = true;
            group.childControlHeight = true;
            group.childForceExpandWidth = true;
            group.childForceExpandHeight = false;
            return group;
        }

        public static HorizontalLayoutGroup Horizontal(Component target, float spacing, RectOffset padding = null,
            TextAnchor align = TextAnchor.MiddleLeft)
        {
            var group = target.gameObject.AddComponent<HorizontalLayoutGroup>();
            group.spacing = spacing;
            group.padding = padding ?? new RectOffset(0, 0, 0, 0);
            group.childAlignment = align;
            group.childControlWidth = true;
            group.childControlHeight = true;
            group.childForceExpandWidth = false;
            group.childForceExpandHeight = true;
            // A force-expanding group reports itself as flexible, so inside a vertical layout it would
            // swallow spare height (tall button rows). Rows keep the height they were given.
            if (!target.TryGetComponent(out LayoutElement le)) le = target.gameObject.AddComponent<LayoutElement>();
            if (le.flexibleHeight < 0f) le.flexibleHeight = 0f;
            return group;
        }

        public static LayoutElement Size(Component target, float height = -1f, float width = -1f, float flexibleWidth = -1f)
        {
            if (!target.TryGetComponent(out LayoutElement le)) le = target.gameObject.AddComponent<LayoutElement>();
            if (height >= 0f) le.minHeight = le.preferredHeight = height;
            if (width >= 0f) le.minWidth = le.preferredWidth = width;
            if (flexibleWidth >= 0f) le.flexibleWidth = flexibleWidth;
            return le;
        }

        // ------------------------------------------------------------------ widgets

        /// <summary>Text at or above this size is set in the display face.</summary>
        public const float DisplayFontThreshold = 34f;

        public static TextMeshProUGUI Text(Transform parent, string text, float size, Color color,
            TextAlignmentOptions align = TextAlignmentOptions.Left, FontStyles style = FontStyles.Normal)
        {
            var rt = Rect("Text", parent);
            var tmp = rt.gameObject.AddComponent<TextMeshProUGUI>();
            // Titles and big numbers use the condensed display face; body copy uses Barlow.
            var font = size >= DisplayFontThreshold ? UIFonts.Display : UIFonts.Body;
            if (font != null) tmp.font = font;
            tmp.text = text;
            tmp.fontSize = size;
            tmp.color = color;
            tmp.alignment = align;
            tmp.fontStyle = style;
            tmp.textWrappingMode = TextWrappingModes.Normal;
            tmp.raycastTarget = false;
            return tmp;
        }

        public static TextMeshProUGUI Label(Transform parent, string text)
        {
            var label = Text(parent, text, 17, GameColors.TextDim, TextAlignmentOptions.Left, FontStyles.Bold);
            label.characterSpacing = 6f;
            return label;
        }

        public static Button Button(Transform parent, string label, Action onClick, Color? background = null, float fontSize = 26)
        {
            bool primary = background.HasValue && background.Value == GameColors.AccentDark;
            var image = Panel(parent, $"Button {label}", primary ? GameColors.Accent : background ?? GameColors.Button);
            var button = image.gameObject.AddComponent<Button>();
            var colors = button.colors;
            colors.normalColor = Color.white;
            colors.highlightedColor = new Color(1.12f, 1.12f, 1.12f, 1f);
            colors.pressedColor = new Color(0.8f, 0.8f, 0.8f, 1f);
            colors.selectedColor = new Color(1.08f, 1.08f, 1.08f, 1f);
            colors.disabledColor = new Color(0.45f, 0.45f, 0.45f, 0.6f);
            colors.colorMultiplier = 1.2f;
            colors.fadeDuration = 0.08f;
            button.colors = colors;
            button.onClick.AddListener(() => View.Audio.AudioService.Play(View.Audio.Sfx.Click, 0.8f, 0f));
            if (onClick != null) button.onClick.AddListener(() => onClick());

            var bar = Panel(image.transform, "AccentBar", primary ? Color.white : GameColors.Accent);
            bar.raycastTarget = false;
            var barRt = bar.rectTransform;
            barRt.anchorMin = new Vector2(0f, 0.2f);
            barRt.anchorMax = new Vector2(0f, 0.8f);
            barRt.pivot = new Vector2(0f, 0.5f);
            barRt.anchoredPosition = new Vector2(10f, 0f);
            barRt.sizeDelta = new Vector2(0f, 0f);

            var text = Text(image.transform, label, fontSize, primary ? GameColors.Background : GameColors.Text, TextAlignmentOptions.Center, FontStyles.Bold).AsDisplay();
            text.characterSpacing = 4f;
            Stretch(text.rectTransform);

            var fx = image.gameObject.AddComponent<ButtonFx>();
            fx.AccentBar = bar;
            fx.Label = text;
            fx.LabelNormal = text.color;
            fx.LabelHover = primary ? Color.black : GameColors.Accent;
            Size(image, 62f);
            return button;
        }

        public static void SetButtonLabel(Button button, string label)
        {
            var tmp = button.GetComponentInChildren<TMP_Text>();
            if (tmp != null) tmp.text = label;
        }

        public static TMP_InputField InputField(Transform parent, string placeholder, string value,
            TMP_InputField.ContentType contentType = TMP_InputField.ContentType.Standard, int characterLimit = 0)
        {
            var image = Panel(parent, "Input", new Color(0.05f, 0.055f, 0.06f, 0.85f));
            Size(image, 56f);
            var outline = image.gameObject.AddComponent<Outline>();
            outline.effectColor = new Color(1f, 1f, 1f, 0.08f);
            outline.effectDistance = new Vector2(1f, -1f);

            var viewport = Rect("Text Area", image.transform);
            Stretch(viewport);
            viewport.offsetMin = new Vector2(18f, 6f);
            viewport.offsetMax = new Vector2(-18f, -6f);
            viewport.gameObject.AddComponent<RectMask2D>();

            var placeholderText = Text(viewport, placeholder, 24, GameColors.TextDim, TextAlignmentOptions.Left, FontStyles.Italic);
            placeholderText.textWrappingMode = TextWrappingModes.NoWrap;
            Stretch(placeholderText.rectTransform);

            var text = Text(viewport, string.Empty, 24, GameColors.Text);
            text.textWrappingMode = TextWrappingModes.NoWrap;
            text.raycastTarget = true;
            Stretch(text.rectTransform);

            var field = image.gameObject.AddComponent<TMP_InputField>();
            field.textViewport = viewport;
            field.textComponent = text;
            field.placeholder = placeholderText;
            field.contentType = contentType;
            field.characterLimit = characterLimit;
            field.caretColor = GameColors.Accent;
            field.selectionColor = new Color(GameColors.Accent.r, GameColors.Accent.g, GameColors.Accent.b, 0.35f);
            field.text = value;
            return field;
        }

        /// <summary>Labelled 0..1 slider row with a percentage readout.</summary>
        public static Slider Slider(Transform parent, string label, float value, Action<float> onChanged)
        {
            var row = Rect($"Slider {label}", parent);
            Size(row, 52f);
            Horizontal(row, 20f, null, TextAnchor.MiddleLeft);

            var name = Text(row, label, 22, GameColors.Text, TextAlignmentOptions.Left, FontStyles.Bold);
            Size(name, -1f, 230f);

            var area = Rect("Track", row);
            Size(area, 52f, -1f, 1f);
            var track = Panel(area, "Background", new Color(1f, 1f, 1f, 0.1f));
            track.rectTransform.anchorMin = new Vector2(0f, 0.5f);
            track.rectTransform.anchorMax = new Vector2(1f, 0.5f);
            track.rectTransform.sizeDelta = new Vector2(0f, 10f);

            var fillArea = Rect("Fill Area", area);
            fillArea.anchorMin = new Vector2(0f, 0.5f);
            fillArea.anchorMax = new Vector2(1f, 0.5f);
            fillArea.sizeDelta = new Vector2(0f, 10f);
            var fill = Panel(fillArea, "Fill", GameColors.Accent);
            fill.rectTransform.sizeDelta = Vector2.zero;

            // The slider stretches the handle to the handle area's height, so keep that area 26 px tall
            // and inset by half a handle so the knob stays on the track at 0% and 100%.
            var handleArea = Rect("Handle Area", area);
            handleArea.anchorMin = new Vector2(0f, 0.5f);
            handleArea.anchorMax = new Vector2(1f, 0.5f);
            handleArea.sizeDelta = new Vector2(-26f, 26f);
            var handle = Panel(handleArea, "Handle", GameColors.Text, false);
            handle.sprite = CircleSprite;
            handle.rectTransform.sizeDelta = new Vector2(26f, 0f);

            var slider = area.gameObject.AddComponent<UnityEngine.UI.Slider>();
            slider.fillRect = fill.rectTransform;
            slider.handleRect = handle.rectTransform;
            slider.targetGraphic = handle;
            slider.direction = UnityEngine.UI.Slider.Direction.LeftToRight;
            slider.minValue = 0f;
            slider.maxValue = 1f;
            slider.value = value;

            var readout = Text(row, Mathf.RoundToInt(value * 100f) + "%", 22, GameColors.TextDim, TextAlignmentOptions.Right, FontStyles.Bold);
            Size(readout, -1f, 80f);
            slider.onValueChanged.AddListener(v =>
            {
                readout.text = Mathf.RoundToInt(v * 100f) + "%";
                onChanged?.Invoke(v);
            });
            return slider;
        }

        /// <summary>Labelled on/off switch row.</summary>
        public static Button Switch(Transform parent, string label, bool value, Action<bool> onChanged)
        {
            var row = Rect($"Switch {label}", parent);
            Size(row, 52f);
            Horizontal(row, 20f, null, TextAnchor.MiddleLeft);
            var name = Text(row, label, 22, GameColors.Text, TextAlignmentOptions.Left, FontStyles.Bold);
            Size(name, -1f, -1f, 1f);

            var track = Panel(row, "Track", GameColors.Button);
            Size(track, 34f, 72f);
            var knob = Panel(track.transform, "Knob", GameColors.Text, false);
            knob.sprite = CircleSprite;
            knob.raycastTarget = false;
            var knobRt = knob.rectTransform;
            knobRt.anchorMin = knobRt.anchorMax = new Vector2(0f, 0.5f);
            knobRt.sizeDelta = new Vector2(26f, 26f);
            var state = Text(row, string.Empty, 20, GameColors.TextDim, TextAlignmentOptions.Right, FontStyles.Bold);
            Size(state, -1f, 60f);

            bool current = value;
            void Refresh()
            {
                track.color = current ? GameColors.Accent : GameColors.Button;
                knobRt.anchoredPosition = new Vector2(current ? 55f : 17f, 0f);
                state.text = current ? "ON" : "OFF";
                state.color = current ? GameColors.Accent : GameColors.TextDim;
            }
            var button = track.gameObject.AddComponent<Button>();
            button.transition = Selectable.Transition.None;
            button.onClick.AddListener(() =>
            {
                current = !current;
                Refresh();
                View.Audio.AudioService.Play(View.Audio.Sfx.Click, 0.8f, 0f);
                onChanged?.Invoke(current);
            });
            Refresh();
            return button;
        }

        /// <summary>A full-screen dimmed overlay with a centred, shadowed card. Returns the card.</summary>
        public static RectTransform Modal(Transform parent, string name, Vector2 cardSize, out GameObject root)
        {
            var dim = Panel(parent, name, new Color(0.02f, 0.02f, 0.03f, 0.72f), false);
            Stretch(dim.rectTransform);
            root = dim.gameObject;

            var card = Panel(dim.transform, "Card", new Color(0.08f, 0.085f, 0.095f, 0.97f));
            Place(card.rectTransform, new Vector2(0.5f, 0.5f), Vector2.zero, cardSize);
            Shadow(card.rectTransform);
            var accent = Panel(card.transform, "Accent", GameColors.Accent);
            accent.raycastTarget = false;
            Place(accent.rectTransform, new Vector2(0.5f, 1f), new Vector2(0f, -14f), new Vector2(120f, 5f), new Vector2(0.5f, 1f));
            accent.gameObject.AddComponent<LayoutElement>().ignoreLayout = true; // not a row of the card's content
            return card.rectTransform;
        }

        /// <summary>A small titled section header with a thin rule, for grouping rows.</summary>
        public static void Section(Transform parent, string title)
        {
            var label = Label(parent, title);
            label.color = GameColors.Accent;
            Size(label, 30f);
        }
    }
}
