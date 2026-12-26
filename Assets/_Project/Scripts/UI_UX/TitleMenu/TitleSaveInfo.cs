using System;
using System.Collections.Generic;
using System.IO;
using System.Text.RegularExpressions;
using System.Threading.Tasks;
using UnityEngine;

namespace GameCore.TitleMenu
{
    /// <summary>
    /// One loadable save as the title screen sees it: the quicksave (F5/F9) or a numbered slot (the save window shows
    /// slot index + 1). The in-game clock (day / hour / minute) is read from the save's "time" block on a worker thread,
    /// because save files are 1-4 MB.
    /// </summary>
    public sealed class TitleSaveEntry
    {
        public int SlotIndex;           // -1 = quicksave
        public string Name;
        public string DataPath;
        public string ThumbPath;
        public DateTime SavedAt;
        public long Ticks;
        public bool IsHal;              // a HAL 9000 / bot save (not the player's own)

        public int Day = -1, Hour, Minute;
        public long Money = long.MinValue;   // cash in the save (long.MinValue = unknown)
        public int Difficulty = -1;          // 0 Clerk, 1 Supervisor, 2 Manager (-1 = unknown)
        public Task<long[]> TimeTask;
        public bool HasMoney => Money != long.MinValue;

        public bool IsQuicksave => SlotIndex < 0;
        public bool HasClock => Day > 0;

        /// <summary>"Day 14 · 4:45 PM", or "" while the clock is still being read.</summary>
        public string ClockText
        {
            get
            {
                if (!HasClock) return "";
                int h12 = Hour % 12; if (h12 == 0) h12 = 12;
                return $"{GameWeek.Label(Day)} · {h12}:{Minute:00} {(Hour < 12 ? "AM" : "PM")}";
            }
        }

        public string SlotLabel => IsQuicksave ? "QUICKSAVE" : $"SLOT {SlotIndex + 1}";

        /// <summary>Copies the worker thread's result once it is done. Returns true the frame it lands.</summary>
        public bool PollClock()
        {
            if (TimeTask == null || !TimeTask.IsCompleted) return false;
            var r = TimeTask.Status == TaskStatus.RanToCompletion ? TimeTask.Result : null;
            TimeTask = null;
            if (r == null) return false;
            Hour = (int)r[0]; Minute = (int)r[1]; Day = (int)r[2];
            if (r[3] != long.MinValue) Money = r[3];
            Difficulty = (int)r[4];
            return true;
        }
    }

    public static class TitleSaveInfo
    {
        [Serializable] private class MetaFile { public MetaSlot[] slots; }
        [Serializable] private class MetaSlot
        {
            public int slotIndex;
            public string saveName;
            public string timestamp;
            public long timestampTicks;
            public string thumbnailFileName;
            public string gameDataFileName;
        }

        private static readonly Regex TimeBlock = new Regex(
            "\"time\"\\s*:\\s*\\{\\s*\"hour\"\\s*:\\s*(\\d+)\\s*,\\s*\"minute\"\\s*:\\s*(\\d+)\\s*,\\s*\"day\"\\s*:\\s*(\\d+)",
            RegexOptions.Compiled);

        /// <summary>Every save the old main menu could load: the quicksave plus each numbered slot with a data file.</summary>
        public static List<TitleSaveEntry> Scan()
        {
            var list = new List<TitleSaveEntry>();
            string dir = SaveSystem.SaveFolder;
            if (string.IsNullOrEmpty(dir) || !Directory.Exists(dir)) return list;

            string quick = Path.Combine(dir, "quicksave.json");
            if (File.Exists(quick))
            {
                var t = File.GetLastWriteTime(quick);
                list.Add(Make(-1, "Quicksave", quick, Path.Combine(dir, "quicksave_thumb.png"), t, t.Ticks));
            }

            string metaPath = Path.Combine(dir, "metadata.json");
            MetaFile meta = null;
            try { if (File.Exists(metaPath)) meta = JsonUtility.FromJson<MetaFile>(File.ReadAllText(metaPath)); }
            catch (Exception e) { Debug.LogWarning($"[TitleMenu] Could not read save metadata: {e.Message}"); }

            if (meta?.slots != null)
            {
                for (int i = 0; i < meta.slots.Length; i++)
                {
                    var md = meta.slots[i];
                    if (md == null || string.IsNullOrEmpty(md.gameDataFileName)) continue;
                    string data = Path.Combine(dir, md.gameDataFileName);
                    if (!File.Exists(data)) continue;
                    DateTime when = md.timestampTicks > 0 ? new DateTime(md.timestampTicks) : File.GetLastWriteTime(data);
                    string thumb = string.IsNullOrEmpty(md.thumbnailFileName) ? null : Path.Combine(dir, md.thumbnailFileName);
                    string name = string.IsNullOrEmpty(md.saveName) ? $"Slot {i + 1}" : md.saveName;
                    list.Add(Make(i, name, data, thumb, when, when.Ticks));
                }
            }
            else
            {
                for (int i = 0; i < 8; i++)
                {
                    string data = Path.Combine(dir, $"slot_{i}_data.json");
                    if (!File.Exists(data)) continue;
                    var t = File.GetLastWriteTime(data);
                    list.Add(Make(i, $"Slot {i + 1}", data, Path.Combine(dir, $"slot_{i}_thumb.png"), t, t.Ticks));
                }
            }
            return list;
        }

        private static TitleSaveEntry Make(int slot, string name, string data, string thumb, DateTime when, long ticks)
        {
            var e = new TitleSaveEntry
            {
                SlotIndex = slot, Name = name, DataPath = data, ThumbPath = thumb, SavedAt = when, Ticks = ticks,
                IsHal = name.StartsWith("HAL", StringComparison.OrdinalIgnoreCase)
                        || name.StartsWith("bot_", StringComparison.OrdinalIgnoreCase),
            };
            string path = data;
            e.TimeTask = Task.Run(() => ReadClock(path));
            return e;
        }

        private static readonly Regex MoneyField = new Regex("\"money\"\\s*:\\s*(-?\\d+)", RegexOptions.Compiled);
        private static readonly Regex DifficultyField = new Regex("\"difficulty\"\\s*:\\s*(\\d+)", RegexOptions.Compiled);

        /// <summary>{ hour, minute, day, money (long.MinValue = none), difficulty (-1 = none) } or null.</summary>
        private static long[] ReadClock(string path)
        {
            try
            {
                string text = File.ReadAllText(path);
                var m = TimeBlock.Match(text);
                if (!m.Success) return null;
                var money = MoneyField.Match(text);
                var diff = DifficultyField.Match(text);
                return new[]
                {
                    long.Parse(m.Groups[1].Value), long.Parse(m.Groups[2].Value), long.Parse(m.Groups[3].Value),
                    money.Success && long.TryParse(money.Groups[1].Value, out var cash) ? cash : long.MinValue,
                    diff.Success ? long.Parse(diff.Groups[1].Value) : -1L,
                };
            }
            catch { return null; }
        }

        /// <summary>The newest save that is the player's own (HAL / bot saves are skipped), or null.</summary>
        public static TitleSaveEntry Newest(List<TitleSaveEntry> all)
        {
            TitleSaveEntry best = null;
            foreach (var e in all)
                if (!e.IsHal && (best == null || e.Ticks > best.Ticks)) best = e;
            return best;
        }

        [Serializable]
        private class LineupOnlySave
        {
            public LastSessionLineupData lastSessionLineup;
            public List<EmployeeRecord> employeeRecords;
        }

        /// <summary>
        /// Reads only the <c>lastSessionLineup</c> block (falling back to <c>employeeRecords</c> for
        /// legacy saves written before lineup tracking existed) so the startup cinematic can display
        /// the top 5 performers and MVP without loading the game scene.
        /// Returns an empty <see cref="LastSessionLineupData"/> if missing, corrupt, or no save exists.
        /// </summary>
        public static LastSessionLineupData ReadLineup(string dataPath)
        {
            if (string.IsNullOrEmpty(dataPath) || !File.Exists(dataPath))
                return new LastSessionLineupData();
            try
            {
                string text = File.ReadAllText(dataPath);
                var parsed = JsonUtility.FromJson<LineupOnlySave>(text);
                if (parsed?.lastSessionLineup != null && parsed.lastSessionLineup.entries != null && parsed.lastSessionLineup.entries.Count > 0)
                    return parsed.lastSessionLineup;

                if (parsed?.employeeRecords != null && parsed.employeeRecords.Count > 0)
                {
                    var fallback = new LastSessionLineupData();
                    for (int i = 0; i < parsed.employeeRecords.Count; i++)
                    {
                        var r = parsed.employeeRecords[i];
                        if (r == null || string.IsNullOrEmpty(r.employeeGuid)) continue;
                        fallback.entries.Add(new EmployeeSessionStats
                        {
                            employeeGuid = r.employeeGuid,
                            employeeName = string.IsNullOrEmpty(r.employeeName) ? "WAREHOUSE PRO" : r.employeeName,
                            role = r.role,
                            wqTasksCompleted = r.career != null ? r.career.tasksToday : 0,
                            underlyingScore = r.career != null ? r.career.tasksToday : 0,
                        });
                    }
                    return fallback;
                }
            }
            catch (Exception e)
            {
                Debug.LogWarning($"[TitleMenu] Could not read lineup from save: {e.Message}");
            }
            return new LastSessionLineupData();
        }
    }
}
