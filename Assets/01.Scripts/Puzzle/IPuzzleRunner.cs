using UnityEngine;

public interface IPuzzleRunner
{
    bool CanOpen(PuzzleContext context);
    bool Open(PuzzleContext context);
    void Close(PuzzleContext context);
}
