using NUnit.Framework;
using UnityEngine;

namespace GameCore.Tests
{
    public class SameFloorTests
    {
        [Test]
        public void SmallStepsInHeight_DoNotCount()
        {
            Assert.AreEqual(5f, SameFloor.Distance(new Vector3(0f, 1f, 0f), new Vector3(3f, 1.2f, 4f)), 0.0001f);
            Assert.AreEqual(new Vector3(-3f, 0f, -4f), SameFloor.Gap(new Vector3(0f, 1f, 0f), new Vector3(3f, 1.2f, 4f)));
        }

        [Test]
        public void UnderTheChair_IsNotAtTheChair()
        {
            var below = new Vector3(0f, 1.1f, 0f); var above = new Vector3(0f, 5.75f, 0f);
            Assert.AreEqual(float.MaxValue, SameFloor.Distance(below, above));
            Assert.Greater(SameFloor.Gap(below, above).magnitude, 100f);
        }

        [Test]
        public void NobodySeesThroughTheFloor()
        {
            var a = new GameObject("a"); var b = new GameObject("b");
            try
            {
                var one = a.AddComponent<EmployeeIdentity>(); var two = b.AddComponent<EmployeeIdentity>();
                a.transform.position = new Vector3(5000f, 1.11f, 0f); b.transform.position = new Vector3(5002f, 1.11f, 0f);
                Assert.IsTrue(HrService.Sees(one, two, 10f));
                b.transform.position = new Vector3(5002f, 5.75f, 0f);
                Assert.IsFalse(HrService.Sees(one, two, 10f));
            }
            finally { Object.DestroyImmediate(a); Object.DestroyImmediate(b); }
        }

        [Test]
        public void OldMess_IsOnTheGroundFloor() => Assert.AreEqual(0, JsonUtility.FromJson<Mess>("{\"id\":3,\"x\":4,\"y\":5}").level);
    }
}
