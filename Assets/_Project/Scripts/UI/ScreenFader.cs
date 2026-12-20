using DeadFrequency.Core;
using TMPro;
using Unity.Netcode;
using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.UI;

namespace DeadFrequency.UI
{
    /// <summary>
    /// Persistent overlay that fades every scene in from black and, while the server is switching the
    /// session to the match scene, shows a loading card with a spinner and a gameplay tip.
    /// </summary>
    public sealed class ScreenFader : MonoBehaviour
    {
        static readonly string[] Tips =
        {
            "Weapons fire on their own. Your job is to keep moving.",
            "Heavy parts slow you down - unless you are the Firefighter.",
            "A downed survivor can be revived: stand close and hold F.",
            "Generator orders bring the camp turrets online for a while.",
            "A failed order makes noise. Expect a horde.",
            "Dash (SPACE) gives a moment of safety. Watch the cooldown ring.",
            "Upgrades are shared choices: every level-up offers each survivor a pick.",
            "Edge markers point at teammates, open orders and the helipad.",
        };

        static ScreenFader s_Instance;

        CanvasGroup m_Group;
        CanvasGroup m_LoadingGroup;
        TextMeshProUGUI m_Title;
        TextMeshProUGUI m_Tip;
        RectTransform m_Spinner;
        NetworkSceneManager m_Hooked;
        bool m_Loading;
        float m_ShownAt;

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
        static void Bootstrap()
        {
            if (s_Instance != null || CommandLineArgs.IsDedicatedServer || Application.isBatchMode) return;
            var go = new GameObject("ScreenFader");
            DontDestroyOnLoad(go);
            s_Instance = go.AddComponent<ScreenFader>();
        }

        void Awake()
        {
            Build();
            SceneManager.sceneLoaded += HandleSceneLoaded;
            FadeIn(0.6f);
        }

        void OnDestroy()
        {
            SceneManager.sceneLoaded -= HandleSceneLoaded;
            if (m_Hooked != null) m_Hooked.OnSceneEvent -= HandleSceneEvent;
        }

        void HandleSceneLoaded(Scene scene, LoadSceneMode mode)
        {
            if (m_Loading) return; // the network load completes the fade itself
            m_Group.alpha = 1f;
            FadeIn(0.45f);
        }

        void HandleSceneEvent(SceneEvent e)
        {
            var net = NetworkManager.Singleton;
            if (net == null || e.ClientId != net.LocalClientId) return;
            if (e.SceneEventType == SceneEventType.Load && e.SceneName == GameConstants.Scenes.Game) ShowLoading();
            else if (e.SceneEventType == SceneEventType.LoadComplete && m_Loading) HideLoading();
        }

        void ShowLoading()
        {
            m_Loading = true;
            m_ShownAt = Time.unscaledTime;
            m_Tip.text = Tips[Random.Range(0, Tips.Length)];
            m_Group.alpha = 1f;
            m_Group.blocksRaycasts = true;
            m_LoadingGroup.alpha = 0f;
            UITween.Fade(m_LoadingGroup, 0f, 1f, 0.25f);
        }

        void HideLoading()
        {
            // Hold the card briefly so the tip can be read, then reveal the match.
            float wait = Mathf.Max(0f, 1.1f - (Time.unscaledTime - m_ShownAt));
            UITween.Fade(m_LoadingGroup, 1f, 0f, 0.25f, UITween.Ease.OutCubic, wait);
            UITween.Fade(m_Group, 1f, 0f, 0.5f, UITween.Ease.OutCubic, wait + 0.15f, () =>
            {
                m_Loading = false;
                m_Group.blocksRaycasts = false;
            });
        }

        void FadeIn(float duration)
        {
            m_Group.blocksRaycasts = false;
            UITween.Fade(m_Group, m_Group.alpha, 0f, duration);
        }

        void Update()
        {
            var net = NetworkManager.Singleton;
            var sm = net != null ? net.SceneManager : null;
            if (sm != m_Hooked)
            {
                if (m_Hooked != null) m_Hooked.OnSceneEvent -= HandleSceneEvent;
                m_Hooked = sm;
                if (m_Hooked != null) m_Hooked.OnSceneEvent += HandleSceneEvent;
            }
            if (m_LoadingGroup.alpha > 0f) m_Spinner.Rotate(0f, 0f, -360f * Time.unscaledDeltaTime);
        }

        void Build()
        {
            var canvas = UIFactory.CreateCanvas("FaderCanvas", 100, false);
            canvas.transform.SetParent(transform, false);
            var black = UIFactory.Panel(canvas.transform, "Black", GameColors.Background, false);
            UIFactory.Stretch(black.rectTransform);
            m_Group = black.gameObject.AddComponent<CanvasGroup>();
            m_Group.alpha = 1f;

            var loading = UIFactory.Rect("Loading", black.transform);
            UIFactory.Stretch(loading);
            m_LoadingGroup = loading.gameObject.AddComponent<CanvasGroup>();
            m_LoadingGroup.alpha = 0f;

            m_Title = UIFactory.Text(loading, "DEPLOYING TO HALDEN CROSSING", 54, GameColors.Text, TextAlignmentOptions.BottomLeft, FontStyles.Bold);
            m_Title.characterSpacing = 4f;
            UIFactory.Place(m_Title.rectTransform, new Vector2(0f, 0f), new Vector2(140f, 200f), new Vector2(1200f, 70f), new Vector2(0f, 0f));
            var rule = UIFactory.Panel(loading, "Rule", GameColors.Accent, false);
            UIFactory.Place(rule.rectTransform, new Vector2(0f, 0f), new Vector2(140f, 180f), new Vector2(120f, 4f), new Vector2(0f, 0f));
            var tipLabel = UIFactory.Text(loading, "TIP", 18, GameColors.Accent, TextAlignmentOptions.TopLeft, FontStyles.Bold);
            tipLabel.characterSpacing = 6f;
            UIFactory.Place(tipLabel.rectTransform, new Vector2(0f, 0f), new Vector2(140f, 150f), new Vector2(80f, 26f), new Vector2(0f, 1f));
            m_Tip = UIFactory.Text(loading, string.Empty, 26, GameColors.TextDim, TextAlignmentOptions.TopLeft);
            UIFactory.Place(m_Tip.rectTransform, new Vector2(0f, 0f), new Vector2(200f, 153f), new Vector2(1300f, 40f), new Vector2(0f, 1f));

            var spinner = UIFactory.Panel(loading, "Spinner", GameColors.Accent, false);
            spinner.sprite = UIFactory.CircleSprite;
            spinner.type = Image.Type.Filled;
            spinner.fillMethod = Image.FillMethod.Radial360;
            spinner.fillAmount = 0.28f;
            m_Spinner = spinner.rectTransform;
            UIFactory.Place(m_Spinner, new Vector2(1f, 0f), new Vector2(-180f, 150f), new Vector2(64f, 64f));
            var hole = UIFactory.Panel(spinner.transform, "Hole", GameColors.Background, false);
            hole.sprite = UIFactory.CircleSprite;
            UIFactory.Stretch(hole.rectTransform, 7f);
        }
    }
}
