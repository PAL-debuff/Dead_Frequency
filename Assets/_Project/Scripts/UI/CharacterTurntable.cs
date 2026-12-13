using UnityEngine;
using UnityEngine.UI;

namespace DeadFrequency.UI
{
    /// <summary>
    /// Renders the picked survivor into a RawImage: a private stage far below the scene with its own camera,
    /// key and rim lights. The model sways slowly and spins in when the pick changes.
    /// </summary>
    public sealed class CharacterTurntable : MonoBehaviour
    {
        static readonly Vector3 StageOrigin = new Vector3(0f, -500f, 0f);
        static readonly int s_Speed = Animator.StringToHash("Speed");

        RawImage m_Target;
        RenderTexture m_Texture;
        Camera m_Camera;
        Transform m_Stage;
        Transform m_Spin;
        GameObject[] m_Models;
        GameObject m_Root;
        int m_Shown = -1;
        float m_SpinFrom;
        float m_SpinTime = 1f;

        public static CharacterTurntable Create(RawImage target, int width, int height)
        {
            var prefab = Resources.Load<GameObject>("UI/CharacterPreview");
            if (prefab == null) return null;
            var t = target.gameObject.AddComponent<CharacterTurntable>();
            t.m_Target = target;
            t.Setup(prefab, width, height);
            return t;
        }

        void Setup(GameObject prefab, int width, int height)
        {
            m_Root = new GameObject("CharacterStage");
            m_Root.transform.position = StageOrigin;
            m_Stage = m_Root.transform;

            m_Spin = new GameObject("Spin").transform;
            m_Spin.SetParent(m_Stage, false);
            var instance = Instantiate(prefab, m_Spin);
            instance.transform.localPosition = Vector3.zero;
            m_Models = new GameObject[instance.transform.childCount];
            for (int i = 0; i < m_Models.Length; i++)
            {
                m_Models[i] = instance.transform.GetChild(i).gameObject;
                m_Models[i].SetActive(false);
            }

            // A soft disc under the feet.
            var disc = GameObject.CreatePrimitive(PrimitiveType.Cylinder);
            Destroy(disc.GetComponent<Collider>());
            disc.transform.SetParent(m_Stage, false);
            disc.transform.localPosition = new Vector3(0f, -0.02f, 0f);
            disc.transform.localScale = new Vector3(1.9f, 0.02f, 1.9f);
            // URP Lit is always in the build (every scene material uses it); Unlit might be stripped.
            var discMat = new Material(Shader.Find("Universal Render Pipeline/Lit"));
            discMat.SetColor("_BaseColor", new Color(0.16f, 0.15f, 0.15f));
            discMat.SetColor("_EmissionColor", new Color(1f, 0.48f, 0.1f) * 0.12f);
            discMat.EnableKeyword("_EMISSION");
            disc.GetComponent<Renderer>().sharedMaterial = discMat;

            m_Texture = new RenderTexture(width, height, 24, RenderTextureFormat.ARGB32) { antiAliasing = 4, name = "CharacterPreviewRT" };
            m_Target.texture = m_Texture;

            var camGo = new GameObject("PreviewCamera");
            camGo.transform.SetParent(m_Stage, false);
            camGo.transform.localPosition = new Vector3(0f, 1.25f, 4.6f);
            camGo.transform.LookAt(m_Stage.position + new Vector3(0f, 0.95f, 0f));
            m_Camera = camGo.AddComponent<Camera>();
            m_Camera.clearFlags = CameraClearFlags.SolidColor;
            m_Camera.backgroundColor = new Color(0f, 0f, 0f, 0f);
            m_Camera.fieldOfView = 30f;
            m_Camera.nearClipPlane = 0.5f;
            m_Camera.farClipPlane = 15f;
            m_Camera.targetTexture = m_Texture;

            AddLight("Key", new Vector3(35f, 150f, 0f), new Color(1f, 0.93f, 0.85f), 1.3f);
            AddLight("Rim", new Vector3(20f, -20f, 0f), new Color(1f, 0.55f, 0.2f), 1.6f);
            AddLight("Fill", new Vector3(10f, 200f, 0f), new Color(0.45f, 0.6f, 1f), 0.4f);
        }

        void AddLight(string name, Vector3 euler, Color color, float intensity)
        {
            var go = new GameObject(name);
            go.transform.SetParent(m_Stage, false);
            go.transform.rotation = Quaternion.Euler(euler);
            var light = go.AddComponent<Light>();
            light.type = LightType.Directional;
            light.color = color;
            light.intensity = intensity;
            light.shadows = LightShadows.None;
        }

        public void Show(int index)
        {
            if (m_Models == null || index == m_Shown) return;
            index = Mathf.Clamp(index, 0, m_Models.Length - 1);
            for (int i = 0; i < m_Models.Length; i++) m_Models[i].SetActive(i == index);
            var anim = m_Models[index].GetComponentInChildren<Animator>();
            if (anim != null) anim.SetFloat(s_Speed, 0f);
            if (m_Shown >= 0)
            {
                m_SpinFrom = -200f;
                m_SpinTime = 0f;
                UITween.Punch(m_Target.transform, 1.06f, 0.35f);
            }
            m_Shown = index;
        }

        void Update()
        {
            if (m_Spin == null) return;
            m_SpinTime = Mathf.Min(1f, m_SpinTime + Time.unscaledDeltaTime / 0.55f);
            float eased = 1f - Mathf.Pow(1f - m_SpinTime, 3f);
            float sway = Mathf.Sin(Time.unscaledTime * 0.6f) * 28f;
            m_Spin.localRotation = Quaternion.Euler(0f, Mathf.Lerp(m_SpinFrom, 0f, eased) + sway, 0f);
        }

        void OnDestroy()
        {
            if (m_Root != null) Destroy(m_Root);
            if (m_Texture != null)
            {
                m_Texture.Release();
                Destroy(m_Texture);
            }
        }
    }
}
