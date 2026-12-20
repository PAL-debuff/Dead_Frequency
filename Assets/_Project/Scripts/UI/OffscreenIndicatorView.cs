using System.Collections.Generic;
using DeadFrequency.Controller;
using DeadFrequency.Controller.Interaction;
using DeadFrequency.Controller.Player;
using DeadFrequency.Core;
using DeadFrequency.Model;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

namespace DeadFrequency.UI
{
    /// <summary>
    /// Edge-of-screen markers for things that matter but are out of view: teammates (red and pulsing when
    /// downed), delivery stations with an open order, and the helipad once the evac is called. Each marker
    /// shows the target's icon, an arrow pointing at it and the distance.
    /// </summary>
    public sealed class OffscreenIndicatorView : MonoBehaviour
    {
        // Keep markers clear of the HUD: the top bar, the bottom vitals/loadout and the order board.
        const float SideInset = 70f, TopInset = 150f, BottomInset = 190f;
        const float ViewportMargin = 0.03f;

        sealed class Marker
        {
            public RectTransform Root;
            public RectTransform ArrowPivot;
            public Image Arrow;
            public Image Ring;
            public Image Icon;
            public TextMeshProUGUI Distance;
            public bool Used;
        }

        readonly List<Marker> m_Markers = new();
        RectTransform m_Canvas;
        int m_Used;

        void Start()
        {
            var canvas = UIFactory.CreateCanvas("IndicatorCanvas", 4, false);
            m_Canvas = (RectTransform)canvas.transform;
        }

        void LateUpdate()
        {
            m_Used = 0;
            var cam = Camera.main;
            var local = PlayerIdentity.Local;
            var flow = GameFlowController.Instance;
            if (cam != null && local != null && flow != null && flow.State == GameState.Playing)
            {
                Vector3 from = local.transform.position;
                foreach (var p in PlayerIdentity.All)
                {
                    if (p == local) continue;
                    var health = p.GetComponent<PlayerHealth>();
                    bool down = health != null && health.Life == PlayerLifeState.Downed;
                    if (health != null && health.Life == PlayerLifeState.Dead) continue;
                    var color = down ? GameColors.Danger : GameColors.Player(p.ColorIndex.Value);
                    Show(cam, from, p.transform.position + Vector3.up, UIIcons.Get("hud_person"), color, down);
                }

                var orders = OrderManager.Instance;
                if (orders != null && !flow.EvacCalled)
                {
                    foreach (var order in orders.Orders)
                    {
                        var station = DeliveryStation.Find(order.Station);
                        if (station != null) Show(cam, from, station.transform.position, UIIcons.Station(order.Station), GameColors.Accent, false);
                    }
                }

                if (flow.EvacCalled && EvacZone.Instance != null)
                    Show(cam, from, EvacZone.Instance.transform.position, UIIcons.Get("hud_helipad"), GameColors.Success, true);
            }

            for (int i = m_Used; i < m_Markers.Count; i++)
                if (m_Markers[i].Root.gameObject.activeSelf) m_Markers[i].Root.gameObject.SetActive(false);
        }

        void Show(Camera cam, Vector3 from, Vector3 target, Sprite icon, Color color, bool pulse)
        {
            Vector3 vp = cam.WorldToViewportPoint(target);
            bool behind = vp.z < 0f;
            if (behind) vp = new Vector3(1f - vp.x, 1f - vp.y, -vp.z);
            bool onScreen = !behind && vp.x > ViewportMargin && vp.x < 1f - ViewportMargin && vp.y > ViewportMargin && vp.y < 1f - ViewportMargin;
            if (onScreen) return;

            var marker = Next();
            Vector2 size = m_Canvas.rect.size;
            Vector2 dir = new Vector2(vp.x - 0.5f, vp.y - 0.5f);
            if (dir.sqrMagnitude < 1e-6f) dir = Vector2.down;
            // Push the point onto the inset screen rectangle along the direction from the centre.
            Vector2 d = new Vector2(dir.x * size.x, dir.y * size.y);
            float halfX = size.x * 0.5f - SideInset;
            float halfY = size.y * 0.5f - (d.y > 0f ? TopInset : BottomInset);
            float scale = Mathf.Min(halfX / Mathf.Max(1e-4f, Mathf.Abs(d.x)), halfY / Mathf.Max(1e-4f, Mathf.Abs(d.y)));
            marker.Root.anchoredPosition = d * scale;
            float angle = Mathf.Atan2(d.y, d.x) * Mathf.Rad2Deg - 90f;
            marker.ArrowPivot.localRotation = Quaternion.Euler(0f, 0f, angle);

            float k = pulse ? 0.5f + 0.5f * Mathf.Sin(Time.unscaledTime * 8f) : 0f;
            marker.Icon.sprite = icon;
            marker.Icon.color = color;
            marker.Ring.color = Color.Lerp(new Color(color.r, color.g, color.b, 0.9f), Color.white, k * 0.6f);
            marker.Arrow.color = marker.Ring.color;
            marker.Root.localScale = Vector3.one * (1f + 0.12f * k);
            float metres = Vector3.Distance(new Vector3(from.x, 0f, from.z), new Vector3(target.x, 0f, target.z));
            marker.Distance.text = $"{Mathf.RoundToInt(metres)}m";
        }

        Marker Next()
        {
            if (m_Used < m_Markers.Count)
            {
                var existing = m_Markers[m_Used++];
                if (!existing.Root.gameObject.activeSelf) existing.Root.gameObject.SetActive(true);
                return existing;
            }

            var marker = new Marker { Root = UIFactory.Rect("Marker", m_Canvas) };
            marker.Root.anchorMin = marker.Root.anchorMax = new Vector2(0.5f, 0.5f);
            marker.Root.sizeDelta = new Vector2(56f, 56f);

            marker.ArrowPivot = UIFactory.Rect("ArrowPivot", marker.Root);
            marker.ArrowPivot.sizeDelta = Vector2.zero;
            marker.Arrow = HudWidgets.Icon(marker.ArrowPivot, UIIcons.Get("hud_arrow"), Color.white, 22f);
            marker.Arrow.rectTransform.anchoredPosition = new Vector2(0f, 38f);

            marker.Ring = UIFactory.Panel(marker.Root, "Ring", Color.white, false);
            marker.Ring.sprite = UIFactory.CircleSprite;
            marker.Ring.raycastTarget = false;
            UIFactory.Stretch(marker.Ring.rectTransform);
            var back = UIFactory.Panel(marker.Ring.transform, "Back", new Color(0.05f, 0.055f, 0.06f, 0.92f), false);
            back.sprite = UIFactory.CircleSprite;
            back.raycastTarget = false;
            UIFactory.Stretch(back.rectTransform, 3f);
            marker.Icon = HudWidgets.Icon(back.transform, null, Color.white, 30f);
            UIFactory.Place(marker.Icon.rectTransform, new Vector2(0.5f, 0.5f), Vector2.zero, new Vector2(30f, 30f));

            marker.Distance = UIFactory.Text(marker.Root, string.Empty, 17, GameColors.Text, TextAlignmentOptions.Top, FontStyles.Bold);
            marker.Distance.outlineWidth = 0.2f;
            marker.Distance.outlineColor = new Color32(0, 0, 0, 200);
            UIFactory.Place(marker.Distance.rectTransform, new Vector2(0.5f, 0f), new Vector2(0f, -4f), new Vector2(80f, 22f), new Vector2(0.5f, 1f));

            m_Markers.Add(marker);
            m_Used++;
            return marker;
        }
    }
}
