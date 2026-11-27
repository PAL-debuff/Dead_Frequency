using UnityEngine;

namespace DeadFrequency.View
{
    /// <summary>Keeps world-space labels (name tags, health bars) facing the camera.</summary>
    public sealed class Billboard : MonoBehaviour
    {
        void LateUpdate()
        {
            var cam = Camera.main;
            if (cam == null) return;
            transform.rotation = cam.transform.rotation;
        }
    }
}
