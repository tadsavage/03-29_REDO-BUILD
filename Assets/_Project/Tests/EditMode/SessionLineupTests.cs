using System.Collections.Generic;
using System.IO;
using GameCore.TitleMenu;
using NUnit.Framework;
using UnityEngine;

public class SessionLineupTests
{
    [SetUp]
    public void SetUp()
    {
        SessionLineupTracker.ResetSession();
    }

    [TearDown]
    public void TearDown()
    {
        SessionLineupTracker.ResetSession();
    }

    [Test]
    public void BuildTopLineup_SevenEmployees_ReturnsTopFiveWithMvpLast()
    {
        var input = new List<EmployeeSessionStats>
        {
            new() { employeeGuid = "g1", employeeName = "Alpha",   wqTasksCompleted = 10, underlyingScore = 10 },
            new() { employeeGuid = "g2", employeeName = "Bravo",   wqTasksCompleted = 50, underlyingScore = 50 },
            new() { employeeGuid = "g3", employeeName = "Charlie", wqTasksCompleted = 30, underlyingScore = 30 },
            new() { employeeGuid = "g4", employeeName = "Delta",   wqTasksCompleted = 20, underlyingScore = 20 },
            new() { employeeGuid = "g5", employeeName = "Echo",    wqTasksCompleted = 40, underlyingScore = 40 },
            new() { employeeGuid = "g6", employeeName = "Foxtrot", wqTasksCompleted = 5,  underlyingScore = 5  },
            new() { employeeGuid = "g7", employeeName = "Golf",    wqTasksCompleted = 60, underlyingScore = 60 },
        };

        var lineup = LastSessionLineupData.BuildTopLineup(input, 5);

        Assert.AreEqual(5, lineup.Count);
        Assert.AreEqual("Delta",   lineup[0].employeeName); // #5
        Assert.AreEqual("Charlie", lineup[1].employeeName); // #4
        Assert.AreEqual("Echo",    lineup[2].employeeName); // #3
        Assert.AreEqual("Bravo",   lineup[3].employeeName); // #2
        Assert.AreEqual("Golf",    lineup[4].employeeName); // #1 MVP last
    }

    [Test]
    public void BuildTopLineup_PartialRoster_ReturnsAllWithMvpLast()
    {
        var input = new List<EmployeeSessionStats>
        {
            new() { employeeGuid = "g1", employeeName = "Low",  wqTasksCompleted = 3,  underlyingScore = 3  },
            new() { employeeGuid = "g2", employeeName = "High", wqTasksCompleted = 12, underlyingScore = 12 },
        };

        var lineup = LastSessionLineupData.BuildTopLineup(input, 5);

        Assert.AreEqual(2, lineup.Count);
        Assert.AreEqual("Low",  lineup[0].employeeName);
        Assert.AreEqual("High", lineup[1].employeeName);
    }

    [Test]
    public void BuildTopLineup_TieBreaker_IsDeterministicByNameThenGuid()
    {
        var input = new List<EmployeeSessionStats>
        {
            new() { employeeGuid = "b", employeeName = "Zed",   wqTasksCompleted = 15, underlyingScore = 15 },
            new() { employeeGuid = "a", employeeName = "Aaron", wqTasksCompleted = 15, underlyingScore = 15 },
            new() { employeeGuid = "c", employeeName = "Aaron", wqTasksCompleted = 15, underlyingScore = 15 },
        };

        var lineup = LastSessionLineupData.BuildTopLineup(input, 5);

        Assert.AreEqual(3, lineup.Count);
        // Best-first order: Aaron(a), Aaron(c), Zed(b) -> reversed for reveal order:
        Assert.AreEqual("Zed",   lineup[0].employeeName);
        Assert.AreEqual("c",     lineup[1].employeeGuid);
        Assert.AreEqual("a",     lineup[2].employeeGuid); // MVP
    }

    [Test]
    public void BuildTopLineup_EmptyOrNull_ReturnsEmptyForRatFallback()
    {
        Assert.AreEqual(0, LastSessionLineupData.BuildTopLineup(null).Count);
        Assert.AreEqual(0, LastSessionLineupData.BuildTopLineup(new List<EmployeeSessionStats>()).Count);
    }

    [Test]
    public void SaveData_JsonRoundTrip_PreservesLineup()
    {
        var save = new SaveData
        {
            saveName = "TestShift",
            lastSessionLineup = SessionLineupTracker.CreateDebugSampleLineup(),
        };

        string json = JsonUtility.ToJson(save);
        var loaded = JsonUtility.FromJson<SaveData>(json);

        Assert.IsNotNull(loaded.lastSessionLineup);
        Assert.AreEqual(save.lastSessionLineup.entries.Count, loaded.lastSessionLineup.entries.Count);
        Assert.AreEqual("TUG DUDLEY", loaded.lastSessionLineup.entries[0].employeeName);
        Assert.AreEqual(42, loaded.lastSessionLineup.entries[0].wqTasksCompleted);
    }

    [Test]
    public void SaveData_LegacyJsonMissingLineup_DeserializesSafely()
    {
        string legacyJson = "{\"saveName\":\"OldSave\",\"money\":100000}";
        var loaded = JsonUtility.FromJson<SaveData>(legacyJson);

        Assert.IsNotNull(loaded);
        Assert.IsNotNull(loaded.lastSessionLineup);
        Assert.IsNotNull(loaded.lastSessionLineup.entries);
        Assert.AreEqual(0, loaded.lastSessionLineup.entries.Count);
    }

    private static EmployeeRecord Person(string guid, string name) => new() { employeeGuid = guid, employeeName = name, role = EmployeeRole.ReachTruckOperator, career = new EmployeeCareer() };

    private static List<PodiumPerson> Read(SaveData save)
    {
        string path = Path.Combine(Path.GetTempPath(), $"podium_test_{System.Guid.NewGuid():N}.json");
        try { File.WriteAllText(path, JsonUtility.ToJson(save)); return TitleSaveInfo.ReadPodium(path); }
        finally { if (File.Exists(path)) File.Delete(path); }
    }

    [Test]
    public void ReadPodium_UsesTheSession_AndOnlyPeopleStillOnStaff()
    {
        var save = new SaveData { employeeRecords = new List<EmployeeRecord> { Person("e1", "Still Here"), Person("e3", "Hired Later") } };
        save.lastSessionLineup = new LastSessionLineupData { version = 2, entries = new List<EmployeeSessionStats>
        {
            new() { employeeGuid = "e1", employeeName = "Still Here", wqTasksCompleted = 22, minutes = 300, pallets = 21, work = 25f, notes = new List<EmployeeCareer.CareerEvent> { new() { day = 2, text = "Reached level 3", kind = 1 } } },
            new() { employeeGuid = "e2", employeeName = "Fired Since", wqTasksCompleted = 90, minutes = 300 },
        } };
        var crew = Read(save);
        Assert.AreEqual(2, crew.Count);
        Assert.AreEqual("Still Here", crew[0].rec.employeeName);
        Assert.AreEqual(22, crew[0].jobs); Assert.AreEqual(300, crew[0].minutes); Assert.AreEqual(21, crew[0].pallets); Assert.AreEqual(25f, crew[0].work);
        Assert.AreEqual("Reached level 3", crew[0].notes[0].text);
        Assert.AreEqual(0, crew[1].minutes);
    }

    [Test]
    public void ReadPodium_OldSave_UsesTheDay()
    {
        var r = Person("e1", "Old Timer");
        r.minutesWorkedToday = 200; r.career.tasksToday = 7; r.career.palletsToday = 6;
        r.career.history.Add(new EmployeeCareer.CareerEvent { day = 4, text = "Reached level 2" }); r.career.history.Add(new EmployeeCareer.CareerEvent { day = 1, text = "Hired" });
        var save = new SaveData { employeeRecords = new List<EmployeeRecord> { r } };
        save.time.day = 4;
        save.lastSessionLineup.entries.Add(new EmployeeSessionStats { employeeGuid = "e1", wqTasksCompleted = 99 });   // version 0: jobs only
        var p = Read(save)[0];
        Assert.AreEqual(7, p.jobs); Assert.AreEqual(200, p.minutes); Assert.AreEqual(7f, p.work); Assert.AreEqual(1, p.notes.Count);
    }

    [Test]
    public void ReadPodium_NoSaveOrBroken_IsNobody()
    {
        Assert.AreEqual(0, TitleSaveInfo.ReadPodium(null).Count);
        Assert.AreEqual(0, TitleSaveInfo.ReadPodium("Z:/not/there.json").Count);
        Assert.AreEqual(0, Read(new SaveData()).Count);
    }

    [Test]
    public void ShortSession_KeepsTheOneTheSaveHad()
    {
        var before = SessionLineupTracker.CreateDebugSampleLineup();
        var r = Person("emp-9", "Pat");
        try
        {
            SessionLineupTracker.ResetSession(before);
            for (int i = 0; i < SessionLineupTracker.RealSession - 1; i++) SessionLineupTracker.MinuteWorked(r);
            Assert.AreSame(before, SessionLineupTracker.CaptureForSave());
            SessionLineupTracker.MinuteWorked(r); SessionLineupTracker.Worked(r, 3f); SessionLineupTracker.Moved(r, 2, 0);
            var now = SessionLineupTracker.CaptureForSave();
            Assert.AreNotSame(before, now);
            Assert.AreEqual(2, now.version);
            var e = now.entries.Find(x => x.employeeGuid == "emp-9");
            Assert.AreEqual(60, e.minutes); Assert.AreEqual(3f, e.work); Assert.AreEqual(2, e.pallets);
        }
        finally { SessionLineupTracker.ResetSession(); }
    }

    [Test]
    public void SessionLineupTracker_RecordAndReset_UpdatesCountsProperly()
    {
        SessionLineupTracker.RecordTaskCompletedForGuid("emp-1", "Sam", EmployeeRole.Receiver);
        SessionLineupTracker.RecordTaskCompletedForGuid("emp-1", "Sam", EmployeeRole.Receiver);
        SessionLineupTracker.RecordTaskCompletedForGuid("emp-2", "Jo", EmployeeRole.OrderSelector);

        Assert.AreEqual(2, SessionLineupTracker.GetTaskCount("emp-1"));
        Assert.AreEqual(1, SessionLineupTracker.GetTaskCount("emp-2"));

        var snapshot = SessionLineupTracker.CaptureForSave();
        Assert.GreaterOrEqual(snapshot.entries.Count, 2);

        SessionLineupTracker.ResetSession();
        Assert.AreEqual(0, SessionLineupTracker.GetTaskCount("emp-1"));
        Assert.AreEqual(0, SessionLineupTracker.TrackedCount);
    }
}
