using System;
using System.Collections.Generic;
using System.IO;
using UnityEngine;

/// <summary>Avatar items the player has earned. Kept per player, across all saves. A mail or popup can listen to <see cref="Unlocked"/>.</summary>
public static class AvatarUnlockManager
{
    public const string VetHelmet = "24_hour_vet_helmet";
    private const string FileName = "avatar_unlocks.json";

    [Serializable] private class Data { public List<string> items = new(); }

    private static Data _data;

    /// <summary>The item that was just unlocked (never raised twice for the same one).</summary>
    public static event Action<string> Unlocked;

    public static bool IsUnlocked(string itemId) => !string.IsNullOrEmpty(itemId) && Loaded.items.Contains(itemId);

    /// <summary>True when this is new to the player.</summary>
    public static bool UnlockAchievementItem(string itemId)
    {
        if (string.IsNullOrEmpty(itemId) || IsUnlocked(itemId)) return false;
        Loaded.items.Add(itemId);
        ManagerProfileStore.Write(FileName, JsonUtility.ToJson(_data, true));
        Unlocked?.Invoke(itemId);
        return true;
    }

    /// <summary>Forgets what is in memory; the file is read again on the next question. Play Mode keeps statics in this project.</summary>
    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
    public static void Reload() => _data = null;

    private static Data Loaded
    {
        get
        {
            if (_data != null) return _data;
            string path = Path.Combine(ManagerProfileStore.Folder, FileName);
            try { if (File.Exists(path)) _data = JsonUtility.FromJson<Data>(File.ReadAllText(path)); }
            catch (Exception e) when (e is ArgumentException || e is IOException) { Debug.LogWarning($"[AvatarUnlocks] Could not read {path}: {e.Message}"); }
            _data ??= new Data();
            _data.items ??= new List<string>();
            return _data;
        }
    }
}
