using System.Collections.Generic;
#if UNITY_EDITOR
using UnityEditor;
#endif
using UnityEngine;

[DisallowMultipleComponent]
public sealed class DataRegistry : MonoBehaviour
{
    [SerializeField] private List<SceneDefinition> scenes = new List<SceneDefinition>();
    [SerializeField] private List<ChapterDefinition> chapters = new List<ChapterDefinition>();

    private readonly Dictionary<SceneId, SceneDefinition> sceneById = new Dictionary<SceneId, SceneDefinition>();
    private readonly Dictionary<ChapterId, ChapterDefinition> chapterById = new Dictionary<ChapterId, ChapterDefinition>();

    public IReadOnlyList<SceneDefinition> Scenes => scenes;
    public IReadOnlyList<ChapterDefinition> Chapters => chapters;

    public void Initialize()
    {
#if UNITY_EDITOR
        AutoAssignDefinitionsInEditor();
#endif
        // A bootstrapped core also needs its definitions in a player build, without AssetDatabase.
        if (scenes.Count == 0 || chapters.Count == 0)
        {
            SaveAssetCatalog catalog = SaveAssetCatalog.GetDefault();
            if (catalog != null)
            {
                if (scenes.Count == 0) { scenes.AddRange(catalog.Scenes); }
                if (chapters.Count == 0) { chapters.AddRange(catalog.Chapters); }
            }
        }
        InitializeScenes();
        InitializeChapters();
    }

    public SceneDefinition GetScene(SceneId sceneId)
    {
        if (sceneId == SceneId.None)
        {
            return null;
        }

        return sceneById.TryGetValue(sceneId, out SceneDefinition scene) ? scene : null;
    }

    public string GetSceneLoadName(SceneId sceneId)
    {
        SceneDefinition scene = GetScene(sceneId);
        return scene == null ? string.Empty : scene.LoadName;
    }

    public SceneId GetSceneIdByPath(string scenePath)
    {
        if (string.IsNullOrWhiteSpace(scenePath))
        {
            return SceneId.None;
        }

        foreach (SceneDefinition scene in scenes)
        {
            if (scene == null)
            {
                continue;
            }

            if (scene.ScenePath == scenePath || scene.LoadName == scenePath)
            {
                return scene.SceneId;
            }
        }

        return SceneId.None;
    }

    public ChapterDefinition GetChapter(ChapterId chapterId)
    {
        if (chapterId == ChapterId.None)
        {
            return null;
        }

        return chapterById.TryGetValue(chapterId, out ChapterDefinition chapter) ? chapter : null;
    }

    public ChapterDefinition GetChapterByScene(SceneId sceneId)
    {
        if (sceneId == SceneId.None)
        {
            return null;
        }

        foreach (ChapterDefinition chapter in chapters)
        {
            if (chapter != null && chapter.SceneId == sceneId)
            {
                return chapter;
            }
        }

        return null;
    }

#if UNITY_EDITOR
    private void AutoAssignDefinitionsInEditor()
    {
        if (scenes.Count == 0)
        {
            LoadAssetsByType(scenes);
        }

        if (chapters.Count == 0)
        {
            LoadAssetsByType(chapters);
        }
    }

    private void LoadAssetsByType<T>(List<T> assets) where T : Object
    {
        string[] guids = AssetDatabase.FindAssets($"t:{typeof(T).Name}");
        foreach (string guid in guids)
        {
            string path = AssetDatabase.GUIDToAssetPath(guid);
            T asset = AssetDatabase.LoadAssetAtPath<T>(path);
            if (asset != null && !assets.Contains(asset))
            {
                assets.Add(asset);
            }
        }
    }
#endif

    private void InitializeScenes()
    {
        sceneById.Clear();

        foreach (SceneDefinition scene in scenes)
        {
            if (scene == null || scene.SceneId == SceneId.None)
            {
                continue;
            }

            if (sceneById.ContainsKey(scene.SceneId))
            {
                Debug.LogWarning($"Duplicate scene id ignored: {scene.SceneId}");
                continue;
            }

            sceneById.Add(scene.SceneId, scene);
        }
    }

    private void InitializeChapters()
    {
        chapterById.Clear();

        foreach (ChapterDefinition chapter in chapters)
        {
            if (chapter == null || chapter.ChapterId == ChapterId.None)
            {
                continue;
            }

            if (chapterById.ContainsKey(chapter.ChapterId))
            {
                Debug.LogWarning($"Duplicate chapter id ignored: {chapter.ChapterId}");
                continue;
            }

            chapterById.Add(chapter.ChapterId, chapter);
        }
    }
}
