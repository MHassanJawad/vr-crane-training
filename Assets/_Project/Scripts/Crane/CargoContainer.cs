using UnityEngine;

namespace PortCrane
{
    /// <summary>A container the level asks the trainee to move. Kinematic while parked, dynamic while handled.</summary>
    public class CargoContainer : MonoBehaviour
    {
        public string id;
        public Rigidbody body;
        public BoxCollider box;

        Vector3 startPosition;
        Quaternion startRotation;
        float stillFor;

        public bool AttachedToSpreader { get; private set; }
        public bool Credited { get; set; }
        public bool WasMoved { get; private set; }
        public bool Settled => !AttachedToSpreader && body.isKinematic;
        public Vector3 AttachPoint => body.position + body.rotation * new Vector3(0f, box.size.y * 0.5f, 0f);

        void Awake()
        {
            startPosition = transform.position;
            startRotation = transform.rotation;
        }

        public void OnAttached() { AttachedToSpreader = true; WasMoved = true; stillFor = 0f; }

        public void OnReleased() { AttachedToSpreader = false; stillFor = 0f; }

        /// <summary>Returns an abandoned container to where it started, so an attempt can never get stuck.</summary>
        public bool Recover()
        {
            if (AttachedToSpreader || Credited || !WasMoved) return false;
            body.isKinematic = true;
            transform.SetPositionAndRotation(startPosition, startRotation);
            body.position = startPosition;
            body.rotation = startRotation;
            WasMoved = false;
            return true;
        }

        /// <summary>Real downward rays from the corners and centre; trigger overlap alone never counts as support.</summary>
        public bool IsSupported()
        {
            int hits = 0;
            Vector3 half = box.size * 0.5f;
            for (int i = 0; i < 5; i++)
            {
                Vector3 local = i == 4 ? Vector3.zero : new Vector3((i & 1) == 0 ? -1 : 1, 0, (i & 2) == 0 ? -1 : 1);
                Vector3 p = body.position + body.rotation * new Vector3(local.x * (half.x - 0.15f), -half.y + 0.2f, local.z * (half.z - 0.15f));
                // The ray starts inside our own collider, which Unity raycasts ignore.
                if (Physics.Raycast(p, Vector3.down, out var h, 0.32f, (1 << Layers.Ground) | (1 << Layers.Obstacle), QueryTriggerInteraction.Ignore)
                    && h.normal.y > 0.9f) hits++;
            }
            return hits >= 3;
        }

        void FixedUpdate()
        {
            if (AttachedToSpreader || body.isKinematic) return;
            bool still = body.linearVelocity.sqrMagnitude < 0.0025f && body.angularVelocity.sqrMagnitude < 0.0025f && IsSupported();
            stillFor = still ? stillFor + Time.fixedDeltaTime : 0f;
            if (stillFor > 0.4f) body.isKinematic = true;
        }
    }
}
