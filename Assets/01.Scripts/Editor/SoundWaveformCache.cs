using System;
using System.Collections.Generic;
using UnityEditor;
using UnityEngine;

public sealed class SoundWaveformCache : IDisposable
{
    public sealed class Waveform
    {
        public readonly float[] Peaks = new float[2048];
        public bool Complete;
        public string Status;
    }

    private const int ChunkFrames = 4096;
    private const int MaximumCachedClips = 8;
    private readonly Dictionary<AudioClip, Waveform> cache = new Dictionary<AudioClip, Waveform>();
    private readonly Queue<AudioClip> order = new Queue<AudioClip>();
    private AudioClip activeClip;
    private Waveform activeWaveform;
    private float[] buffer;
    private int frame;
    private double startedAt;

    public event Action<AudioClip> Changed;

    public SoundWaveformCache()
    {
        EditorApplication.update += Update;
    }

    public Waveform Get(AudioClip clip)
    {
        if (clip == null)
        {
            return null;
        }

        if (cache.TryGetValue(clip, out Waveform existing))
        {
            if (!existing.Complete && activeClip != clip)
            {
                Begin(clip, existing);
            }
            return existing;
        }

        while (cache.Count >= MaximumCachedClips)
        {
            cache.Remove(order.Dequeue());
        }

        Waveform waveform = new Waveform();
        cache.Add(clip, waveform);
        order.Enqueue(clip);
        if (clip.loadType == AudioClipLoadType.Streaming)
        {
            waveform.Complete = true;
            waveform.Status = "Streaming 음원은 파형을 읽을 수 없습니다. 시간 입력과 미리듣기로 구간을 조절하세요.";
        }
        else
        {
            Begin(clip, waveform);
        }
        return waveform;
    }

    public void Clear()
    {
        activeClip = null;
        activeWaveform = null;
        buffer = null;
        cache.Clear();
        order.Clear();
    }

    public void Dispose()
    {
        EditorApplication.update -= Update;
        Clear();
    }

    private void Begin(AudioClip clip, Waveform waveform)
    {
        activeClip = clip;
        activeWaveform = waveform;
        frame = 0;
        startedAt = EditorApplication.timeSinceStartup;
        Array.Clear(waveform.Peaks, 0, waveform.Peaks.Length);
        buffer = new float[ChunkFrames * Mathf.Max(1, clip.channels)];
        waveform.Status = "파형을 불러오는 중…";
        if (clip.loadState == AudioDataLoadState.Unloaded)
        {
            clip.LoadAudioData();
        }
    }

    private void Update()
    {
        if (activeClip == null || activeWaveform == null)
        {
            return;
        }

        if (activeClip.loadState != AudioDataLoadState.Loaded)
        {
            if (activeClip.loadState == AudioDataLoadState.Failed || EditorApplication.timeSinceStartup - startedAt > 5d)
            {
                Finish("파형 데이터를 불러오지 못했습니다. 시간 입력과 미리듣기는 사용할 수 있습니다.");
            }
            return;
        }

        if (activeClip.loadType == AudioClipLoadType.CompressedInMemory)
        {
            Finish("압축 상태 음원은 파형 데이터를 읽을 수 없습니다. 임포트 설정을 바꾸지 않고 시간 입력과 미리듣기를 지원합니다.");
            return;
        }

        double deadline = EditorApplication.timeSinceStartup + 0.006d;
        int channels = Mathf.Max(1, activeClip.channels);
        do
        {
            bool read;
            try
            {
                read = activeClip.GetData(buffer, frame);
            }
            catch (Exception)
            {
                read = false;
            }

            if (!read)
            {
                Finish("이 음원은 파형 데이터를 제공하지 않습니다. 시간 입력과 미리듣기로 구간을 조절하세요.");
                return;
            }

            int framesToRead = Mathf.Min(ChunkFrames, activeClip.samples - frame);
            for (int index = 0; index < framesToRead; index++)
            {
                int bin = Mathf.Min(activeWaveform.Peaks.Length - 1, (int)((long)(frame + index) * activeWaveform.Peaks.Length / activeClip.samples));
                float peak = activeWaveform.Peaks[bin];
                for (int channel = 0; channel < channels; channel++)
                {
                    peak = Mathf.Max(peak, Mathf.Abs(buffer[index * channels + channel]));
                }
                activeWaveform.Peaks[bin] = Mathf.Clamp01(peak);
            }
            frame += framesToRead;
            if (frame >= activeClip.samples)
            {
                Finish("녹색 시작 / 주황색 종료 핸들을 드래그하세요. 흰 선은 페이드 볼륨입니다.");
                return;
            }
        }
        while (EditorApplication.timeSinceStartup < deadline);

        activeWaveform.Status = $"파형을 불러오는 중… {(long)frame * 100 / activeClip.samples}%";
        Changed?.Invoke(activeClip);
    }

    private void Finish(string status)
    {
        AudioClip clip = activeClip;
        activeWaveform.Status = status;
        activeWaveform.Complete = true;
        activeClip = null;
        activeWaveform = null;
        buffer = null;
        Changed?.Invoke(clip);
    }
}
