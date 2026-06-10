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
    public ChapterLoadRequestedEvent(ChapterId chapterId, SceneId sceneId, string sceneName)
    {
        ChapterId = chapterId;
        SceneId = sceneId;
        SceneName = sceneName;
    }

    public ChapterId ChapterId { get; }
    public SceneId SceneId { get; }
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
