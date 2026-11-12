using System;
using System.Collections.Generic;
using UnityEngine;

public static class SaveDataValidator
{
    public static void Validate(GameSaveData data, SaveAssetCatalog catalog, DataRegistry registry = null)
    {
        Require(data != null && data.schemaVersion == GameSaveData.CurrentVersion, "지원하지 않는 저장 버전입니다.");
        Require(catalog != null, "저장 데이터 카탈로그가 없습니다.");
        catalog.Initialize();
        Require(Enum.IsDefined(typeof(ChapterId), data.currentChapterId) && data.currentChapterId != ChapterId.None && Enum.IsDefined(typeof(SceneId), data.currentSceneId) && data.currentSceneId != SceneId.None, "저장된 Chapter가 올바르지 않습니다.");
        if (registry != null)
        {
            ChapterDefinition chapter = registry.GetChapter(data.currentChapterId);
            Require(chapter != null && chapter.SceneId == data.currentSceneId, "저장된 Chapter와 Scene이 일치하지 않습니다.");
        }

        Require(data.player != null && data.player.sceneId == data.currentSceneId && Valid(data.player.position) && Valid(data.player.rotation), "플레이어 위치 정보가 올바르지 않습니다.");
        Require(data.visitedChapters != null && data.completedChapters != null && data.advancedChapters != null && data.inventory != null && data.puzzles != null && data.flows != null && data.acquiredItems != null && data.completedDialogues != null && data.milestones != null && data.presentedChecklistEntries != null && data.albumIds != null && data.worlds != null, "저장 데이터 일부가 누락되었습니다.");
        ValidateChapters(data.visitedChapters);
        ValidateChapters(data.completedChapters);
        ValidateChapters(data.advancedChapters);
        foreach (ChapterId id in data.advancedChapters)
        {
            Require(data.completedChapters.Contains(id), "완료되지 않은 Chapter의 이동 이력이 있습니다.");
        }

        HashSet<string> itemIds = new HashSet<string>(StringComparer.Ordinal);
        foreach (GameSaveData.InventoryItem saved in data.inventory)
        {
            Require(saved != null && itemIds.Add(saved.itemId ?? string.Empty), "아이템 기록이 중복되거나 잘못되었습니다.");
            ItemDefinition item = catalog.GetItem(saved.itemId);
            Require(item != null && saved.quantity > 0 && saved.quantity <= item.MaxStack, "알 수 없는 아이템 또는 수량: " + saved.itemId);
            Require(string.IsNullOrEmpty(saved.payloadType) || saved.payloadType == "repaired_suit.v1", "지원하지 않는 아이템 부가 정보입니다.");
            if (saved.payloadType == "repaired_suit.v1")
            {
                Require(item is RepairedSuitItemDefinition && saved.fabrics != null && saved.fabrics.Count == 3, "수선된 옷의 원단 정보가 누락되었습니다.");
                HashSet<string> fabrics = new HashSet<string>(StringComparer.Ordinal);
                foreach (GameSaveData.Fabric fabric in saved.fabrics)
                {
                    Require(fabric != null && fabrics.Add(fabric.garmentId ?? string.Empty) && (fabric.garmentId == RepairedSuitFabricData.CardiganId || fabric.garmentId == RepairedSuitFabricData.NecktieId || fabric.garmentId == RepairedSuitFabricData.PantsId) && Enum.IsDefined(typeof(FabricType), fabric.fabric) && fabric.fabric != FabricType.None, "수선 원단 정보가 올바르지 않습니다.");
                }
            }
        }

        HashSet<string> puzzleIds = new HashSet<string>(StringComparer.Ordinal);
        foreach (GameSaveData.PuzzleProgress puzzle in data.puzzles)
        {
            Require(puzzle != null && puzzleIds.Add(puzzle.progressKey ?? string.Empty) && catalog.HasProgressKey(puzzle.progressKey), "알 수 없거나 중복된 퍼즐 진행 키입니다.");
            Require(Enum.IsDefined(typeof(PuzzleState), puzzle.state) && puzzle.placements != null, "퍼즐 상태 정보가 올바르지 않습니다.");
            PuzzleSaveLayout layout = catalog.GetPuzzleLayout(puzzle.progressKey);
            Require(layout != null, "퍼즐 저장 구성이 누락되었습니다.");
            HashSet<string> pieces = new HashSet<string>(StringComparer.Ordinal);
            HashSet<string> slots = new HashSet<string>(StringComparer.Ordinal);
            foreach (GameSaveData.Placement placement in puzzle.placements)
            {
                Require(placement != null && !string.IsNullOrWhiteSpace(placement.pieceId) && !string.IsNullOrWhiteSpace(placement.slotId) && pieces.Add(placement.pieceId) && slots.Add(placement.slotId) && layout.HasPlacement(placement.pieceId, placement.slotId), "퍼즐 조각 배치가 올바르지 않습니다.");
            }

            ValidateIds(puzzle.screws, layout.HasScrew);
            ValidateIds(puzzle.cuts, layout.HasCut);
            ValidateIds(puzzle.seams, id => layout.HasSeam(id) && puzzle.cuts.Contains(id));
            ValidateIds(puzzle.completedTargets, layout.HasTarget);
        }

        HashSet<string> flowIds = new HashSet<string>(StringComparer.Ordinal);
        foreach (GameSaveData.FlowProgress flow in data.flows)
        {
            Require(flow != null && flowIds.Add(flow.flowId ?? string.Empty), "플로 기록이 올바르지 않습니다.");
            FlowDefinition definition = catalog.GetFlow(flow.flowId);
            Require(definition != null && flow.flags != null, "알 수 없는 플로 정의입니다.");
            ValidateIds(flow.executedRules, id => HasRule(definition, id));
            HashSet<string> flagIds = new HashSet<string>(StringComparer.Ordinal);
            foreach (GameSaveData.Flag flag in flow.flags)
            {
                Require(flag != null && flagIds.Add(flag.flagId ?? string.Empty) && catalog.GetFlag(flag.flagId) != null, "알 수 없거나 중복된 플래그입니다.");
            }
        }

        ValidateIds(data.acquiredItems, id => catalog.GetItem(id) != null);
        ValidateIds(data.completedDialogues, id => catalog.GetDialogue(id) != null);
        ValidateIds(data.albumIds, catalog.HasAlbumId);
        HashSet<string> milestonePuzzles = new HashSet<string>(StringComparer.Ordinal);
        foreach (GameSaveData.Milestone milestone in data.milestones)
        {
            Require(milestone != null && milestonePuzzles.Add(milestone.puzzleId ?? string.Empty) && catalog.GetPuzzle(milestone.puzzleId) != null, "마일스톤의 퍼즐 ID가 올바르지 않습니다.");
            ValidateIds(milestone.completedIds, id => true);
        }

        HashSet<string> checklistIds = new HashSet<string>(StringComparer.Ordinal);
        foreach (GameSaveData.ChecklistEntry entry in data.presentedChecklistEntries)
        {
            Require(entry != null && checklistIds.Add(entry.checklistId + "/" + entry.entryId) && catalog.GetChecklistEntry(entry.checklistId, entry.entryId) != null, "체크리스트 표시 이력이 올바르지 않습니다.");
        }

        HashSet<SceneId> scenes = new HashSet<SceneId>();
        foreach (GameSaveData.ChapterWorld world in data.worlds)
        {
            Require(world != null && world.objects != null && scenes.Add(world.sceneId) && world.sceneId != SceneId.None && Enum.IsDefined(typeof(SceneId), world.sceneId) && world.chapterId != ChapterId.None && Enum.IsDefined(typeof(ChapterId), world.chapterId), "월드 기록이 올바르지 않습니다.");
            if (registry != null)
            {
                Require(registry.GetChapter(world.chapterId)?.SceneId == world.sceneId, "월드의 Chapter가 일치하지 않습니다.");
            }

            HashSet<string> objects = new HashSet<string>(StringComparer.Ordinal);
            foreach (GameSaveData.WorldPose pose in world.objects)
            {
                Require(pose != null && !string.IsNullOrWhiteSpace(pose.objectId) && objects.Add(pose.objectId) && Valid(pose.localPosition) && Valid(pose.localRotation), "오브젝트 위치 정보가 올바르지 않습니다.");
            }
        }
    }

    private static void ValidateChapters(List<ChapterId> ids)
    {
        HashSet<ChapterId> seen = new HashSet<ChapterId>();
        foreach (ChapterId id in ids)
        {
            Require(id != ChapterId.None && Enum.IsDefined(typeof(ChapterId), id) && seen.Add(id), "Chapter 진행 이력이 올바르지 않습니다.");
        }
    }

    private static void ValidateIds(List<string> ids, Func<string, bool> known)
    {
        Require(ids != null, "진행 ID 목록이 누락되었습니다.");
        HashSet<string> seen = new HashSet<string>(StringComparer.Ordinal);
        foreach (string id in ids)
        {
            Require(!string.IsNullOrWhiteSpace(id) && seen.Add(id) && known(id), "알 수 없거나 중복된 진행 ID: " + id);
        }
    }

    private static bool HasRule(FlowDefinition definition, string id)
    {
        foreach (FlowRule rule in definition.Rules)
        {
            if (rule != null && rule.RuleId == id)
            {
                return true;
            }
        }

        return false;
    }

    private static bool Valid(Vector3 value) => Finite(value.x) && Finite(value.y) && Finite(value.z) && value.sqrMagnitude < 100000000f;
    private static bool Valid(Quaternion value) => Finite(value.x) && Finite(value.y) && Finite(value.z) && Finite(value.w) && Mathf.Abs(value.x * value.x + value.y * value.y + value.z * value.z + value.w * value.w - 1f) < 0.01f;
    private static bool Finite(float value) => !float.IsNaN(value) && !float.IsInfinity(value);
    private static void Require(bool condition, string message)
    {
        if (!condition)
        {
            throw new InvalidOperationException(message);
        }
    }
}
