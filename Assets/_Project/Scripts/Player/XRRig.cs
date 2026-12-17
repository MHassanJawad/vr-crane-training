using System.Collections;
using Unity.XR.CoreUtils;
using UnityEngine;
using UnityEngine.XR.Interaction.Toolkit.Locomotion.Teleportation;
using UnityEngine.XR.Interaction.Toolkit.Locomotion.Turning;

namespace PortCrane
{
    /// <summary>Tracked rig: teleport arc on the right stick, 30-degree snap turn, seated calibration. Never writes the head pose.</summary>
    public class XRRig : PlayerRig
    {
        public XROrigin origin;
        public Camera cam;
        public Transform rightHand, wristAnchor;
        public TeleportationProvider teleport;
        public SnapTurnProvider snapTurn;
        public LineRenderer arc;
        public Transform reticle;
        public Color validColor = new Color(0.3f, 0.9f, 0.5f), invalidColor = new Color(0.95f, 0.3f, 0.25f);

        const float StandingEyeHeight = 1.65f;
        Transform seat;
        bool aiming;
        Vector3? destination;
        readonly Vector3[] points = new Vector3[30];

        public override Camera Cam => cam;

        public override void PlaceOnGround(Vector3 position, float yaw)
        {
            seat = null;
            transform.SetParent(null, true);
            AlignOnGround(position, yaw);
            if (isActiveAndEnabled) StartCoroutine(AlignWhenTracked(position, yaw));
        }

        void AlignOnGround(Vector3 position, float yaw)
        {
            transform.SetPositionAndRotation(position, Quaternion.identity);
            origin.MatchOriginUpCameraForward(Vector3.up, Quaternion.Euler(0f, yaw, 0f) * Vector3.forward);
            Vector3 head = cam.transform.position;
            transform.position += new Vector3(position.x - head.x, 0f, position.z - head.z);
        }

        // Head tracking can start a few frames after the scene does.
        IEnumerator AlignWhenTracked(Vector3 position, float yaw)
        {
            float limit = Time.unscaledTime + 1.5f;
            if (cam.transform.localPosition != Vector3.zero) yield break;
            while (cam.transform.localPosition == Vector3.zero && Time.unscaledTime < limit) yield return null;
            if (seat == null) AlignOnGround(position, yaw);
        }

        public override void Sit(Transform seatAnchor)
        {
            seat = seatAnchor;
            transform.SetParent(seat, false);
            transform.localPosition = Vector3.zero;
            transform.localRotation = Quaternion.identity;
            origin.MatchOriginUpCameraForward(seat.up, seat.forward);
            origin.MoveCameraToWorldLocation(seat.position);
        }

        /// <summary>Seated: put the eyes back on the seat anchor. On foot: lift a seated player to standing eye height.</summary>
        public override void Recenter()
        {
            if (seat != null) { Sit(seat); return; }
            var s = GameBootstrap.Settings;
            s.seatedOffset = Mathf.Clamp(StandingEyeHeight - cam.transform.localPosition.y, 0f, 1f);
            GameBootstrap.Instance.Progress.SaveSettings();
        }

        void Update()
        {
            var offset = origin.CameraFloorOffsetObject.transform;
            float want = GameBootstrap.Settings.seatedOffset;
            if (!Mathf.Approximately(offset.localPosition.y, want))
            {
                offset.localPosition = new Vector3(0f, want, 0f);
                if (seat != null) Sit(seat);
            }

            var L = Level.Current;
            bool walking = L != null && L.player.Mode == PlayerMode.OnFoot && !L.ui.ModalOpen;
            snapTurn.enabled = walking;
            float stick = walking ? L.input.TeleportStick.y : 0f;
            if (stick > 0.6f) aiming = true;
            if (aiming && stick < 0.3f)
            {
                aiming = false;
                if (walking && destination.HasValue) StartCoroutine(Teleport(destination.Value));
            }
            DrawArc(aiming);
        }

        IEnumerator Teleport(Vector3 p)
        {
            yield return ScreenFader.Current.Fade(1f, 0.1f);
            teleport.QueueTeleportRequest(new TeleportRequest { destinationPosition = p, matchOrientation = UnityEngine.XR.Interaction.Toolkit.Locomotion.Teleportation.MatchOrientation.None });
            yield return null;
            yield return null;
            yield return ScreenFader.Current.Fade(0f, 0.15f);
        }

        void DrawArc(bool on)
        {
            arc.enabled = on;
            destination = null;
            int n = 0;
            if (on)
            {
                Vector3 p = rightHand.position, v = rightHand.forward * 9f;
                points[n++] = p;
                while (n < points.Length)
                {
                    Vector3 next = p + v * 0.06f;
                    v += Vector3.down * (9.81f * 0.06f);
                    if (Physics.Linecast(p, next, out var hit, Layers.SolidMask, QueryTriggerInteraction.Ignore))
                    {
                        points[n++] = hit.point;
                        if (TeleportRules.IsValid(hit)) destination = hit.point;
                        break;
                    }
                    points[n++] = p = next;
                }
                arc.positionCount = n;
                arc.SetPositions(points);
                arc.startColor = arc.endColor = destination.HasValue ? validColor : invalidColor;
            }
            reticle.gameObject.SetActive(destination.HasValue);
            if (destination.HasValue) reticle.SetPositionAndRotation(destination.Value + Vector3.up * 0.02f, Quaternion.identity);
        }
    }
}
