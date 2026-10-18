using System;
using System.IO;
using UnityEditor;
using UnityEditor.Profiling;
using UnityEditorInternal;
using UnityEngine;

// Compile with Pipeline run_script so the watcher does not become a runtime asset.
public static class VfxProfilerCaptureWatcher
{
    [Serializable]
    private sealed class CaptureStatus
    {
        public string phase;
        public string startedUtc;
        public string savedUtc;
        public string capturePath;
        public string player;
        public string expectedConnectionName;
        public string firstDataUtc;
        public string error;
        public int connectionId;
        public int triggerFrame = -1;
        public double triggerStartTimeMs;
        public int firstFrameCameraRenders;
        public int firstSavedFrame;
        public int lastSavedFrame;
        public bool triggerRetained;
    }

    private static CaptureStatus status;
    private static string statusPath;
    private static double nextPoll;
    private static double deadline;
    private static double stopAt;
    private static int scannedFrame = -1;
    private static bool attached;
    private static bool previousDeepProfiling;
    private static double attachedAt;
    private static bool receivedFrames;

    public static string Start(string fileStem, string connectionName)
    {
        if (status != null)
        {
            throw new InvalidOperationException("This watcher has already been started.");
        }

        if (ProfilerDriver.enabled)
        {
            throw new InvalidOperationException("An existing Profiler recording is active.");
        }

        if (fileStem != Path.GetFileName(fileStem))
        {
            throw new ArgumentException("Use a file name without directory separators.", nameof(fileStem));
        }

        if (string.IsNullOrWhiteSpace(connectionName))
        {
            throw new ArgumentException("Use the unique Player connection name supplied at launch.", nameof(connectionName));
        }

        bool profilerWindowOpen = Array.Exists(Resources.FindObjectsOfTypeAll<EditorWindow>(),
            window => window.GetType().FullName == "UnityEditor.ProfilerWindow");
        if (!profilerWindowOpen && !EditorApplication.ExecuteMenuItem("Window/Analysis/Profiler"))
        {
            throw new InvalidOperationException("The Profiler window could not be opened.");
        }

        ProfilerDriver.enabled = false;

        string directory = Path.GetFullPath(Path.Combine(Application.dataPath, "../ProfilerCaptures"));
        Directory.CreateDirectory(directory);
        string capturePath = Path.Combine(directory, fileStem + ".data");
        statusPath = Path.Combine(directory, fileStem + ".capture-status.json");
        if (File.Exists(capturePath) || File.Exists(statusPath))
        {
            throw new IOException("Choose a new capture name; existing results are preserved.");
        }

        previousDeepProfiling = ProfilerDriver.deepProfiling;
        status = new CaptureStatus
        {
            phase = "waiting_for_player",
            startedUtc = DateTime.UtcNow.ToString("O"),
            capturePath = capturePath,
            expectedConnectionName = connectionName
        };
        deadline = EditorApplication.timeSinceStartup + 600.0;
        WriteStatus();
        EditorApplication.update += Tick;
        return statusPath;
    }

    private static void Tick()
    {
        double now = EditorApplication.timeSinceStartup;
        if (now < nextPoll)
        {
            return;
        }

        nextPoll = now + 0.1;
        try
        {
            if (now > deadline)
            {
                throw new TimeoutException("No VFX capture completed within ten minutes.");
            }

            if (!attached)
            {
                int player = FindPlayer();
                if (player == -1)
                {
                    return;
                }

                ProfilerDriver.connectedProfiler = player;
                ProfilerDriver.deepProfiling = false;
                ProfilerDriver.ClearAllFrames();
                ProfilerDriver.enabled = true;
                status.connectionId = player;
                status.player = ProfilerDriver.GetConnectionIdentifier(player);
                status.phase = "waiting_for_first_frame";
                attached = true;
                attachedAt = now;
                WriteStatus();
            }

            if (ProfilerDriver.connectedProfiler != status.connectionId)
            {
                throw new IOException("The selected Player disconnected or the Profiler target changed.");
            }

            int first = ProfilerDriver.firstFrameIndex;
            int last = ProfilerDriver.lastFrameIndex;
            if (last < 0)
            {
                if (now - attachedAt > 15.0)
                {
                    throw new TimeoutException("No Player frames reached the Editor within fifteen seconds.");
                }

                return;
            }

            if (!receivedFrames)
            {
                using (RawFrameDataView initial = ProfilerDriver.GetRawFrameDataView(last, 0))
                {
                    if (!initial.valid || initial.sampleCount == 0)
                    {
                        if (now - attachedAt > 15.0)
                        {
                            throw new TimeoutException("The Player sent no valid raw frame within fifteen seconds.");
                        }

                        return;
                    }
                }

                receivedFrames = true;
                status.firstDataUtc = DateTime.UtcNow.ToString("O");
                status.phase = "recording_waiting_for_vfx";
                WriteStatus();
            }

            if (status.triggerFrame < 0)
            {
                for (int frame = Math.Max(first, scannedFrame + 1); frame <= last; frame++)
                {
                    using (RawFrameDataView view = ProfilerDriver.GetRawFrameDataView(frame, 0))
                    {
                        if (!view.valid)
                        {
                            continue;
                        }

                        int visibleMarker = view.GetMarkerId("VFXBenchmark.PopupVisible:" + status.expectedConnectionName);
                        if (visibleMarker == -1) { continue; }
                        bool popupBecameVisible = false;
                        for (int sample = 0; sample < view.sampleCount; sample++)
                        {
                            if (view.GetSampleMarkerId(sample) == visibleMarker)
                            {
                                popupBecameVisible = true;
                                break;
                            }
                        }
                        if (!popupBecameVisible) { continue; }
                        int marker = view.GetMarkerId("Inl_UniversalRenderPipeline.RenderSingleCameraInternal: VFX Render Camera");
                        if (marker == -1)
                        {
                            continue;
                        }

                        int count = 0;
                        for (int sample = 0; sample < view.sampleCount; sample++)
                        {
                            if (view.GetSampleMarkerId(sample) == marker)
                            {
                                count++;
                            }
                        }

                        if (count > 0)
                        {
                            status.triggerFrame = frame;
                            status.triggerStartTimeMs = view.frameStartTimeMs;
                            status.firstFrameCameraRenders = count;
                            status.phase = "vfx_detected_recording_tail";
                            stopAt = now + 0.8;
                            WriteStatus();
                            break;
                        }
                    }
                }

                scannedFrame = last;
            }

            if (status.triggerFrame >= 0 && now >= stopAt)
            {
                ProfilerDriver.enabled = false;
                status.firstSavedFrame = ProfilerDriver.firstFrameIndex;
                status.lastSavedFrame = ProfilerDriver.lastFrameIndex;
                status.triggerRetained = status.triggerFrame >= status.firstSavedFrame;
                if (!ProfilerDriver.SaveProfile(status.capturePath))
                {
                    throw new IOException("Unity could not save the Profiler capture.");
                }

                status.phase = "saved";
                status.savedUtc = DateTime.UtcNow.ToString("O");
                Finish();
            }
        }
        catch (Exception exception)
        {
            status.phase = "failed";
            status.error = exception.ToString();
            Finish();
        }
    }

    private static int FindPlayer()
    {
        int selected = -1;
        foreach (int id in ProfilerDriver.GetAvailableProfilers())
        {
            string name = ProfilerDriver.GetConnectionIdentifier(id);
            if (id == -1 || name.IndexOf("WindowsPlayer", StringComparison.OrdinalIgnoreCase) < 0 ||
                name.IndexOf(status.expectedConnectionName, StringComparison.OrdinalIgnoreCase) < 0)
            {
                continue;
            }

            if (selected != -1)
            {
                throw new InvalidOperationException("More than one Windows Player is connected.");
            }

            selected = id;
        }

        return selected;
    }

    private static void Finish()
    {
        EditorApplication.update -= Tick;
        if (attached)
        {
            ProfilerDriver.enabled = false;
            ProfilerDriver.deepProfiling = previousDeepProfiling;
        }

        WriteStatus();
    }

    private static void WriteStatus()
    {
        File.WriteAllText(statusPath, JsonUtility.ToJson(status, true));
    }
}
