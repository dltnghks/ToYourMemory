public enum DialoguePlayStatus
{
    Rejected,
    Started,
    Queued
}

public readonly struct DialoguePlayResult
{
    public DialoguePlayResult(int sessionId, DialoguePlayStatus status)
    {
        SessionId = sessionId;
        Status = status;
    }

    public int SessionId { get; }
    public DialoguePlayStatus Status { get; }
    public bool IsAccepted => Status != DialoguePlayStatus.Rejected;
}