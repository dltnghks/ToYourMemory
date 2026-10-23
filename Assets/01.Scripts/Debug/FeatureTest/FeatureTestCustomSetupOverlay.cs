using System;
using System.Collections.Generic;
using System.Text;
using UnityEngine;

[DisallowMultipleComponent]
public sealed class FeatureTestCustomSetupOverlay : MonoBehaviour
{
    [SerializeField] private FeatureTestCatalog catalog;

    private readonly List<SceneDefinition> sceneOptions = new List<SceneDefinition>();
    private readonly List<ItemDefinition> itemOptions = new List<ItemDefinition>();
    private readonly List<AlbumEntryDefinition> albumOptions = new List<AlbumEntryDefinition>();
    private readonly List<AlbumMemoryDefinition> memoryOptions = new List<AlbumMemoryDefinition>();
    private readonly List<PuzzleDefinition> puzzleOptions = new List<PuzzleDefinition>();
    private readonly List<FeatureTestCase> quickCases = new List<FeatureTestCase>();
    private readonly List<FeatureTestSessionCase> customCases = new List<FeatureTestSessionCase>();

    private FeatureTestSessionConfig sessionConfig;
    private string[] sceneLabels = Array.Empty<string>();
    private string[] itemLabels = Array.Empty<string>();
    private string[] albumLabels = Array.Empty<string>();
    private string[] memoryLabels = Array.Empty<string>();
    private string[] puzzleLabels = Array.Empty<string>();
    private string[] puzzleStateLabels = Array.Empty<string>();
    private int sceneIndex;
    private int itemIndex;
    private int albumIndex;
    private int memoryIndex;
    private int puzzleIndex;
    private int puzzleStateIndex = (int)PuzzleState.Available;
    private int customCaseIndex = -1;
    private string quantityText = "1";
    private string customCaseName = "Custom Case 1";
    private string feedback;
    private const float WindowMargin = 24f;
    private const float WindowGap = 16f;
    private const int QuickPresetWindowId = 17001;
    private const int CustomSetupWindowId = 17002;

    private Vector2 quickPresetScrollPosition;
    private Vector2 customSetupScrollPosition;
    private GUIStyle headerStyle;
    private GUIStyle bodyStyle;
    private GUIStyle summaryStyle;
    private GUIStyle buttonStyle;
    private GUIStyle textFieldStyle;
    private GUIStyle windowStyle;

    private void OnGUI()
    {
        EnsureInitialized();
        EnsureStyles();

        float availableWidth = Mathf.Max(640f, Screen.width - (WindowMargin * 2f) - WindowGap);
        float quickPresetWidth = Mathf.Clamp(availableWidth * 0.35f, 320f, 520f);
        float customSetupWidth = availableWidth - quickPresetWidth;
        float windowHeight = Mathf.Max(420f, Screen.height - (WindowMargin * 2f));

        Rect quickPresetRect = new Rect(WindowMargin, WindowMargin, quickPresetWidth, windowHeight);
        Rect customSetupRect = new Rect(
            WindowMargin + quickPresetWidth + WindowGap,
            WindowMargin,
            customSetupWidth,
            windowHeight);

        GUI.Window(QuickPresetWindowId, quickPresetRect, DrawQuickPresetWindow, "QUICK PRESETS", windowStyle);
        GUI.Window(CustomSetupWindowId, customSetupRect, DrawCustomSetupWindow, "CUSTOM SETUP", windowStyle);
    }

    private void DrawQuickPresetWindow(int windowId)
    {
        GUILayout.BeginVertical();
        GUILayout.Label("Prepared profile scenarios. Select one to apply it and load its target scene.", bodyStyle);
        GUILayout.Space(6f);

        quickPresetScrollPosition = GUILayout.BeginScrollView(quickPresetScrollPosition);
        DrawQuickPresets();
        DrawFeedback();
        GUILayout.EndScrollView();
        GUILayout.EndVertical();
    }

    private void DrawCustomSetupWindow(int windowId)
    {
        GUILayout.BeginVertical();

        if (catalog == null)
        {
            GUILayout.Label(
                "Missing FeatureTestCatalog. Use ToYourMemory > Testing > Feature Test Hub > Refresh Custom Setup Catalog.",
                bodyStyle);
            GUILayout.EndVertical();
            return;
        }

        GUILayout.Label("Build a temporary state, then load it or save it as a session-only custom case.", bodyStyle);
        GUILayout.Space(6f);

        customSetupScrollPosition = GUILayout.BeginScrollView(customSetupScrollPosition);
        DrawCustomSetupHeader();
        DrawTargetScene();
        DrawInventory();
        DrawAlbumEntries();
        DrawAlbumMemories();
        DrawPuzzleStates();

        GUILayout.Space(8f);
        GUILayout.Label("CURRENT SETUP", headerStyle);
        GUILayout.Label(BuildSummary(), summaryStyle);

        GUILayout.Space(8f);
        GUILayout.BeginHorizontal();
        if (GUILayout.Button("Clear Custom State", buttonStyle, GUILayout.Height(42f)))
        {
            sessionConfig.Clear();
            feedback = "Custom state cleared. Target scene was kept.";
        }

        if (GUILayout.Button("Apply & Load", buttonStyle, GUILayout.Height(42f)))
        {
            ApplyAndLoad();
        }
        GUILayout.EndHorizontal();

        DrawCustomCases();
        DrawFeedback();

        GUILayout.EndScrollView();
        GUILayout.EndVertical();
    }

    private void DrawFeedback()
    {
        if (string.IsNullOrWhiteSpace(feedback))
        {
            return;
        }

        GUILayout.Space(8f);
        GUILayout.Label(feedback, bodyStyle);
    }


    private void DrawQuickPresets()
    {
        if (quickCases.Count == 0)
        {
            GUILayout.Label("No FeatureTestCase assets are assigned.", bodyStyle);
            return;
        }

        for (int i = 0; i < quickCases.Count; i++)
        {
            FeatureTestCase testCase = quickCases[i];
            GUILayout.BeginVertical(GUI.skin.box);
            if (GUILayout.Button(string.Format("[{0}] {1}", testCase.Category, testCase.DisplayName), buttonStyle, GUILayout.Height(42f)))
            {
                bool didStart = FeatureTestRunner.ApplyAndLoad(testCase);
                feedback = didStart
                    ? string.Format("Loading {0} with {1}.", testCase.TargetScene, testCase.DisplayName)
                    : "Could not start the preset. Check the Console.";
            }

            if (!string.IsNullOrWhiteSpace(testCase.Instructions))
            {
                GUILayout.Label(testCase.Instructions, bodyStyle);
            }

            GUILayout.EndVertical();
        }
    }

    private void DrawCustomSetupHeader()
    {
        GUILayout.Label("Temporary state only. Existing FeatureTestProfile assets are never changed.", bodyStyle);
    }

    private void DrawCustomCases()
    {
        GUILayout.Space(12f);
        GUILayout.Label("CUSTOM CASES", headerStyle);
        GUILayout.Label("Save the current custom setup for this Play Mode session. Delete removes only this session entry.", bodyStyle);

        GUILayout.BeginHorizontal();
        customCaseName = GUILayout.TextField(customCaseName, textFieldStyle);
        if (GUILayout.Button("Add Current Setup", buttonStyle, GUILayout.Width(180f), GUILayout.Height(36f)))
        {
            AddCustomCase();
        }
        GUILayout.EndHorizontal();

        if (customCases.Count == 0)
        {
            GUILayout.Label("No custom cases yet.", bodyStyle);
            return;
        }

        string[] labels = BuildCustomCaseLabels();
        customCaseIndex = GUILayout.SelectionGrid(customCaseIndex, labels, 1, buttonStyle);
        customCaseIndex = Mathf.Clamp(customCaseIndex, 0, customCases.Count - 1);

        GUILayout.BeginHorizontal();
        if (GUILayout.Button("Load Selected Case", buttonStyle, GUILayout.Height(36f)))
        {
            sessionConfig = customCases[customCaseIndex].SessionConfig.Clone();
            sceneIndex = FindSceneIndex(sessionConfig.TargetScene);
            feedback = string.Format("Loaded custom case: {0}", customCases[customCaseIndex].Name);
        }

        if (GUILayout.Button("Delete Selected Case", buttonStyle, GUILayout.Height(36f)))
        {
            string deletedName = customCases[customCaseIndex].Name;
            customCases.RemoveAt(customCaseIndex);
            customCaseIndex = customCases.Count == 0 ? -1 : Mathf.Clamp(customCaseIndex, 0, customCases.Count - 1);
            feedback = string.Format("Deleted custom case: {0}", deletedName);
        }
        GUILayout.EndHorizontal();
    }

    private void AddCustomCase()
    {
        string caseName = string.IsNullOrWhiteSpace(customCaseName)
            ? string.Format("Custom Case {0}", customCases.Count + 1)
            : customCaseName.Trim();

        customCases.Add(new FeatureTestSessionCase(caseName, sessionConfig.Clone()));
        customCaseIndex = customCases.Count - 1;
        customCaseName = string.Format("Custom Case {0}", customCases.Count + 1);
        feedback = string.Format("Added custom case: {0}", caseName);
    }

    private void LoadQuickCases()
    {
        FeatureTestHubView hubView = GetComponentInParent<FeatureTestHubView>();
        if (hubView == null)
        {
            return;
        }

        for (int i = 0; i < hubView.TestCases.Count; i++)
        {
            FeatureTestCase testCase = hubView.TestCases[i];
            if (testCase != null && !quickCases.Contains(testCase))
            {
                quickCases.Add(testCase);
            }
        }
    }

    private string[] BuildCustomCaseLabels()
    {
        string[] labels = new string[customCases.Count];
        for (int i = 0; i < customCases.Count; i++)
        {
            labels[i] = string.Format("{0} ({1})", customCases[i].Name, customCases[i].SessionConfig.TargetScene);
        }

        return labels;
    }

    private void DrawTargetScene()
    {
        GUILayout.Space(8f);
        GUILayout.Label("Target Scene", headerStyle);
        int selectedIndex = GUILayout.SelectionGrid(sceneIndex, sceneLabels, 1, buttonStyle);
        if (selectedIndex != sceneIndex && sceneOptions.Count > 0)
        {
            sceneIndex = selectedIndex;
            sessionConfig.TargetScene = sceneOptions[sceneIndex].SceneId;
        }
    }

    private void DrawInventory()
    {
        GUILayout.Space(8f);
        GUILayout.Label("Inventory", headerStyle);
        int selectedIndex = GUILayout.SelectionGrid(itemIndex, itemLabels, 2, buttonStyle);
        if (selectedIndex != itemIndex && itemOptions.Count > 0)
        {
            itemIndex = selectedIndex;
            quantityText = sessionConfig.GetItemQuantity(itemOptions[itemIndex]).ToString();
        }

        GUILayout.BeginHorizontal();
        GUILayout.Label("Quantity", GUILayout.Width(72f));
        quantityText = GUILayout.TextField(quantityText, textFieldStyle, GUILayout.Width(110f));
        if (GUILayout.Button("Set Item", buttonStyle, GUILayout.Height(36f)))
        {
            SetItemQuantity();
        }
        GUILayout.EndHorizontal();
        GUILayout.Label("Use 0 to remove the selected item. Values are limited by each item stack size.", bodyStyle);
    }

    private void DrawAlbumEntries()
    {
        GUILayout.Space(8f);
        GUILayout.Label("Album Entries", headerStyle);
        int selectedIndex = GUILayout.SelectionGrid(albumIndex, albumLabels, 1, buttonStyle);
        if (selectedIndex != albumIndex && albumOptions.Count > 0)
        {
            albumIndex = selectedIndex;
        }

        if (albumOptions.Count > 0)
        {
            AlbumEntryDefinition entry = albumOptions[albumIndex];
            bool isAcquired = sessionConfig.IsAlbumEntryAcquired(entry);
            if (GUILayout.Button(isAcquired ? "Remove Selected Entry" : "Acquire Selected Entry", buttonStyle, GUILayout.Height(36f)))
            {
                sessionConfig.SetAlbumEntryAcquired(entry, !isAcquired);
            }
        }
    }

    private void DrawAlbumMemories()
    {
        GUILayout.Space(8f);
        GUILayout.Label("Album Memories", headerStyle);
        int selectedIndex = GUILayout.SelectionGrid(memoryIndex, memoryLabels, 1, buttonStyle);
        if (selectedIndex != memoryIndex && memoryOptions.Count > 0)
        {
            memoryIndex = selectedIndex;
        }

        if (memoryOptions.Count > 0)
        {
            AlbumMemoryDefinition memory = memoryOptions[memoryIndex];
            bool isAcquired = sessionConfig.IsAlbumMemoryAcquired(memory);
            if (GUILayout.Button(isAcquired ? "Remove Selected Memory" : "Acquire Selected Memory", buttonStyle, GUILayout.Height(36f)))
            {
                sessionConfig.SetAlbumMemoryAcquired(memory, !isAcquired);
            }
        }
    }
    private void DrawPuzzleStates()
    {
        GUILayout.Space(8f);
        GUILayout.Label("Puzzle State", headerStyle);
        int selectedIndex = GUILayout.SelectionGrid(puzzleIndex, puzzleLabels, 2, buttonStyle);
        if (selectedIndex != puzzleIndex && puzzleOptions.Count > 0)
        {
            puzzleIndex = selectedIndex;
        }

        puzzleStateIndex = GUILayout.Toolbar(puzzleStateIndex, puzzleStateLabels, buttonStyle);
        if (puzzleOptions.Count > 0 && GUILayout.Button("Set Selected Puzzle State", buttonStyle, GUILayout.Height(36f)))
        {
            sessionConfig.SetPuzzleState(puzzleOptions[puzzleIndex], (PuzzleState)puzzleStateIndex);
        }

        GUILayout.Label("Direct play opens a puzzle after loading and skips scene-start dialogue. Supply its items and prerequisite progress above.", bodyStyle);
        if (puzzleOptions.Count > 0 && GUILayout.Button("Open Selected Puzzle After Loading", buttonStyle, GUILayout.Height(36f)))
        {
            sessionConfig.PuzzleToOpen = puzzleOptions[puzzleIndex];
            sessionConfig.SetPuzzleState(sessionConfig.PuzzleToOpen, PuzzleState.Available);
        }

        if (sessionConfig.PuzzleToOpen != null && GUILayout.Button("Use Normal Scene Entry", buttonStyle, GUILayout.Height(32f)))
        {
            sessionConfig.PuzzleToOpen = null;
        }
    }

    private void ApplyAndLoad()
    {
        if (sceneOptions.Count == 0)
        {
            feedback = "No playable scene is configured.";
            return;
        }

        sessionConfig.TargetScene = sceneOptions[sceneIndex].SceneId;
        bool didStart = FeatureTestRunner.ApplyAndLoad(sessionConfig);
        feedback = didStart
            ? string.Format("Loading {0} with the custom setup.", sessionConfig.TargetScene)
            : "Could not start the custom setup. Check the Console.";
    }

    private void SetItemQuantity()
    {
        if (itemOptions.Count == 0)
        {
            feedback = "No inventory item is configured.";
            return;
        }

        if (!int.TryParse(quantityText, out int quantity))
        {
            feedback = "Quantity must be a whole number.";
            return;
        }

        ItemDefinition item = itemOptions[itemIndex];
        sessionConfig.SetItemQuantity(item, quantity);
        quantityText = sessionConfig.GetItemQuantity(item).ToString();
    }

    private void EnsureInitialized()
    {
        if (sessionConfig != null)
        {
            return;
        }

        sessionConfig = new FeatureTestSessionConfig();
        LoadQuickCases();
        if (catalog == null)
        {
            return;
        }

        AddPlayableScenes();
        AddOptions(catalog.Items, itemOptions);
        AddOptions(catalog.AlbumEntries, albumOptions);
        AddOptions(catalog.AlbumMemories, memoryOptions);
        AddOptions(catalog.Puzzles, puzzleOptions);

        sceneLabels = BuildSceneLabels();
        itemLabels = BuildItemLabels();
        albumLabels = BuildAlbumLabels();
        memoryLabels = BuildMemoryLabels();
        puzzleLabels = BuildPuzzleLabels();
        puzzleStateLabels = Enum.GetNames(typeof(PuzzleState));

        sceneIndex = FindSceneIndex(SceneId.Chapter01Attic);
        if (sceneOptions.Count > 0)
        {
            sessionConfig.TargetScene = sceneOptions[sceneIndex].SceneId;
        }
    }

    private void AddPlayableScenes()
    {
        for (int i = 0; i < catalog.Scenes.Count; i++)
        {
            SceneDefinition scene = catalog.Scenes[i];
            if (scene != null && IsPlayableScene(scene.SceneId) && !sceneOptions.Contains(scene))
            {
                sceneOptions.Add(scene);
            }
        }
    }

    private static void AddOptions<T>(IReadOnlyList<T> source, List<T> destination) where T : UnityEngine.Object
    {
        for (int i = 0; i < source.Count; i++)
        {
            T entry = source[i];
            if (entry != null && !destination.Contains(entry))
            {
                destination.Add(entry);
            }
        }
    }

    private void EnsureStyles()
    {
        if (headerStyle != null)
        {
            return;
        }

        headerStyle = new GUIStyle(GUI.skin.label)
        {
            fontStyle = FontStyle.Bold,
            fontSize = 22,
            wordWrap = true
        };
        bodyStyle = new GUIStyle(GUI.skin.label)
        {
            fontSize = 18,
            wordWrap = true
        };
        summaryStyle = new GUIStyle(GUI.skin.label)
        {
            fontSize = 18,
            wordWrap = true,
            richText = false
        };
        buttonStyle = new GUIStyle(GUI.skin.button)
        {
            fontSize = 18,
            wordWrap = true,
            alignment = TextAnchor.MiddleCenter
        };
        textFieldStyle = new GUIStyle(GUI.skin.textField)
        {
            fontSize = 18
        };
        windowStyle = new GUIStyle(GUI.skin.window)
        {
            fontSize = 24,
            fontStyle = FontStyle.Bold
        };
    }

    private string[] BuildSceneLabels()
    {
        string[] labels = new string[sceneOptions.Count];
        for (int i = 0; i < sceneOptions.Count; i++)
        {
            labels[i] = string.Format("{0} ({1})", sceneOptions[i].SceneId, sceneOptions[i].SceneName);
        }

        return labels;
    }

    private string[] BuildItemLabels()
    {
        string[] labels = new string[itemOptions.Count];
        for (int i = 0; i < itemOptions.Count; i++)
        {
            labels[i] = itemOptions[i].DisplayName;
        }

        return labels;
    }

    private string[] BuildAlbumLabels()
    {
        string[] labels = new string[albumOptions.Count];
        for (int i = 0; i < albumOptions.Count; i++)
        {
            labels[i] = GetAlbumLabel(albumOptions[i]);
        }

        return labels;
    }

    private string[] BuildMemoryLabels()
    {
        string[] labels = new string[memoryOptions.Count];
        for (int i = 0; i < memoryOptions.Count; i++)
        {
            labels[i] = GetMemoryLabel(memoryOptions[i]);
        }

        return labels;
    }
    private string[] BuildPuzzleLabels()
    {
        string[] labels = new string[puzzleOptions.Count];
        for (int i = 0; i < puzzleOptions.Count; i++)
        {
            labels[i] = puzzleOptions[i].DisplayName;
        }

        return labels;
    }

    private string BuildSummary()
    {
        StringBuilder builder = new StringBuilder();
        builder.Append("Scene: ");
        builder.AppendLine(sessionConfig.TargetScene.ToString());
        builder.Append("Direct puzzle: ");
        builder.AppendLine(sessionConfig.PuzzleToOpen != null ? sessionConfig.PuzzleToOpen.DisplayName : "None (normal scene entry)");

        builder.Append("Items: ");
        builder.AppendLine(sessionConfig.ItemQuantities.Count.ToString());
        foreach (KeyValuePair<ItemDefinition, int> item in sessionConfig.ItemQuantities)
        {
            builder.Append("  - ");
            builder.Append(item.Key.DisplayName);
            builder.Append(" x");
            builder.AppendLine(item.Value.ToString());
        }

        builder.Append("Album: ");
        builder.AppendLine(sessionConfig.AcquiredAlbumEntries.Count.ToString());
        foreach (AlbumEntryDefinition entry in sessionConfig.AcquiredAlbumEntries)
        {
            builder.Append("  - ");
            builder.AppendLine(GetAlbumLabel(entry));
        }

        builder.Append("Memories: ");
        builder.AppendLine(sessionConfig.AcquiredAlbumMemories.Count.ToString());
        foreach (AlbumMemoryDefinition memory in sessionConfig.AcquiredAlbumMemories)
        {
            builder.Append("  - ");
            builder.AppendLine(GetMemoryLabel(memory));
        }
        builder.Append("Puzzles: ");
        builder.AppendLine(sessionConfig.PuzzleStates.Count.ToString());
        foreach (KeyValuePair<PuzzleDefinition, PuzzleState> puzzle in sessionConfig.PuzzleStates)
        {
            builder.Append("  - ");
            builder.Append(puzzle.Key.DisplayName);
            builder.Append(": ");
            builder.AppendLine(puzzle.Value.ToString());
        }

        return builder.ToString();
    }

    private int FindSceneIndex(SceneId sceneId)
    {
        for (int i = 0; i < sceneOptions.Count; i++)
        {
            if (sceneOptions[i].SceneId == sceneId)
            {
                return i;
            }
        }

        return 0;
    }

    private static bool IsPlayableScene(SceneId sceneId)
    {
        switch (sceneId)
        {
            case SceneId.Chapter01Attic:
            case SceneId.Chapter02Stairs:
            case SceneId.Chapter03LivingRoom:
            case SceneId.Chapter04Hallway:
            case SceneId.Chapter05OwnerRoom:
            case SceneId.TestScene:
                return true;
            default:
                return false;
        }
    }

    private static string GetMemoryLabel(AlbumMemoryDefinition memory)
    {
        if (memory == null)
        {
            return "No album memories";
        }

        return string.IsNullOrWhiteSpace(memory.PhotoTitle) ? memory.name : memory.PhotoTitle;
    }
    private static string GetAlbumLabel(AlbumEntryDefinition entry)
    {
        if (entry == null)
        {
            return "No album entries";
        }

        return string.IsNullOrWhiteSpace(entry.DisplayName) ? entry.name : entry.DisplayName;
    }
}



