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
    /// and every screen shares one look. Canvases scale from a 1920x1080 reference resolution.
    /// </summary>
    public static class UIFactory
    {
        public static readonly Vector2 ReferenceResolution = new Vector2(1920f, 1080f);

        public static Canvas CreateCanvas(string name, int sortingOrder = 0)
        {
            EnsureEventSystem();
            var go = new GameObject(name, typeof(RectTransform), typeof(Canvas), typeof(CanvasScaler), typeof(GraphicRaycaster));
            var canvas = go.GetComponent<Canvas>();
            canvas.renderMode = RenderMode.ScreenSpaceOverlay;
            canvas.sortingOrder = sortingOrder;
            var scaler = go.GetComponent<CanvasScaler>();
            scaler.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize;
            scaler.referenceResolution = ReferenceResolution;
            scaler.matchWidthOrHeight = 0.5f;
            return canvas;
        }

        public static void EnsureEventSystem()
        {
            if (Object.FindAnyObjectByType<EventSystem>() != null) return;
            new GameObject("EventSystem", typeof(EventSystem), typeof(InputSystemUIInputModule));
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

        public static Image Panel(Transform parent, string name, Color color)
        {
            var rt = Rect(name, parent);
            var image = rt.gameObject.AddComponent<Image>();
            image.color = color;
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

        public static TextMeshProUGUI Text(Transform parent, string text, float size, Color color,
            TextAlignmentOptions align = TextAlignmentOptions.Left, FontStyles style = FontStyles.Normal)
        {
            var rt = Rect("Text", parent);
            var tmp = rt.gameObject.AddComponent<TextMeshProUGUI>();
            tmp.text = text;
            tmp.fontSize = size;
            tmp.color = color;
            tmp.alignment = align;
            tmp.fontStyle = style;
            tmp.textWrappingMode = TextWrappingModes.Normal;
            tmp.raycastTarget = false;
            return tmp;
        }

        public static TextMeshProUGUI Label(Transform parent, string text) =>
            Text(parent, text, 18, GameColors.TextDim, TextAlignmentOptions.Left, FontStyles.Bold);

        public static Button Button(Transform parent, string label, Action onClick, Color? background = null, float fontSize = 26)
        {
            var image = Panel(parent, $"Button {label}", background ?? GameColors.Button);
            var button = image.gameObject.AddComponent<Button>();
            var colors = button.colors;
            colors.normalColor = Color.white;
            colors.highlightedColor = new Color(1.25f, 1.25f, 1.25f, 1f);
            colors.pressedColor = new Color(0.8f, 0.8f, 0.8f, 1f);
            colors.selectedColor = Color.white;
            colors.disabledColor = new Color(0.45f, 0.45f, 0.45f, 0.6f);
            colors.colorMultiplier = 1.2f;
            button.colors = colors;
            button.onClick.AddListener(() => View.Audio.AudioService.Play(View.Audio.Sfx.Click, 0.8f, 0f));
            if (onClick != null) button.onClick.AddListener(() => onClick());

            var text = Text(image.transform, label, fontSize, GameColors.Text, TextAlignmentOptions.Center, FontStyles.Bold);
            Stretch(text.rectTransform);
            Size(image, 64f);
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
            var image = Panel(parent, "Input", GameColors.PanelLight);
            Size(image, 56f);

            var viewport = Rect("Text Area", image.transform);
            Stretch(viewport);
            viewport.offsetMin = new Vector2(16f, 6f);
            viewport.offsetMax = new Vector2(-16f, -6f);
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

        /// <summary>A full-screen dimmed overlay with a centred card. Returns the card.</summary>
        public static RectTransform Modal(Transform parent, string name, Vector2 cardSize, out GameObject root)
        {
            var dim = Panel(parent, name, new Color(0f, 0f, 0f, 0.7f));
            Stretch(dim.rectTransform);
            root = dim.gameObject;

            var card = Panel(dim.transform, "Card", GameColors.Panel);
            Place(card.rectTransform, new Vector2(0.5f, 0.5f), Vector2.zero, cardSize);
            var accent = Panel(card.transform, "Accent", GameColors.Accent);
            Place(accent.rectTransform, new Vector2(0.5f, 1f), Vector2.zero, new Vector2(cardSize.x, 6f), new Vector2(0.5f, 1f));
            return card.rectTransform;
        }
    }
}
