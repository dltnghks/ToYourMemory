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
        return entry != null && !string.IsNullOrWhiteSpace(entry.EntryId) && acquiredIds.Contains(entry.EntryId);
    }

    public bool Acquire(AlbumEntryDefinition entry)
    {
        if (entry == null || string.IsNullOrWhiteSpace(entry.EntryId))
        {
            GameDebugger.LogWarning("Album acquisition requires an entry with a stable id.", this);
            return false;
        }

        if (!acquiredIds.Add(entry.EntryId))
        {
            return false;
        }

        Changed?.Invoke();
        return true;
    }
    public void Clear()
    {
        if (acquiredIds.Count == 0)
        {
            return;
        }

        acquiredIds.Clear();
        Changed?.Invoke();
    }
}
