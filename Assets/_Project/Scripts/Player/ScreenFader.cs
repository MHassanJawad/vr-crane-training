using System.Collections;
using UnityEngine;

namespace PortCrane
{
    /// <summary>Black quad just in front of the active camera. Runs on unscaled time.</summary>
    public class ScreenFader : MonoBehaviour
    {
        public static ScreenFader Current { get; private set; }
        public Renderer quad;

        static readonly int ColorId = Shader.PropertyToID("_Color");
        MaterialPropertyBlock block;
        float alpha;
        int run; // the newest fade wins

        void OnEnable()
        {
            Current = this;
            block = new MaterialPropertyBlock();
            Set(1f);
            StartCoroutine(Fade(0f, 0.6f)); // every scene fades in
        }

        void OnDisable()
        {
            if (Current == this) Current = null;
        }

        public IEnumerator Fade(float to, float seconds)
        {
            int mine = ++run;
            if (!GameBootstrap.Settings.fades) seconds = 0.05f;
            float from = alpha, t = 0f;
            while (t < 1f && mine == run)
            {
                yield return null;
                t += Time.unscaledDeltaTime / seconds;
                if (mine == run) Set(Mathf.Lerp(from, to, t));
            }
        }

        void Set(float a)
        {
            alpha = a;
            quad.enabled = a > 0.001f;
            block.SetColor(ColorId, new Color(0f, 0f, 0f, a));
            quad.SetPropertyBlock(block);
        }
    }
}
