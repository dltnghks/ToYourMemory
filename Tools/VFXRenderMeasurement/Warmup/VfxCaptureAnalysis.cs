using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Linq;
using System.Text;
using UnityEditor.Profiling;
using UnityEditorInternal;
using UnityEngine;

public static class VfxCaptureAnalysis
{
    [Serializable]
    private sealed class Frame
    {
        public int frame;
        public double elapsedMs;
        public double startTimeMs;
        public double mainMs;
        public double renderThreadMs;
        public double gpuMs;
        public double swapWaitMs;
        public double presentWaitMs;
        public double saveMs;
        public long gcBytes;
        public int vfxRenders;
        public bool popupVisible;
    }

    [Serializable]
    private sealed class Marker
    {
        public string thread;
        public string name;
        public double ms;
    }

    [Serializable]
    private sealed class Statistics
    {
        public int frames;
        public double medianMs;
        public double p95Ms;
        public double p99Ms;
        public double maxMs;
        public int above16_667Ms;
        public int above33_333Ms;
    }

    [Serializable]
    private sealed class Result
    {
        public string path;
        public int totalFrames;
        public double durationMs;
        public Frame trigger;
        public Frame nextFrame;
        public Frame peak;
        public Statistics eventWindow0To500Ms;
        public Statistics allFrames;
        public Statistics positiveGpuWindow;
        public int gpuMissingWindowFrames;
        public int vfxWindowFrames;
        public int vfxWindowMinRenders;
        public int vfxWindowMaxRenders;
        public double eventWindowSaveMs;
        public Marker[] triggerTopMarkers;
        public Marker[] nextTopMarkers;
        public Marker[] peakTopMarkers;
        public Marker[] triggerTopSelfMarkers;
        public Marker[] nextTopSelfMarkers;
    }

    public static string Analyze(string fileStem)
    {
        string tool = Path.GetFullPath(Path.Combine(Application.dataPath, "../Tools/VFXRenderMeasurement/Warmup/VfxCaptureAnalysis.cs"));
        if (!File.Exists(tool) || ProfilerDriver.enabled)
        {
            throw new InvalidOperationException("Use the original Editor with recording stopped.");
        }

        if (fileStem != Path.GetFileName(fileStem))
        {
            throw new ArgumentException("Use a capture file name.");
        }

        string root = Path.GetFullPath(Path.Combine(Application.dataPath, "../ProfilerCaptures"));
        string capture = Path.Combine(root, fileStem + ".data");
        string connection = Newtonsoft.Json.Linq.JObject.Parse(File.ReadAllText(Path.Combine(root, fileStem + ".capture-status.json")))["expectedConnectionName"].ToString();
        string visibleMarkerName = "VFXBenchmark.PopupVisible:" + connection;
        if (!ProfilerDriver.LoadProfile(capture, false))
        {
            throw new IOException("Capture could not be loaded.");
        }

        List<Frame> rows = new List<Frame>();
        double firstStart = 0;
        for (int frame = ProfilerDriver.firstFrameIndex; frame <= ProfilerDriver.lastFrameIndex; frame++)
        {
            using (RawFrameDataView main = ProfilerDriver.GetRawFrameDataView(frame, 0))
            {
                if (!main.valid)
                {
                    continue;
                }

                if (rows.Count == 0)
                {
                    firstStart = main.frameStartTimeMs;
                }

                Frame row = new Frame
                {
                    frame = frame,
                    startTimeMs = main.frameStartTimeMs,
                    elapsedMs = main.frameStartTimeMs - firstStart,
                    mainMs = main.frameTimeMs,
                    gpuMs = ReadCounter(main, "GPU Frame Time") / 1000000.0,
                    gcBytes = ReadCounter(main, "GC Allocated In Frame")
                };
                using (RawFrameDataView render = ProfilerDriver.GetRawFrameDataView(frame, 1))
                {
                    row.renderThreadMs = render.valid ? render.frameTimeMs : 0;
                }

                for (int sample = 0; sample < main.sampleCount; sample++)
                {
                    string name = main.GetSampleName(sample);
                    double ms = main.GetSampleTimeMs(sample);
                    if (name == visibleMarkerName) { row.popupVisible = true; }
                    if (name.StartsWith("Inl_UniversalRenderPipeline.RenderSingleCameraInternal: VFX Render Camera", StringComparison.Ordinal))
                    {
                        row.vfxRenders++;
                    }
                    else if (name == "DXGI.WaitOnSwapChain")
                    {
                        row.swapWaitMs += ms;
                    }
                    else if (name == "Gfx.WaitForPresentOnGfxThread")
                    {
                        row.presentWaitMs += ms;
                    }
                    else if (name.Contains("::SaveManager.SaveRoutine()"))
                    {
                        row.saveMs += ms;
                    }
                }

                rows.Add(row);
            }
        }

        Frame trigger = rows.FirstOrDefault(row => row.popupVisible && row.vfxRenders > 0);
        if (trigger == null)
        {
            throw new InvalidOperationException("Capture has no VFX camera samples.");
        }

        Frame next = rows.FirstOrDefault(row => row.frame > trigger.frame);
        Frame[] window = rows.Where(row => row.elapsedMs >= trigger.elapsedMs && row.elapsedMs <= trigger.elapsedMs + 500.0).ToArray();
        Frame peak = window.OrderByDescending(row => row.mainMs).First();
        Frame[] vfx = window.Where(row => row.vfxRenders > 0).ToArray();
        Result result = new Result
        {
            path = capture,
            totalFrames = rows.Count,
            durationMs = rows.Last().elapsedMs + rows.Last().mainMs,
            trigger = trigger,
            nextFrame = next,
            peak = peak,
            eventWindow0To500Ms = Describe(window.Select(row => row.mainMs)),
            allFrames = Describe(rows.Select(row => row.mainMs)),
            positiveGpuWindow = Describe(window.Where(row => row.gpuMs > 0).Select(row => row.gpuMs)),
            gpuMissingWindowFrames = window.Count(row => row.gpuMs <= 0),
            vfxWindowFrames = vfx.Length,
            vfxWindowMinRenders = vfx.Min(row => row.vfxRenders),
            vfxWindowMaxRenders = vfx.Max(row => row.vfxRenders),
            eventWindowSaveMs = window.Sum(row => row.saveMs),
            triggerTopMarkers = ReadMarkers(trigger.frame),
            nextTopMarkers = next != null ? ReadMarkers(next.frame) : new Marker[0],
            peakTopMarkers = ReadMarkers(peak.frame),
            triggerTopSelfMarkers = ReadSelfMarkers(trigger.frame),
            nextTopSelfMarkers = next != null ? ReadSelfMarkers(next.frame) : new Marker[0]
        };
        string json = Newtonsoft.Json.JsonConvert.SerializeObject(result, Newtonsoft.Json.Formatting.Indented);
        File.WriteAllText(Path.Combine(root, fileStem + ".vfx-analysis.json"), json, new UTF8Encoding(false));
        StringBuilder csv = new StringBuilder("frame,elapsed_ms,Main Thread Span,VFX Camera Renders,SwapChain Wait Ms,Present Wait Ms,Render Thread Span,GPU Frame Time,GC Allocated In Frame,SaveRoutine Total Ms\r\n");
        foreach (Frame row in rows)
        {
            csv.AppendLine(string.Join(",", new double[] { row.frame, row.elapsedMs, row.mainMs, row.vfxRenders, row.swapWaitMs,
                row.presentWaitMs, row.renderThreadMs, row.gpuMs * 1000000.0, row.gcBytes, row.saveMs }
                .Select(value => value.ToString("R", CultureInfo.InvariantCulture))));
        }

        File.WriteAllText(Path.Combine(root, fileStem + ".analysis.frames.csv"), csv.ToString(), new UTF8Encoding(false));
        return json;
    }

    private static long ReadCounter(RawFrameDataView view, string name)
    {
        int marker = view.GetMarkerId(name);
        return marker >= 0 && view.HasCounterValue(marker) ? view.GetCounterValueAsLong(marker) : 0;
    }

    private static Statistics Describe(IEnumerable<double> source)
    {
        double[] values = source.OrderBy(value => value).ToArray();
        if (values.Length == 0)
        {
            return new Statistics();
        }

        return new Statistics
        {
            frames = values.Length,
            medianMs = Quantile(values, 0.5),
            p95Ms = Quantile(values, 0.95),
            p99Ms = Quantile(values, 0.99),
            maxMs = values.Last(),
            above16_667Ms = values.Count(value => value > 1000.0 / 60),
            above33_333Ms = values.Count(value => value > 1000.0 / 30)
        };
    }

    private static double Quantile(double[] values, double fraction)
    {
        return values[Math.Max(0, (int)Math.Ceiling(values.Length * fraction) - 1)];
    }

    private static Marker[] ReadMarkers(int frame)
    {
        List<Marker> markers = new List<Marker>();
        for (int thread = 0; thread < 2; thread++)
        {
            using (RawFrameDataView view = ProfilerDriver.GetRawFrameDataView(frame, thread))
            {
                if (!view.valid)
                {
                    continue;
                }

                markers.AddRange(Enumerable.Range(1, Math.Max(0, view.sampleCount - 1))
                    .Select(sample => new Marker { thread = view.threadName, name = view.GetSampleName(sample), ms = view.GetSampleTimeMs(sample) })
                    .OrderByDescending(marker => marker.ms).Take(12));
            }
        }

        return markers.ToArray();
    }

    private static Marker[] ReadSelfMarkers(int frame)
    {
        List<Marker> markers = new List<Marker>();
        for (int thread = 0; thread < 2; thread++)
        {
            using (RawFrameDataView view = ProfilerDriver.GetRawFrameDataView(frame, thread))
            {
                if (!view.valid)
                {
                    continue;
                }

                Stack<int> stack = new Stack<int>();
                Stack<int> ends = new Stack<int>();
                double[] self = new double[view.sampleCount];
                for (int sample = 0; sample < view.sampleCount; sample++)
                {
                    while (ends.Count > 0 && sample > ends.Peek())
                    {
                        ends.Pop();
                        stack.Pop();
                    }

                    double ms = view.GetSampleTimeMs(sample);
                    self[sample] += ms;
                    if (stack.Count > 0)
                    {
                        self[stack.Peek()] -= ms;
                    }

                    int descendants = view.GetSampleChildrenCountRecursive(sample);
                    if (descendants > 0)
                    {
                        stack.Push(sample);
                        ends.Push(sample + descendants);
                    }
                }

                markers.AddRange(Enumerable.Range(1, Math.Max(0, view.sampleCount - 1))
                    .GroupBy(sample => view.GetSampleName(sample))
                    .Select(group => new Marker { thread = view.threadName, name = group.Key,
                        ms = group.Sum(sample => Math.Max(0, self[sample])) })
                    .OrderByDescending(marker => marker.ms).Take(10));
            }
        }

        return markers.ToArray();
    }
}
