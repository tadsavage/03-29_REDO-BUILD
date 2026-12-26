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

    [Test]
    public void TitleSaveInfo_ReadLineup_ReadsSavedLineupFromFile()
    {
        string path = Path.Combine(Path.GetTempPath(), $"lineup_test_{System.Guid.NewGuid():N}.json");
        try
        {
            var save = new SaveData
            {
                lastSessionLineup = new LastSessionLineupData
                {
                    entries = new List<EmployeeSessionStats>
                    {
                        new() { employeeGuid = "e1", employeeName = "MVP Worker", role = EmployeeRole.OrderSelector, wqTasksCompleted = 22, underlyingScore = 22 },
                    }
                }
            };
            File.WriteAllText(path, JsonUtility.ToJson(save));

            var read = TitleSaveInfo.ReadLineup(path);
            Assert.IsTrue(read.HasPerformers);
            Assert.AreEqual(1, read.entries.Count);
            Assert.AreEqual("MVP Worker", read.entries[0].employeeName);
            Assert.AreEqual(22, read.entries[0].wqTasksCompleted);
        }
        finally
        {
            if (File.Exists(path)) File.Delete(path);
        }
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
