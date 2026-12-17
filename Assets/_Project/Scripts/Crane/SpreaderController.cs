using System;
using UnityEngine;

namespace PortCrane
{
    /// <summary>Validates and performs container lock and release. Cargo is held by a FixedJoint, never by parenting.</summary>
    public class SpreaderController : MonoBehaviour
    {
        public Rigidbody body;
        public BoxCollider box;
        public float topOffset = 0.725f;
        public float maxHorizontal = 0.25f, maxVertical = 0.2f, maxYaw = 5f, maxRelativeSpeed = 0.35f;

        FixedJoint joint;
        CargoContainer ignoring;

        public CargoContainer Attached { get; private set; }
        public Vector3 TopPoint => body.position + body.rotation * new Vector3(0f, topOffset, 0f);
        public Vector3 BottomPoint => body.position + body.rotation * new Vector3(0f, -box.size.y * 0.5f, 0f);
        public float Height => BottomPoint.y;
        public event Action<CargoContainer, bool> LockChanged;

        public bool Supported => Attached != null && Attached.IsSupported();

        public bool TryLock(out string reason)
        {
            reason = null;
            if (Attached != null) { reason = "A container is already attached."; return false; }
            if (!Level.Current.safety.CanLift(out reason)) return false;

            CargoContainer best = null;
            float bestDistance = 2.5f;
            foreach (var c in Level.Current.cargos)
            {
                float d = Placement.CentreError(BottomPoint, c.AttachPoint);
                if (d < bestDistance) { bestDistance = d; best = c; }
            }
            if (best == null) { reason = "No assigned container under the spreader."; return false; }
            if (best.Credited) { reason = "Container " + best.id + " is already delivered."; return false; }
            if (bestDistance > maxHorizontal) { reason = $"Not centred: {bestDistance:0.00} m off (limit {maxHorizontal:0.00} m)."; return false; }
            float gap = Mathf.Abs(BottomPoint.y - best.AttachPoint.y);
            if (gap > maxVertical) { reason = $"Lower the spreader onto the container: {gap:0.0} m gap."; return false; }
            float yaw = Placement.YawError(body.rotation.eulerAngles.y, best.body.rotation.eulerAngles.y);
            if (yaw > maxYaw) { reason = $"Spreader and container are not parallel: {yaw:0}° apart."; return false; }
            if ((body.linearVelocity - best.body.linearVelocity).magnitude > maxRelativeSpeed) { reason = "Let the spreader settle first."; return false; }

            RestoreCollision();
            ignoring = best;
            Physics.IgnoreCollision(box, best.box, true);
            best.body.isKinematic = false;
            best.OnAttached();
            joint = gameObject.AddComponent<FixedJoint>();
            joint.connectedBody = best.body;
            joint.enableCollision = false;
            Attached = best;
            LockChanged?.Invoke(best, true);
            return true;
        }

        public bool TryRelease(out string reason)
        {
            reason = null;
            if (Attached == null) { reason = "Nothing is attached."; return false; }
            if (!Attached.IsSupported())
            {
                reason = "Unsafe release: the container is not resting on the ground.";
                Level.Current.score.Report(ScoreEvent.UnsafeRelease, "release", null);
                return false;
            }
            if (Attached.body.linearVelocity.magnitude > 0.2f || Attached.body.angularVelocity.magnitude > 0.2f)
            {
                reason = "Wait for the load to stop moving.";
                return false;
            }
            var c = Attached;
            Destroy(joint);
            joint = null;
            Attached = null;
            c.OnReleased();
            LockChanged?.Invoke(c, false);
            return true;
        }

        void FixedUpdate()
        {
            if (Attached == null && ignoring != null &&
                (BottomPoint.y - ignoring.AttachPoint.y > 0.1f || Placement.CentreError(BottomPoint, ignoring.AttachPoint) > 8f))
                RestoreCollision();
        }

        void RestoreCollision()
        {
            if (ignoring == null) return;
            Physics.IgnoreCollision(box, ignoring.box, false);
            ignoring = null;
        }
    }
}
