using UnityEngine;

namespace PortCrane
{
    /// <summary>Per-scene registry wired by the generator. Reloading the scene resets every reference.</summary>
    [DefaultExecutionOrder(-100)]
    public class Level : MonoBehaviour
    {
        public static Level Current { get; private set; }

        public LevelConfig config;
        public InputRouter input;
        public CraneController crane;
        public SpreaderController spreader;
        public PlayerModeController player;
        public InspectionManager inspections;
        public TaskManager tasks;
        public ScoreManager score;
        public SafetyManager safety;
        public UIController ui;
        public WindController wind;
        public CargoContainer[] cargos;
        public LandingZone[] zones;

        void Awake() => Current = this;

        void OnDestroy()
        {
            if (Current == this) Current = null;
        }

        public CargoContainer Cargo(string id) => System.Array.Find(cargos, c => c.id == id);
        public LandingZone Zone(string id) => System.Array.Find(zones, z => z.id == id);
    }
}
