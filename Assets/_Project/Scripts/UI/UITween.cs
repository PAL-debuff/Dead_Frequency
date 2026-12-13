using System;
using System.Collections.Generic;
using UnityEngine;

namespace DeadFrequency.UI
{
    /// <summary>
    /// A tiny tween runner for UI motion (no third-party dependency). Tweens run on unscaled time, are keyed
    /// by target + channel so a new tween on the same property replaces the old one, and stop by themselves
    /// when their target is destroyed.
    /// </summary>
    public sealed class UITween : MonoBehaviour
    {
        public enum Ease { Linear, OutCubic, OutBack, InCubic, InOutCubic, OutElastic }

        sealed class Job
        {
            public UnityEngine.Object Target;
            public int Channel;
            public float Delay;
            public float Duration;
            public float Time;
            public Ease Ease;
            public Action<float> Step;
            public Action Done;
        }

        static UITween s_Runner;
        readonly List<Job> m_Jobs = new();

        const int ChannelScale = 1, ChannelAlpha = 2, ChannelMove = 3, ChannelColor = 4, ChannelCustom = 5;

        static UITween Runner
        {
            get
            {
                if (s_Runner != null) return s_Runner;
                var go = new GameObject("UITween");
                DontDestroyOnLoad(go);
                s_Runner = go.AddComponent<UITween>();
                return s_Runner;
            }
        }

        void Update()
        {
            float dt = UnityEngine.Time.unscaledDeltaTime;
            for (int i = m_Jobs.Count - 1; i >= 0; i--)
            {
                if (i >= m_Jobs.Count) continue; // a callback removed jobs
                var job = m_Jobs[i];
                if (job.Target == null) { m_Jobs.RemoveAt(i); continue; }
                if (job.Delay > 0f) { job.Delay -= dt; continue; }
                job.Time += dt;
                float t = job.Duration <= 0f ? 1f : Mathf.Clamp01(job.Time / job.Duration);
                job.Step(Evaluate(job.Ease, t));
                if (t >= 1f)
                {
                    m_Jobs.Remove(job);
                    job.Done?.Invoke();
                }
            }
        }

        public static float Evaluate(Ease ease, float t)
        {
            switch (ease)
            {
                case Ease.OutCubic: return 1f - Mathf.Pow(1f - t, 3f);
                case Ease.InCubic: return t * t * t;
                case Ease.InOutCubic: return t < 0.5f ? 4f * t * t * t : 1f - Mathf.Pow(-2f * t + 2f, 3f) / 2f;
                case Ease.OutBack:
                    const float c1 = 1.70158f, c3 = c1 + 1f;
                    return 1f + c3 * Mathf.Pow(t - 1f, 3f) + c1 * Mathf.Pow(t - 1f, 2f);
                case Ease.OutElastic:
                    if (t <= 0f || t >= 1f) return t;
                    return Mathf.Pow(2f, -10f * t) * Mathf.Sin((t * 10f - 0.75f) * (2f * Mathf.PI / 3f)) + 1f;
                default: return t;
            }
        }

        static void Add(UnityEngine.Object target, int channel, float duration, float delay, Ease ease, Action<float> step, Action done)
        {
            var runner = Runner;
            runner.m_Jobs.RemoveAll(j => j.Target == target && j.Channel == channel);
            runner.m_Jobs.Add(new Job { Target = target, Channel = channel, Duration = duration, Delay = delay, Ease = ease, Step = step, Done = done });
        }

        public static void Kill(UnityEngine.Object target)
        {
            if (s_Runner != null) s_Runner.m_Jobs.RemoveAll(j => j.Target == target);
        }

        // ------------------------------------------------------------------ helpers

        public static void Scale(Transform target, Vector3 from, Vector3 to, float duration, Ease ease = Ease.OutBack, float delay = 0f, Action done = null)
        {
            target.localScale = from;
            Add(target, ChannelScale, duration, delay, ease, t => target.localScale = Vector3.LerpUnclamped(from, to, t), done);
        }

        /// <summary>Quick "pop": jumps to <paramref name="amount"/> times its size and springs back to 1.</summary>
        public static void Punch(Transform target, float amount = 1.18f, float duration = 0.35f)
        {
            Scale(target, Vector3.one * amount, Vector3.one, duration, Ease.OutElastic);
        }

        public static void Fade(CanvasGroup group, float from, float to, float duration, Ease ease = Ease.OutCubic, float delay = 0f, Action done = null)
        {
            group.alpha = from;
            Add(group, ChannelAlpha, duration, delay, ease, t => group.alpha = Mathf.LerpUnclamped(from, to, t), done);
        }

        public static void Move(RectTransform target, Vector2 from, Vector2 to, float duration, Ease ease = Ease.OutCubic, float delay = 0f, Action done = null)
        {
            target.anchoredPosition = from;
            Add(target, ChannelMove, duration, delay, ease, t => target.anchoredPosition = Vector2.LerpUnclamped(from, to, t), done);
        }

        public static void Color(UnityEngine.UI.Graphic target, Color from, Color to, float duration, Ease ease = Ease.OutCubic, float delay = 0f)
        {
            target.color = from;
            Add(target, ChannelColor, duration, delay, ease, t => target.color = UnityEngine.Color.LerpUnclamped(from, to, t), null);
        }

        /// <summary>Any value: <paramref name="step"/> receives the eased 0..1 progress.</summary>
        public static void Value(UnityEngine.Object owner, float duration, Action<float> step, Ease ease = Ease.OutCubic, float delay = 0f, Action done = null)
        {
            Add(owner, ChannelCustom, duration, delay, ease, step, done);
        }

        /// <summary>Slides in from an offset while fading in; the canonical "panel appears" motion.</summary>
        /// <paramref name="home"/> is the resting position: pass the stored one, not the current position,
        /// which may be mid-animation.
        public static void Appear(RectTransform target, Vector2 home, Vector2 offset, float duration = 0.4f, float delay = 0f)
        {
            if (!target.TryGetComponent(out CanvasGroup group)) group = target.gameObject.AddComponent<CanvasGroup>();
            Move(target, home + offset, home, duration, Ease.OutCubic, delay);
            Fade(group, 0f, 1f, duration * 0.8f, Ease.OutCubic, delay);
        }
    }
}
