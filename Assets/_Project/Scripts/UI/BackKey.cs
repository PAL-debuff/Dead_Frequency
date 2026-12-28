using UnityEngine;
using UnityEngine.InputSystem;

namespace DeadFrequency.UI
{
    /// <summary>
    /// Esc on PC, the Back button or gesture on Android. An Android device can register a dozen keyboards (volume keys,
    /// headset...) and Back arrives from whichever one, so <c>Keyboard.current</c> only becomes the right one with the
    /// first press, which was then missed. This reads Escape on every keyboard, every input update.
    /// </summary>
    public static class BackKey
    {
        static int s_PressedFrame = -1;
        static bool s_WasDown;

        public static bool PressedThisFrame => s_PressedFrame == Time.frameCount;

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        static void Init()
        {
            s_PressedFrame = -1;
            s_WasDown = false;
            InputSystem.onAfterUpdate -= Poll;
            InputSystem.onAfterUpdate += Poll;
        }

        static void Poll()
        {
            bool down = false, pressed = false;
            var devices = InputSystem.devices;
            for (int i = 0; i < devices.Count; i++)
            {
                if (devices[i] is not Keyboard kb) continue;
                down |= kb.escapeKey.isPressed;
                pressed |= kb.escapeKey.wasPressedThisFrame; // also catches a press and release within one frame
            }
            if (pressed || (down && !s_WasDown)) s_PressedFrame = Time.frameCount;
            s_WasDown = down;
        }
    }
}
