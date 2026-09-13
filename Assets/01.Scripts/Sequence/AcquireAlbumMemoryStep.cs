using System;
using UnityEngine;

[CreateAssetMenu(menuName = "ToYourMemory/Sequence/Acquire Album Memory", fileName = "AcquireAlbumMemory")]
public sealed class AcquireAlbumMemoryStep : SequenceStepAsset
{
    [SerializeField] private AlbumMemoryDefinition memory;

    public override void Execute(Action onCompleted)
    {
        AlbumCollection album = GameServices.Album;
        if (album != null)
        {
            album.Acquire(memory);
        }
        else
        {
            GameDebugger.LogError("AlbumCollection is missing when acquiring an album memory.", this);
        }

        onCompleted?.Invoke();
    }
}