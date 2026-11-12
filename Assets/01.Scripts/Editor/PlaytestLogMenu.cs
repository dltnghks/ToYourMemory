using System.IO;
using UnityEditor;

public static class PlaytestLogMenu
{
    [MenuItem("ToYourMemory/Testing/Playtest Logs/Open Folder", false, 510)]
    private static void OpenFolder()
    {
        Directory.CreateDirectory(PlaytestLogRecorder.LogDirectory);
        EditorUtility.RevealInFinder(PlaytestLogRecorder.LogDirectory);
    }

    [MenuItem("ToYourMemory/Testing/Playtest Logs/Upload Settings", false, 511)]
    private static void OpenUploadSettings()
    {
        Selection.activeObject = PlaytestLogUploadSettingsAsset.GetOrCreate();
    }
}
