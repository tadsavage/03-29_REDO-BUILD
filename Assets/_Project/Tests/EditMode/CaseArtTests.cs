using System.Collections.Generic;
using System.Linq;
using GameCore.Gameplay.Cases;
using GameCore.Inventory;
using NUnit.Framework;
using UnityEngine;

public class CaseArtTests
{
    private static SkuData[] Items => Resources.LoadAll<SkuData>("Resource_SOs/SKUs");

    [Test]
    public void AboutSixInTenItemsAreTan()
    {
        var items = Items;
        float share = items.Count(s => CaseLook.For(s.ItemNumber, s.ItemDescription, s.CaseWeight).IsTan) / (float)items.Length;
        Assert.That(share, Is.InRange(.52f, .70f));
    }

    [Test]
    public void SameItemAlwaysLooksTheSame_AndItemsDiffer()
    {
        var a = CaseLook.For(304759, "Cereal", 5f); var b = CaseLook.For(304759, "Cereal", 5f);
        Assert.AreEqual(a.Board, b.Board); Assert.AreEqual(a.Tape, b.Tape); Assert.AreEqual(a.SideLayout, b.SideLayout);
        var kinds = new HashSet<string>(Items.Select(s => CaseLook.For(s.ItemNumber, "", 1f)).Select(l => $"{l.Board}{l.Tape}{l.SideLayout}{l.EndLayout}"));
        Assert.Greater(kinds.Count, 40);
    }

    [Test]
    public void PlayerColoursAreKept()
    {
        var look = CaseLook.ForPlayer(123456, "My Thing", 3f, Color.gray, Color.cyan);
        Assert.AreEqual(Color.gray, look.Board); Assert.AreEqual(Color.cyan, look.Tape);
    }

    [Test]
    public void EveryItemsCaseIsOneMeshWithOneMaterial_StandingOnItsOrigin()
    {
        var shared = Resources.Load<Material>(CaseModel.MaterialPath);
        var fresh = Resources.Load<Material>(CaseModel.MaterialPath + "Fresh");      // every commodity but grocery
        Assert.IsNotNull(shared); Assert.IsNotNull(fresh);
        foreach (var s in Items)
        {
            var sheet = s.Commodity == Commodity.Grocery ? shared : fresh;
            Assert.IsNotNull(s.Prefab, s.name);
            var all = s.Prefab.GetComponentsInChildren<Renderer>(true);
            Assert.AreEqual(1, all.Length, s.name);
            Assert.AreEqual(1, all[0].sharedMaterials.Length, s.name);
            Assert.IsTrue(all[0].sharedMaterial == sheet || all[0].sharedMaterial.name.EndsWith("_Own"), s.name);
            var mesh = s.Prefab.GetComponent<MeshFilter>().sharedMesh;
            Assert.IsTrue(mesh.isReadable, s.name + ": PalletLoadBatcher needs a readable mesh");
            Assert.AreEqual(0f, mesh.bounds.min.y, .0005f, s.name);
        }
    }

    [Test]
    public void MeshIsExactlyAsBigAsAsked_AndFacesOutward()
    {
        var size = new Vector3(.3f, .2f, .4f); var r = new Rect(0, 0, 1, 1);
        var mesh = CaseModel.BuildMesh(size, r, r, r);
        Assert.Less((mesh.bounds.size - size).magnitude, .00001f);
        var v = mesh.vertices; var t = mesh.triangles; var n = mesh.normals; var middle = mesh.bounds.center;
        Assert.AreEqual(44 * 3, t.Length);
        for (int i = 0; i < t.Length; i += 3)
        {
            var cross = Vector3.Cross(v[t[i + 1]] - v[t[i]], v[t[i + 2]] - v[t[i]]);
            Assert.Greater(Vector3.Dot(cross, (v[t[i]] + v[t[i + 1]] + v[t[i + 2]]) / 3f - middle), 0f);
        }
        for (int i = 0; i < v.Length; i++) Assert.Greater(Vector3.Dot(n[i], v[i] - middle), 0f);
        Object.DestroyImmediate(mesh);
    }

    [Test]
    public void CaseWithoutPictureOrNameStillPaints()
    {
        var kit = CaseStamps.Load(); Assert.IsNotNull(kit);
        foreach (var size in new[] { new Vector3(.3f, .2f, .4f), new Vector3(.05f, .03f, .04f), new Vector3(.6f, .7f, .2f) })
        {
            var tex = CaseModel.PaintOwn(CaseLook.For(1, null, 0f), null, kit, size, 300f, out var x, out var z, out var top);
            Assert.Greater(tex.width * tex.height, 0);
            foreach (var r in new[] { x, z, top }) Assert.IsTrue(r.xMin >= 0 && r.yMin >= 0 && r.xMax <= 1 && r.yMax <= 1);
            Object.DestroyImmediate(tex);
        }
    }
}
