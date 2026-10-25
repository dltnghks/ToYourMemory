using System;
using UnityEngine;
using UnityEngine.UIElements;

public sealed class SoundWaveformElement : VisualElement
{
    private float[] peaks;
    private float duration;
    private float start;
    private float end;
    private float fadeIn;
    private float fadeOut;
    private float position = -1f;

    public event Action<float, float> RangeChanged;
    public event Action DragStarted;
    public event Action DragEnded;

    public float Duration => duration;
    public float Start => start;
    public float End => end;

    public SoundWaveformElement()
    {
        name = "waveform";
        AddToClassList("sound-waveform");
        focusable = true;
        generateVisualContent += Draw;
        this.AddManipulator(new SoundWaveformRangeManipulator(this));
    }

    public void SetWaveform(float[] values, float clipDuration)
    {
        peaks = values;
        duration = clipDuration;
        MarkDirtyRepaint();
    }

    public void SetRange(float startSeconds, float endSeconds, float fadeInSeconds, float fadeOutSeconds)
    {
        start = startSeconds;
        end = endSeconds;
        fadeIn = fadeInSeconds;
        fadeOut = fadeOutSeconds;
        MarkDirtyRepaint();
    }

    public void SetPosition(float seconds)
    {
        if (Mathf.Approximately(position, seconds))
        {
            return;
        }
        position = seconds;
        MarkDirtyRepaint();
    }

    internal void BeginDrag()
    {
        DragStarted?.Invoke();
    }

    internal void EndDrag()
    {
        DragEnded?.Invoke();
    }

    internal void ChangeRange(float startSeconds, float endSeconds)
    {
        RangeChanged?.Invoke(startSeconds, endSeconds);
    }

    private void Draw(MeshGenerationContext context)
    {
        Rect bounds = contentRect;
        if (bounds.width < 1f || bounds.height < 1f || duration <= 0f)
        {
            return;
        }

        Painter2D painter = context.painter2D;
        float left = bounds.xMin;
        float top = bounds.yMin;
        float width = bounds.width;
        float height = bounds.height;
        float startX = left + start / duration * width;
        float endX = left + end / duration * width;
        float centerY = top + height * 0.55f;

        FillRectangle(painter, new Rect(startX, top, endX - startX, height), new Color(0.19f, 0.45f, 0.57f, 0.22f));
        painter.strokeColor = new Color(0.42f, 0.47f, 0.51f, 0.6f);
        painter.lineWidth = 1f;
        painter.BeginPath();
        painter.MoveTo(new Vector2(left, centerY));
        painter.LineTo(new Vector2(left + width, centerY));
        painter.Stroke();

        if (peaks != null)
        {
            int bars = Mathf.Min(peaks.Length, Mathf.Max(1, Mathf.FloorToInt(width)));
            for (int index = 0; index < bars; index++)
            {
                int from = index * peaks.Length / bars;
                int to = Mathf.Max(from + 1, (index + 1) * peaks.Length / bars);
                float peak = 0f;
                for (int sample = from; sample < to; sample++)
                {
                    peak = Mathf.Max(peak, peaks[sample]);
                }

                float x = left + (index + 0.5f) / bars * width;
                float amplitude = Mathf.Max(0.5f, peak * height * 0.36f);
                painter.strokeColor = x >= startX && x <= endX
                    ? new Color(0.51f, 0.81f, 0.88f)
                    : new Color(0.40f, 0.44f, 0.49f);
                painter.BeginPath();
                painter.MoveTo(new Vector2(x, centerY - amplitude));
                painter.LineTo(new Vector2(x, centerY + amplitude));
                painter.Stroke();
            }
        }

        painter.strokeColor = new Color(0.93f, 0.95f, 0.98f, 0.75f);
        painter.lineWidth = 1.5f;
        painter.BeginPath();
        const int envelopeSegments = 80;
        for (int index = 0; index <= envelopeSegments; index++)
        {
            float seconds = Mathf.Lerp(start, end, index / (float)envelopeSegments);
            float gain = 1f;
            if (fadeIn > 0f)
            {
                gain *= Mathf.Clamp01((seconds - start) / fadeIn);
            }
            if (fadeOut > 0f)
            {
                gain *= Mathf.Clamp01((end - seconds) / fadeOut);
            }

            Vector2 point = new Vector2(left + seconds / duration * width, top + height * (0.44f - gain * 0.32f));
            if (index == 0)
            {
                painter.MoveTo(point);
            }
            else
            {
                painter.LineTo(point);
            }
        }
        painter.Stroke();

        DrawHandle(painter, startX, top, height, new Color(0.34f, 0.93f, 0.70f), true);
        DrawHandle(painter, endX, top, height, new Color(1f, 0.69f, 0.35f), false);
        if (position >= 0f)
        {
            float playheadX = left + Mathf.Clamp(position / duration, 0f, 1f) * width;
            painter.strokeColor = new Color(1f, 0.34f, 0.42f);
            painter.lineWidth = 2f;
            painter.BeginPath();
            painter.MoveTo(new Vector2(playheadX, top));
            painter.LineTo(new Vector2(playheadX, top + height));
            painter.Stroke();
        }
    }

    private static void DrawHandle(Painter2D painter, float x, float y, float height, Color color, bool isStart)
    {
        painter.strokeColor = color;
        painter.lineWidth = 3f;
        painter.BeginPath();
        painter.MoveTo(new Vector2(x, y));
        painter.LineTo(new Vector2(x, y + height));
        painter.Stroke();
        painter.fillColor = color;
        painter.BeginPath();
        painter.MoveTo(new Vector2(x, y));
        painter.LineTo(new Vector2(x + (isStart ? 11f : -11f), y));
        painter.LineTo(new Vector2(x, y + 14f));
        painter.ClosePath();
        painter.Fill();
    }

    private static void FillRectangle(Painter2D painter, Rect rect, Color color)
    {
        painter.fillColor = color;
        painter.BeginPath();
        painter.MoveTo(new Vector2(rect.xMin, rect.yMin));
        painter.LineTo(new Vector2(rect.xMax, rect.yMin));
        painter.LineTo(new Vector2(rect.xMax, rect.yMax));
        painter.LineTo(new Vector2(rect.xMin, rect.yMax));
        painter.ClosePath();
        painter.Fill();
    }
}
