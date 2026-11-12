using System.IO;
using System.Text;
using UnityEditor;
using UnityEditor.Build;
using UnityEngine;

public sealed class PlaytestLogBuildProcessor : BuildPlayerProcessor
{
    public override void PrepareForBuild(BuildPlayerContext context)
    {
        if ((context.BuildPlayerOptions.options & BuildOptions.Development) == 0)
        {
            return;
        }

        PlaytestLogUploadSettingsAsset asset = AssetDatabase.LoadAssetAtPath<PlaytestLogUploadSettingsAsset>(PlaytestLogUploadSettingsAsset.AssetPath);
        PlaytestLogUploadSettings settings = asset != null ? asset.GetSettings() : null;
        if (settings == null || !settings.IsConfigured)
        {
            Debug.LogWarning("[PlaytestLog] This Development Build will keep logs locally because the upload endpoint is not configured.");
            return;
        }

        string directory = Path.GetFullPath("Temp/PlaytestLogBuild");
        Directory.CreateDirectory(directory);
        string path = Path.Combine(directory, PlaytestLogUploadSettings.FileName);
        File.WriteAllText(path, JsonUtility.ToJson(settings), new UTF8Encoding(false));
        context.AddAdditionalPathToStreamingAssets(path, PlaytestLogUploadSettings.FileName);
    }
}
