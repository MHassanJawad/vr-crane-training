using System;
using System.Collections;
using UnityEngine;

namespace PortCrane
{
    /// <summary>Chooses the one live rig and owns the on-foot / cabin transitions.</summary>
    [DefaultExecutionOrder(-60)]
    public class PlayerModeController : MonoBehaviour
    {
        public PlayerRig desktopRig, xrRig;
        public Transform spawn, seat, exitPoint;
        public CabinAccess access;

        public PlayerRig Rig { get; private set; }
        public PlayerMode Mode { get; private set; } = PlayerMode.OnFoot;
        public event Action<PlayerMode> ModeChanged;

        static Level L => Level.Current;

        void Awake()
        {
            Rig = GameBootstrap.IsXR ? xrRig : desktopRig;
            (GameBootstrap.IsXR ? desktopRig : xrRig).gameObject.SetActive(false);
            Rig.gameObject.SetActive(true);
        }

        void Start()
        {
            Rig.PlaceOnGround(spawn.position, spawn.eulerAngles.y);
            if (L != null) L.input.Exit += RequestExit;
        }

        public bool CanEnter(out string reason)
        {
            reason = null;
            if (Mode != PlayerMode.OnFoot) reason = "Already in the cabin.";
            else if (L.tasks.State == TaskState.Briefing) reason = "Finish the briefing first.";
            else if (!L.crane.Stationary) reason = "The crane is moving.";
            return reason == null;
        }

        public bool CanExit(out string reason)
        {
            reason = null;
            if (Mode != PlayerMode.InCabin) reason = "Not in the cabin.";
            else if (L.spreader.Attached != null) reason = "Cannot exit: a container is still attached.";
            else if (!L.crane.Stationary) reason = "Cannot exit: the crane is still moving.";
            else if (!L.crane.InPark) reason = "Cannot exit: drive back to the park area first.";
            else if (!TeleportRules.IsClear(exitPoint.position)) reason = "Cannot exit: the ground exit is blocked.";
            return reason == null;
        }

        public void RequestEnter()
        {
            if (CanEnter(out string reason)) StartCoroutine(Transition(true));
            else L.ui.Toast(reason, ToastKind.Warning);
        }

        public void RequestExit()
        {
            if (CanExit(out string reason)) StartCoroutine(Transition(false));
            else L.ui.Toast(reason, ToastKind.Warning);
        }

        IEnumerator Transition(bool entering)
        {
            SetMode(entering ? PlayerMode.Entering : PlayerMode.Exiting);
            yield return ScreenFader.Current.Fade(1f, 0.35f);
            if (entering) Rig.Sit(seat);
            else Rig.PlaceOnGround(exitPoint.position, exitPoint.eulerAngles.y);
            SetMode(entering ? PlayerMode.InCabin : PlayerMode.OnFoot);
            yield return ScreenFader.Current.Fade(0f, 0.35f);
        }

        void SetMode(PlayerMode m)
        {
            Mode = m;
            L.input.SetMode(m);
            ModeChanged?.Invoke(m);
        }
    }
}
