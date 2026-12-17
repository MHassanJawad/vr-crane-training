using System;
using UnityEngine;

namespace PortCrane
{
    [CreateAssetMenu(menuName = "Port Crane/Level Config")]
    public class LevelConfig : ScriptableObject
    {
        public int levelIndex = 1;
        public string displayName = "Basic Training";
        public string sceneName = "Level01_Basic";
        [TextArea(4, 12)] public string briefing;
        public HintMode hints = HintMode.Full;
        public float placementTolerance = 0.75f;
        public float yawTolerance = 5f;
        public float swingWarning = 15f;
        public int passScore = 70;
        public Transfer[] transfers;

        [Header("Wind (acceleration, m/s^2)")]
        public bool wind;
        public Vector3 windDirection = Vector3.right;
        public float windMean = 0.12f, windGust = 0.12f;
        public int windSeed = 7;

        [Serializable] public struct Transfer { public string cargoId, zoneId; }
    }
}
