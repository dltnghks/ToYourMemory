using System;
using UnityEditor;
using UnityEngine;

public sealed class PlaytestLogUploadSettingsAsset : ScriptableObject
{
    public const string AssetPath = "Assets/01.Scripts/Editor/PlaytestLogUploadSettings.asset";
    [SerializeField] private string spreadsheetUrl;
    [SerializeField] private string endpointUrl;
    [SerializeField] private string uploadToken;
    [SerializeField, Range(1, 50)] private int batchSize = 50;
    [SerializeField, Min(5f)] private float uploadIntervalSeconds = 10f;

    public PlaytestLogUploadSettings GetSettings()
    {
        PlaytestLogUploadSettings settings = new PlaytestLogUploadSettings
        {
            endpointUrl = endpointUrl,
            uploadToken = uploadToken,
            batchSize = batchSize,
            uploadIntervalSeconds = uploadIntervalSeconds
        };
        settings.ClampValues();
        return settings;
    }

    public static PlaytestLogUploadSettingsAsset GetOrCreate()
    {
        PlaytestLogUploadSettingsAsset settings = AssetDatabase.LoadAssetAtPath<PlaytestLogUploadSettingsAsset>(AssetPath);
        if (settings == null)
        {
            settings = CreateInstance<PlaytestLogUploadSettingsAsset>();
            settings.uploadToken = Guid.NewGuid().ToString("N") + Guid.NewGuid().ToString("N");
            AssetDatabase.CreateAsset(settings, AssetPath);
        }
        return settings;
    }
}
