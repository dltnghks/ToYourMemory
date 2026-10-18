using System;
using System.Collections.Generic;
using UnityEngine;

[DisallowMultipleComponent]
public sealed class AlbumCollection : MonoBehaviour
{
    private readonly HashSet<string> acquiredIds = new HashSet<string>(StringComparer.Ordinal);

    public event Action Changed;

    public bool IsAcquired(AlbumEntryDefinition entry)
    {
        return IsAcquired(entry != null ? entry.EntryId : null);
    }

    public bool IsAcquired(AlbumMemoryDefinition memory)
    {
        return IsAcquired(memory != null ? memory.MemoryId : null);
    }

    public bool Acquire(AlbumEntryDefinition entry)
    {
        return Acquire(entry != null ? entry.EntryId : null, "entry");
    }

    public bool Acquire(AlbumMemoryDefinition memory)
    {
        return Acquire(memory != null ? memory.MemoryId : null, "memory");
    }

    public void Clear()
    {
        if (acquiredIds.Count == 0)
        {
            return;
        }

        acquiredIds.Clear();
        Changed?.Invoke();
        EventBus.Publish(new SessionProgressChangedEvent());
    }

    public List<string> CaptureState() => new List<string>(acquiredIds);

    public void RestoreState(List<string> ids)
    {
        acquiredIds.Clear();
        acquiredIds.UnionWith(ids);
    }

    public void NotifyRestored() => Changed?.Invoke();

    private bool IsAcquired(string collectionId)
    {
        return !string.IsNullOrWhiteSpace(collectionId) && acquiredIds.Contains(collectionId);
    }

    private bool Acquire(string collectionId, string typeName)
    {
        if (string.IsNullOrWhiteSpace(collectionId))
        {
            GameDebugger.LogWarning($"Album acquisition requires a {typeName} with a stable id.", this);
            return false;
        }

        if (!acquiredIds.Add(collectionId))
        {
            return false;
        }

        PlaytestLog.Record(PlaytestEventNames.AlbumAcquired, this, targetId: collectionId, value: typeName);
        Changed?.Invoke();
        EventBus.Publish(new SessionProgressChangedEvent());
        return true;
    }
}
