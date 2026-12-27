using System;
using System.IO;
using UnityEngine;

/// <summary>Reads and writes the one General Manager of this player, in a file beside the saves.</summary>
public static class ManagerProfileStore
{
    public const string FileName = "manager_profile.json";

    /// <summary>Tests point this at a folder of their own.</summary>
    public static string FolderOverride;

    /// <summary>After a save, with the new look.</summary>
    public static event Action<ManagerProfile> Saved;

    public static string Folder => FolderOverride ?? SaveSystem.SaveFolder;
    private static string FilePath => Path.Combine(Folder, FileName);

    public static bool Exists => Load() != null;

    /// <summary>The saved manager, or null when there is none. A damaged file is set aside as .broken, so the player can make a new manager.</summary>
    public static ManagerProfile Load()
    {
        string path = FilePath;
        if (!File.Exists(path)) return null;
        try
        {
            var p = JsonUtility.FromJson<ManagerProfile>(File.ReadAllText(path));
            if (p != null && ManagerProfile.IsNameValid(p.name)) return p.Clean();
        }
        catch (ArgumentException) { }
        catch (IOException e)
        {
            Debug.LogWarning($"[ManagerProfile] Could not read {path}: {e.Message}");
            return null;   // perhaps only locked for a moment: leave it where it is
        }
        File.Copy(path, path + ".broken", true);
        File.Delete(path);
        Debug.LogWarning($"[ManagerProfile] {path} was damaged; kept as {FileName}.broken.");
        return null;
    }

    public static void Save(ManagerProfile profile)
    {
        profile.Clean();
        Write(FileName, JsonUtility.ToJson(profile, true));
        Saved?.Invoke(profile);
    }

    /// <summary>Written beside the target first, so a crash in the middle never leaves half a file.</summary>
    internal static void Write(string fileName, string json)
    {
        Directory.CreateDirectory(Folder);
        string path = Path.Combine(Folder, fileName), temp = path + ".tmp";
        File.WriteAllText(temp, json);
        if (File.Exists(path)) File.Replace(temp, path, null);
        else File.Move(temp, path);
    }
}
