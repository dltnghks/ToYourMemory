using System.Diagnostics;
using UnityEngine;

public static class PlaytestLog
{
    [Conditional("UNITY_EDITOR")]
    [Conditional("DEVELOPMENT_BUILD")]
    public static void Record(string eventName, Object source = null, string result = null, string reason = null,
        string puzzleId = null, string itemId = null, string targetId = null, string value = null,
        int quantity = 0, double durationSeconds = -1d, float distance = -1f)
    {
#if UNITY_EDITOR || DEVELOPMENT_BUILD
        if (!PlaytestLogRecorder.IsRecording)
        {
            return;
        }

        PlaytestLogRecorder.Record(new PlaytestLogEntry
        {
            eventName = eventName,
            source = GetSourcePath(source),
            result = result,
            reason = reason,
            puzzleId = puzzleId,
            itemId = itemId,
            targetId = targetId,
            value = value,
            quantity = quantity,
            durationSeconds = durationSeconds,
            distance = distance
        });
#endif
    }

    [Conditional("UNITY_EDITOR")]
    [Conditional("DEVELOPMENT_BUILD")]
    public static void PuzzleOpened(PuzzleController puzzle)
    {
#if UNITY_EDITOR || DEVELOPMENT_BUILD
        PlaytestLogRecorder.PuzzleOpened(puzzle);
#endif
    }

    [Conditional("UNITY_EDITOR")]
    [Conditional("DEVELOPMENT_BUILD")]
    public static void PuzzleClosed(PuzzleController puzzle)
    {
#if UNITY_EDITOR || DEVELOPMENT_BUILD
        PlaytestLogRecorder.PuzzleClosed(puzzle);
#endif
    }

#if UNITY_EDITOR || DEVELOPMENT_BUILD
    public static string GetSourcePath(Object source)
    {
        if (source == null)
        {
            return string.Empty;
        }

        Transform target = source is Component component ? component.transform : source is GameObject gameObject ? gameObject.transform : null;
        if (target == null)
        {
            return source != null ? source.name : string.Empty;
        }

        string path = target.name;
        while (target.parent != null)
        {
            target = target.parent;
            path = target.name + "/" + path;
        }

        return path;
    }
#endif
}
