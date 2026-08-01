using System;

[Serializable]
public sealed class PuzzleStateTransitionDefinition
{
    public PuzzleState FromState;
    public PuzzleState ToState;
    public EventSequenceAsset Sequence;
}
