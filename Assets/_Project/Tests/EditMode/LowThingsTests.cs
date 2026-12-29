using NUnit.Framework;
using UnityEngine;

public class LowThingsTests
{
    [TestCase("Racking", true)]
    [TestCase("Walls", true)]
    [TestCase("Barrier", true)]
    [TestCase("Grounds", false)]
    [TestCase("Vehicles", false)]
    [TestCase("Inventory", false)]
    public void WhatPeopleCanHitTheirHeadsOn(string category, bool counts)
    {
        var data = ScriptableObject.CreateInstance<ObjDataSO>();
        data.category = category;
        Assert.AreEqual(counts, LowThings.Counts(data));
        data.isFloor = true;
        Assert.IsFalse(LowThings.Counts(data), "a floor is under people");
        Object.DestroyImmediate(data);
    }

    [Test]
    public void TheCrewAndEveryVisitorHaveTheDuck()
    {
        foreach (var path in new[] { "Actors/EmployeeSystem/EmployeeSpawner.cs", "Actors/EmployeeSystem/AmbulanceService.cs", "Actors/GuardController.cs", "Actors/BettyBehavior.cs",
                     "Gameplay/Fire/FireVisit.cs", "Gameplay/Pests/ExterminatorVisit.cs", "Gameplay/Vending/VendingDelivery.cs", "Gameplay/Sanitation/CleanupService.cs" })
            StringAssert.Contains("DuckUnder.Attach(", System.IO.File.ReadAllText(Application.dataPath + "/_Project/Scripts/" + path), path);
    }
}
