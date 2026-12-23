using System.Collections.Generic;
using System.Globalization;
using UnityEngine;

namespace GameCore.Hud
{
    /// <summary>
    /// The last four items the player actually placed, newest first (Mr Savage, 2026-12-23), for the dock's quick-pick quad.
    /// Kept as <c>ObjDataSO.id</c> in PlayerPrefs, so it carries over between sessions. Only the player's own build tool
    /// records here (BuildState); HAL's placements, loads and undo / redo do not.
    /// </summary>
    public static class RecentBuilds
    {
        public const int Count = 4;
        private const string Pref = "BuildCatalog.Recent";

        private static List<int> _ids;

        /// <summary>Goes up on every change, so the HUD can redraw without subscribing to a static event.</summary>
        public static int Version { get; private set; }

        public static IReadOnlyList<int> Ids => _ids ??= Parse(PlayerPrefs.GetString(Pref, ""));

        public static void Record(ObjDataSO item)
        {
            if (item == null) return;
            _ = Ids;   // load before changing
            Add(_ids, item.id);
            PlayerPrefs.SetString(Pref, string.Join(",", _ids));
            Version++;
        }

        /// <summary>Puts <paramref name="id"/> at the front; an id already listed moves there, the fifth falls off.</summary>
        public static void Add(List<int> ids, int id)
        {
            ids.Remove(id);
            ids.Insert(0, id);
            if (ids.Count > Count) ids.RemoveRange(Count, ids.Count - Count);
        }

        /// <summary>Reads the saved "12,5,33" text; anything that is not a number, and repeats, are skipped.</summary>
        public static List<int> Parse(string text)
        {
            var ids = new List<int>(Count);
            if (string.IsNullOrEmpty(text)) return ids;
            foreach (var part in text.Split(','))
            {
                if (ids.Count == Count) break;
                if (int.TryParse(part, NumberStyles.Integer, CultureInfo.InvariantCulture, out int id) && !ids.Contains(id)) ids.Add(id);
            }
            return ids;
        }

        // No domain reload on entering Play: read PlayerPrefs afresh each session.
        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        private static void ResetForNewSession() => _ids = null;
    }
}
