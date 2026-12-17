using UnityEngine;

namespace PortCrane
{
    /// <summary>
    /// Drives the kinematic hoist anchor in world space (X trolley, Z gantry). The spreader hangs from that anchor
    /// by a joint and is never parented to anything that moves here; the visuals merely follow.
    /// </summary>
    [DefaultExecutionOrder(-10)]
    public class CraneController : MonoBehaviour
    {
        public Rigidbody anchor;
        public Transform gantryVisual, trolleyVisual;
        public HoistController hoist;
        public SpreaderController spreader;

        public float anchorHeight = 22.68f; // trolley rail height of the crane model
        public Vector2 trolleyRange = new Vector2(-9f, 7.2f), gantryRange = new Vector2(-30f, 30f); // right limit keeps the cabin off the legs
        public Vector2 parkPosition; // x trolley, y gantry
        public float parkTolerance = 1f;
        public float gantrySpeed = 2f, trolleySpeed = 1.5f, acceleration = 0.4f, stopDeceleration = 6f;

        AxisMotor gantry, trolley;
        Vector3 previous, current;

        public bool EmergencyStopped { get; private set; }
        public float SwingAngle { get; private set; }
        public float TravelSpeed => Mathf.Abs(gantry.velocity) + Mathf.Abs(trolley.velocity);
        public bool Stationary => TravelSpeed < 0.02f && Mathf.Abs(hoist.Velocity) < 0.02f;
        public Vector2 Position => new Vector2(trolley.position, gantry.position);
        public bool InPark => Mathf.Abs(trolley.position - parkPosition.x) <= parkTolerance &&
                              Mathf.Abs(gantry.position - parkPosition.y) <= parkTolerance;
        public bool Parked => InPark && Stationary;

        void Awake()
        {
            trolley.position = parkPosition.x;
            gantry.position = parkPosition.y;
            previous = current = AnchorPose;
            anchor.position = current;
            ApplyVisuals(current);
        }

        Vector3 AnchorPose => new Vector3(trolley.position, anchorHeight, gantry.position);

        public void EngageEmergencyStop() => EmergencyStopped = true;

        public bool ResetEmergencyStop(CraneCommand held)
        {
            if (!held.IsNeutral) return false;
            EmergencyStopped = false;
            return true;
        }

        void FixedUpdate()
        {
            var level = Level.Current;
            CraneCommand cmd = level != null ? level.safety.Filter(level.input.Command) : default;
            float accel = acceleration;
            if (EmergencyStopped) { cmd = default; accel = stopDeceleration; }

            float dt = Time.fixedDeltaTime;
            gantry.Step(cmd.gantry, gantrySpeed, accel, gantryRange.x, gantryRange.y, dt);
            trolley.Step(cmd.trolley, trolleySpeed, accel, trolleyRange.x, trolleyRange.y, dt);
            hoist.Step(cmd.hoist, EmergencyStopped, dt);

            previous = current;
            current = AnchorPose;
            anchor.MovePosition(current);

            Vector3 cable = spreader.TopPoint - anchor.position;
            SwingAngle = hoist.Taut && cable.sqrMagnitude > 1f ? Vector3.Angle(cable, Vector3.down) : 0f;
        }

        void Update()
        {
            float t = Mathf.Clamp01((Time.time - Time.fixedTime) / Time.fixedDeltaTime);
            ApplyVisuals(Vector3.Lerp(previous, current, t));
        }

        void ApplyVisuals(Vector3 p)
        {
            gantryVisual.position = new Vector3(0f, 0f, p.z);
            trolleyVisual.localPosition = new Vector3(p.x, anchorHeight, 0f);
        }
    }
}
