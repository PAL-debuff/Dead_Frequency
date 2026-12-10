using System;
using DeadFrequency.Core;
using DeadFrequency.View.Audio;
using TMPro;
using UnityEngine;

namespace DeadFrequency.UI
{
    /// <summary>
    /// Settings window shared by the main menu and the in-game Esc menu: master / music / effects volume
    /// sliders, fullscreen and screen-shake switches. Every change applies immediately and is saved.
    /// </summary>
    public sealed class SettingsPanel : MonoBehaviour
    {
        GameObject m_Root;
        Action m_OnClosed;

        public bool IsOpen => m_Root != null && m_Root.activeSelf;

        /// <summary>Frame on which a settings window last closed, so the same Esc press isn't handled twice.</summary>
        public static int ClosedFrame { get; private set; } = -1;

        public static SettingsPanel Create(Transform canvas, Action onClosed = null)
        {
            var host = UIFactory.Rect("Settings", canvas);
            UIFactory.Stretch(host);
            var panel = host.gameObject.AddComponent<SettingsPanel>();
            panel.m_OnClosed = onClosed;
            panel.Build(host);
            return panel;
        }

        public void Open()
        {
            m_Root.SetActive(true);
            m_Root.transform.SetAsLastSibling();
        }

        public void Close()
        {
            if (!IsOpen) return;
            m_Root.SetActive(false);
            ClosedFrame = Time.frameCount;
            m_OnClosed?.Invoke();
        }

        void Build(Transform host)
        {
            var card = UIFactory.Modal(host, "SettingsModal", new Vector2(760f, PlatformInfo.IsMobile ? 780f : 720f), out m_Root);
            UIFactory.Vertical(card, 10f, new RectOffset(56, 56, 52, 40));

            var title = UIFactory.Text(card, "SETTINGS", 46, GameColors.Text, TextAlignmentOptions.Left, FontStyles.Bold);
            title.characterSpacing = 8f;
            UIFactory.Size(title, 64f);
            var hint = UIFactory.Text(card, "Changes apply instantly and are saved on this device.", 19, GameColors.TextDim);
            UIFactory.Size(hint, 34f);

            UIFactory.Size(UIFactory.Rect("Spacer", card), 10f);
            UIFactory.Section(card, "AUDIO");
            UIFactory.Slider(card, "Master", AudioService.MasterVolume, v => AudioService.SetVolumes(v, AudioService.MusicVolume, AudioService.SfxVolume));
            UIFactory.Slider(card, "Music", AudioService.MusicVolume, v => AudioService.SetVolumes(AudioService.MasterVolume, v, AudioService.SfxVolume));
            UIFactory.Slider(card, "Sound effects", AudioService.SfxVolume, v =>
            {
                AudioService.SetVolumes(AudioService.MasterVolume, AudioService.MusicVolume, v);
                AudioService.Play(Sfx.Pistol, 0.6f, 0f); // instant preview of the new level
            });

            UIFactory.Size(UIFactory.Rect("Spacer", card), 14f);
            UIFactory.Section(card, "DISPLAY");
            if (PlatformInfo.IsMobile)
            {
                UIFactory.Switch(card, "High graphics", GameSettings.HighGraphics, on => { GameSettings.HighGraphics = on; View.MobileQuality.Apply(); });
                UIFactory.Switch(card, "Battery saver (30 FPS)", GameSettings.BatterySaver, on => { GameSettings.BatterySaver = on; View.MobileQuality.Apply(); });
            }
            else UIFactory.Switch(card, "Fullscreen", GameSettings.Fullscreen, on => GameSettings.Fullscreen = on);
            UIFactory.Switch(card, "Screen shake", GameSettings.ScreenShake, on => GameSettings.ScreenShake = on);

            UIFactory.Size(UIFactory.Rect("Spacer", card), 18f);
            UIFactory.Button(card, "BACK", Close, GameColors.AccentDark);
            m_Root.SetActive(false);
        }

        void Update()
        {
            // Esc closes the window (the Esc menu checks IsOpen so it doesn't also toggle).
            var kb = UnityEngine.InputSystem.Keyboard.current;
            if (IsOpen && kb != null && kb.escapeKey.wasPressedThisFrame) Close();
        }
    }
}
