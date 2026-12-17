using TMPro;
using UnityEngine;

namespace PortCrane
{
    /// <summary>The screen mounted in the cabin.</summary>
    public class CabinConsole : MonoBehaviour
    {
        TextMeshProUGUI objective;
        float next;

        void Start()
        {
            var c = UiKit.WorldCanvas("ConsoleCanvas", new Vector2(640f, 300f), 0.00085f, null);
            c.transform.SetParent(transform, false);
            var bg = UiKit.Panel("Bg", c.transform, UiKit.Navy);
            UiKit.Stretch(bg.rectTransform, 0f);
            objective = UiKit.Text(c.transform, "", 26f, UiKit.Amber);
            UiKit.Pin(objective.rectTransform, new Vector2(0f, 1f), new Vector2(28f, -14f), new Vector2(590f, 80f));
            var host = UiKit.Rect("Telemetry", c.transform);
            UiKit.Pin(host, new Vector2(0.5f, 0f), new Vector2(0f, 4f), new Vector2(640f, 200f));
            TelemetryView.Build(host);
        }

        void Update()
        {
            if (Time.unscaledTime < next) return;
            next = Time.unscaledTime + 0.3f;
            objective.text = Level.Current.tasks.ObjectiveText();
        }
    }
}
