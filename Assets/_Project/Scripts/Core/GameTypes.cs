using System;
using System.Collections.Generic;

namespace PortCrane
{
    public static class Layers
    {
        public const int Ground = 8, Load = 9, Obstacle = 10, Player = 11, Crane = 12;
        public const int GroundMask = 1 << Ground;
        public const int SolidMask = (1 << Ground) | (1 << Obstacle) | (1 << Load) | (1 << Crane);
    }

    public enum TaskState { Briefing, PreInspection, Ready, CabinOperation, Parking, FinalInspection, Results }
    public enum PlayerMode { OnFoot, Entering, InCabin, Exiting }
    public enum HintMode { Full, Limited, Minimal }
    public enum ToastKind { Info, Success, Warning }
    public enum ScoreEvent { Collision, Swing, UnsafeRelease, MissedInspection, RestrictedZone }

    /// <summary>Normalised operator command; every axis is -1..1. Hoist positive = up.</summary>
    public struct CraneCommand
    {
        public float gantry, trolley, hoist;
        public bool IsNeutral => Math.Abs(gantry) < 0.05f && Math.Abs(trolley) < 0.05f && Math.Abs(hoist) < 0.05f;
    }

    [Serializable]
    public class ResultData
    {
        public int level, score;
        public bool passed, complete;
        public float timeSeconds, maxSwing;
        public int collisions, swingEvents, unsafeReleases, missedInspections, restrictedEntries;
        public int inspectionsDone, hazardsReported, placementPenalty;
        public List<float> placementErrors = new List<float>();
        public List<string> feedback = new List<string>();
    }
}
