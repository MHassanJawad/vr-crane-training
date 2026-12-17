using UnityEngine;

namespace PortCrane
{
    /// <summary>Waves a small flag mesh; points downwind and stiffens with wind strength.</summary>
    public class FlagVisual : MonoBehaviour
    {
        public MeshFilter filter;
        Mesh mesh;
        Vector3[] rest, moved;

        void Start()
        {
            mesh = filter.mesh; // instance
            rest = mesh.vertices;
            moved = new Vector3[rest.Length];
        }

        void Update()
        {
            var wind = Level.Current != null ? Level.Current.wind : null;
            float strength = wind != null && Level.Current.config.wind ? wind.Strength : 0.03f;
            Vector3 dir = wind != null ? wind.Direction : Vector3.right;
            transform.rotation = Quaternion.LookRotation(dir) * Quaternion.Euler(0f, -90f, 0f); // the cloth model extends along local +X
            float droop = Mathf.Lerp(1.1f, 0.1f, Mathf.Clamp01(strength / 0.2f));
            for (int i = 0; i < rest.Length; i++)
            {
                Vector3 v = rest[i];
                float d = v.x;
                v.z += Mathf.Sin(d * 3f - Time.time * (3f + strength * 20f)) * 0.12f * d;
                v.y -= d * d * 0.25f * droop;
                v.x *= 1f - 0.25f * droop;
                moved[i] = v;
            }
            mesh.vertices = moved;
            mesh.RecalculateNormals();
        }

        void OnDestroy() => Destroy(mesh);
    }
}
