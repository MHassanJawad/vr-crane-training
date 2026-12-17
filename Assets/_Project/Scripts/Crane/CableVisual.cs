using UnityEngine;

namespace PortCrane
{
    /// <summary>Four decorative ropes between trolley and spreader. No physics.</summary>
    public class CableVisual : MonoBehaviour
    {
        public Transform trolley, spreader;
        public LineRenderer[] lines;
        static readonly Vector2[] Corners = { new Vector2(-.4f, -.4f), new Vector2(.4f, -.4f), new Vector2(-.4f, .4f), new Vector2(.4f, .4f) };

        void LateUpdate()
        {
            for (int i = 0; i < lines.Length; i++)
            {
                lines[i].SetPosition(0, trolley.TransformPoint(new Vector3(Corners[i].x, 0.42f, Corners[i].y)));
                lines[i].SetPosition(1, spreader.TransformPoint(new Vector3(Corners[i].x, 0.8f, Corners[i].y)));
            }
        }
    }
}
