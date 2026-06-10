public readonly struct GameStateChangedEvent
{
    public GameStateChangedEvent(GameState previousState, GameState currentState)
    {
        PreviousState = previousState;
        CurrentState = currentState;
    }

    public GameState PreviousState { get; }
    public GameState CurrentState { get; }
}

public readonly struct ChapterLoadRequestedEvent
{
    public ChapterLoadRequestedEvent(string chapterId, string sceneName)
    {
        ChapterId = chapterId;
        SceneName = sceneName;
    }

    public string ChapterId { get; }
    public string SceneName { get; }
}

public readonly struct EndingRequestedEvent
{
    public EndingRequestedEvent(string endingId)
    {
        EndingId = endingId;
    }

    public string EndingId { get; }
}
