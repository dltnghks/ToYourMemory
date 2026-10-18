#if UNITY_EDITOR || DEVELOPMENT_BUILD
using System;
using UnityEngine;

[Serializable]
public sealed class PlaytestLogEntry
{
    public int schemaVersion = 1;
    public string sessionId;
    public long sequence;
    public string utcTime;
    public double elapsedSeconds;
    public int frame;
    public string eventName;
    public string scene;
    public string gameState;
    public string popup;
    public string puzzleId;
    public string source;
    public string itemId;
    public string targetId;
    public string result;
    public string reason;
    public string value;
    public int quantity;
    public double durationSeconds = -1d;
    public float distance = -1f;
    public bool hasPlayerPosition;
    public Vector3 playerPosition;
    public bool usedDevelopmentClear;
    public string severity;
    public string stackTrace;
    public int sampleFrames;
    public double averageFps;
    public double worstFrameMs;
    public int slowFrames;
    public double managedMemoryMiB;
    public int suppressedDiagnostics;
    public int droppedDiagnostics;
    public bool applicationFocused;
    public bool applicationPaused;
    public EnvironmentInfo environment;

    [Serializable]
    public sealed class EnvironmentInfo
    {
        public bool developmentBuild;
        public bool editor;
        public string appVersion;
        public string buildGuid;
        public string unityVersion;
        public string platform;
        public string operatingSystem;
        public string graphicsDevice;
        public string qualityLevel;
        public int systemMemoryMiB;
        public int screenWidth;
        public int screenHeight;
    }
}
#endif
