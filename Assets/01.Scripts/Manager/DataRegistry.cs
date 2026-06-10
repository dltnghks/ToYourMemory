using System.Collections.Generic;
using UnityEngine;

[DisallowMultipleComponent]
public sealed class DataRegistry : MonoBehaviour
{
    [SerializeField] private List<ChapterDefinition> chapters = new List<ChapterDefinition>();

    private readonly Dictionary<string, ChapterDefinition> chapterById = new Dictionary<string, ChapterDefinition>();

    public IReadOnlyList<ChapterDefinition> Chapters => chapters;

    public void Initialize()
    {
        chapterById.Clear();

        foreach (ChapterDefinition chapter in chapters)
        {
            if (chapter == null || string.IsNullOrWhiteSpace(chapter.ChapterId))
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

    public ChapterDefinition GetChapter(string chapterId)
    {
        if (string.IsNullOrWhiteSpace(chapterId))
        {
            return null;
        }

        return chapterById.TryGetValue(chapterId, out ChapterDefinition chapter) ? chapter : null;
    }
}

