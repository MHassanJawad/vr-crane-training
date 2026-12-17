using UnityEngine;

namespace PortCrane
{
    /// <summary>Motor hum that follows crane speed, muffled when a wall stands between it and the listener.</summary>
    public class CraneAudio : MonoBehaviour
    {
        public AudioSource motor;
        public AudioLowPassFilter muffle;
        float nextCheck;

        void Update()
        {
            var L = Level.Current;
            float effort = Mathf.Clamp01(L.crane.TravelSpeed / 2f + Mathf.Abs(L.crane.hoist.Velocity) * 0.6f);
            motor.volume = Mathf.MoveTowards(motor.volume, effort * 0.6f, Time.deltaTime);
            motor.pitch = 0.7f + 0.5f * effort;

            if (Time.time < nextCheck) return;
            nextCheck = Time.time + 0.25f;
            bool blocked = L.player.Mode == PlayerMode.OnFoot && Physics.Linecast(motor.transform.position,
                L.player.Rig.Cam.transform.position, 1 << Layers.Obstacle, QueryTriggerInteraction.Ignore);
            muffle.cutoffFrequency = blocked ? 900f : 22000f;
        }
    }
}
