using UnityEngine;
using UnityEngine.XR.Interaction.Toolkit.Interactables;

namespace PortCrane
{
    /// <summary>Anything the player can use. Desktop reaches it by crosshair, VR by controller ray or direct touch.</summary>
    public abstract class Interactable : MonoBehaviour
    {
        public float range = 4f;

        public abstract string Prompt { get; }
        public virtual bool Available => true;
        protected abstract void OnUse();

        protected virtual void Start()
        {
            if (!GameBootstrap.IsXR) return;
            var x = gameObject.AddComponent<XRSimpleInteractable>();
            x.selectEntered.AddListener(_ => Use());
        }

        public bool InRange
        {
            get
            {
                var rig = Level.Current != null && Level.Current.player != null ? Level.Current.player.Rig : null;
                return rig != null && Vector3.Distance(rig.Cam.transform.position, transform.position) <= range + 1f;
            }
        }

        public void Use()
        {
            if (Available && InRange && !Level.Current.ui.ModalOpen) OnUse();
        }
    }
}
