using System;
using System.Collections.Generic;
using UnityEngine;

[Serializable]
public sealed class GameSaveData
{
    public const int CurrentVersion = 2;
    public int schemaVersion = CurrentVersion;
    public string slotId;
    public string savedAtUtc;
    public ChapterId currentChapterId;
    public SceneId currentSceneId;
    public List<ChapterId> visitedChapters = new List<ChapterId>();
    public List<ChapterId> completedChapters = new List<ChapterId>();
    public List<ChapterId> advancedChapters = new List<ChapterId>();
    public List<InventoryItem> inventory = new List<InventoryItem>();
    public List<PuzzleProgress> puzzles = new List<PuzzleProgress>();
    public List<FlowProgress> flows = new List<FlowProgress>();
    public List<string> acquiredItems = new List<string>();
    public List<string> completedDialogues = new List<string>();
    public List<Milestone> milestones = new List<Milestone>();
    public List<ChecklistEntry> presentedChecklistEntries = new List<ChecklistEntry>();
    public List<string> albumIds = new List<string>();
    public List<ChapterWorld> worlds = new List<ChapterWorld>();
    public PlayerPose player;
    [Serializable]
    public sealed class InventoryItem
    {
        public string itemId;
        public int quantity;
        public string payloadType;
        public List<Fabric> fabrics = new List<Fabric>();
    }

    [Serializable]
    public sealed class Fabric
    {
        public string garmentId;
        public FabricType fabric;
    }

    [Serializable]
    public sealed class PuzzleProgress
    {
        public string progressKey;
        public PuzzleState state;
        public List<Placement> placements = new List<Placement>();
        public List<string> screws = new List<string>();
        public List<string> cuts = new List<string>();
        public List<string> seams = new List<string>();
        public List<string> completedTargets = new List<string>();
    }

    [Serializable]
    public sealed class Placement
    {
        public string pieceId;
        public string slotId;
    }

    [Serializable]
    public sealed class FlowProgress
    {
        public string flowId;
        public List<string> executedRules = new List<string>();
        public List<Flag> flags = new List<Flag>();
    }

    [Serializable]
    public sealed class Flag
    {
        public string flagId;
        public bool value;
    }

    [Serializable]
    public sealed class Milestone
    {
        public string puzzleId;
        public List<string> completedIds = new List<string>();
    }

    [Serializable]
    public sealed class ChecklistEntry
    {
        public string checklistId;
        public string entryId;
    }

    [Serializable]
    public sealed class ChapterWorld
    {
        public ChapterId chapterId;
        public SceneId sceneId;
        public List<WorldPose> objects = new List<WorldPose>();
    }

    [Serializable]
    public sealed class WorldPose
    {
        public string objectId;
        public Vector3 localPosition;
        public Quaternion localRotation = Quaternion.identity;
    }

    [Serializable]
    public sealed class PlayerPose
    {
        public SceneId sceneId;
        public Vector3 position;
        public Quaternion rotation = Quaternion.identity;
        public string fallbackSpawnId = "default";
    }
}
