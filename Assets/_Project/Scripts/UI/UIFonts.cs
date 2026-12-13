using TMPro;
using UnityEngine;

namespace DeadFrequency.UI
{
    /// <summary>
    /// The two UI typefaces (SIL OFL, see Fonts/Barlow/Barlow-OFL.txt). Body text is Barlow; titles, numbers
    /// and buttons use Barlow Condensed. Both font assets map Bold to a real bold cut through their weight
    /// table, so FontStyles.Bold never falls back to synthetic bolding. Built by Dead Frequency/Build UI Fonts.
    /// </summary>
    public static class UIFonts
    {
        public const string BodyPath = "Fonts/Barlow SDF";
        public const string DisplayPath = "Fonts/Barlow Condensed SDF";

        static TMP_FontAsset s_Body;
        static TMP_FontAsset s_Display;

        public static TMP_FontAsset Body => s_Body != null ? s_Body : s_Body = Resources.Load<TMP_FontAsset>(BodyPath);
        public static TMP_FontAsset Display => s_Display != null ? s_Display : s_Display = Resources.Load<TMP_FontAsset>(DisplayPath);

        /// <summary>Switches a text to the display face (no-op if the asset is missing, e.g. before the first build).</summary>
        public static T AsDisplay<T>(this T text) where T : TMP_Text
        {
            if (Display != null) text.font = Display;
            return text;
        }
    }
}
