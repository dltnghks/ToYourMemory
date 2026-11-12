using System;
using UnityEditor;
using UnityEngine;

[InitializeOnLoad]
public sealed class SaveCatalogAutoUpdater : AssetPostprocessor
{
    private static bool rebuildQueued;
    private static bool rebuilding;
    private static double rebuildAfter;

    static SaveCatalogAutoUpdater()
    {
        EditorApplication.playModeStateChanged += OnPlayModeStateChanged;
    }

    private static void OnPostprocessAllAssets(string[] importedAssets, string[] deletedAssets,
        string[] movedAssets, string[] movedFromAssetPaths, bool didDomainReload)
    {
        if (didDomainReload || HasContentChanges(importedAssets) || HasContentChanges(deletedAssets) ||
            HasContentChanges(movedAssets) || HasContentChanges(movedFromAssetPaths))
        {
            QueueRebuild();
        }
    }

    private static bool HasContentChanges(string[] paths)
    {
        foreach (string path in paths)
        {
            if (path.StartsWith("Assets/", StringComparison.Ordinal) &&
                (path.EndsWith(".asset", StringComparison.OrdinalIgnoreCase) ||
                 path.EndsWith(".prefab", StringComparison.OrdinalIgnoreCase) ||
                 string.IsNullOrEmpty(System.IO.Path.GetExtension(path))))
            {
                return true;
            }
        }

        return false;
    }

    private static void QueueRebuild()
    {
        rebuildQueued = true;
        rebuildAfter = EditorApplication.timeSinceStartup + 0.2d;
        EditorApplication.update -= RebuildWhenReady;
        EditorApplication.update += RebuildWhenReady;
    }

    private static void RebuildWhenReady()
    {
        if (!rebuildQueued || EditorApplication.isPlayingOrWillChangePlaymode)
        {
            EditorApplication.update -= RebuildWhenReady;
            return;
        }

        if (EditorApplication.timeSinceStartup < rebuildAfter || EditorApplication.isCompiling ||
            EditorApplication.isUpdating || BuildPipeline.isBuildingPlayer)
        {
            return;
        }

        try
        {
            RefreshNow();
        }
        catch (Exception exception)
        {
            Debug.LogError("[SaveCatalog] Automatic update failed: " + exception.Message);
        }
    }

    internal static void RefreshNow()
    {
        if (rebuilding)
        {
            return;
        }

        EditorApplication.update -= RebuildWhenReady;
        rebuildQueued = false;
        rebuilding = true;
        try
        {
            SaveCatalogBuilder.Rebuild();
        }
        finally
        {
            rebuilding = false;
        }
    }

    private static void OnPlayModeStateChanged(PlayModeStateChange state)
    {
        if (state == PlayModeStateChange.ExitingEditMode)
        {
            try
            {
                RefreshNow();
            }
            catch (Exception exception)
            {
                EditorApplication.isPlaying = false;
                Debug.LogError("[SaveCatalog] Cannot enter Play Mode: " + exception.Message);
            }
        }
        else if (state == PlayModeStateChange.EnteredEditMode && rebuildQueued)
        {
            QueueRebuild();
        }
    }
}
