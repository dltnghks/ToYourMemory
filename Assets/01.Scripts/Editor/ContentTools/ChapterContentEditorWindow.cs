using System.Collections.Generic;
using UnityEditor;
using UnityEngine;

public sealed class ChapterContentEditorWindow : EditorWindow
{
    private const string MenuPath = "ToYourMemory/Content/Chapter Content Editor";
    private const string WindowTitle = "Chapter Content";
    private const string DefaultRootPath = "Assets/08.ScriptableObjects/Core/ChapterContent";

    private readonly List<ChapterDefinition> chapters = new List<ChapterDefinition>();

    private Vector2 listScroll;
    private Vector2 detailScroll;
    private ChapterDefinition selectedChapter;
    private Object selectedContent;
    private Editor selectedContentEditor;
    private string newItemName = "NewItem";
    private string newRecipeName = "NewRecipe";
    private string newPuzzleName = "NewPuzzle";

    [MenuItem(MenuPath, false, 100)]
    public static void Open()
    {
        ChapterContentEditorWindow window = GetWindow<ChapterContentEditorWindow>(WindowTitle);
        window.minSize = new Vector2(920f, 540f);
        window.RefreshChapters();
        window.Show();
    }

    private void OnEnable()
    {
        RefreshChapters();
    }

    private void OnDisable()
    {
        DestroySelectedContentEditor();
    }

    private void OnGUI()
    {
        DrawToolbar();
        DrawChapterSelector();

        EditorGUILayout.BeginHorizontal();
        DrawContentListPanel();
        DrawContentDetailPanel();
        EditorGUILayout.EndHorizontal();
    }

    private void DrawToolbar()
    {
        EditorGUILayout.BeginHorizontal(EditorStyles.toolbar);
        if (GUILayout.Button("Refresh", EditorStyles.toolbarButton, GUILayout.Width(70f)))
        {
            RefreshChapters();
        }

        GUILayout.FlexibleSpace();
        EditorGUILayout.LabelField(DefaultRootPath, EditorStyles.miniLabel);
        EditorGUILayout.EndHorizontal();
    }

    private void DrawChapterSelector()
    {
        EditorGUILayout.BeginVertical(EditorStyles.helpBox);
        EditorGUILayout.LabelField("Chapters", EditorStyles.boldLabel);

        if (chapters.Count == 0)
        {
            EditorGUILayout.HelpBox("No ChapterDefinition assets found.", MessageType.Warning);
            EditorGUILayout.EndVertical();
            return;
        }

        int currentIndex = Mathf.Max(0, chapters.IndexOf(selectedChapter));
        int nextIndex = GUILayout.Toolbar(currentIndex, BuildChapterLabels());
        if (nextIndex >= 0 && nextIndex < chapters.Count && chapters[nextIndex] != selectedChapter)
        {
            SelectChapter(chapters[nextIndex]);
        }

        DrawSelectedChapterInfo();
        EditorGUILayout.EndVertical();
    }

    private void DrawSelectedChapterInfo()
    {
        if (selectedChapter == null)
        {
            return;
        }

        EditorGUILayout.Space();
        EditorGUILayout.LabelField("Chapter Info", EditorStyles.boldLabel);
        EditorGUILayout.LabelField(GetAssetPath(selectedChapter), EditorStyles.miniLabel);

        SerializedObject chapterObject = new SerializedObject(selectedChapter);
        chapterObject.Update();
        EditorGUILayout.BeginVertical(EditorStyles.helpBox);
        DrawChapterInfoField(chapterObject, "chapterId");
        DrawChapterInfoField(chapterObject, "displayName");
        DrawChapterInfoField(chapterObject, "sceneId");
        DrawChapterInfoField(chapterObject, "mainNpcId");
        DrawChapterInfoField(chapterObject, "memorySymbolId");
        EditorGUILayout.EndVertical();
        chapterObject.ApplyModifiedProperties();
    }

    private void DrawChapterInfoField(SerializedObject chapterObject, string propertyName)
    {
        SerializedProperty property = chapterObject.FindProperty(propertyName);
        if (property != null)
        {
            EditorGUILayout.PropertyField(property);
        }
    }

    private void DrawContentListPanel()
    {
        EditorGUILayout.BeginVertical(GUILayout.Width(390f));

        if (selectedChapter == null)
        {
            EditorGUILayout.HelpBox("Select a chapter to edit its content.", MessageType.Info);
            EditorGUILayout.EndVertical();
            return;
        }

        SerializedObject chapterObject = new SerializedObject(selectedChapter);
        chapterObject.Update();

        EditorGUILayout.LabelField("Create", EditorStyles.boldLabel);
        DrawCreateButtons(chapterObject);
        EditorGUILayout.Space();

        listScroll = EditorGUILayout.BeginScrollView(listScroll);
        EditorGUILayout.LabelField("Content", EditorStyles.boldLabel);
        DrawListSection(chapterObject, "items", "Items");
        DrawListSection(chapterObject, "combinationRecipes", "Combination Recipes");
        DrawListSection(chapterObject, "puzzles", "Puzzles");
        EditorGUILayout.EndScrollView();

        chapterObject.ApplyModifiedProperties();
        EditorGUILayout.EndVertical();
    }

    private void DrawCreateButtons(SerializedObject chapterObject)
    {
        EditorGUILayout.BeginVertical(EditorStyles.helpBox);
        DrawCreateButton<ItemDefinition>(chapterObject, "items", "Item", "Inventory", "itemId", ref newItemName);
        DrawCreateButton<ItemCombinationRecipe>(chapterObject, "combinationRecipes", "Recipe", "Inventory", "recipeId", ref newRecipeName);
        DrawCreateButton<PuzzleDefinition>(chapterObject, "puzzles", "Puzzle", "Puzzle", "puzzleId", ref newPuzzleName);
        EditorGUILayout.EndVertical();
    }

    private void DrawCreateButton<T>(
        SerializedObject chapterObject,
        string propertyName,
        string label,
        string folderName,
        string idPropertyName,
        ref string assetName) where T : ScriptableObject
    {
        EditorGUILayout.BeginHorizontal();
        EditorGUILayout.LabelField(label, GUILayout.Width(54f));
        assetName = EditorGUILayout.TextField(assetName);

        if (!GUILayout.Button("Create", GUILayout.Width(70f)))
        {
            EditorGUILayout.EndHorizontal();
            return;
        }

        SerializedProperty property = chapterObject.FindProperty(propertyName);
        if (property == null)
        {
            EditorGUILayout.EndHorizontal();
            return;
        }

        T asset = CreateContentAsset<T>(assetName, folderName, idPropertyName);
        if (asset == null)
        {
            EditorGUILayout.EndHorizontal();
            return;
        }

        AddObjectToList(property, asset);
        SelectContent(asset);
        EditorGUILayout.EndHorizontal();
    }

    private void DrawContentDetailPanel()
    {
        EditorGUILayout.BeginVertical();
        EditorGUILayout.LabelField("Info", EditorStyles.boldLabel);
        detailScroll = EditorGUILayout.BeginScrollView(detailScroll);
        DrawSelectedContentInspector();
        EditorGUILayout.EndScrollView();
        EditorGUILayout.EndVertical();
    }

    private void DrawListSection(
        SerializedObject chapterObject,
        string propertyName,
        string title)
    {
        SerializedProperty property = chapterObject.FindProperty(propertyName);
        if (property == null)
        {
            return;
        }

        EditorGUILayout.BeginVertical(EditorStyles.helpBox);
        EditorGUI.indentLevel++;
        property.isExpanded = EditorGUILayout.Foldout(property.isExpanded, $"{title} ({property.arraySize})", true);
        if (property.isExpanded)
        {
            for (int i = 0; i < property.arraySize; i++)
            {
                SerializedProperty element = property.GetArrayElementAtIndex(i);
                EditorGUILayout.BeginHorizontal();
                EditorGUILayout.PropertyField(element, GUIContent.none);

                Object current = element.objectReferenceValue;
                GUI.enabled = current != null;
                if (GUILayout.Button("Edit", GUILayout.Width(48f)))
                {
                    SelectContent(current);
                }
                GUI.enabled = true;

                if (GUILayout.Button("-", GUILayout.Width(24f)))
                {
                    property.DeleteArrayElementAtIndex(i);
                    break;
                }

                EditorGUILayout.EndHorizontal();
            }

            if (GUILayout.Button("Add Slot"))
            {
                property.arraySize++;
            }
        }
        EditorGUI.indentLevel--;

        EditorGUILayout.EndVertical();
    }

    private void DrawSelectedContentInspector()
    {
        selectedContent = EditorGUILayout.ObjectField(selectedContent, typeof(Object), false);
        if (selectedContent == null)
        {
            DestroySelectedContentEditor();
            EditorGUILayout.HelpBox("Select an item, recipe, or puzzle from the left panel.", MessageType.Info);
            return;
        }

        if (selectedContentEditor == null || selectedContentEditor.target != selectedContent)
        {
            DestroySelectedContentEditor();
            selectedContentEditor = Editor.CreateEditor(selectedContent);
        }

        EditorGUILayout.BeginVertical(EditorStyles.helpBox);
        selectedContentEditor.OnInspectorGUI();
        EditorGUILayout.EndVertical();
    }

    private T CreateContentAsset<T>(string assetName, string folderName, string idPropertyName) where T : ScriptableObject
    {
        string folder = EnsureChapterContentFolder(folderName);
        string sanitizedName = SanitizeAssetName(assetName, typeof(T).Name);
        string path = AssetDatabase.GenerateUniqueAssetPath($"{folder}/{selectedChapter.ChapterId}_{sanitizedName}.asset");

        T asset = CreateInstance<T>();
        SetDefaultId(asset, idPropertyName, path);

        AssetDatabase.CreateAsset(asset, path);
        AssetDatabase.SaveAssets();
        AssetDatabase.Refresh();
        EditorGUIUtility.PingObject(asset);
        return asset;
    }

    private void SetDefaultId(Object asset, string idPropertyName, string assetPath)
    {
        SerializedObject serializedObject = new SerializedObject(asset);
        SerializedProperty idProperty = serializedObject.FindProperty(idPropertyName);
        if (idProperty != null && idProperty.propertyType == SerializedPropertyType.String)
        {
            idProperty.stringValue = BuildDefaultId(assetPath);
            serializedObject.ApplyModifiedPropertiesWithoutUndo();
        }
    }

    private string BuildDefaultId(string assetPath)
    {
        string fileName = System.IO.Path.GetFileNameWithoutExtension(assetPath);
        return fileName.Replace(" ", "_").Replace("-", "_").ToLowerInvariant();
    }

    private string SanitizeAssetName(string assetName, string fallback)
    {
        string name = string.IsNullOrWhiteSpace(assetName) ? fallback : assetName.Trim();
        foreach (char invalidChar in System.IO.Path.GetInvalidFileNameChars())
        {
            name = name.Replace(invalidChar.ToString(), string.Empty);
        }

        return string.IsNullOrWhiteSpace(name) ? fallback : name;
    }

    private string EnsureChapterContentFolder(string folderName)
    {
        EnsureFolder("Assets", "08.ScriptableObjects");
        EnsureFolder("Assets/08.ScriptableObjects", "Core");
        EnsureFolder("Assets/08.ScriptableObjects/Core", "ChapterContent");

        string chapterFolder = $"{DefaultRootPath}/{selectedChapter.ChapterId}";
        EnsureFolder(DefaultRootPath, selectedChapter.ChapterId.ToString());

        string contentFolder = $"{chapterFolder}/{folderName}";
        EnsureFolder(chapterFolder, folderName);
        return contentFolder;
    }

    private void EnsureFolder(string parent, string child)
    {
        string path = $"{parent}/{child}";
        if (!AssetDatabase.IsValidFolder(path))
        {
            AssetDatabase.CreateFolder(parent, child);
        }
    }

    private void AddObjectToList(SerializedProperty listProperty, Object asset)
    {
        listProperty.arraySize++;
        SerializedProperty element = listProperty.GetArrayElementAtIndex(listProperty.arraySize - 1);
        element.objectReferenceValue = asset;
        listProperty.serializedObject.ApplyModifiedProperties();
        EditorUtility.SetDirty(selectedChapter);
    }

    private void SelectChapter(ChapterDefinition chapter)
    {
        selectedChapter = chapter;
        selectedContent = null;
        DestroySelectedContentEditor();
    }

    private void SelectContent(Object content)
    {
        selectedContent = content;
        DestroySelectedContentEditor();
    }

    private void RefreshChapters()
    {
        chapters.Clear();
        string[] guids = AssetDatabase.FindAssets("t:ChapterDefinition");
        foreach (string guid in guids)
        {
            string path = AssetDatabase.GUIDToAssetPath(guid);
            ChapterDefinition chapter = AssetDatabase.LoadAssetAtPath<ChapterDefinition>(path);
            if (chapter != null)
            {
                chapters.Add(chapter);
            }
        }

        chapters.Sort((a, b) => a.ChapterId.CompareTo(b.ChapterId));
        if (selectedChapter == null && chapters.Count > 0)
        {
            SelectChapter(chapters[0]);
        }
    }

    private string GetChapterTitle(ChapterDefinition chapter)
    {
        return string.IsNullOrWhiteSpace(chapter.DisplayName)
            ? chapter.ChapterId.ToString()
            : $"{chapter.ChapterId} - {chapter.DisplayName}";
    }

    private string[] BuildChapterLabels()
    {
        string[] labels = new string[chapters.Count];
        for (int i = 0; i < chapters.Count; i++)
        {
            ChapterDefinition chapter = chapters[i];
            labels[i] = chapter != null ? GetChapterTitle(chapter) : "<Missing Chapter>";
        }

        return labels;
    }

    private string GetAssetPath(Object asset)
    {
        return asset != null ? AssetDatabase.GetAssetPath(asset) : string.Empty;
    }

    private void DestroySelectedContentEditor()
    {
        if (selectedContentEditor != null)
        {
            DestroyImmediate(selectedContentEditor);
            selectedContentEditor = null;
        }
    }

}
