using System;
using UnityEngine;

[CreateAssetMenu(menuName = "ToYourMemory/Sequence/Acquire Album Entry", fileName = "AcquireAlbumEntry")]
public sealed class AcquireAlbumEntryStep : SequenceStepAsset
{
    [SerializeField] private AlbumEntryDefinition entry;

    public override void Execute(Action onCompleted)
    {
        AlbumCollection album = GameServices.Album;
        if (album != null)
        {
            album.Acquire(entry);
        }
        else
        {
            GameDebugger.LogError("AlbumCollection is missing when acquiring an album entry.", this);
        }

        onCompleted?.Invoke();
    }
}
