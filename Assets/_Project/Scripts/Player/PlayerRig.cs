using UnityEngine;

namespace PortCrane
{
    /// <summary>What the game needs from a player body, desktop or VR.</summary>
    public abstract class PlayerRig : MonoBehaviour
    {
        public abstract Camera Cam { get; }
        /// <summary>Stand the player on the ground, facing yaw.</summary>
        public abstract void PlaceOnGround(Vector3 position, float yaw);
        /// <summary>Sit the player so the eyes are at the seat anchor, riding with it.</summary>
        public abstract void Sit(Transform seat);
        /// <summary>Re-align the current pose (VR recenter / seated calibration).</summary>
        public virtual void Recenter() { }
    }
}
