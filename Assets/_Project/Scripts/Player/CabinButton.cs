using UnityEngine;

namespace PortCrane
{
    /// <summary>Physical cabin buttons: crosshair click on desktop, controller touch or ray in VR.</summary>
    public class CabinButton : Interactable
    {
        public enum Kind { LockRelease, EmergencyStop, ResetStop, Exit }

        public Kind kind;
        public Transform cap;

        float pressed;
        Vector3 rest;

        static Level L => Level.Current;

        public override string Prompt =>
            kind == Kind.LockRelease ? (L.spreader.Attached != null ? "Release container" : "Lock container") :
            kind == Kind.EmergencyStop ? "Emergency stop" :
            kind == Kind.ResetStop ? "Reset emergency stop" : "Exit cabin";

        public override bool Available => L.player.Mode == PlayerMode.InCabin;

        protected override void Start()
        {
            base.Start();
            rest = cap.localPosition;
        }

        protected override void OnUse()
        {
            pressed = 1f;
            GameBootstrap.Instance.Audio.Play("click");
            switch (kind)
            {
                case Kind.LockRelease: L.safety.ToggleLock(); break;
                case Kind.EmergencyStop: L.safety.EmergencyStop(); break;
                case Kind.ResetStop: L.safety.ResetStop(); break;
                case Kind.Exit: L.player.RequestExit(); break;
            }
        }

        void Update()
        {
            pressed = Mathf.MoveTowards(pressed, 0f, Time.deltaTime * 4f);
            cap.localPosition = rest + Vector3.down * (0.015f * pressed);
        }
    }
}
