using UnityEngine;

namespace PortCrane
{
    public class DesktopRig : PlayerRig
    {
        public Camera cam;
        public CharacterController body;
        public float walkSpeed = 4f, eyeHeight = 1.65f;

        float yaw, pitch, fall;
        Transform seat;

        public override Camera Cam => cam;
        public Interactable Focus { get; private set; }

        static Level L => Level.Current;

        void Start()
        {
            if (L == null) { SetCursor(false); return; }
            L.input.Interact += UseFocus;
            L.input.Inspect += UseFocus;
        }

        void OnDisable() => SetCursor(false);

        static void SetCursor(bool locked)
        {
            Cursor.lockState = locked ? CursorLockMode.Locked : CursorLockMode.None;
            Cursor.visible = !locked;
        }

        public override void PlaceOnGround(Vector3 position, float newYaw)
        {
            seat = null;
            transform.SetParent(null, true);
            body.enabled = false;
            transform.SetPositionAndRotation(position, Quaternion.Euler(0f, newYaw, 0f));
            cam.transform.localPosition = new Vector3(0f, eyeHeight, 0f);
            yaw = newYaw;
            pitch = fall = 0f;
            body.enabled = true;
        }

        public override void Sit(Transform seatAnchor)
        {
            body.enabled = false;
            seat = seatAnchor;
            transform.SetParent(seat, false);
            transform.localPosition = Vector3.zero;
            transform.localRotation = Quaternion.identity;
            cam.transform.localPosition = Vector3.zero;
            LookAt(L.spreader.transform.position);
            pitch = Mathf.Min(pitch, 62f); // towards the work area, with the controls still in view
        }

        /// <summary>Autopilot aims the view when taking screenshots.</summary>
        public void LookAt(Vector3 world)
        {
            Vector3 d = Quaternion.Inverse(seat != null ? seat.rotation : Quaternion.identity) * (world - cam.transform.position);
            yaw = Mathf.Atan2(d.x, d.z) * Mathf.Rad2Deg;
            pitch = -Mathf.Atan2(d.y, new Vector2(d.x, d.z).magnitude) * Mathf.Rad2Deg;
        }

        void UseFocus()
        {
            if (Focus != null) Focus.Use();
        }

        void Update()
        {
            if (L == null) return;
            bool free = !L.ui.ModalOpen && !GameBootstrap.Instance.Loading;
            SetCursor(free && !Application.isBatchMode && !SafetyManager.IgnoreFocus);
            Focus = null;
            if (!free) return;

            Vector2 look = L.input.Look * (0.08f * GameBootstrap.Settings.mouseSensitivity);
            yaw += look.x;
            pitch = Mathf.Clamp(pitch - look.y, -80f, 85f);
            cam.transform.localRotation = Quaternion.Euler(pitch, seat != null ? yaw : 0f, 0f);

            if (seat == null && body.enabled)
            {
                transform.rotation = Quaternion.Euler(0f, yaw, 0f);
                Vector2 m = Vector2.ClampMagnitude(L.input.Move, 1f);
                fall = body.isGrounded ? -1f : fall - 9.81f * Time.deltaTime;
                body.Move((transform.TransformDirection(new Vector3(m.x, 0f, m.y)) * walkSpeed + Vector3.up * fall) * Time.deltaTime);
            }

            if (Physics.Raycast(cam.transform.position, cam.transform.forward, out var hit, 8f, ~(1 << Layers.Player), QueryTriggerInteraction.Collide))
            {
                var i = hit.collider.GetComponentInParent<Interactable>();
                if (i != null && i.Available && i.InRange) Focus = i;
            }
        }
    }
}
