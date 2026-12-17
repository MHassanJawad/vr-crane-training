using System;
using UnityEngine;

namespace PortCrane
{
    /// <summary>Rate-limited axis that brakes early enough to stop inside its travel limits.</summary>
    [Serializable]
    public struct AxisMotor
    {
        public float position, velocity;

        public void Step(float command, float maxSpeed, float accel, float min, float max, float dt)
        {
            float target = Mathf.Clamp(command, -1f, 1f) * maxSpeed;
            float room = target > 0 ? max - position : position - min;
            float safe = Mathf.Sqrt(2f * accel * Mathf.Max(0f, room));
            target = Mathf.Clamp(target, -safe, safe);
            velocity = Mathf.MoveTowards(velocity, target, accel * dt);
            position += velocity * dt;
            if (position <= min) { position = min; velocity = Mathf.Max(0f, velocity); }
            if (position >= max) { position = max; velocity = Mathf.Min(0f, velocity); }
        }
    }

    /// <summary>Counts a threshold crossing once, then re-arms only below 70 % of the threshold.</summary>
    public struct SwingGate
    {
        bool tripped;
        public bool Tripped => tripped;

        public bool Step(float angle, float threshold)
        {
            if (!tripped && angle > threshold) { tripped = true; return true; }
            if (tripped && angle < threshold * 0.7f) tripped = false;
            return false;
        }
    }

    public static class Placement
    {
        /// <summary>Containers look the same turned 180 degrees, so yaw error folds into 0..90.</summary>
        public static float YawError(float a, float b)
        {
            float d = Mathf.Abs(Mathf.DeltaAngle(a, b));
            return d > 90f ? 180f - d : d;
        }

        public static float CentreError(Vector3 a, Vector3 b) => new Vector2(a.x - b.x, a.z - b.z).magnitude;

        public static bool Valid(Vector3 cargo, float cargoYaw, Vector3 zone, float zoneYaw, float tolerance, float yawTolerance)
            => CentreError(cargo, zone) <= tolerance && YawError(cargoYaw, zoneYaw) <= yawTolerance;
    }
}
