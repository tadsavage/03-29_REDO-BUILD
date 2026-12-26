using System;
using System.Collections.Generic;
using GameCore.Labor;
using UnityEngine;

/// <summary>
/// Per-employee performance snapshot for the pro-sports startup lineup cinematic.
/// Currently ranks by <see cref="wqTasksCompleted"/>; additional metrics can contribute
/// through <see cref="SessionLineupTracker.ComputeUnderlyingScore"/> without changing the save schema.
/// </summary>
[Serializable]
public class EmployeeSessionStats
{
    public string employeeGuid;
    public string employeeName;
    public EmployeeRole role;
    public int wqTasksCompleted;
    public float underlyingScore;

    public EmployeeSessionStats Clone() => new EmployeeSessionStats
    {
        employeeGuid = employeeGuid,
        employeeName = employeeName,
        role = role,
        wqTasksCompleted = wqTasksCompleted,
        underlyingScore = underlyingScore,
    };
}

/// <summary>
/// Saved at the end of a play session (and on every save) inside <see cref="SaveData.lastSessionLineup"/>
/// so the TitleMenu startup cinematic can load and showcase the top 5 performers without loading the game scene.
/// </summary>
[Serializable]
public class LastSessionLineupData
{
    public List<EmployeeSessionStats> entries = new();
    public long sessionTimestampTicks;

    public bool HasPerformers => entries != null && entries.Count > 0;

    /// <summary>
    /// Selects up to <paramref name="maxCount"/> performers ranked best-first (score desc, WQ tasks desc,
    /// name asc, guid asc), then reverses the slice so the intro reveals #5 -> #4 -> #3 -> #2 -> MVP last.
    /// Returns an empty list when no performers exist (triggering the empty-roster rat fallback).
    /// </summary>
    public static List<EmployeeSessionStats> BuildTopLineup(IList<EmployeeSessionStats> source, int maxCount = 5)
    {
        var result = new List<EmployeeSessionStats>();
        if (source == null || source.Count == 0 || maxCount <= 0)
            return result;

        var sorted = new List<EmployeeSessionStats>(source.Count);
        for (int i = 0; i < source.Count; i++)
        {
            if (source[i] != null)
                sorted.Add(source[i].Clone());
        }

        if (sorted.Count == 0)
            return result;

        sorted.Sort(CompareBestFirst);

        int take = Mathf.Min(maxCount, sorted.Count);
        for (int i = take - 1; i >= 0; i--)
            result.Add(sorted[i]);

        return result;
    }

    public static int CompareBestFirst(EmployeeSessionStats a, EmployeeSessionStats b)
    {
        int scoreCmp = b.underlyingScore.CompareTo(a.underlyingScore);
        if (scoreCmp != 0) return scoreCmp;

        int taskCmp = b.wqTasksCompleted.CompareTo(a.wqTasksCompleted);
        if (taskCmp != 0) return taskCmp;

        int nameCmp = string.Compare(a.employeeName ?? "", b.employeeName ?? "", StringComparison.OrdinalIgnoreCase);
        if (nameCmp != 0) return nameCmp;

        return string.Compare(a.employeeGuid ?? "", b.employeeGuid ?? "", StringComparison.Ordinal);
    }

    public List<EmployeeSessionStats> GetTopLineup(int maxCount = 5) => BuildTopLineup(entries, maxCount);
}

public enum LineupCinematicDebugMode
{
    Auto = 0,
    ForcePopulated = 1,
    ForceEmptyRat = 2,
}

/// <summary>
/// Tracks per-employee Work Queue completions during the active play session and produces
/// <see cref="LastSessionLineupData"/> snapshots for <see cref="SaveData"/>.
/// Domain-Reload-safe (resets statics and re-hooks <see cref="WorkQueueSystem.OnTaskCompleted"/>).
/// </summary>
public static class SessionLineupTracker
{
    private static readonly Dictionary<string, EmployeeSessionStats> s_sessionStats = new();

    /// <summary>Optional debug override so both the Top-5/MVP path and the empty-roster rat path can be previewed.</summary>
    public static LineupCinematicDebugMode DebugMode = LineupCinematicDebugMode.Auto;

    /// <summary>Optional override lineup used during testing/previews when non-null.</summary>
    public static LastSessionLineupData DebugOverrideLineup;

    public static int TrackedCount => s_sessionStats.Count;

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
    private static void Init()
    {
        // Domain Reload is off in Play entry: clear stale session tallies and unhook before re-hooking.
        s_sessionStats.Clear();
#if !UNITY_EDITOR
        DebugMode = LineupCinematicDebugMode.Auto;
        DebugOverrideLineup = null;
#endif

        WorkQueueSystem.OnTaskCompleted -= OnTaskCompleted;
        WorkQueueSystem.OnTaskCompleted += OnTaskCompleted;
    }

    /// <summary>Clears tallies for a new play session (call after loading a save or starting a new game).</summary>
    public static void ResetSession()
    {
        s_sessionStats.Clear();
    }

    /// <summary>
    /// Extensible scoring formula for ranking performers and selecting the MVP.
    /// Currently 1 point per completed Work Queue task.
    /// </summary>
    public static float ComputeUnderlyingScore(EmployeeSessionStats stats)
    {
        if (stats == null) return 0f;
        return stats.wqTasksCompleted;
    }

    public static void RecordTaskCompletedForGuid(string employeeGuid, string employeeName = null, EmployeeRole role = EmployeeRole.OrderSelector)
    {
        if (string.IsNullOrEmpty(employeeGuid)) return;

        if (!s_sessionStats.TryGetValue(employeeGuid, out var entry))
        {
            entry = new EmployeeSessionStats
            {
                employeeGuid = employeeGuid,
                employeeName = string.IsNullOrEmpty(employeeName) ? "WAREHOUSE PRO" : employeeName,
                role = role,
                wqTasksCompleted = 0,
            };
            s_sessionStats[employeeGuid] = entry;
        }
        else
        {
            if (!string.IsNullOrEmpty(employeeName))
                entry.employeeName = employeeName;
            entry.role = role;
        }

        entry.wqTasksCompleted++;
        entry.underlyingScore = ComputeUnderlyingScore(entry);
    }

    public static int GetTaskCount(string employeeGuid)
    {
        if (string.IsNullOrEmpty(employeeGuid)) return 0;
        return s_sessionStats.TryGetValue(employeeGuid, out var entry) ? entry.wqTasksCompleted : 0;
    }

    /// <summary>
    /// Builds a save-ready lineup snapshot combining active roster members and session task tallies.
    /// If the warehouse has zero employees and zero completions, returns an empty lineup so the
    /// startup cinematic triggers the empty-roster rat scene.
    /// </summary>
    public static LastSessionLineupData CaptureForSave()
    {
        var snapshot = new LastSessionLineupData
        {
            sessionTimestampTicks = DateTime.Now.Ticks,
        };

        var merged = new Dictionary<string, EmployeeSessionStats>(s_sessionStats.Count);
        foreach (var kvp in s_sessionStats)
        {
            if (kvp.Value == null) continue;
            var clone = kvp.Value.Clone();
            clone.underlyingScore = ComputeUnderlyingScore(clone);
            merged[kvp.Key] = clone;
        }

        if (EmployeeRegistry.Instance != null)
        {
            var all = EmployeeRegistry.Instance.All;
            if (all != null)
            {
                foreach (var emp in all)
                {
                    var rec = emp != null ? emp.Record : null;
                    if (rec == null || string.IsNullOrEmpty(rec.employeeGuid)) continue;

                    if (merged.TryGetValue(rec.employeeGuid, out var existing))
                    {
                        if (!string.IsNullOrEmpty(rec.employeeName))
                            existing.employeeName = rec.employeeName;
                        existing.role = rec.role;
                        existing.underlyingScore = ComputeUnderlyingScore(existing);
                    }
                    else
                    {
                        var added = new EmployeeSessionStats
                        {
                            employeeGuid = rec.employeeGuid,
                            employeeName = string.IsNullOrEmpty(rec.employeeName) ? "WAREHOUSE PRO" : rec.employeeName,
                            role = rec.role,
                            wqTasksCompleted = 0,
                        };
                        added.underlyingScore = ComputeUnderlyingScore(added);
                        merged[rec.employeeGuid] = added;
                    }
                }
            }
        }

        snapshot.entries.AddRange(merged.Values);
        snapshot.entries.Sort(LastSessionLineupData.CompareBestFirst);
        return snapshot;
    }

    /// <summary>Sample top-5 roster for Editor preview / debug testing.</summary>
    public static LastSessionLineupData CreateDebugSampleLineup()
    {
        return new LastSessionLineupData
        {
            sessionTimestampTicks = DateTime.Now.Ticks,
            entries = new List<EmployeeSessionStats>
            {
                new() { employeeGuid = "dbg-1", employeeName = "TUG DUDLEY",      role = EmployeeRole.DockStockerOperator, wqTasksCompleted = 42, underlyingScore = 42 },
                new() { employeeGuid = "dbg-2", employeeName = "MARGE 'PALLET'",  role = EmployeeRole.ReachTruckOperator,  wqTasksCompleted = 35, underlyingScore = 35 },
                new() { employeeGuid = "dbg-3", employeeName = "GARY FORK",       role = EmployeeRole.OrderSelector,       wqTasksCompleted = 29, underlyingScore = 29 },
                new() { employeeGuid = "dbg-4", employeeName = "LENA STACKS",     role = EmployeeRole.Receiver,            wqTasksCompleted = 24, underlyingScore = 24 },
                new() { employeeGuid = "dbg-5", employeeName = "RICKY TAPE",      role = EmployeeRole.Sanitation,          wqTasksCompleted = 18, underlyingScore = 18 },
                new() { employeeGuid = "dbg-6", employeeName = "BENCH WARMER",    role = EmployeeRole.OrderSelector,       wqTasksCompleted = 9,  underlyingScore = 9  },
            }
        };
    }

    private static void OnTaskCompleted(WorkTask task)
    {
        if (task == null || string.IsNullOrEmpty(task.AssignedToEmployeeGuid)) return;

        string name = null;
        EmployeeRole role = EmployeeRole.OrderSelector;

        if (EmployeeRegistry.Instance != null)
        {
            var emp = EmployeeRegistry.Instance.GetByGuid(task.AssignedToEmployeeGuid);
            if (emp != null && emp.Record != null)
            {
                name = emp.Record.employeeName;
                role = emp.Record.role;
            }
        }

        RecordTaskCompletedForGuid(task.AssignedToEmployeeGuid, name, role);
    }
}
