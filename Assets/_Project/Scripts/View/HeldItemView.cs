using DeadFrequency.Controller.Player;
using DeadFrequency.Model;
using UnityEngine;

namespace DeadFrequency.View
{
    /// <summary>
    /// Shows the carried item in the player's hands. On the owner it uses the predicted value, so a
    /// pickup appears instantly; everyone else sees the replicated value.
    /// </summary>
    public sealed class HeldItemView : MonoBehaviour
    {
        [SerializeField] PlayerInteractor m_Interactor;
        [SerializeField] Renderer m_Renderer;

        MaterialPropertyBlock m_Block;
        ItemId m_Shown = (ItemId)255;

        void LateUpdate()
        {
            if (m_Interactor == null || m_Renderer == null) return;
            var held = m_Interactor.IsSpawned ? m_Interactor.DisplayHeld : ItemId.None;
            if (held == m_Shown) return;
            m_Shown = held;

            var def = GameDatabase.Instance.GetItem(held);
            m_Renderer.gameObject.SetActive(def != null);
            if (def == null) return;
            m_Block ??= new MaterialPropertyBlock();
            m_Renderer.GetPropertyBlock(m_Block);
            m_Block.SetColor("_BaseColor", def.Color);
            m_Block.SetColor("_EmissionColor", def.Color * 0.3f);
            m_Renderer.SetPropertyBlock(m_Block);
            m_Renderer.transform.localScale = def.Size;
        }
    }
}
