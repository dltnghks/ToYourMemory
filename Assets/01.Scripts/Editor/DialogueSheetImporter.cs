#if UNITY_EDITOR
using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text;
using UnityEditor;
using UnityEngine;
using UnityEngine.Networking;

public sealed class DialogueSheetImporter : EditorWindow
{
    private const string DefaultUrl = "https://script.google.com/macros/s/AKfycbxVctR2jGfemDJGrhametKpo-pzaf2Xv4LZCmCkws-QJThQMIEtN8j08g1sf_o9Qnvrwg/exec";
    private const string DefaultSpreadsheetUrl = "https://docs.google.com/spreadsheets/d/1kiFY4zSoW9MpKOupUYARmGhZwuOd5pP17pGVliaqpDU/edit";
    private const string DefaultAssetPath = "Assets/Resources/Data/Dialogue/DialogueDatabase.asset";

    private string apiUrl = DefaultUrl;
    private string spreadsheetUrl = DefaultSpreadsheetUrl;
    private string assetPath = DefaultAssetPath;
    private UnityWebRequest request;
    private DialogueApiResponse pendingResponse;
    private string sheetCsvUrl;
    private bool isDownloadingSheet;

    [MenuItem("ToYourMemory/Content/Dialogue/Import Sheet", false, 120)]
    private static void Open()
    {
        GetWindow<DialogueSheetImporter>("Dialogue Importer");
    }

    private void OnDisable()
    {
        EditorApplication.update -= PollRequest;
        if (request != null)
        {
            request.Abort();
            request.Dispose();
            request = null;
        }

        pendingResponse = null;
        isDownloadingSheet = false;
    }

    private void OnGUI()
    {
        EditorGUILayout.LabelField("Google Sheet Dialogue Import", EditorStyles.boldLabel);
        apiUrl = EditorGUILayout.TextField("API URL", apiUrl);
        spreadsheetUrl = EditorGUILayout.TextField("Spreadsheet URL", spreadsheetUrl);
        assetPath = EditorGUILayout.TextField("Asset Path", assetPath);

        using (new EditorGUI.DisabledScope(request != null))
        {
            if (GUILayout.Button("Import"))
            {
                StartImport();
            }
        }

        if (request != null)
        {
            EditorGUILayout.HelpBox("Importing...", MessageType.Info);
        }
    }

    private void StartImport()
    {
        if (string.IsNullOrWhiteSpace(apiUrl))
        {
            EditorUtility.DisplayDialog("Dialogue Import", "API URL is required.", "OK");
            return;
        }

        if (!TryGetSpreadsheetId(spreadsheetUrl, out string spreadsheetId))
        {
            EditorUtility.DisplayDialog("Dialogue Import", "A Google Spreadsheet URL is required.", "OK");
            return;
        }

        sheetCsvUrl = "https://docs.google.com/spreadsheets/d/" + spreadsheetId +
            "/gviz/tq?tqx=out:csv&sheet=DialogueLines";
        pendingResponse = null;
        isDownloadingSheet = false;
        string requestUrl = apiUrl.Contains("?") ? apiUrl + "&mode=dialogue" : apiUrl + "?mode=dialogue";
        request = UnityWebRequest.Get(requestUrl);
        request.timeout = 30;
        request.SendWebRequest();
        EditorApplication.update += PollRequest;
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
                string source = isDownloadingSheet ? "DialogueLines sheet" : "Dialogue API";
                EditorUtility.DisplayDialog("Dialogue Import Failed", source + ": " + completedRequest.error, "OK");
                return;
            }

            if (!isDownloadingSheet)
            {
                pendingResponse = JsonUtility.FromJson<DialogueApiResponse>(completedRequest.downloadHandler.text);
                if (pendingResponse == null)
                {
                    throw new InvalidOperationException("The API returned invalid JSON.");
                }

                if (!pendingResponse.success)
                {
                    string message = pendingResponse.errors == null || pendingResponse.errors.Length == 0
                        ? "The API reported a validation failure."
                        : string.Join("\n", pendingResponse.errors.Select(error =>
                            error.sheet + " row " + error.row + ": " + error.message));
                    EditorUtility.DisplayDialog("Dialogue Import Failed", message, "OK");
                    return;
                }

                isDownloadingSheet = true;
                request = UnityWebRequest.Get(sheetCsvUrl);
                request.timeout = 30;
                request.SendWebRequest();
                return;
            }

            ImportResponse(pendingResponse, completedRequest.downloadHandler.text);
        }
        catch (Exception exception)
        {
            Debug.LogException(exception);
            EditorUtility.DisplayDialog("Dialogue Import Failed", exception.Message, "OK");
        }
        finally
        {
            completedRequest.Dispose();
            if (request == null)
            {
                EditorApplication.update -= PollRequest;
                pendingResponse = null;
                isDownloadingSheet = false;
            }

            Repaint();
        }
    }

    private void ImportResponse(DialogueApiResponse response, string sheetCsv)
    {
        ApplyLineOverrides(response.lines, sheetCsv);

        DialogueDatabase database = LoadOrCreateDatabase();
        List<DialogueAnchorDefinition> anchors = ConvertAnchors(response.anchors);
        List<DialogueEventDefinition> events = ConvertEvents(response.events);
        database.ReplaceData(
            ConvertGroups(response.groups, response.lines, anchors, events),
            anchors,
            events);

        EditorUtility.SetDirty(database);
        AssetDatabase.SaveAssets();
        AssetDatabase.Refresh();
        Selection.activeObject = database;
        EditorGUIUtility.PingObject(database);
        EditorUtility.DisplayDialog("Dialogue Import", "Dialogue data imported successfully.", "OK");
    }

    private static void ApplyLineOverrides(DialogueApiLine[] lines, string csv)
    {
        List<List<string>> rows = ParseCsv(csv);
        if (rows.Count == 0)
        {
            throw new InvalidOperationException("DialogueLines sheet is empty.");
        }

        int idColumn = rows[0].FindIndex(value => value.Trim() == "DialogueId");
        int sideColumn = rows[0].FindIndex(value => value.Trim() == "PortraitSide");
        int nameColumn = rows[0].FindIndex(value => value.Trim() == "Name");
        if (idColumn < 0 || sideColumn < 0 || nameColumn < 0)
        {
            throw new InvalidOperationException("DialogueLines requires DialogueId, PortraitSide and Name columns.");
        }

        Dictionary<string, string> sidesById = new Dictionary<string, string>(StringComparer.Ordinal);
        Dictionary<string, string> namesById = new Dictionary<string, string>(StringComparer.Ordinal);
        for (int i = 1; i < rows.Count; i++)
        {
            List<string> row = rows[i];
            string id = idColumn < row.Count ? row[idColumn].Trim() : string.Empty;
            if (string.IsNullOrWhiteSpace(id))
            {
                continue;
            }

            string side = sideColumn < row.Count ? row[sideColumn].Trim() : string.Empty;
            if (!string.Equals(side, "Left", StringComparison.OrdinalIgnoreCase) &&
                !string.Equals(side, "Right", StringComparison.OrdinalIgnoreCase))
            {
                throw new InvalidOperationException("DialogueLines row " + (i + 1) +
                    ": PortraitSide must be Left or Right.");
            }

            if (!sidesById.TryAdd(id, side))
            {
                throw new InvalidOperationException("DialogueLines row " + (i + 1) +
                    ": duplicate DialogueId " + id + ".");
            }

            namesById.Add(id, nameColumn < row.Count ? row[nameColumn].Trim() : string.Empty);
        }

        foreach (DialogueApiLine line in lines ?? new DialogueApiLine[0])
        {
            if (!sidesById.TryGetValue(line.DialogueId, out string side))
            {
                throw new InvalidOperationException("PortraitSide is missing for " + line.DialogueId + ".");
            }

            line.PortraitSide = side;
            line.Name = namesById[line.DialogueId];
        }
    }

    private static List<List<string>> ParseCsv(string csv)
    {
        List<List<string>> rows = new List<List<string>>();
        List<string> row = new List<string>();
        StringBuilder value = new StringBuilder();
        bool inQuotes = false;

        for (int i = 0; i < csv.Length; i++)
        {
            char current = csv[i];
            if (current == '"')
            {
                if (inQuotes && i + 1 < csv.Length && csv[i + 1] == '"')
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
                value.Clear();
            }
            else if ((current == '\r' || current == '\n') && !inQuotes)
            {
                if (current == '\r' && i + 1 < csv.Length && csv[i + 1] == '\n')
                {
                    i++;
                }

                row.Add(value.ToString());
                value.Clear();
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
            throw new InvalidOperationException("DialogueLines CSV has an unclosed quote.");
        }

        if (row.Count > 0 || value.Length > 0)
        {
            row.Add(value.ToString());
            rows.Add(row);
        }

        return rows;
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

    private DialogueDatabase LoadOrCreateDatabase()
    {
        string normalizedPath = assetPath.Replace('\\', '/');
        string directory = Path.GetDirectoryName(normalizedPath);
        if (!string.IsNullOrWhiteSpace(directory) && !Directory.Exists(directory))
        {
            Directory.CreateDirectory(directory);
            AssetDatabase.Refresh();
        }

        DialogueDatabase database = AssetDatabase.LoadAssetAtPath<DialogueDatabase>(normalizedPath);
        if (database != null)
        {
            return database;
        }

        database = CreateInstance<DialogueDatabase>();
        AssetDatabase.CreateAsset(database, normalizedPath);
        return database;
    }

    private List<DialogueGroupAsset> ConvertGroups(
        DialogueApiGroup[] source,
        DialogueApiLine[] lineSource,
        List<DialogueAnchorDefinition> anchors,
        List<DialogueEventDefinition> events)
    {
        string groupDirectory = "Assets/08.ScriptableObjects/Core/Dialogue/Groups";
        if (!Directory.Exists(groupDirectory))
        {
            Directory.CreateDirectory(groupDirectory);
            AssetDatabase.Refresh();
        }

        DialogueApiLine[] sourceLines = lineSource ?? new DialogueApiLine[0];
        return (source ?? new DialogueApiGroup[0])
            .Select(group =>
            {
                string path = groupDirectory + "/" + SanitizeFileName(group.GroupId) + ".asset";
                DialogueGroupAsset asset = AssetDatabase.LoadAssetAtPath<DialogueGroupAsset>(path);
                if (asset == null)
                {
                    asset = CreateInstance<DialogueGroupAsset>();
                    AssetDatabase.CreateAsset(asset, path);
                }

                List<DialogueLineDefinition> lines = ConvertLines(
                    sourceLines.Where(line => line.GroupId == group.GroupId).ToArray(), anchors, events);
                asset.ReplaceData(
                    group.GroupId,
                    ParseEnum(group.DefaultPresentationType, DialoguePresentationType.FixedPanel),
                    group.PauseGame,
                    group.Note,
                    lines);
                EditorUtility.SetDirty(asset);
                return asset;
            }).ToList();
    }

    private static List<DialogueLineDefinition> ConvertLines(
        DialogueApiLine[] source,
        List<DialogueAnchorDefinition> anchors,
        List<DialogueEventDefinition> events)
    {
        return (source ?? new DialogueApiLine[0])
            .OrderBy(line => line.GroupId)
            .ThenBy(line => line.Order)
            .Select(line =>
            {
                DialogueEventDefinition eventDefinition = events.Find(
                    gameEvent => gameEvent != null && gameEvent.EventId == line.EventId);
                if (!string.IsNullOrWhiteSpace(line.EventId) && eventDefinition == null)
                {
                    Debug.LogWarning("Dialogue event not found for line " + line.DialogueId + ": " + line.EventId);
                }

                return new DialogueLineDefinition
                {
                    DialogueId = line.DialogueId,
                    GroupId = line.GroupId,
                    Order = line.Order,
                    SpeakerId = line.SpeakerId,
                    Name = line.Name,
                    PortraitSide = ParseEnum(line.PortraitSide, DialoguePortraitSide.Left),
                    Text = line.Text,
                    Emotion = string.IsNullOrWhiteSpace(line.Emotion) ? "normal" : line.Emotion,
                    AnchorDefinition = anchors.Find(anchor => anchor != null && anchor.AnchorId == line.AnchorId),
                    EventDefinition = eventDefinition,
                    EventTiming = ParseEnum(line.EventTiming, DialogueEventTiming.After),
                    Note = line.Note
                };
            }).ToList();
    }

    private static List<DialogueAnchorDefinition> ConvertAnchors(DialogueApiAnchor[] source)
    {
        string directory = "Assets/08.ScriptableObjects/Core/Dialogue/Anchors";
        if (!Directory.Exists(directory))
        {
            Directory.CreateDirectory(directory);
            AssetDatabase.Refresh();
        }

        return (source ?? new DialogueApiAnchor[0]).Select(anchor =>
        {
            string path = directory + "/" + SanitizeFileName(anchor.AnchorId) + ".asset";
            DialogueAnchorDefinition definition = AssetDatabase.LoadAssetAtPath<DialogueAnchorDefinition>(path);
            if (definition == null)
            {
                definition = CreateInstance<DialogueAnchorDefinition>();
                AssetDatabase.CreateAsset(definition, path);
            }

            definition.SetData(
                anchor.AnchorId,
                ParseEnum(anchor.OwnerType, DialogueAnchorOwnerType.Scene),
                anchor.OwnerId,
                anchor.Description,
                anchor.Note);
            EditorUtility.SetDirty(definition);
            return definition;
        }).ToList();
    }

    private static List<DialogueEventDefinition> ConvertEvents(DialogueApiEvent[] source)
    {
        const string directory = "Assets/08.ScriptableObjects/Core/Dialogue/Events";
        if (!Directory.Exists(directory))
        {
            Directory.CreateDirectory(directory);
            AssetDatabase.Refresh();
        }

        Dictionary<string, DialogueEventDefinition> existingEvents =
            new Dictionary<string, DialogueEventDefinition>(StringComparer.Ordinal);
        foreach (string guid in AssetDatabase.FindAssets("t:DialogueEventDefinition", new[] { directory }))
        {
            DialogueEventDefinition existing = AssetDatabase.LoadAssetAtPath<DialogueEventDefinition>(
                AssetDatabase.GUIDToAssetPath(guid));
            if (existing != null && !string.IsNullOrWhiteSpace(existing.EventId))
            {
                if (existingEvents.ContainsKey(existing.EventId))
                {
                    Debug.LogWarning("Duplicate dialogue event asset: " + existing.EventId);
                }
                else
                {
                    existingEvents.Add(existing.EventId, existing);
                }
            }
        }

        List<DialogueEventDefinition> events = new List<DialogueEventDefinition>();
        HashSet<string> importedIds = new HashSet<string>(StringComparer.Ordinal);
        foreach (DialogueApiEvent gameEvent in source ?? new DialogueApiEvent[0])
        {
            if (string.IsNullOrWhiteSpace(gameEvent.EventId) || !importedIds.Add(gameEvent.EventId))
            {
                Debug.LogWarning("Dialogue event has an empty or duplicate EventId: " + gameEvent.EventId);
                continue;
            }

            existingEvents.TryGetValue(gameEvent.EventId, out DialogueEventDefinition definition);
            if (definition == null)
            {
                string path = directory + "/" + SanitizeFileName(gameEvent.EventId) + ".asset";
                if (AssetDatabase.LoadMainAssetAtPath(path) != null)
                {
                    Debug.LogError("Dialogue event asset path is already used: " + path);
                    continue;
                }

                definition = CreateInstance<DialogueEventDefinition>();
                AssetDatabase.CreateAsset(definition, path);
            }

            DialogueEventType type = ParseEnum(gameEvent.EventType, DialogueEventType.StartDialogue);
            ItemDefinition item = type == DialogueEventType.AcquireItem || type == DialogueEventType.RemoveItem
                ? definition.ItemDefinition : null;
            TutorialDefinition tutorial = type == DialogueEventType.ShowTutorial
                ? definition.TutorialDefinition : null;
            if (type == DialogueEventType.AcquireItem || type == DialogueEventType.RemoveItem)
            {
                ItemDefinition resolvedItem = FindItem(gameEvent.Parameter);
                if (resolvedItem != null)
                {
                    item = resolvedItem;
                }
                else
                {
                    Debug.LogWarning("Dialogue event item could not be resolved: " +
                        gameEvent.EventId + " -> " + gameEvent.Parameter);
                }
            }
            else if (type == DialogueEventType.ShowTutorial)
            {
                string tutorialId = string.IsNullOrWhiteSpace(gameEvent.Parameter)
                    ? gameEvent.EventId
                    : gameEvent.Parameter;
                TutorialDefinition resolvedTutorial = FindTutorial(tutorialId);
                if (resolvedTutorial != null)
                {
                    tutorial = resolvedTutorial;
                }
                else
                {
                    Debug.LogWarning("Dialogue tutorial could not be resolved: " +
                        gameEvent.EventId + " -> " + tutorialId);
                }
            }

            definition.ReplaceData(
                gameEvent.EventId,
                type,
                item,
                tutorial,
                type == DialogueEventType.AcquireItem || type == DialogueEventType.RemoveItem ||
                    type == DialogueEventType.ShowTutorial ? string.Empty : gameEvent.Parameter,
                gameEvent.Description,
                gameEvent.Note);
            EditorUtility.SetDirty(definition);
            events.Add(definition);
        }

        return events;
    }

    private static ItemDefinition FindItem(string itemId)
    {
        if (string.IsNullOrWhiteSpace(itemId))
        {
            return null;
        }

        foreach (string guid in AssetDatabase.FindAssets("t:ItemDefinition"))
        {
            ItemDefinition item = AssetDatabase.LoadAssetAtPath<ItemDefinition>(AssetDatabase.GUIDToAssetPath(guid));
            if (item != null && item.ItemId == itemId)
            {
                return item;
            }
        }

        return null;
    }

    private static TutorialDefinition FindTutorial(string tutorialId)
    {
        foreach (string guid in AssetDatabase.FindAssets("t:TutorialDefinition"))
        {
            TutorialDefinition tutorial = AssetDatabase.LoadAssetAtPath<TutorialDefinition>(AssetDatabase.GUIDToAssetPath(guid));
            if (tutorial != null && tutorial.TutorialId == tutorialId)
            {
                return tutorial;
            }
        }

        return null;
    }

    private static T ParseEnum<T>(string value, T defaultValue) where T : struct
    {
        return Enum.TryParse(value, true, out T parsed) ? parsed : defaultValue;
    }

    private static string SanitizeFileName(string value)
    {
        string fileName = string.IsNullOrWhiteSpace(value) ? "UnnamedGroup" : value;
        foreach (char invalidCharacter in Path.GetInvalidFileNameChars())
        {
            fileName = fileName.Replace(invalidCharacter, '_');
        }

        return fileName;
    }

    [Serializable] private sealed class DialogueApiResponse
    {
        public bool success;
        public DialogueApiGroup[] groups;
        public DialogueApiLine[] lines;
        public DialogueApiAnchor[] anchors;
        public DialogueApiEvent[] events;
        public DialogueApiError[] errors;
    }

    [Serializable] private sealed class DialogueApiGroup
    {
        public string GroupId;
        public string DefaultPresentationType;
        public bool PauseGame;
        public string Note;
    }

    [Serializable] private sealed class DialogueApiLine
    {
        public string DialogueId;
        public string GroupId;
        public int Order;
        public string SpeakerId;
        public string Name;
        public string PortraitSide;
        public string Text;
        public string Emotion;
        public string AnchorId;
        public string EventId;
        public string EventTiming;
        public string Note;
    }

    [Serializable] private sealed class DialogueApiAnchor
    {
        public string AnchorId;
        public string OwnerType;
        public string OwnerId;
        public string Description;
        public string Note;
    }

    [Serializable] private sealed class DialogueApiEvent
    {
        public string EventId;
        public string EventType;
        public string Parameter;
        public string Description;
        public string Note;
    }

    [Serializable] private sealed class DialogueApiError
    {
        public string code;
        public string sheet;
        public int row;
        public string message;
    }
}
#endif

