#if UNITY_EDITOR
using UnityEditor;
using UnityEngine;

/// <summary>
/// Editor preview toggles for the startup lineup cinematic so both the Top-5/MVP path
/// and the empty-roster rat fallback can be tested immediately in Play Mode.
/// </summary>
public static class LineupCinematicDebugMenu
{
    [MenuItem("Tools/Lineup Cinematic/Mode: Auto (From Latest Save)")]
    private static void SetAuto()
    {
        SessionLineupTracker.DebugMode = LineupCinematicDebugMode.Auto;
        SessionLineupTracker.DebugOverrideLineup = null;
        Debug.Log("[LineupCinematic] Mode set to Auto (reads latest save).");
    }

    [MenuItem("Tools/Lineup Cinematic/Mode: Force Top-5 + MVP Preview")]
    private static void SetForcePopulated()
    {
        SessionLineupTracker.DebugMode = LineupCinematicDebugMode.ForcePopulated;
        SessionLineupTracker.DebugOverrideLineup = SessionLineupTracker.CreateDebugSampleLineup();
        TitleSplash.ResetSessionGate();
        Debug.Log("[LineupCinematic] Mode set to ForcePopulated. Press Play in TitleMenu to preview Top-5 + MVP.");
    }

    [MenuItem("Tools/Lineup Cinematic/Mode: Force Empty-Roster Rat Preview")]
    private static void SetForceEmptyRat()
    {
        SessionLineupTracker.DebugMode = LineupCinematicDebugMode.ForceEmptyRat;
        SessionLineupTracker.DebugOverrideLineup = null;
        TitleSplash.ResetSessionGate();
        Debug.Log("[LineupCinematic] Mode set to ForceEmptyRat. Press Play in TitleMenu to preview the rat fallback.");
    }

    [MenuItem("Tools/Lineup Cinematic/Reset Splash Gate")]
    private static void ResetGate()
    {
        TitleSplash.ResetSessionGate();
        Debug.Log("[LineupCinematic] TitleSplash session gate reset.");
    }
}
#endif
