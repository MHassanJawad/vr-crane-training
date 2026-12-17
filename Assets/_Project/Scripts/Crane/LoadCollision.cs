using UnityEngine;

namespace PortCrane
{
    /// <summary>On the spreader and every movable container: turns real impacts into one scored event per obstacle.</summary>
    public class LoadCollision : MonoBehaviour
    {
        const float HardLanding = 1.5f, ObstacleBump = 0.2f;

        void OnCollisionEnter(Collision c)
        {
            var level = Level.Current;
            if (level == null || level.player == null || level.player.Mode != PlayerMode.InCabin) return;
            float speed = c.relativeVelocity.magnitude;
            int layer = c.collider.gameObject.layer;
            bool obstacle = layer == Layers.Obstacle || layer == Layers.Crane;
            if (speed < (obstacle ? ObstacleBump : HardLanding)) return;

            GameBootstrap.Instance.Audio.PlayAt("impact", c.GetContact(0).point, Mathf.Clamp01(speed / 2f));
            if (obstacle) level.score.Report(ScoreEvent.Collision, c.collider.name, "Collision with an obstacle.");
            else level.score.Report(ScoreEvent.Collision, "hard", "Hard landing. Lower more gently.");
        }
    }
}
