using UnityEngine;

namespace PortCrane
{
    /// <summary>Seeded, bounded, smooth side force on the hanging assembly only. Expressed as acceleration so mass does not matter.</summary>
    public class WindController : MonoBehaviour
    {
        public Transform flagPole;

        /// <summary>Current strength in m/s².</summary>
        public float Strength { get; private set; }
        public Vector3 Direction { get; private set; } = Vector3.right;

        public static float StrengthAt(LevelConfig c, float time) => Mathf.Max(0f,
            c.windMean + c.windGust * (2f * Mathf.Clamp01(Mathf.PerlinNoise(c.windSeed + time * 0.12f, 0.37f)) - 1f));

        void FixedUpdate()
        {
            var level = Level.Current;
            if (!level.config.wind) return;
            Direction = level.config.windDirection.normalized;
            Strength = StrengthAt(level.config, Time.time);
            Vector3 a = Direction * Strength;

            var s = level.spreader;
            if (s.Supported || !level.crane.hoist.Taut) return;
            s.body.AddForce(a, ForceMode.Acceleration);
            if (s.Attached != null) s.Attached.body.AddForce(a, ForceMode.Acceleration);
        }
    }

}
