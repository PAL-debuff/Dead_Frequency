using DeadFrequency.Controller.Player;
using DeadFrequency.Core;
using UnityEngine;

namespace DeadFrequency.View.Audio
{
    public enum MusicMood { Menu, Lobby, Match, Silent }

    /// <summary>
    /// Client-only audio playback: a pool of voices for one-shots (with per-sound rate limiting so 20
    /// gunshots in one tick don't stack into noise), cheap top-down positional audio (volume and stereo
    /// pan relative to the local player), three synced music layers, and saved volume settings.
    /// Never created on a dedicated server.
    /// </summary>
    public sealed class AudioService : MonoBehaviour
    {
        const int Voices = 28;
        const string SfxKey = "df_sfx_volume";
        const string MusicKey = "df_music_volume";
        const string MasterKey = "df_master_volume";

        public static AudioService Instance { get; private set; }

        public static float SfxVolume { get; private set; } = 0.8f;
        public static float MusicVolume { get; private set; } = 0.5f;
        public static float MasterVolume { get; private set; } = 1f;

        readonly AudioSource[] m_Voices = new AudioSource[Voices];
        readonly float[] m_VoiceStarted = new float[Voices];
        readonly float[] m_LastPlayed = new float[(int)Sfx.Count];
        AudioSource m_Pad, m_Bass, m_Drums, m_Helicopter;
        float m_Intensity;
        MusicMood m_Mood = MusicMood.Menu;

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
        static void Boot()
        {
            if (Instance != null || CommandLineArgs.IsDedicatedServer || Application.isBatchMode) return;
            var go = new GameObject("AudioService");
            DontDestroyOnLoad(go);
            go.AddComponent<AudioService>();
            go.AddComponent<AudioDirector>();
        }

        void Awake()
        {
            Instance = this;
            LoadSettings();
            float t0 = Time.realtimeSinceStartup;
            SfxBank.EnsureBuilt();
            MusicBank.EnsureBuilt();
            Debug.Log($"[Audio] Synthesized {(int)Sfx.Count} effects and 3 music layers in {(Time.realtimeSinceStartup - t0) * 1000f:0} ms");

            for (int i = 0; i < Voices; i++)
            {
                var source = gameObject.AddComponent<AudioSource>();
                source.playOnAwake = false;
                source.spatialBlend = 0f;
                m_Voices[i] = source;
            }
            for (int i = 0; i < m_LastPlayed.Length; i++) m_LastPlayed[i] = -10f;

            m_Pad = Loop(MusicBank.Pad);
            m_Bass = Loop(MusicBank.Bass);
            m_Drums = Loop(MusicBank.Drums);
            double start = AudioSettings.dspTime + 0.2;
            m_Pad.PlayScheduled(start);
            m_Bass.PlayScheduled(start);
            m_Drums.PlayScheduled(start);
            m_Helicopter = Loop(SfxBank.Get(Sfx.Helicopter));
        }

        void OnDestroy()
        {
            if (Instance == this) Instance = null;
        }

        AudioSource Loop(AudioClip clip)
        {
            var source = gameObject.AddComponent<AudioSource>();
            source.clip = clip;
            source.loop = true;
            source.playOnAwake = false;
            source.volume = 0f;
            return source;
        }

        // ------------------------------------------------------------------ one-shots

        /// <summary>Minimum seconds between two plays of the same sound.</summary>
        static float MinInterval(Sfx sfx) => sfx switch
        {
            Sfx.Pistol or Sfx.NailGun or Sfx.Turret or Sfx.Drone => 0.045f,
            Sfx.Hit => 0.035f,
            Sfx.Crit => 0.06f,
            Sfx.ZombieDeath => 0.05f,
            Sfx.XpPickup => 0.05f,
            Sfx.PlayerHurt => 0.25f,
            Sfx.Rejected => 0.2f,
            _ => 0.02f,
        };

        public static void Play(Sfx sfx, float volume = 1f, float pitchJitter = 0.04f, float pan = 0f)
        {
            if (Instance != null) Instance.PlayInternal(sfx, volume, pitchJitter, pan);
        }

        /// <summary>Plays a world sound: quieter with distance from the local player, panned left/right.</summary>
        public static void PlayAt(Sfx sfx, Vector3 position, float volume = 1f, float pitchJitter = 0.06f)
        {
            if (Instance == null) return;
            Vector3 listener = ListenerPosition();
            float dx = position.x - listener.x;
            float dz = position.z - listener.z;
            float distance = Mathf.Sqrt(dx * dx + dz * dz);
            float attenuation = Mathf.Clamp01(1f - (distance - 6f) / 26f);
            if (attenuation <= 0.02f) return;
            Instance.PlayInternal(sfx, volume * attenuation * attenuation, pitchJitter, Mathf.Clamp(dx / 18f, -0.75f, 0.75f));
        }

        public static Vector3 ListenerPosition()
        {
            if (PlayerIdentity.Local != null) return PlayerIdentity.Local.transform.position;
            var cam = Camera.main;
            return cam != null ? cam.transform.position : Vector3.zero;
        }

        void PlayInternal(Sfx sfx, float volume, float pitchJitter, float pan)
        {
            if (SfxVolume <= 0f || volume <= 0f) return;
            float now = Time.unscaledTime;
            int id = (int)sfx;
            if (now - m_LastPlayed[id] < MinInterval(sfx)) return;
            m_LastPlayed[id] = now;

            // A free voice, or steal the oldest one.
            int pick = 0;
            float oldest = float.MaxValue;
            for (int i = 0; i < Voices; i++)
            {
                if (!m_Voices[i].isPlaying) { pick = i; break; }
                if (m_VoiceStarted[i] < oldest) { oldest = m_VoiceStarted[i]; pick = i; }
            }

            var source = m_Voices[pick];
            source.clip = SfxBank.Get(sfx);
            source.volume = Mathf.Clamp01(volume * SfxVolume);
            source.pitch = 1f + Random.Range(-pitchJitter, pitchJitter);
            source.panStereo = pan;
            source.Play();
            m_VoiceStarted[pick] = now;
        }

        // ------------------------------------------------------------------ music and loops

        public static void SetMood(MusicMood mood, float intensity = 0f)
        {
            if (Instance == null) return;
            Instance.m_Mood = mood;
            Instance.m_Intensity = Mathf.Clamp01(intensity);
        }

        public static void SetHelicopter(float volume)
        {
            if (Instance == null) return;
            var heli = Instance.m_Helicopter;
            if (volume > 0.01f && !heli.isPlaying) heli.Play();
            heli.volume = Mathf.Clamp01(volume) * SfxVolume;
            if (volume <= 0.01f && heli.isPlaying) heli.Stop();
        }

        void Update()
        {
            float pad, bass, drums;
            switch (m_Mood)
            {
                case MusicMood.Menu: pad = 0.8f; bass = 0f; drums = 0f; break;
                case MusicMood.Lobby: pad = 0.8f; bass = 0.45f; drums = 0f; break;
                case MusicMood.Match:
                    pad = 0.7f;
                    bass = 0.5f + 0.4f * m_Intensity;
                    drums = Mathf.Clamp01((m_Intensity - 0.15f) / 0.6f);
                    break;
                default: pad = bass = drums = 0f; break;
            }
            float k = 1f - Mathf.Exp(-Time.unscaledDeltaTime * 1.5f);
            m_Pad.volume = Mathf.Lerp(m_Pad.volume, pad * MusicVolume * 0.5f, k);
            m_Bass.volume = Mathf.Lerp(m_Bass.volume, bass * MusicVolume * 0.45f, k);
            m_Drums.volume = Mathf.Lerp(m_Drums.volume, drums * MusicVolume * 0.5f, k);
        }

        // ------------------------------------------------------------------ settings

        public static void SetVolumes(float master, float music, float sfx)
        {
            MasterVolume = Mathf.Clamp01(master);
            MusicVolume = Mathf.Clamp01(music);
            SfxVolume = Mathf.Clamp01(sfx);
            AudioListener.volume = MasterVolume;
            try
            {
                PlayerPrefs.SetFloat(MasterKey, MasterVolume);
                PlayerPrefs.SetFloat(MusicKey, MusicVolume);
                PlayerPrefs.SetFloat(SfxKey, SfxVolume);
                PlayerPrefs.Save();
            }
            catch { /* settings are a convenience */ }
        }

        static void LoadSettings()
        {
            try
            {
                SfxVolume = PlayerPrefs.GetFloat(SfxKey, 0.8f);
                MusicVolume = PlayerPrefs.GetFloat(MusicKey, 0.4f);
                MasterVolume = PlayerPrefs.GetFloat(MasterKey, 1f);
                AudioListener.volume = MasterVolume;
            }
            catch { /* defaults */ }
        }
    }
}
