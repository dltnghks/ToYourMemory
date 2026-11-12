#if UNITY_EDITOR || DEVELOPMENT_BUILD
using System;

[Serializable]
public sealed class PlaytestLogUploadSettings
{
    public const string FileName = "PlaytestLogUpload.json";
    public string endpointUrl;
    public string uploadToken;
    public int batchSize = 50;
    public float uploadIntervalSeconds = 10f;
    public int timeoutSeconds = 15;
    public int maximumAttempts = 5;

    public bool IsConfigured => IsValidEndpoint(endpointUrl) && !string.IsNullOrWhiteSpace(uploadToken);

    public static bool IsValidEndpoint(string value)
    {
        return Uri.TryCreate(value, UriKind.Absolute, out Uri uri) && uri.Scheme == "https" &&
            uri.Host == "script.google.com" && uri.AbsolutePath.StartsWith("/macros/s/", StringComparison.Ordinal) &&
            uri.AbsolutePath.EndsWith("/exec", StringComparison.Ordinal) && string.IsNullOrEmpty(uri.Query);
    }

    public void ClampValues()
    {
        batchSize = Math.Max(1, Math.Min(50, batchSize));
        uploadIntervalSeconds = Math.Max(5f, Math.Min(120f, uploadIntervalSeconds));
        timeoutSeconds = Math.Max(5, Math.Min(60, timeoutSeconds));
        maximumAttempts = Math.Max(1, Math.Min(5, maximumAttempts));
    }
}
#endif
