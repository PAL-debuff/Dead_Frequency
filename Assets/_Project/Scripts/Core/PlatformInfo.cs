using UnityEngine;

namespace DeadFrequency.Core
{
    /// <summary>
    /// Mobile vs desktop presentation. <c>-mobile</c> forces the phone layout (touch controls, larger UI)
    /// on PC so it can be tested with the mouse.
    /// </summary>
    public static class PlatformInfo
    {
        static bool? s_Mobile;

        public static bool IsMobile => s_Mobile ??= Application.isMobilePlatform || CommandLineArgs.Has("-mobile");

        /// <summary>True on an actual phone or tablet (not the PC preview): device-only settings such as frame rate.</summary>
        public static bool IsMobileDevice => Application.isMobilePlatform;
    }

    /// <summary>Names of the action controls as the player sees them on this platform.</summary>
    public static class ControlHints
    {
        public static string Interact => PlatformInfo.IsMobile ? "GRAB" : "E";
        public static string Use => PlatformInfo.IsMobile ? "HOLD" : "F";
        public static string Drop => PlatformInfo.IsMobile ? "DROP" : "Q";
        public static string Dash => PlatformInfo.IsMobile ? "DASH" : "SPACE";
    }
}
