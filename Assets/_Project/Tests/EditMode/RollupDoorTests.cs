using NUnit.Framework;
using UnityEngine;
using UnityEngine.AI;

/// <summary>The door frame's NavMesh block must stay put when the panel rolls up.</summary>
public class RollupDoorTests
{
    private GameObject _door;
    private Transform _panel;

    [SetUp] public void Setup()
    {
        _door = new GameObject("door");
        _door.transform.SetPositionAndRotation(new Vector3(3f, 1f, 7f), Quaternion.Euler(0f, 90f, 0f));
        _panel = new GameObject("panel").transform;
        _panel.SetParent(_door.transform, false);
        var o = _panel.gameObject.AddComponent<NavMeshObstacle>();
        o.shape = NavMeshObstacleShape.Box;
        o.center = new Vector3(-2.5f, 0f, 0f);
        o.size = new Vector3(2f, 0.5f, 0.5f);
        o.carving = true;
    }

    [TearDown] public void Teardown() => Object.DestroyImmediate(_door);

    [Test] public void BlockStaysWithTheFrame_WhenThePanelMoves()
    {
        var before = _panel.TransformPoint(new Vector3(-2.5f, 0f, 0f));
        var still = RollupDoorController.PinObstacle(_panel);
        _panel.localPosition += Vector3.up * 3.8f;
        Assert.IsFalse(_panel.GetComponent<NavMeshObstacle>().enabled);
        Assert.IsTrue(still.carving);
        Assert.AreEqual(new Vector3(2f, 0.5f, 0.5f), still.size);
        Assert.Less(Vector3.Distance(before, still.transform.TransformPoint(still.center)), 0.001f);
    }

    [Test] public void SecondControllerOnTheSamePanel_AddsNothing()
    {
        RollupDoorController.PinObstacle(_panel);
        Assert.IsNull(RollupDoorController.PinObstacle(_panel));
        Assert.AreEqual(2, _door.transform.childCount);
    }
}
