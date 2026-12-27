using System.Collections.Generic;
using GameCore.Persistence;
using NUnit.Framework;
using UnityEngine;

public class DoubledPalletTests
{
    private static OutboundPalletSnapshot P(float z, int cases, string who = "a", float y = 0f)
    {
        var s = new OutboundPalletSnapshot { orderId = "o", carrierEmployeeGuid = who, carrierLocalPosition = new Vector3(0f, y, z) };
        for (int i = 0; i < cases; i++) s.caseLocalPositions.Add(Vector3.zero);
        return s;
    }

    private static string Left(params OutboundPalletSnapshot[] all)
    {
        var list = new List<OutboundPalletSnapshot>(all);
        string kept = "";
        for (int i = 0; i < list.Count; i++) if (!OutboundPalletPersistence.IsDoubledEmpty(list[i], list)) kept += i;
        return kept;
    }

    [Test] public void AFullAndAnEmptySideBySideBothStay() => Assert.AreEqual("01", Left(P(-0.95f, 27), P(-2f, 0)));
    [Test] public void TwoEmptiesInOneSpotKeepOne() => Assert.AreEqual("01", Left(P(-0.95f, 27), P(-2f, 0), P(-2f, 0, y: 0.25f)));
    [Test] public void TheOneWithCasesStays() => Assert.AreEqual("1", Left(P(-2f, 0), P(-2f, 5)));
    [Test] public void NeverLosesCases() => Assert.AreEqual("01", Left(P(-2f, 5), P(-2f, 5)));
    [Test] public void OtherJacksDoNotCount() => Assert.AreEqual("01", Left(P(-2f, 0, "a"), P(-2f, 0, "b")));
    [Test] public void NotOnAJackIsLeftAlone() => Assert.AreEqual("01", Left(P(-2f, 0, ""), P(-2f, 0, "")));
}
