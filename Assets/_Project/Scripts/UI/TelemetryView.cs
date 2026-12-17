using TMPro;
using UnityEngine;
using UnityEngine.UI;

namespace PortCrane
{
    /// <summary>Crane read-out plus a top-down centring display. Used on the cabin console and the desktop HUD.</summary>
    public class TelemetryView : MonoBehaviour
    {
        const float Radius = 78f, MetresAtEdge = 2.5f;
        TextMeshProUGUI left, right, align;
        RectTransform dot;
        Image dotImage;
        float nextText;

        public static TelemetryView Build(RectTransform host)
        {
            var v = host.gameObject.AddComponent<TelemetryView>();
            v.left = UiKit.Text(host, "", 22f, UiKit.White);
            UiKit.Pin(v.left.rectTransform, new Vector2(0f, 0.5f), new Vector2(26f, 0f), new Vector2(200f, 170f));
            v.left.alignment = TextAlignmentOptions.Left;
            v.right = UiKit.Text(host, "", 20f, UiKit.White);
            UiKit.Pin(v.right.rectTransform, new Vector2(0f, 0.5f), new Vector2(218f, 0f), new Vector2(210f, 170f));
            v.right.alignment = TextAlignmentOptions.Left;

            var scope = UiKit.Panel("Scope", host, UiKit.Slate);
            UiKit.Pin(scope.rectTransform, new Vector2(1f, 0.5f), new Vector2(-24f, 12f), Vector2.one * Radius * 2f);
            Bar(scope.transform, new Vector2(Radius * 2f, 2f));
            Bar(scope.transform, new Vector2(2f, Radius * 2f));
            v.dotImage = UiKit.Panel("Dot", scope.transform, UiKit.Amber);
            v.dot = UiKit.Pin(v.dotImage.rectTransform, Vector2.one * 0.5f, Vector2.zero, new Vector2(16f, 30f));
            v.align = UiKit.Text(host, "", 19f, UiKit.Grey, TextAlignmentOptions.Center);
            UiKit.Pin(v.align.rectTransform, new Vector2(1f, 0f), new Vector2(-24f, 6f), new Vector2(Radius * 2f + 20f, 26f));
            return v;
        }

        static void Bar(Transform parent, Vector2 size)
        {
            var i = UiKit.Panel("Bar", parent, new Color(1f, 1f, 1f, 0.25f));
            i.sprite = null;
            UiKit.Pin(i.rectTransform, Vector2.one * 0.5f, Vector2.zero, size);
        }

        static string Paint(bool good, string a, string b) => good ? "<color=#5BD68A>" + a + "</color>" : "<color=#FFB84D>" + b + "</color>";

        void Update()
        {
            var L = Level.Current;
            var t = L.tasks.NextTransfer();
            bool showAlign = t.HasValue && L.tasks.State == TaskState.CabinOperation;
            dot.gameObject.SetActive(showAlign);
            float error = 0f;
            if (showAlign)
            {
                bool carrying = L.spreader.Attached != null;
                Vector3 goal = carrying ? L.Zone(t.Value.zoneId).transform.position : L.Cargo(t.Value.cargoId).AttachPoint;
                Vector3 d = goal - L.spreader.BottomPoint; // where the target lies, seen from the spreader
                error = new Vector2(d.x, d.z).magnitude;
                dot.anchoredPosition = Vector2.ClampMagnitude(new Vector2(d.x, d.z) / MetresAtEdge, 1f) * (Radius - 10f);
                float limit = carrying ? L.config.placementTolerance : L.spreader.maxHorizontal;
                dotImage.color = error <= limit ? UiKit.Green : UiKit.Amber;
            }

            if (Time.unscaledTime < nextText) return;
            nextText = Time.unscaledTime + 0.15f;
            float warn = L.config.swingWarning;
            string wind = L.config.wind ? $"\nWind  <b>{L.wind.Strength * 10f:0.0}</b> from {Compass(L.wind.Direction)}" : "";
            left.text = $"Height  <b>{L.spreader.Height:0.0} m</b>\nSwing  <b>{Paint(L.crane.SwingAngle < warn * 0.6f, $"{L.crane.SwingAngle:0.0}°", $"{L.crane.SwingAngle:0.0}° / {warn:0}°")}</b>" +
                        $"\nDelivered  <b>{L.tasks.TransfersDone}/{L.tasks.TransfersTotal}</b>{wind}";
            right.text = Paint(L.spreader.Attached != null, "LOCKED " + (L.spreader.Attached != null ? L.spreader.Attached.id : ""), "UNLOCKED") +
                         "\n" + Paint(L.crane.InPark, "IN PARK AREA", "OUT OF PARK") +
                         "\n" + (L.crane.EmergencyStopped ? "<color=#F2594D>EMERGENCY STOP</color>" : Paint(L.crane.Stationary, "STATIONARY", "MOVING"));
            align.text = showAlign ? $"{(L.spreader.Attached != null ? "ZONE " + t.Value.zoneId : "BOX " + t.Value.cargoId)}  {error:0.00} m" : "";
        }

        static string Compass(Vector3 d) => Mathf.Abs(d.x) > Mathf.Abs(d.z) ? (d.x > 0 ? "left" : "right") : (d.z > 0 ? "behind" : "ahead");
    }
}
