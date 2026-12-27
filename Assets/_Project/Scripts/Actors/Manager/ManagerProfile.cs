using System;
using System.Collections.Generic;
using UnityEngine;

public enum ManagerBody { Regular, Skinny, BigBoned }

/// <summary>The player's General Manager: who they are and what they look like. One per player, shared by every save (see <see cref="ManagerProfileStore"/>).
/// Slots use the assembler's own keys (<see cref="ModularAvatarAssembler.EditableOverrideKeys"/>), parts their AOD object names.</summary>
[Serializable]
public class ManagerProfile
{
    public const float MinHeightCm = 152f, MaxHeightCm = 213f;   // 5' 0" to 7' 0"
    public const int MaxName = 28;                               // the New Career name box holds as many

    [Serializable]
    public class Worn
    {
        public string key;
        public string part;         // "" = nothing in this slot
        public int color = -1;      // -1 = as the part was made
    }

    public string name = "";
    public string employeeId = "";
    public string gender = "male";
    public ManagerBody body = ManagerBody.Regular;
    public float heightCm = 178f;
    public int skin = -1;           // -1 = as the parts were made
    public int browColor = -1;
    public List<Worn> worn = new();

    public Worn Get(string key) => worn.Find(w => w.key == key);

    public void Set(string key, string part, int color)
    {
        var w = Get(key);
        if (w == null) worn.Add(w = new Worn { key = key });
        w.part = part ?? "";
        w.color = color;
    }

    public ManagerProfile Copy() => JsonUtility.FromJson<ManagerProfile>(JsonUtility.ToJson(this));

    /// <summary>Puts anything out of range back in range (a hand-edited or older file).</summary>
    public ManagerProfile Clean()
    {
        name = CleanName(name);
        if (string.IsNullOrEmpty(employeeId)) employeeId = NewId(new System.Random());
        if (gender != "female") gender = "male";
        if (!Enum.IsDefined(typeof(ManagerBody), body)) body = ManagerBody.Regular;
        heightCm = float.IsNaN(heightCm) ? 178f : Mathf.Clamp(heightCm, MinHeightCm, MaxHeightCm);
        worn ??= new List<Worn>();
        worn.RemoveAll(w => w == null || string.IsNullOrEmpty(w.key));
        return this;
    }

    public static string CleanName(string typed)
    {
        typed = (typed ?? "").Trim();
        return typed.Length <= MaxName ? typed : typed.Substring(0, MaxName).TrimEnd();
    }

    public static bool IsNameValid(string typed) => CleanName(typed).Length > 0;

    public static string NewId(System.Random rng) => "WHSE-" + rng.Next(100, 1000);

    public static string HeightText(float cm)
    {
        int inches = Mathf.RoundToInt(cm / 2.54f);
        return $"{inches / 12}' {inches % 12}\" / {Mathf.RoundToInt(cm)} cm";
    }
}
