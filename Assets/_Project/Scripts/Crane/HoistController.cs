using UnityEngine;

namespace PortCrane
{
    /// <summary>Cable length = the spreader joint's linear limit. Short slack is allowed; long slack and stretch are not.</summary>
    public class HoistController : MonoBehaviour
    {
        public ConfigurableJoint joint;
        public Rigidbody anchor;
        public SpreaderController spreader;
        public float minLength = 5f, maxLength = 22f, startLength = 20.1f, speed = 1f, acceleration = 0.8f;

        const float SlackAllowance = 0.25f;
        AxisMotor axis; // position = cable length

        public float Length => axis.position;
        public float Velocity => axis.velocity;
        public float Distance => Vector3.Distance(anchor.position, spreader.TopPoint);
        public bool Taut => Distance > axis.position - 0.1f;
        /// <summary>The load is caught on something and the cable is being pulled through it.</summary>
        public bool Snagged => Distance > axis.position + 0.6f;

        void Awake()
        {
            axis.position = startLength;
            ApplyLimit();
        }

        public void Step(float up, bool stop, float dt)
        {
            float distance = Distance;
            if (axis.position > distance + SlackAllowance)
            {
                axis.position = Mathf.Min(axis.position, distance + SlackAllowance); // take up slack
                if (up < 0f) { up = 0f; axis.velocity = 0f; }
            }
            axis.Step(-up, speed, stop ? 6f : acceleration, minLength, maxLength, dt);
            ApplyLimit();
        }

        void ApplyLimit() => joint.linearLimit = new SoftJointLimit { limit = axis.position };
    }
}
