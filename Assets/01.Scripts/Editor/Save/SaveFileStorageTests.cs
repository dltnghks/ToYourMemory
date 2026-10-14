using System;
using System.IO;
using System.Reflection;
using NUnit.Framework;
using UnityEngine;

public sealed class SaveFileStorageTests
{
    private string directory;
    private SaveFileStorage storage;
    private GameObject root;
    [SetUp]
    public void SetUp()
    {
        directory = Path.Combine(Path.GetDirectoryName(Application.dataPath), "Temp", "SaveTests", Guid.NewGuid().ToString("N"));
        storage = new SaveFileStorage(directory);
        root = new GameObject("SaveFileStorageTests");
    }

    [TearDown]
    public void TearDown()
    {
        UnityEngine.Object.DestroyImmediate(root);
        if (Directory.Exists(directory))
        {
            foreach (string path in Directory.GetFiles(directory))
            {
                File.Delete(path);
            }

            Directory.Delete(directory);
        }
    }

    [Test]
    public void FirstSaveAndReplacement_PreserveTheLastCompleteFile()
    {
        storage.Write(SaveManager.ManualSlot, "{\"value\":1}");
        storage.Write(SaveManager.ManualSlot, "{\"value\":2}");
        Assert.That(storage.Read(SaveManager.ManualSlot), Is.EqualTo("{\"value\":2}"));
        Assert.That(storage.Read(SaveManager.ManualSlot, true), Is.EqualTo("{\"value\":1}"));
        Assert.That(Directory.GetFiles(directory, "*.tmp"), Is.Empty);
    }

    [TestCase("../outside")]
    [TestCase("C:\\outside")]
    [TestCase("manual/01")]
    public void SlotPathsCannotEscapeTheSaveDirectory(string slotId)
    {
        Assert.Throws<ArgumentException>(() => storage.GetPath(slotId));
    }

    [TestCase(false)]
    [TestCase(true)]
    public void CorruptPrimary_UsesTheValidatedBackup(bool oversized)
    {
        string valid = JsonUtility.ToJson(SaveSystemTests.CreateData());
        storage.Write(SaveManager.ManualSlot, valid);
        storage.Write(SaveManager.ManualSlot, valid);
        File.WriteAllText(storage.GetPath(SaveManager.ManualSlot), oversized ? new string ('x', 4 * 1024 * 1024 + 1) : "{damaged");
        SaveManager manager = CreateManager();
        GameSaveData latest = manager.GetLatestSave();
        Assert.That(latest, Is.Not.Null);
        Assert.That(latest.slotId, Is.EqualTo(SaveManager.ManualSlot));
        Assert.DoesNotThrow(() => typeof(SaveManager).GetMethod("ProtectExistingBackup", BindingFlags.NonPublic | BindingFlags.Instance).Invoke(manager, new object[]{SaveManager.ManualSlot}));
        storage.Write(SaveManager.ManualSlot, valid, true);
        Assert.That(storage.Read(SaveManager.ManualSlot, true), Is.EqualTo(valid));
    }

    [Test]
    public void MissingOrIncompleteSaves_AreNotAdvertisedAsLoadable()
    {
        SaveManager manager = CreateManager();
        Assert.That(manager.GetLatestSave(), Is.Null);
        storage.Write(SaveManager.ManualSlot, "{}");
        Assert.That(manager.GetLatestSave(), Is.Null);
    }

    [Test]
    public void RecreatingTheStorage_ReadsTheExistingFile()
    {
        storage.Write(SaveManager.ManualSlot, JsonUtility.ToJson(SaveSystemTests.CreateData()));
        SaveFileStorage recreated = new SaveFileStorage(directory);
        GameSaveData data = JsonUtility.FromJson<GameSaveData>(recreated.Read(SaveManager.ManualSlot));
        Assert.That(data.currentChapterId, Is.EqualTo(ChapterId.Attic));
    }

    private SaveManager CreateManager()
    {
        SaveManager manager = root.AddComponent<SaveManager>();
        typeof(SaveManager).GetField("storage", BindingFlags.NonPublic | BindingFlags.Instance).SetValue(manager, storage);
        return manager;
    }

    [Test]
    public void VersionOneSlot_IsMigratedBeforeValidationWithoutOverwritingTheFile()
    {
        GameSaveData data = SaveSystemTests.CreateData();
        data.schemaVersion = 1;
        data.acquiredItems.Add("attic_doorknob");
        data.puzzles.Add(new GameSaveData.PuzzleProgress { progressKey = "attic_door", state = PuzzleState.Available });
        string json = JsonUtility.ToJson(data).Replace(",\"completedTargets\":[]", string.Empty);
        storage.Write(SaveManager.ManualSlot, json);
        GameSaveData loaded = CreateManager().GetLatestSave();
        Assert.That(loaded, Is.Not.Null);
        Assert.That(loaded.schemaVersion, Is.EqualTo(GameSaveData.CurrentVersion));
        Assert.That(loaded.puzzles[0].placements[0].pieceId, Is.EqualTo(DoorPuzzlePopup.DoorknobPlacementId));
        Assert.That(storage.Read(SaveManager.ManualSlot), Is.EqualTo(json));
    }

    [Test]
    public void UnsupportedNewerPrimary_DoesNotSilentlyLoadAnOlderBackup()
    {
        GameSaveData data = SaveSystemTests.CreateData();
        storage.Write(SaveManager.ManualSlot, JsonUtility.ToJson(data));
        data.schemaVersion++;
        storage.Write(SaveManager.ManualSlot, JsonUtility.ToJson(data));
        Assert.That(CreateManager().GetLatestSave(), Is.Null);
        Assert.That(JsonUtility.FromJson<GameSaveData>(storage.Read(SaveManager.ManualSlot)).schemaVersion, Is.EqualTo(data.schemaVersion));
    }

    [Test]
    public void ResettingTheSession_DoesNotDeleteExistingSaves()
    {
        storage.Write(SaveManager.ManualSlot, JsonUtility.ToJson(SaveSystemTests.CreateData()));
        CreateManager().ResetSession();
        Assert.That(storage.Read(SaveManager.ManualSlot), Is.Not.Null);
    }

    [Test]
    public void FailedReplacement_PreservesThePreviousCompleteFile()
    {
        if (Environment.OSVersion.Platform != PlatformID.Win32NT)
        {
            Assert.Ignore("Windows file replacement failure test.");
        }

        storage.Write(SaveManager.ManualSlot, "{\"value\":1}");
        string path = storage.GetPath(SaveManager.ManualSlot);
        File.SetAttributes(path, FileAttributes.ReadOnly);
        try
        {
            Assert.That(() => storage.Write(SaveManager.ManualSlot, "{\"value\":2}"), Throws.Exception);
            Assert.That(storage.Read(SaveManager.ManualSlot), Is.EqualTo("{\"value\":1}"));
        }
        finally
        {
            File.SetAttributes(path, FileAttributes.Normal);
        }

        Assert.That(Directory.GetFiles(directory, "*.tmp"), Is.Empty);
    }
}
