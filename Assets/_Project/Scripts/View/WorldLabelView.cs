using DeadFrequency.Controller.Interaction;
using TMPro;
using UnityEngine;

namespace DeadFrequency.View
{
    /// <summary>Floating, camera-facing status text above an interactable (station recipe, workbench progress).</summary>
    public sealed class WorldLabelView : MonoBehaviour
    {
        [SerializeField] Interactable m_Source;
        [SerializeField] TMP_Text m_Text;

        float m_NextRefresh;

        void LateUpdate()
        {
            var cam = Camera.main;
            if (cam != null) transform.rotation = cam.transform.rotation;
            if (m_Source == null || m_Text == null || Time.time < m_NextRefresh) return;
            m_NextRefresh = Time.time + 0.2f;
            string label = m_Source.IsSpawned ? m_Source.GetWorldLabel() : null;
            m_Text.text = label ?? string.Empty;
        }
    }
}
