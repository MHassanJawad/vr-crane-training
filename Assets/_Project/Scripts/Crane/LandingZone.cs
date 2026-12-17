using UnityEngine;

namespace PortCrane
{
    /// <summary>A painted destination. Credits its cargo once, after release, support, accuracy and a steady dwell.</summary>
    public class LandingZone : MonoBehaviour
    {
        public string id, cargoId;
        public Renderer[] outline;
        public Material doneMaterial;

        const float DwellRequired = 0.5f;
        float dwell;

        public bool Filled { get; private set; }

        public static bool Accepts(string wanted, CargoContainer c, bool supported, Vector3 zone, float zoneYaw, LevelConfig cfg) =>
            c.id == wanted && !c.AttachedToSpreader && c.WasMoved && supported &&
            c.body.linearVelocity.magnitude < 0.05f &&
            Placement.Valid(c.body.position, c.body.rotation.eulerAngles.y, zone, zoneYaw, cfg.placementTolerance, cfg.yawTolerance);

        void FixedUpdate()
        {
            if (Filled) return;
            var level = Level.Current;
            var cargo = level.Cargo(cargoId);
            bool ok = cargo != null && !cargo.AttachedToSpreader && cargo.WasMoved &&
                      Accepts(cargoId, cargo, cargo.IsSupported(), transform.position, transform.eulerAngles.y, level.config);
            dwell = ok ? dwell + Time.fixedDeltaTime : 0f;
            if (dwell < DwellRequired) return;

            Filled = true;
            cargo.Credited = true;
            cargo.body.isKinematic = true;
            foreach (var r in outline) r.sharedMaterial = doneMaterial;
            level.tasks.OnTransferCompleted(this, cargo, Placement.CentreError(cargo.body.position, transform.position));
        }
    }
}
