using UnityEngine;

namespace DeadFrequency.Core
{
    /// <summary>Shared palette for UI and player identification.</summary>
    public static class GameColors
    {
        public static readonly Color Background = Hex(0x111315);
        public static readonly Color Panel = new Color(0.09f, 0.10f, 0.11f, 0.92f);
        public static readonly Color PanelLight = new Color(0.16f, 0.17f, 0.19f, 0.95f);
        public static readonly Color Accent = Hex(0xFF7A1A);      // emergency orange
        public static readonly Color AccentDark = Hex(0xB34F0A);
        public static readonly Color Danger = Hex(0xE5413A);
        public static readonly Color Success = Hex(0x5DD16B);
        public static readonly Color Text = Hex(0xEDE8E0);
        public static readonly Color TextDim = Hex(0x9A968F);
        public static readonly Color Button = Hex(0x2A2D31);
        public static readonly Color ButtonHover = Hex(0x3A3E44);

        static readonly Color[] s_PlayerColors =
        {
            Hex(0xFF8A2A), // orange
            Hex(0x35C9F2), // cyan
            Hex(0x8BE04A), // lime
            Hex(0xE45AE0), // magenta
        };

        public static Color Player(int index) => s_PlayerColors[Mathf.Abs(index) % s_PlayerColors.Length];

        public static Color Hex(int rgb) =>
            new Color(((rgb >> 16) & 0xFF) / 255f, ((rgb >> 8) & 0xFF) / 255f, (rgb & 0xFF) / 255f, 1f);

        public static string ToHex(Color c) => ColorUtility.ToHtmlStringRGB(c);
    }
}
