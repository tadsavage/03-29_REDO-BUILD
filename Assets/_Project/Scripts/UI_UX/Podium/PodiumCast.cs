using System;
using System.Collections.Generic;
using UnityEngine;

/// <summary>The one-piece staff models (guards, supervisors, office), copied from the EmployeeSpawner in Main.unity by Tools > Podium > Build Stage: the title menu
/// has no spawner to ask. Whoever is not in here wears the modular avatar.</summary>
public class PodiumCast : ScriptableObject
{
    public const string Path = "Podium/PodiumCast";

    [Serializable] public class Entry { public EmployeeRole role; public bool female; public GameObject[] models; }
    public List<Entry> entries = new();
    public RuntimeAnimatorController idle;

    /// <summary>The person from a save, standing at the origin, or null when there are no parts.</summary>
    public GameObject Build(EmployeeRecord r)
    {
        bool female = r.gender == EmployeeGender.Female;
        int seed = ModularAvatarAssembler.StableSeed(r.employeeGuid);
        var e = entries.Find(x => x.role == r.role && x.female == female);
        GameObject body = null;
        if (e != null && e.models.Length > 0)
        {
            var model = e.models[((seed % e.models.Length) + e.models.Length) % e.models.Length];     // the same pick as in the game
            if (model != null) { body = Instantiate(model); EmployeeSpawner.StripForeignLocomotion(body); }
        }
        if (body == null)
        {
            var lib = ModularAvatarAssembler.LoadLibrary();
            if (lib == null) return null;
            body = ModularAvatarAssembler.Build(lib, female ? "female" : "male", new System.Random(seed), r.role, r.AvatarOverridesDict(), out _);
        }
        if (body == null) return null;
        body.name = r.employeeName;
        body.transform.SetPositionAndRotation(Vector3.zero, Quaternion.identity);
        body.transform.localScale = Vector3.one;
        foreach (var s in body.GetComponentsInChildren<SkinnedMeshRenderer>(true)) s.updateWhenOffscreen = true;
        AvatarAppearanceController.Animate(body, idle);
        return body;
    }
}
