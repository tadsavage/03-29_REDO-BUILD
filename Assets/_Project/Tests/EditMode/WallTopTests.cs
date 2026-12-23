using System.Collections.Generic;
using NUnit.Framework;
using UnityEngine;

public class WallTopTests
{
    [Test] public void HiddenParts_DoNotCountAsTheTopOfTheWall()
    {
        var wall = GameObject.CreatePrimitive(PrimitiveType.Cube);          // top at 0.5
        var marker = GameObject.CreatePrimitive(PrimitiveType.Sphere);      // sticks out above, invisible (TruckPivot)
        try
        {
            marker.transform.SetParent(wall.transform);
            marker.transform.position = Vector3.up * 2f;
            var renderers = new List<Renderer>(wall.GetComponentsInChildren<Renderer>(true));
            Assert.AreEqual(2.5f, WallVisibilityManager.VisibleTopY(renderers, 0f), 0.001f);
            marker.GetComponent<Renderer>().enabled = false;
            Assert.AreEqual(0.5f, WallVisibilityManager.VisibleTopY(renderers, 0f), 0.001f);
        }
        finally { Object.DestroyImmediate(wall); }
    }

    [Test] public void NothingVisible_UsesTheFallback() =>
        Assert.AreEqual(3f, WallVisibilityManager.VisibleTopY(new List<Renderer>(), 3f));
}
