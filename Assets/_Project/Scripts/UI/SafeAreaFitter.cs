using DeadFrequency.Core;
using UnityEngine;

namespace DeadFrequency.UI
{
    /// <summary>
    /// Keeps a canvas's UI clear of notches, punch-hole cameras and rounded corners.
    /// Every child placed at a point (HUD widgets, menus, buttons) is moved into a "SafeArea" rect that matches
    /// <see cref="Screen.safeArea"/>; full-screen backgrounds and dimmers (anchor-stretched, zero offsets) stay on the
    /// canvas so they still cover the whole screen. Children added later (toasts, popups) are picked up too.
    /// <c>-safearea N</c> on PC simulates an N-pixel notch on the left and right for testing.
    /// </summary>
    public sealed class SafeAreaFitter : MonoBehaviour
    {
        RectTransform m_Canvas;
        RectTransform m_Safe;
        Rect m_Applied;
        Vector2Int m_Screen;
        int m_ChildCount = -1;

        static float s_SimulatedInset = -1f;

        public static void Attach(Canvas canvas)
        {
            if (!PlatformInfo.IsMobile) return;
            canvas.gameObject.AddComponent<SafeAreaFitter>();
        }

        void Awake()
        {
            m_Canvas = (RectTransform)transform;
            m_Safe = new GameObject("SafeArea", typeof(RectTransform)).GetComponent<RectTransform>();
            m_Safe.SetParent(m_Canvas, false);
            m_Safe.anchorMin = Vector2.zero;
            m_Safe.anchorMax = Vector2.one;
            m_Safe.offsetMin = m_Safe.offsetMax = Vector2.zero;
            m_Safe.SetAsLastSibling();
            ApplyArea();
        }

        public static Rect SafeRect()
        {
            if (s_SimulatedInset < 0f)
            {
                s_SimulatedInset = 0f;
                string arg = CommandLineArgs.Get("-safearea", null);
                if (!string.IsNullOrEmpty(arg) && float.TryParse(arg, out float v)) s_SimulatedInset = Mathf.Max(0f, v);
            }
            var r = Screen.safeArea;
            if (s_SimulatedInset > 0f) r = new Rect(s_SimulatedInset, 0f, Screen.width - 2f * s_SimulatedInset, Screen.height);
            return r;
        }

        void ApplyArea()
        {
            var r = SafeRect();
            m_Applied = r;
            m_Screen = new Vector2Int(Screen.width, Screen.height);
            if (Screen.width <= 0 || Screen.height <= 0) return;
            m_Safe.anchorMin = new Vector2(r.xMin / Screen.width, r.yMin / Screen.height);
            m_Safe.anchorMax = new Vector2(r.xMax / Screen.width, r.yMax / Screen.height);
            m_Safe.offsetMin = m_Safe.offsetMax = Vector2.zero;
        }

        static bool IsBackground(RectTransform rt)
        {
            bool stretched = rt.anchorMin.x != rt.anchorMax.x || rt.anchorMin.y != rt.anchorMax.y;
            return stretched && rt.offsetMin == Vector2.zero && rt.offsetMax == Vector2.zero;
        }

        void LateUpdate()
        {
            if (SafeRect() != m_Applied || m_Screen.x != Screen.width || m_Screen.y != Screen.height) ApplyArea();
            if (m_Canvas.childCount == m_ChildCount) return;

            // Move new point-placed children into the safe rect. The safe rect takes the place of the first one,
            // so draw order against full-screen overlays built after it is kept.
            // The first time, the safe rect is still last: it moves to where the first point-placed child was.
            bool first = m_ChildCount < 0;
            int insertAt = -1;
            for (int i = 0; i < m_Canvas.childCount; i++)
            {
                var child = m_Canvas.GetChild(i) as RectTransform;
                if (child == null || child == m_Safe) continue;
                if (IsBackground(child))
                {
                    // A full-screen container (no graphic of its own, e.g. a HUD root): fit its children the same way.
                    if (child.GetComponent<UnityEngine.UI.Graphic>() == null && child.GetComponent<SafeAreaFitter>() == null
                        && child.GetComponent<SafeAreaRect>() == null)
                        child.gameObject.AddComponent<SafeAreaFitter>();
                    continue;
                }
                if (insertAt < 0) insertAt = i;
                child.SetParent(m_Safe, false);
                i--;
            }
            if (first && insertAt >= 0)
            {
                // Moving the safe rect up shifts everything between by one, so popups built after stay on top of it.
                if (m_Safe.GetSiblingIndex() < insertAt) insertAt--;
                m_Safe.SetSiblingIndex(insertAt);
            }
            m_ChildCount = m_Canvas.childCount;
        }
    }

    /// <summary>Keeps one full-screen rect (e.g. the touch controls) inside the safe area.</summary>
    public sealed class SafeAreaRect : MonoBehaviour
    {
        Rect m_Applied;

        void OnEnable() => Apply();

        void LateUpdate()
        {
            if (SafeAreaFitter.SafeRect() != m_Applied) Apply();
        }

        void Apply()
        {
            var r = SafeAreaFitter.SafeRect();
            m_Applied = r;
            if (Screen.width <= 0 || Screen.height <= 0) return;
            var rt = (RectTransform)transform;
            rt.anchorMin = new Vector2(r.xMin / Screen.width, r.yMin / Screen.height);
            rt.anchorMax = new Vector2(r.xMax / Screen.width, r.yMax / Screen.height);
            rt.offsetMin = rt.offsetMax = Vector2.zero;
        }
    }
}
