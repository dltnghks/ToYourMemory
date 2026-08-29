#if UNITY_EDITOR
using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Text;
using UnityEditor;
using UnityEngine;
using UnityEngine.Networking;

public sealed class GameDataSheetImporter : EditorWindow
{
    private const string DefaultSpreadsheetUrl = "https://docs.google.com/spreadsheets/d/1u1hQvGjWN6sZAtbQQEfuWO7c0r20_eh--c_1yGLmJX4/edit";

    private static readonly string[] SheetNames =
    {
        "ItemData",
        "PuzzleData",
        "PuzzleRequirementData",
        "PuzzleRewardData"
    };

    private readonly Dictionary<string, string> csvBySheet = new Dictionary<string, string>(StringComparer.Ordinal);

    private string spreadsheetUrl = DefaultSpreadsheetUrl;
    private UnityWebRequest request;
    private int requestIndex;
    private bool recreateExistingAssets = true;
    private string status;
    private MessageType statusType = MessageType.Info;

    [MenuItem("Tools/ToYourMemory/Import Game Data Sheet")]
    public static void Open()
    {
        GameDataSheetImporter window = GetWindow<GameDataSheetImporter>("Game Data Importer");
        window.minSize = new Vector2(520f, 230f);
        window.Show();
    }

    private void OnDisable()
    {
        CancelDownload();
    }

    private void OnGUI()
    {
        EditorGUILayout.LabelField("Google Sheet Game Data Import", EditorStyles.boldLabel);
        EditorGUILayout.HelpBox(
            "ItemData, PuzzleData, PuzzleRequirementData, PuzzleRewardData를 내려받아 에셋을 ID 기준으로 갱신합니다. "
            + "없는 ID는 챕터 콘텐츠 폴더에 새 SO로 생성하며, 적용 전 모든 참조와 형식을 검증합니다.",
            MessageType.Info);
        spreadsheetUrl = EditorGUILayout.TextField("Spreadsheet URL", spreadsheetUrl);
        EditorGUILayout.HelpBox(
            "Unity Editor가 CSV를 읽을 수 있도록 시트를 링크가 있는 사용자에게 공개하거나 웹에 게시해야 합니다.",
            MessageType.None);
        recreateExistingAssets = EditorGUILayout.ToggleLeft(
            "Recreate imported SOs while preserving GUID references",
            recreateExistingAssets);
        if (recreateExistingAssets)
        {
            EditorGUILayout.HelpBox(
                "테이블에 있는 기존 ItemDefinition과 PuzzleDefinition .asset 파일을 재생성합니다. "
                + "같은 .meta GUID를 유지해 프리팹과 SO 참조를 보존합니다.",
                MessageType.Warning);
        }

        using (new EditorGUI.DisabledScope(request != null))
        {
            if (GUILayout.Button("Download and Import"))
            {
                StartDownload();
            }
        }

        if (request != null)
        {
            EditorGUILayout.HelpBox(string.Format("Downloading {0}...", SheetNames[requestIndex]), MessageType.Info);
        }
        else if (!string.IsNullOrWhiteSpace(status))
        {
            EditorGUILayout.HelpBox(status, statusType);
        }
    }

    private void StartDownload()
    {
        if (!TryGetSpreadsheetId(spreadsheetUrl, out string spreadsheetId))
        {
            Fail("Spreadsheet URL에 Google Sheets ID가 없습니다.");
            return;
        }

        csvBySheet.Clear();
        requestIndex = 0;
        status = "Downloading spreadsheet data...";
        statusType = MessageType.Info;
        EditorApplication.update += PollRequest;
        StartRequest(spreadsheetId);
    }

    private void StartRequest(string spreadsheetId)
    {
        string url = string.Format(
            "https://docs.google.com/spreadsheets/d/{0}/gviz/tq?tqx=out:csv&sheet={1}",
            spreadsheetId,
            UnityWebRequest.EscapeURL(SheetNames[requestIndex]));
        request = UnityWebRequest.Get(url);
        request.timeout = 30;
        request.SendWebRequest();
        Repaint();
    }

    private void PollRequest()
    {
        if (request == null || !request.isDone)
        {
            return;
        }

        UnityWebRequest completedRequest = request;
        request = null;
        try
        {
            if (completedRequest.result != UnityWebRequest.Result.Success)
            {
                Fail(string.Format("{0} download failed: {1}", SheetNames[requestIndex], completedRequest.error));
                return;
            }

            csvBySheet[SheetNames[requestIndex]] = completedRequest.downloadHandler.text;
        }
        finally
        {
            completedRequest.Dispose();
        }

        requestIndex++;
        if (requestIndex < SheetNames.Length)
        {
            TryGetSpreadsheetId(spreadsheetUrl, out string spreadsheetId);
            StartRequest(spreadsheetId);
            return;
        }

        EditorApplication.update -= PollRequest;
        ImportDownloadedSheets();
    }

    private void ImportDownloadedSheets()
    {
        try
        {
            Dictionary<string, Sheet> sheets = new Dictionary<string, Sheet>(StringComparer.Ordinal);
            for (int i = 0; i < SheetNames.Length; i++)
            {
                string sheetName = SheetNames[i];
                sheets.Add(sheetName, Sheet.Parse(sheetName, csvBySheet[sheetName]));
            }

            ValidateSheets(sheets);
            if (recreateExistingAssets
                && !EditorUtility.DisplayDialog(
                    "Recreate Imported SOs",
                    "테이블에 있는 기존 ItemDefinition과 PuzzleDefinition을 재생성합니다.\n"
                    + "프리팹과 SO 참조는 GUID를 유지해 복구합니다. 계속할까요?",
                    "Recreate and Import",
                    "Cancel"))
            {
                status = "Import canceled.";
                statusType = MessageType.Info;
                return;
            }

            ApplySheets(sheets, recreateExistingAssets);
            status = string.Format(
                "Imported {0} items and {1} puzzles.",
                sheets["ItemData"].Rows.Count,
                sheets["PuzzleData"].Rows.Count);
            statusType = MessageType.Info;
            EditorUtility.DisplayDialog("Game Data Importer", status, "OK");
        }
        catch (Exception exception)
        {
            Fail(exception.Message);
        }

        Repaint();
    }

    private static void ValidateSheets(Dictionary<string, Sheet> sheets)
    {
        Sheet items = sheets["ItemData"];
        Sheet puzzles = sheets["PuzzleData"];
        Sheet requirements = sheets["PuzzleRequirementData"];
        Sheet rewards = sheets["PuzzleRewardData"];
        items.RequireHeaders(
            "item_id", "chapter_id", "display_name", "description", "icon_path", "preview_path", "use_animation_path",
            "stackable", "max_stack", "preview_width", "preview_height", "preview_pivot_x", "preview_pivot_y",
            "preview_scale_x", "preview_scale_y", "preview_rotation_z", "pointer_offset_x", "pointer_offset_y", "preview_alpha");
        puzzles.RequireHeaders(
            "puzzle_id", "chapter_id", "display_name", "initial_state", "popup_prefab_path",
            "consume_requirements_on_start", "disable_controller_after_reward",
            "missing_requirements_message", "reward_blocked_message");
        requirements.RequireHeaders("puzzle_id", "item_id", "quantity", "consume_on_use");
        rewards.RequireHeaders("puzzle_id", "item_id", "quantity");
        items.RemoveTemplateRows("item_id", "chapter_id", "display_name");
        puzzles.RemoveTemplateRows("puzzle_id", "chapter_id", "display_name", "initial_state", "popup_prefab_path");
        requirements.RemoveTemplateRows("puzzle_id", "item_id");
        rewards.RemoveTemplateRows("puzzle_id", "item_id");

        Dictionary<string, ItemDefinition> itemsById = FindAssetsById<ItemDefinition>(item => item.ItemId, "ItemDefinition");
        HashSet<string> itemIds = new HashSet<string>(StringComparer.Ordinal);
        HashSet<string> puzzleIds = new HashSet<string>(StringComparer.Ordinal);

        for (int i = 0; i < items.Rows.Count; i++)
        {
            Row row = items.Rows[i];
            string id = row.Required("item_id");
            EnsureUnique(itemIds, id, "ItemData", row.Number, "item_id");
            ValidateChapter(row.Required("chapter_id"), "ItemData", row.Number);
            ValidateOptionalAsset<Sprite>(row.Optional("icon_path"), "ItemData", row.Number, "icon_path");
            ValidateOptionalAsset<Sprite>(row.Optional("preview_path"), "ItemData", row.Number, "preview_path");
            ValidateOptionalAsset<AnimationClip>(row.Optional("use_animation_path"), "ItemData", row.Number, "use_animation_path");
            ParseBool(row.Required("stackable"), "ItemData", row.Number, "stackable");
            ParsePositiveInt(row.Required("max_stack"), "ItemData", row.Number, "max_stack");
            ParsePreview(row);
        }

        for (int i = 0; i < puzzles.Rows.Count; i++)
        {
            Row row = puzzles.Rows[i];
            string id = row.Required("puzzle_id");
            EnsureUnique(puzzleIds, id, "PuzzleData", row.Number, "puzzle_id");
            ValidateChapter(row.Required("chapter_id"), "PuzzleData", row.Number);
            ParseInitialState(row.Required("initial_state"), row.Number);
            ParseBool(row.Required("consume_requirements_on_start"), "PuzzleData", row.Number, "consume_requirements_on_start");
            ParseBool(row.Required("disable_controller_after_reward"), "PuzzleData", row.Number, "disable_controller_after_reward");
            LoadPopup(row.Required("popup_prefab_path"), row.Number);
        }

        ValidateRelations(requirements, "PuzzleRequirementData", puzzleIds, itemIds, itemsById, true);
        ValidateRelations(rewards, "PuzzleRewardData", puzzleIds, itemIds, itemsById, false);
    }

    private static void ValidateRelations(
        Sheet sheet,
        string sheetName,
        HashSet<string> puzzleIds,
        HashSet<string> importedItemIds,
        Dictionary<string, ItemDefinition> itemsById,
        bool hasConsumeOnUse)
    {
        HashSet<string> keys = new HashSet<string>(StringComparer.Ordinal);
        for (int i = 0; i < sheet.Rows.Count; i++)
        {
            Row row = sheet.Rows[i];
            string puzzleId = row.Required("puzzle_id");
            string itemId = row.Required("item_id");
            EnsureUnique(keys, string.Format("{0}|{1}", puzzleId, itemId), sheetName, row.Number, "puzzle_id + item_id");
            if (!puzzleIds.Contains(puzzleId))
            {
                throw new InvalidOperationException(string.Format("{0} row {1}: PuzzleData에 '{2}'가 없습니다.", sheetName, row.Number, puzzleId));
            }

            if (!itemsById.ContainsKey(itemId) && !importedItemIds.Contains(itemId))
            {
                throw new InvalidOperationException(string.Format("{0} row {1}: item_id '{2}'에 해당하는 에셋 또는 ItemData 행이 없습니다.", sheetName, row.Number, itemId));
            }
            ParsePositiveInt(row.Required("quantity"), sheetName, row.Number, "quantity");
            if (hasConsumeOnUse)
            {
                ParseBool(row.Required("consume_on_use"), sheetName, row.Number, "consume_on_use");
            }
        }
    }

    private static void ParsePreview(Row row)
    {
        ParsePositiveFloat(row.Required("preview_width"), "ItemData", row.Number, "preview_width");
        ParsePositiveFloat(row.Required("preview_height"), "ItemData", row.Number, "preview_height");
        ParseFloat(row.Required("preview_pivot_x"), "ItemData", row.Number, "preview_pivot_x");
        ParseFloat(row.Required("preview_pivot_y"), "ItemData", row.Number, "preview_pivot_y");
        float scaleX = ParseFloat(row.Required("preview_scale_x"), "ItemData", row.Number, "preview_scale_x");
        float scaleY = ParseFloat(row.Required("preview_scale_y"), "ItemData", row.Number, "preview_scale_y");
        ParseFloat(row.Required("preview_rotation_z"), "ItemData", row.Number, "preview_rotation_z");
        ParseFloat(row.Required("pointer_offset_x"), "ItemData", row.Number, "pointer_offset_x");
        ParseFloat(row.Required("pointer_offset_y"), "ItemData", row.Number, "pointer_offset_y");
        float alpha = ParseFloat(row.Required("preview_alpha"), "ItemData", row.Number, "preview_alpha");
        if (Mathf.Approximately(scaleX, 0f) || Mathf.Approximately(scaleY, 0f) || alpha < 0.1f || alpha > 1f)
        {
            throw new InvalidOperationException(string.Format("ItemData row {0}: preview 값이 유효하지 않습니다.", row.Number));
        }
    }

    private static void ApplySheets(Dictionary<string, Sheet> sheets, bool recreateAssets)
    {
        if (recreateAssets)
        {
            RecreateImportedAssets(sheets["ItemData"], sheets["PuzzleData"]);
        }

        Dictionary<string, ItemDefinition> itemsById = FindAssetsById<ItemDefinition>(item => item.ItemId, "ItemDefinition");
        Dictionary<string, PuzzleDefinition> puzzlesById = FindAssetsById<PuzzleDefinition>(puzzle => puzzle.PuzzleId, "PuzzleDefinition");
        EnsureItemAssets(sheets["ItemData"], itemsById);
        EnsurePuzzleAssets(sheets["PuzzleData"], puzzlesById);
        Dictionary<string, List<Row>> requirements = GroupByPuzzleId(sheets["PuzzleRequirementData"]);
        Dictionary<string, List<Row>> rewards = GroupByPuzzleId(sheets["PuzzleRewardData"]);
        int undoGroup = Undo.GetCurrentGroup();
        Undo.SetCurrentGroupName("Import Game Data Sheet");

        for (int i = 0; i < sheets["ItemData"].Rows.Count; i++)
        {
            Row row = sheets["ItemData"].Rows[i];
            ApplyItem(itemsById[row.Required("item_id")], row);
        }

        for (int i = 0; i < sheets["PuzzleData"].Rows.Count; i++)
        {
            Row row = sheets["PuzzleData"].Rows[i];
            string puzzleId = row.Required("puzzle_id");
            requirements.TryGetValue(puzzleId, out List<Row> puzzleRequirements);
            rewards.TryGetValue(puzzleId, out List<Row> puzzleRewards);
            ApplyPuzzle(puzzlesById[puzzleId], row, puzzleRequirements, puzzleRewards, itemsById);
        }

        AssetDatabase.SaveAssets();
        Undo.CollapseUndoOperations(undoGroup);
    }

    private static void ApplyItem(ItemDefinition target, Row row)
    {
        Undo.RecordObject(target, "Import Item Data");
        SerializedObject serializedObject = new SerializedObject(target);
        serializedObject.Update();
        Property(serializedObject, "itemId").stringValue = row.Required("item_id");
        Property(serializedObject, "displayName").stringValue = row.Required("display_name");
        Property(serializedObject, "description").stringValue = row.Optional("description");
        Property(serializedObject, "icon").objectReferenceValue = LoadOptional<Sprite>(row.Optional("icon_path"));
        Property(serializedObject, "preview").objectReferenceValue = LoadOptional<Sprite>(row.Optional("preview_path"));
        Property(serializedObject, "itemUseAnimationClip").objectReferenceValue = LoadOptional<AnimationClip>(row.Optional("use_animation_path"));
        Property(serializedObject, "stackable").boolValue = ParseBool(row.Required("stackable"), "ItemData", row.Number, "stackable");
        Property(serializedObject, "maxStack").intValue = ParsePositiveInt(row.Required("max_stack"), "ItemData", row.Number, "max_stack");

        SerializedProperty preview = Property(serializedObject, "previewTransform");
        Property(preview, "sizeDelta").vector2Value = new Vector2(
            ParsePositiveFloat(row.Required("preview_width"), "ItemData", row.Number, "preview_width"),
            ParsePositiveFloat(row.Required("preview_height"), "ItemData", row.Number, "preview_height"));
        Property(preview, "pivot").vector2Value = new Vector2(
            ParseFloat(row.Required("preview_pivot_x"), "ItemData", row.Number, "preview_pivot_x"),
            ParseFloat(row.Required("preview_pivot_y"), "ItemData", row.Number, "preview_pivot_y"));
        Property(preview, "localScale").vector3Value = new Vector3(
            ParseFloat(row.Required("preview_scale_x"), "ItemData", row.Number, "preview_scale_x"),
            ParseFloat(row.Required("preview_scale_y"), "ItemData", row.Number, "preview_scale_y"),
            1f);
        Property(preview, "rotationZ").floatValue = ParseFloat(row.Required("preview_rotation_z"), "ItemData", row.Number, "preview_rotation_z");
        Property(preview, "pointerOffset").vector2Value = new Vector2(
            ParseFloat(row.Required("pointer_offset_x"), "ItemData", row.Number, "pointer_offset_x"),
            ParseFloat(row.Required("pointer_offset_y"), "ItemData", row.Number, "pointer_offset_y"));
        Property(preview, "alpha").floatValue = ParseFloat(row.Required("preview_alpha"), "ItemData", row.Number, "preview_alpha");
        serializedObject.ApplyModifiedProperties();
        EditorUtility.SetDirty(target);
    }

    private static void ApplyPuzzle(
        PuzzleDefinition target,
        Row row,
        List<Row> requirements,
        List<Row> rewards,
        Dictionary<string, ItemDefinition> itemsById)
    {
        Undo.RecordObject(target, "Import Puzzle Data");
        SerializedObject serializedObject = new SerializedObject(target);
        serializedObject.Update();
        Property(serializedObject, "puzzleId").stringValue = row.Required("puzzle_id");
        Property(serializedObject, "displayName").stringValue = row.Required("display_name");
        Property(serializedObject, "initialState").enumValueIndex = (int)ParseInitialState(row.Required("initial_state"), row.Number);
        Property(serializedObject, "popupPrefab").objectReferenceValue = LoadPopup(row.Required("popup_prefab_path"), row.Number);
        Property(serializedObject, "consumeRequirementsOnStart").boolValue = ParseBool(row.Required("consume_requirements_on_start"), "PuzzleData", row.Number, "consume_requirements_on_start");
        Property(serializedObject, "disableControllerAfterReward").boolValue = ParseBool(row.Required("disable_controller_after_reward"), "PuzzleData", row.Number, "disable_controller_after_reward");
        Property(serializedObject, "missingRequirementsMessage").stringValue = row.Optional("missing_requirements_message");
        Property(serializedObject, "rewardBlockedMessage").stringValue = row.Optional("reward_blocked_message");
        ApplyRequirements(Property(serializedObject, "startRequirements"), requirements, itemsById);
        ApplyRewards(Property(serializedObject, "rewards"), rewards, itemsById);
        serializedObject.ApplyModifiedProperties();
        EditorUtility.SetDirty(target);
    }

    private static void ApplyRequirements(SerializedProperty property, List<Row> rows, Dictionary<string, ItemDefinition> itemsById)
    {
        property.ClearArray();
        if (rows == null)
        {
            return;
        }

        for (int i = 0; i < rows.Count; i++)
        {
            Row row = rows[i];
            property.InsertArrayElementAtIndex(property.arraySize);
            SerializedProperty element = property.GetArrayElementAtIndex(property.arraySize - 1);
            Property(element, "item").objectReferenceValue = itemsById[row.Required("item_id")];
            Property(element, "quantity").intValue = ParsePositiveInt(row.Required("quantity"), "PuzzleRequirementData", row.Number, "quantity");
            Property(element, "consumeOnUse").boolValue = ParseBool(row.Required("consume_on_use"), "PuzzleRequirementData", row.Number, "consume_on_use");
        }
    }

    private static void ApplyRewards(SerializedProperty property, List<Row> rows, Dictionary<string, ItemDefinition> itemsById)
    {
        property.ClearArray();
        if (rows == null)
        {
            return;
        }

        for (int i = 0; i < rows.Count; i++)
        {
            Row row = rows[i];
            property.InsertArrayElementAtIndex(property.arraySize);
            SerializedProperty element = property.GetArrayElementAtIndex(property.arraySize - 1);
            Property(element, "item").objectReferenceValue = itemsById[row.Required("item_id")];
            Property(element, "quantity").intValue = ParsePositiveInt(row.Required("quantity"), "PuzzleRewardData", row.Number, "quantity");
        }
    }

    private static Dictionary<string, List<Row>> GroupByPuzzleId(Sheet sheet)
    {
        Dictionary<string, List<Row>> result = new Dictionary<string, List<Row>>(StringComparer.Ordinal);
        for (int i = 0; i < sheet.Rows.Count; i++)
        {
            Row row = sheet.Rows[i];
            string puzzleId = row.Required("puzzle_id");
            if (!result.TryGetValue(puzzleId, out List<Row> rows))
            {
                rows = new List<Row>();
                result.Add(puzzleId, rows);
            }

            rows.Add(row);
        }

        return result;
    }

    private static void RecreateImportedAssets(Sheet itemSheet, Sheet puzzleSheet)
    {
        Dictionary<string, ItemDefinition> existingItems = FindAssetsById<ItemDefinition>(item => item.ItemId, "ItemDefinition");
        Dictionary<string, PuzzleDefinition> existingPuzzles = FindAssetsById<PuzzleDefinition>(puzzle => puzzle.PuzzleId, "PuzzleDefinition");
        List<RebuildTarget> itemTargets = CollectRebuildTargets(itemSheet, existingItems, "item_id");
        List<RebuildTarget> puzzleTargets = CollectRebuildTargets(puzzleSheet, existingPuzzles, "puzzle_id");

        DeleteAssetFiles(itemTargets);
        DeleteAssetFiles(puzzleTargets);
        AssetDatabase.Refresh();

        RecreateItemAssets(itemTargets);
        RecreatePuzzleAssets(puzzleTargets);
        AssetDatabase.SaveAssets();
        AssetDatabase.Refresh();
        VerifyGuids(itemTargets);
        VerifyGuids(puzzleTargets);
    }

    private static List<RebuildTarget> CollectRebuildTargets<T>(
        Sheet sheet,
        Dictionary<string, T> assetsById,
        string idColumn)
        where T : UnityEngine.Object
    {
        List<RebuildTarget> result = new List<RebuildTarget>();
        for (int i = 0; i < sheet.Rows.Count; i++)
        {
            string id = sheet.Rows[i].Required(idColumn);
            if (!assetsById.TryGetValue(id, out T asset))
            {
                continue;
            }

            string path = AssetDatabase.GetAssetPath(asset);
            string guid = AssetDatabase.AssetPathToGUID(path);
            if (string.IsNullOrWhiteSpace(path) || string.IsNullOrWhiteSpace(guid))
            {
                throw new InvalidOperationException(string.Format("'{0}' 에셋의 경로 또는 GUID를 확인할 수 없습니다.", id));
            }

            result.Add(new RebuildTarget
            {
                id = id,
                path = path,
                guid = guid
            });
        }

        return result;
    }

    private static void DeleteAssetFiles(List<RebuildTarget> targets)
    {
        for (int i = 0; i < targets.Count; i++)
        {
            RebuildTarget target = targets[i];
            if (!File.Exists(target.path))
            {
                throw new InvalidOperationException(string.Format("재생성할 에셋 파일이 없습니다: {0}", target.path));
            }

            File.Delete(target.path);
        }
    }

    private static void RecreateItemAssets(List<RebuildTarget> targets)
    {
        for (int i = 0; i < targets.Count; i++)
        {
            RebuildTarget target = targets[i];
            ItemDefinition item = ScriptableObject.CreateInstance<ItemDefinition>();
            InitializeIdentity(item, "itemId", target.id);
            AssetDatabase.CreateAsset(item, target.path);
        }
    }

    private static void RecreatePuzzleAssets(List<RebuildTarget> targets)
    {
        for (int i = 0; i < targets.Count; i++)
        {
            RebuildTarget target = targets[i];
            PuzzleDefinition puzzle = ScriptableObject.CreateInstance<PuzzleDefinition>();
            InitializeIdentity(puzzle, "puzzleId", target.id);
            AssetDatabase.CreateAsset(puzzle, target.path);
        }
    }

    private static void VerifyGuids(List<RebuildTarget> targets)
    {
        for (int i = 0; i < targets.Count; i++)
        {
            RebuildTarget target = targets[i];
            string recreatedGuid = AssetDatabase.AssetPathToGUID(target.path);
            if (!string.Equals(target.guid, recreatedGuid, StringComparison.Ordinal))
            {
                throw new InvalidOperationException(
                    string.Format("{0}의 GUID가 변경되었습니다. 프리팹과 SO 참조를 확인하세요.", target.path));
            }
        }
    }

    private static void EnsureItemAssets(Sheet sheet, Dictionary<string, ItemDefinition> itemsById)
    {
        for (int i = 0; i < sheet.Rows.Count; i++)
        {
            Row row = sheet.Rows[i];
            string itemId = row.Required("item_id");
            if (itemsById.ContainsKey(itemId))
            {
                continue;
            }

            ChapterDefinition chapter = FindChapter(row.Required("chapter_id"), "ItemData", row.Number);
            ItemDefinition item = ScriptableObject.CreateInstance<ItemDefinition>();
            InitializeIdentity(item, "itemId", itemId);
            AssetDatabase.CreateAsset(item, CreateContentAssetPath(chapter.ChapterId, "Inventory", itemId));
            Undo.RegisterCreatedObjectUndo(item, "Create Item Definition");
            AddToChapter(chapter, "items", item);
            itemsById.Add(itemId, item);
        }
    }

    private static void EnsurePuzzleAssets(Sheet sheet, Dictionary<string, PuzzleDefinition> puzzlesById)
    {
        for (int i = 0; i < sheet.Rows.Count; i++)
        {
            Row row = sheet.Rows[i];
            string puzzleId = row.Required("puzzle_id");
            if (puzzlesById.ContainsKey(puzzleId))
            {
                continue;
            }

            ChapterDefinition chapter = FindChapter(row.Required("chapter_id"), "PuzzleData", row.Number);
            PuzzleDefinition puzzle = ScriptableObject.CreateInstance<PuzzleDefinition>();
            InitializeIdentity(puzzle, "puzzleId", puzzleId);
            AssetDatabase.CreateAsset(puzzle, CreateContentAssetPath(chapter.ChapterId, "Puzzle", puzzleId));
            Undo.RegisterCreatedObjectUndo(puzzle, "Create Puzzle Definition");
            AddToChapter(chapter, "puzzles", puzzle);
            puzzlesById.Add(puzzleId, puzzle);
        }
    }

    private static void InitializeIdentity(UnityEngine.Object asset, string propertyName, string id)
    {
        SerializedObject serializedObject = new SerializedObject(asset);
        serializedObject.Update();
        Property(serializedObject, propertyName).stringValue = id;
        serializedObject.ApplyModifiedPropertiesWithoutUndo();
        EditorUtility.SetDirty(asset);
    }

    private static void AddToChapter<T>(ChapterDefinition chapter, string propertyName, T asset)
        where T : UnityEngine.Object
    {
        SerializedObject serializedObject = new SerializedObject(chapter);
        serializedObject.Update();
        SerializedProperty property = Property(serializedObject, propertyName);
        for (int i = 0; i < property.arraySize; i++)
        {
            if (property.GetArrayElementAtIndex(i).objectReferenceValue == asset)
            {
                return;
            }
        }

        Undo.RecordObject(chapter, "Register Chapter Content");
        property.arraySize++;
        property.GetArrayElementAtIndex(property.arraySize - 1).objectReferenceValue = asset;
        serializedObject.ApplyModifiedProperties();
        EditorUtility.SetDirty(chapter);
    }

    private static ChapterDefinition FindChapter(string value, string sheetName, int rowNumber)
    {
        if (!Enum.TryParse(value, true, out ChapterId chapterId) || chapterId == ChapterId.None)
        {
            throw new InvalidOperationException(string.Format("{0} row {1}: chapter_id '{2}'가 유효하지 않습니다.", sheetName, rowNumber, value));
        }

        string[] guids = AssetDatabase.FindAssets("t:ChapterDefinition");
        ChapterDefinition result = null;
        for (int i = 0; i < guids.Length; i++)
        {
            ChapterDefinition chapter = AssetDatabase.LoadAssetAtPath<ChapterDefinition>(AssetDatabase.GUIDToAssetPath(guids[i]));
            if (chapter == null || chapter.ChapterId != chapterId)
            {
                continue;
            }

            if (result != null)
            {
                throw new InvalidOperationException(string.Format("ChapterId '{0}'를 사용하는 ChapterDefinition 에셋이 둘 이상 존재합니다.", chapterId));
            }

            result = chapter;
        }

        if (result == null)
        {
            throw new InvalidOperationException(string.Format("{0} row {1}: ChapterId '{2}'에 해당하는 ChapterDefinition 에셋이 없습니다.", sheetName, rowNumber, chapterId));
        }

        return result;
    }

    private static string CreateContentAssetPath(ChapterId chapterId, string folderName, string id)
    {
        const string root = "Assets/08.ScriptableObjects/Core/ChapterContent";
        EnsureFolder("Assets", "08.ScriptableObjects");
        EnsureFolder("Assets/08.ScriptableObjects", "Core");
        EnsureFolder("Assets/08.ScriptableObjects/Core", "ChapterContent");

        string chapterFolder = string.Format("{0}/{1}", root, chapterId);
        EnsureFolder(root, chapterId.ToString());
        string contentFolder = string.Format("{0}/{1}", chapterFolder, folderName);
        EnsureFolder(chapterFolder, folderName);
        return AssetDatabase.GenerateUniqueAssetPath(string.Format("{0}/{1}.asset", contentFolder, SanitizeFileName(id)));
    }

    private static void EnsureFolder(string parent, string child)
    {
        string path = string.Format("{0}/{1}", parent, child);
        if (!AssetDatabase.IsValidFolder(path))
        {
            AssetDatabase.CreateFolder(parent, child);
        }
    }

    private static string SanitizeFileName(string value)
    {
        string result = string.IsNullOrWhiteSpace(value) ? "NewContent" : value.Trim();
        char[] invalidCharacters = System.IO.Path.GetInvalidFileNameChars();
        for (int i = 0; i < invalidCharacters.Length; i++)
        {
            result = result.Replace(invalidCharacters[i].ToString(), string.Empty);
        }

        return string.IsNullOrWhiteSpace(result) ? "NewContent" : result;
    }

    private static Dictionary<string, T> FindAssetsById<T>(Func<T, string> getId, string typeName)
        where T : UnityEngine.Object
    {
        string[] guids = AssetDatabase.FindAssets(string.Format("t:{0}", typeName));
        Dictionary<string, T> result = new Dictionary<string, T>(StringComparer.Ordinal);
        for (int i = 0; i < guids.Length; i++)
        {
            T asset = AssetDatabase.LoadAssetAtPath<T>(AssetDatabase.GUIDToAssetPath(guids[i]));
            string id = asset != null ? getId(asset) : null;
            if (asset == null || string.IsNullOrWhiteSpace(id))
            {
                continue;
            }

            if (result.ContainsKey(id))
            {
                throw new InvalidOperationException(string.Format("{0} ID '{1}'가 둘 이상 존재합니다. 먼저 Content ID 검증을 실행하세요.", typeName, id));
            }

            result.Add(id, asset);
        }

        return result;
    }

    private static void RequireAsset<T>(Dictionary<string, T> assets, string id, string sheetName, int rowNumber, string columnName)
        where T : UnityEngine.Object
    {
        if (!assets.ContainsKey(id))
        {
            throw new InvalidOperationException(string.Format("{0} row {1}: {2} '{3}'에 해당하는 에셋이 없습니다.", sheetName, rowNumber, columnName, id));
        }
    }

    private static void ValidateOptionalAsset<T>(string path, string sheetName, int rowNumber, string columnName)
        where T : UnityEngine.Object
    {
        if (!string.IsNullOrWhiteSpace(path) && AssetDatabase.LoadAssetAtPath<T>(path) == null)
        {
            throw new InvalidOperationException(string.Format("{0} row {1}: {2} '{3}'에서 {4} 에셋을 찾을 수 없습니다.", sheetName, rowNumber, columnName, path, typeof(T).Name));
        }
    }

    private static T LoadOptional<T>(string path) where T : UnityEngine.Object
    {
        return string.IsNullOrWhiteSpace(path) ? null : AssetDatabase.LoadAssetAtPath<T>(path);
    }

    private static PuzzlePopupBase LoadPopup(string path, int rowNumber)
    {
        GameObject prefab = AssetDatabase.LoadAssetAtPath<GameObject>(path);
        PuzzlePopupBase popup = prefab != null ? prefab.GetComponent<PuzzlePopupBase>() : null;
        if (popup == null)
        {
            throw new InvalidOperationException(string.Format("PuzzleData row {0}: popup_prefab_path '{1}'에서 PuzzlePopupBase를 찾을 수 없습니다.", rowNumber, path));
        }

        return popup;
    }

    private static SerializedProperty Property(SerializedObject serializedObject, string name)
    {
        SerializedProperty property = serializedObject.FindProperty(name);
        if (property == null)
        {
            throw new InvalidOperationException(string.Format("{0}: '{1}' 필드를 찾을 수 없습니다.", serializedObject.targetObject.name, name));
        }

        return property;
    }

    private static SerializedProperty Property(SerializedProperty property, string name)
    {
        SerializedProperty child = property.FindPropertyRelative(name);
        if (child == null)
        {
            throw new InvalidOperationException(string.Format("{0}: '{1}' 필드를 찾을 수 없습니다.", property.name, name));
        }

        return child;
    }

    private static void EnsureUnique(HashSet<string> values, string value, string sheetName, int rowNumber, string columnName)
    {
        if (!values.Add(value))
        {
            throw new InvalidOperationException(string.Format("{0} row {1}: {2} '{3}'가 중복되었습니다.", sheetName, rowNumber, columnName, value));
        }
    }

    private static void ValidateChapter(string value, string sheetName, int rowNumber)
    {
        FindChapter(value, sheetName, rowNumber);
    }

    private static PuzzleState ParseInitialState(string value, int rowNumber)
    {
        switch (value.Trim().ToLowerInvariant())
        {
            case "locked":
                return PuzzleState.Locked;
            case "available":
                return PuzzleState.Available;
            case "completed":
                return PuzzleState.Completed;
            case "rewarded":
                return PuzzleState.Rewarded;
            default:
                throw new InvalidOperationException(string.Format("PuzzleData row {0}: initial_state '{1}'가 유효하지 않습니다.", rowNumber, value));
        }
    }

    private static bool ParseBool(string value, string sheetName, int rowNumber, string columnName)
    {
        if (string.Equals(value, "true", StringComparison.OrdinalIgnoreCase) || value == "1")
        {
            return true;
        }

        if (string.Equals(value, "false", StringComparison.OrdinalIgnoreCase) || value == "0")
        {
            return false;
        }

        throw new InvalidOperationException(string.Format("{0} row {1}: {2}은 TRUE 또는 FALSE여야 합니다.", sheetName, rowNumber, columnName));
    }

    private static int ParsePositiveInt(string value, string sheetName, int rowNumber, string columnName)
    {
        if (!int.TryParse(value, NumberStyles.Integer, CultureInfo.InvariantCulture, out int parsed) || parsed < 1)
        {
            throw new InvalidOperationException(string.Format("{0} row {1}: {2}은 1 이상의 정수여야 합니다.", sheetName, rowNumber, columnName));
        }

        return parsed;
    }

    private static float ParsePositiveFloat(string value, string sheetName, int rowNumber, string columnName)
    {
        float parsed = ParseFloat(value, sheetName, rowNumber, columnName);
        if (parsed <= 0f)
        {
            throw new InvalidOperationException(string.Format("{0} row {1}: {2}은 0보다 커야 합니다.", sheetName, rowNumber, columnName));
        }

        return parsed;
    }

    private static float ParseFloat(string value, string sheetName, int rowNumber, string columnName)
    {
        if (!float.TryParse(value, NumberStyles.Float, CultureInfo.InvariantCulture, out float parsed)
            || float.IsNaN(parsed)
            || float.IsInfinity(parsed))
        {
            throw new InvalidOperationException(string.Format("{0} row {1}: {2} 값이 유효한 숫자가 아닙니다.", sheetName, rowNumber, columnName));
        }

        return parsed;
    }

    private static bool TryGetSpreadsheetId(string url, out string spreadsheetId)
    {
        const string marker = "/spreadsheets/d/";
        spreadsheetId = null;
        int markerIndex = string.IsNullOrWhiteSpace(url) ? -1 : url.IndexOf(marker, StringComparison.Ordinal);
        if (markerIndex < 0)
        {
            return false;
        }

        int startIndex = markerIndex + marker.Length;
        int endIndex = url.IndexOf('/', startIndex);
        spreadsheetId = (endIndex < 0 ? url.Substring(startIndex) : url.Substring(startIndex, endIndex - startIndex)).Trim();
        return !string.IsNullOrWhiteSpace(spreadsheetId);
    }

    private void Fail(string message)
    {
        CancelDownload();
        status = message;
        statusType = MessageType.Error;
        Debug.LogError(string.Format("Game data import failed: {0}", message));
        EditorUtility.DisplayDialog("Game Data Importer Failed", message, "OK");
        Repaint();
    }

    private void CancelDownload()
    {
        EditorApplication.update -= PollRequest;
        if (request == null)
        {
            return;
        }

        request.Abort();
        request.Dispose();
        request = null;
    }

    private sealed class Sheet
    {
        private readonly string name;
        private readonly Dictionary<string, int> headerIndexes;

        public readonly List<Row> Rows = new List<Row>();

        private Sheet(string name, Dictionary<string, int> headerIndexes)
        {
            this.name = name;
            this.headerIndexes = headerIndexes;
        }

        public static Sheet Parse(string name, string csv)
        {
            List<List<string>> values = Csv.Parse(csv);
            if (values.Count == 0)
            {
                throw new InvalidOperationException(string.Format("{0} 시트가 비어 있습니다.", name));
            }

            Dictionary<string, int> headers = new Dictionary<string, int>(StringComparer.OrdinalIgnoreCase);
            for (int i = 0; i < values[0].Count; i++)
            {
                string header = values[0][i].Trim();
                if (string.IsNullOrWhiteSpace(header))
                {
                    continue;
                }

                if (headers.ContainsKey(header))
                {
                    throw new InvalidOperationException(string.Format("{0} 시트의 헤더 '{1}'가 중복되었습니다.", name, header));
                }

                headers.Add(header, i);
            }

            Sheet sheet = new Sheet(name, headers);
            for (int i = 1; i < values.Count; i++)
            {
                if (!IsBlank(values[i]))
                {
                    sheet.Rows.Add(new Row(name, i + 1, values[i], headers));
                }
            }

            return sheet;
        }

        public void RequireHeaders(params string[] headers)
        {
            for (int i = 0; i < headers.Length; i++)
            {
                if (!headerIndexes.ContainsKey(headers[i]))
                {
                    throw new InvalidOperationException(string.Format("{0} 시트에 '{1}' 헤더가 없습니다.", name, headers[i]));
                }
            }
        }

        public void RemoveTemplateRows(params string[] identityColumns)
        {
            for (int i = Rows.Count - 1; i >= 0; i--)
            {
                bool hasIdentityValue = false;
                for (int j = 0; j < identityColumns.Length; j++)
                {
                    if (!string.IsNullOrWhiteSpace(Rows[i].Optional(identityColumns[j])))
                    {
                        hasIdentityValue = true;
                        break;
                    }
                }

                if (!hasIdentityValue)
                {
                    Rows.RemoveAt(i);
                }
            }
        }

        private static bool IsBlank(List<string> values)
        {
            for (int i = 0; i < values.Count; i++)
            {
                if (!string.IsNullOrWhiteSpace(values[i]))
                {
                    return false;
                }
            }

            return true;
        }
    }

    private sealed class Row
    {
        private readonly string sheetName;
        private readonly List<string> values;
        private readonly Dictionary<string, int> headerIndexes;

        public int Number { get; }

        public Row(string sheetName, int number, List<string> values, Dictionary<string, int> headerIndexes)
        {
            this.sheetName = sheetName;
            Number = number;
            this.values = values;
            this.headerIndexes = headerIndexes;
        }

        public string Required(string name)
        {
            string value = Optional(name);
            if (string.IsNullOrWhiteSpace(value))
            {
                throw new InvalidOperationException(string.Format("{0} row {1}: {2} 값이 필요합니다.", sheetName, Number, name));
            }

            return value;
        }

        public string Optional(string name)
        {
            if (!headerIndexes.TryGetValue(name, out int index) || index >= values.Count)
            {
                return string.Empty;
            }

            return values[index].Trim();
        }
    }

    private sealed class RebuildTarget
    {
        public string id;
        public string path;
        public string guid;
    }

    private static class Csv
    {
        public static List<List<string>> Parse(string text)
        {
            List<List<string>> rows = new List<List<string>>();
            List<string> row = new List<string>();
            StringBuilder value = new StringBuilder();
            bool inQuotes = false;

            for (int i = 0; i < text.Length; i++)
            {
                char current = text[i];
                if (current == '"')
                {
                    if (inQuotes && i + 1 < text.Length && text[i + 1] == '"')
                    {
                        value.Append('"');
                        i++;
                    }
                    else
                    {
                        inQuotes = !inQuotes;
                    }
                }
                else if (current == ',' && !inQuotes)
                {
                    row.Add(value.ToString());
                    value.Length = 0;
                }
                else if ((current == '\r' || current == '\n') && !inQuotes)
                {
                    if (current == '\r' && i + 1 < text.Length && text[i + 1] == '\n')
                    {
                        i++;
                    }

                    row.Add(value.ToString());
                    value.Length = 0;
                    rows.Add(row);
                    row = new List<string>();
                }
                else
                {
                    value.Append(current);
                }
            }

            if (inQuotes)
            {
                throw new InvalidOperationException("CSV에 닫히지 않은 따옴표가 있습니다.");
            }

            if (row.Count > 0 || value.Length > 0)
            {
                row.Add(value.ToString());
                rows.Add(row);
            }

            return rows;
        }
    }
}
#endif
