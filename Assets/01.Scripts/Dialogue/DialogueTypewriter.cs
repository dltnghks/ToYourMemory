using UnityEngine;

public sealed class DialogueTypewriter
{
    private int totalCharacterCount;
    private float visibleCharacterProgress;

    public int VisibleCharacterCount { get; private set; }
    public bool IsRevealing => VisibleCharacterCount < totalCharacterCount;

    public void Begin(int characterCount)
    {
        totalCharacterCount = Mathf.Max(0, characterCount);
        visibleCharacterProgress = 0f;
        VisibleCharacterCount = 0;
    }

    public void Tick(float unscaledDeltaTime, float charactersPerSecond)
    {
        if (!IsRevealing)
        {
            return;
        }

        visibleCharacterProgress += Mathf.Max(0f, unscaledDeltaTime) * Mathf.Max(0f, charactersPerSecond);
        VisibleCharacterCount = Mathf.Min(totalCharacterCount, Mathf.FloorToInt(visibleCharacterProgress));
    }

    public void Complete()
    {
        visibleCharacterProgress = totalCharacterCount;
        VisibleCharacterCount = totalCharacterCount;
    }
}