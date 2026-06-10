using System.Collections.Generic;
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

    public ChapterDefinition GetChapter(ChapterId chapterId)
    {
        if (chapterId == ChapterId.None)
        {
            return null;
        }

        return chapterById.TryGetValue(chapterId, out ChapterDefinition chapter) ? chapter : null;
    }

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
