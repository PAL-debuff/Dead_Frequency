using UnityEngine;

namespace DeadFrequency.Controller
{
    /// <summary>Spawn locations for players in the Game scene. The children are the points.</summary>
    public sealed class PlayerSpawnPoints : MonoBehaviour
    {
        public static PlayerSpawnPoints Instance { get; private set; }

        void Awake() => Instance = this;

        void OnDestroy()
        {
            if (Instance == this) Instance = null;
        }

        public Vector3 Get(int index)
        {
            if (transform.childCount == 0) return transform.position;
            return transform.GetChild(Mathf.Abs(index) % transform.childCount).position;
        }

        void OnDrawGizmos()
        {
            Gizmos.color = Color.green;
            foreach (Transform t in transform) Gizmos.DrawWireSphere(t.position, 0.6f);
        }
    }
}
