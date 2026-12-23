using NUnit.Framework;
using UnityEngine;

public class AmbulanceTests
{
    [Test]
    public void Strobe_DoubleFlash_AndTheLampsNeverFlashTogether()
    {
        int flashes = 0; bool was = false, both = false;
        for (int i = 0; i < 1000; i++)
        {
            float x = i / 1000f;
            bool on = AmbulanceVehicle.Flash(x);
            if (on && !was) flashes++;
            was = on;
            both |= on && AmbulanceVehicle.Flash((x + 0.5f) % 1f);
        }
        Assert.AreEqual(2, flashes);
        Assert.IsFalse(both);
    }

    [Test]
    public void Prefab_HasEverythingThePickupNeeds()
    {
        var p = Resources.Load<GameObject>(AmbulanceService.PrefabPath);
        Assert.IsNotNull(p);
        Assert.IsNotNull(p.GetComponent<EmployeeCar>());
        var v = p.GetComponent<AmbulanceVehicle>();
        Assert.IsNotNull(v.Stretcher);
        Assert.AreEqual(2, v.Paramedics.Length);
        foreach (var m in v.Paramedics) Assert.IsTrue(m.GetComponentInChildren<Animator>(true).isHuman);
        Assert.IsNotNull(p.GetComponentInChildren<AudioSource>(true).clip);
        foreach (var r in p.GetComponentsInChildren<Renderer>(true)) Assert.IsNotNull(r.sharedMaterial, r.name);
    }
}
