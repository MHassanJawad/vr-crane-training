using UnityEngine;
using UnityEngine.XR.Interaction.Toolkit;
using UnityEngine.XR.Interaction.Toolkit.Interactables;

namespace PortCrane
{
    /// <summary>
    /// Spring-return lever. Grip it in VR and push; hand displacement from the grab point becomes the axis value.
    /// Without a hand on it, it tilts to mirror the current command so desktop players see it move too.
    /// </summary>
    public class CraneLever : XRBaseInteractable
    {
        public Transform stick;
        public bool twoAxis = true;
        public float fullThrow = 0.12f, maxTilt = 25f;

        Vector3 grabPoint;

        public bool Grabbed => isSelected;
        public Vector2 Value { get; private set; }

        protected override void OnSelectEntered(SelectEnterEventArgs args)
        {
            base.OnSelectEntered(args);
            grabPoint = Local(args.interactorObject.transform.position);
            AudioFeedback.Pulse(0.3f, 0.05f);
        }

        protected override void OnSelectExited(SelectExitEventArgs args)
        {
            base.OnSelectExited(args);
            Value = Vector2.zero;
        }

        // Measured in the cabin's frame, so crane travel never reads as lever movement.
        Vector3 Local(Vector3 world) => transform.InverseTransformPoint(world);

        public override void ProcessInteractable(XRInteractionUpdateOrder.UpdatePhase phase)
        {
            base.ProcessInteractable(phase);
            if (phase != XRInteractionUpdateOrder.UpdatePhase.Dynamic) return;
            if (isSelected)
            {
                Vector3 d = Local(interactorsSelecting[0].transform.position) - grabPoint;
                Value = new Vector2(twoAxis ? Shape(d.x) : 0f, Shape(d.z));
            }
            Vector2 v = isSelected ? Value : Mirror();
            stick.localRotation = Quaternion.Slerp(stick.localRotation, Quaternion.Euler(v.y * maxTilt, 0f, -v.x * maxTilt), Time.deltaTime * 12f);
        }

        float Shape(float metres)
        {
            float v = Mathf.Clamp(metres / fullThrow, -1f, 1f);
            return Mathf.Abs(v) < 0.12f ? 0f : v;
        }

        Vector2 Mirror()
        {
            if (Level.Current == null) return Vector2.zero;
            var c = Level.Current.input.Command;
            return twoAxis ? new Vector2(c.trolley, c.gantry) : new Vector2(0f, c.hoist);
        }
    }
}
