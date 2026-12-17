using System;
using UnityEngine;
using UnityEngine.InputSystem;

namespace PortCrane
{
    /// <summary>
    /// The only reader of player input. Publishes one crane command plus edge-triggered events and
    /// forces every axis back to neutral whenever mode, pause, focus or tracking changes.
    /// </summary>
    [DefaultExecutionOrder(-50)]
    public class InputRouter : MonoBehaviour
    {
        public InputActionAsset actions;

        public event Action Interact, Inspect, Lock, Exit, EmergencyStop, ResetStop, Tablet, Pause;

        public CraneCommand Command { get; private set; }
        public Vector2 Move { get; private set; }
        public Vector2 Look { get; private set; }
        /// <summary>Raw right stick, for VR teleport aiming.</summary>
        public Vector2 TeleportStick { get; private set; }

        /// <summary>Physical levers. A grabbed lever replaces the matching stick axis; the two are never summed.</summary>
        public CraneLever travelLever, hoistLever;

        /// <summary>Autopilot and tests drive the crane through the same path as a player.</summary>
        [NonSerialized] public CraneCommand? external;

        InputActionMap onFoot, cabin, ui;
        InputAction move, look, teleport, travel, hoist, fine;
        bool uiOpen, awaitingNeutral;
        PlayerMode mode;

        void Awake()
        {
            actions = Instantiate(actions); // private copy: enabling maps must not leak between scenes
            onFoot = actions.FindActionMap("OnFoot", true);
            cabin = actions.FindActionMap("Cabin", true);
            ui = actions.FindActionMap("UI", true);
            move = onFoot["Move"]; look = ui["Look"]; teleport = onFoot["Teleport"];
            travel = cabin["Travel"]; hoist = cabin["Hoist"]; fine = cabin["Fine"];
            onFoot["Interact"].performed += _ => Interact?.Invoke();
            cabin["Interact"].performed += _ => Interact?.Invoke();
            onFoot["Inspect"].performed += _ => Inspect?.Invoke();
            cabin["Lock"].performed += _ => Lock?.Invoke();
            cabin["Exit"].performed += _ => Exit?.Invoke();
            cabin["EmergencyStop"].performed += _ => EmergencyStop?.Invoke();
            cabin["ResetStop"].performed += _ => ResetStop?.Invoke();
            ui["Tablet"].performed += _ => Tablet?.Invoke();
            ui["Pause"].performed += _ => Pause?.Invoke();
        }

        void OnEnable() => Apply();

        void OnDisable() => actions.Disable();

        void OnDestroy() => Destroy(actions);

        public void SetMode(PlayerMode m) { mode = m; Apply(); }

        public void SetUIOpen(bool open) { uiOpen = open; Apply(); }

        /// <summary>Drops any held command; the operator must centre the controls before motion resumes.</summary>
        public void Neutralize()
        {
            Command = default;
            Move = Look = TeleportStick = Vector2.zero;
            awaitingNeutral = true;
        }

        void Apply()
        {
            Toggle(onFoot, mode == PlayerMode.OnFoot && !uiOpen);
            Toggle(cabin, mode == PlayerMode.InCabin && !uiOpen);
            Toggle(ui, true);
            Neutralize();
        }

        static void Toggle(InputActionMap map, bool on)
        {
            if (on) map.Enable(); else map.Disable();
        }

        void Update()
        {
            Look = uiOpen ? Vector2.zero : look.ReadValue<Vector2>();
            Move = move.ReadValue<Vector2>();
            TeleportStick = teleport.ReadValue<Vector2>();

            Vector2 t = travelLever != null && travelLever.Grabbed ? travelLever.Value : Dead(travel.ReadValue<Vector2>());
            float h = hoistLever != null && hoistLever.Grabbed ? hoistLever.Value.y : Dead(hoist.ReadValue<float>());
            if (fine.IsPressed()) { t *= 0.3f; h *= 0.3f; }

            var c = new CraneCommand { trolley = t.x, gantry = t.y, hoist = h };
            if (external.HasValue) c = external.Value;
            if (awaitingNeutral && c.IsNeutral) awaitingNeutral = false;
            Command = mode == PlayerMode.InCabin && !uiOpen && !awaitingNeutral ? c : default;
        }

        static float Dead(float v) => Mathf.Abs(v) < 0.15f ? 0f : v;
        static Vector2 Dead(Vector2 v) => new Vector2(Dead(v.x), Dead(v.y));
    }
}
