using System.IO;
using UnityEditor;

public static class PlaytestLogMenu
{
    [MenuItem("Tools/ToYourMemory/Playtest Logs/Open Folder")]
    private static void OpenFolder()
    {
        Directory.CreateDirectory(PlaytestLogRecorder.LogDirectory);
        EditorUtility.RevealInFinder(PlaytestLogRecorder.LogDirectory);
    }

    [MenuItem("Tools/ToYourMemory/Playtest Logs/Upload Settings")]
    private static void OpenUploadSettings()
    {
        Selection.activeObject = PlaytestLogUploadSettingsAsset.GetOrCreate();
    }
}
