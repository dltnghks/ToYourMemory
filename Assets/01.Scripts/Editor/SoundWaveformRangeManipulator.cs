using UnityEngine;
using UnityEngine.UIElements;

public sealed class SoundWaveformRangeManipulator : PointerManipulator
{
    private readonly SoundWaveformElement waveform;
    private bool dragging;
    private bool draggingStart;
    private int pointerId;

    public SoundWaveformRangeManipulator(SoundWaveformElement waveform)
    {
        this.waveform = waveform;
    }

    protected override void RegisterCallbacksOnTarget()
    {
        target.RegisterCallback<PointerDownEvent>(OnPointerDown);
        target.RegisterCallback<PointerMoveEvent>(OnPointerMove);
        target.RegisterCallback<PointerUpEvent>(OnPointerUp);
        target.RegisterCallback<PointerCaptureOutEvent>(OnCaptureOut);
    }

    protected override void UnregisterCallbacksFromTarget()
    {
        target.UnregisterCallback<PointerDownEvent>(OnPointerDown);
        target.UnregisterCallback<PointerMoveEvent>(OnPointerMove);
        target.UnregisterCallback<PointerUpEvent>(OnPointerUp);
        target.UnregisterCallback<PointerCaptureOutEvent>(OnCaptureOut);
        FinishDrag();
    }

    private void OnPointerDown(PointerDownEvent evt)
    {
        if (evt.button != 0 || waveform.Duration <= 0f || waveform.contentRect.width <= 0f)
        {
            return;
        }

        float seconds = GetSeconds(evt.localPosition.x);
        draggingStart = Mathf.Abs(seconds - waveform.Start) <= Mathf.Abs(seconds - waveform.End);
        pointerId = evt.pointerId;
        dragging = true;
        target.CapturePointer(pointerId);
        target.Focus();
        waveform.BeginDrag();
        ChangeRange(seconds);
        evt.StopPropagation();
    }

    private void OnPointerMove(PointerMoveEvent evt)
    {
        if (dragging && evt.pointerId == pointerId)
        {
            ChangeRange(GetSeconds(evt.localPosition.x));
            evt.StopPropagation();
        }
    }

    private void OnPointerUp(PointerUpEvent evt)
    {
        if (dragging && evt.pointerId == pointerId)
        {
            ChangeRange(GetSeconds(evt.localPosition.x));
            FinishDrag();
            evt.StopPropagation();
        }
    }

    private void OnCaptureOut(PointerCaptureOutEvent evt)
    {
        FinishDrag();
    }

    private void ChangeRange(float seconds)
    {
        if (draggingStart)
        {
            waveform.ChangeRange(Mathf.Min(seconds, waveform.End), waveform.End);
        }
        else
        {
            waveform.ChangeRange(waveform.Start, Mathf.Max(seconds, waveform.Start));
        }
    }

    private float GetSeconds(float x)
    {
        return Mathf.Clamp01((x - waveform.contentRect.xMin) / waveform.contentRect.width) * waveform.Duration;
    }

    private void FinishDrag()
    {
        if (!dragging)
        {
            return;
        }

        dragging = false;
        if (target.HasPointerCapture(pointerId))
        {
            target.ReleasePointer(pointerId);
        }
        waveform.EndDrag();
    }
}
