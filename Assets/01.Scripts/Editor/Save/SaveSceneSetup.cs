using System;
using System.Collections.Generic;
using StarterAssets;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.SceneManagement;

public static class SaveSceneSetup
{
    [MenuItem("ToYourMemory/Setup/Save/Configure Chapter 1 Movable Objects", false, 601)]
    public static void ConfigureChapterOneObjects()
    {
        RequireEditMode();
        const string path = "Assets/04.Prefabs/Chapter01/CH01_Map.prefab";
        GameObject contents = PrefabUtility.LoadPrefabContents(path);
        try
        {
            MovableObject[] movableObjects = contents.GetComponentsInChildren<MovableObject>(true);
            if (movableObjects.Length == 0)
            {
                throw new InvalidOperationException("Chapter 1 movable objects are missing.");
            }

            foreach (MovableObject movable in movableObjects)
            {
                SaveableWorldTransform saveable = movable.GetComponent<SaveableWorldTransform>();
                saveable = saveable != null ? saveable : movable.gameObject.AddComponent<SaveableWorldTransform>();
                SerializedObject settings = new SerializedObject(saveable);
                SerializedProperty id = settings.FindProperty("objectId");
                if (string.IsNullOrEmpty(id.stringValue))
                {
                    id.stringValue = Guid.NewGuid().ToString("N");
                }

                settings.FindProperty("reference").objectReferenceValue = contents.transform;
                settings.ApplyModifiedPropertiesWithoutUndo();
            }

            PrefabUtility.SaveAsPrefabAsset(contents, path);
        }
        finally
        {
            PrefabUtility.UnloadPrefabContents(contents);
        }
    }

    [MenuItem("ToYourMemory/Setup/Save/Configure Active Chapter Scene", false, 600)]
    public static void ConfigureActiveChapter()
    {
        RequireEditMode();
        Scene scene = SceneManager.GetActiveScene();
        if (scene.isDirty)
        {
            throw new InvalidOperationException("Save the current scene changes before adding chapter save bindings.");
        }

        SceneDefinition sceneDefinition = null;
        foreach (string guid in AssetDatabase.FindAssets("t:SceneDefinition"))
        {
            SceneDefinition candidate = AssetDatabase.LoadAssetAtPath<SceneDefinition>(AssetDatabase.GUIDToAssetPath(guid));
            if (candidate.ScenePath == scene.path)
            {
                sceneDefinition = candidate;
                break;
            }
        }

        ChapterDefinition chapter = null;
        if (sceneDefinition != null)
        {
            foreach (string guid in AssetDatabase.FindAssets("t:ChapterDefinition"))
            {
                ChapterDefinition candidate = AssetDatabase.LoadAssetAtPath<ChapterDefinition>(AssetDatabase.GUIDToAssetPath(guid));
                if (candidate.SceneId == sceneDefinition.SceneId)
                {
                    chapter = candidate;
                    break;
                }
            }
        }

        if (chapter == null)
        {
            throw new InvalidOperationException("The active scene is not a registered Chapter.");
        }

        CharacterController player = null;
        List<SaveableWorldTransform> objects = new List<SaveableWorldTransform>();
        foreach (GameObject root in scene.GetRootGameObjects())
        {
            objects.AddRange(root.GetComponentsInChildren<SaveableWorldTransform>(true));
            foreach (CharacterController candidate in root.GetComponentsInChildren<CharacterController>(true))
            {
                if (candidate.GetComponent<ThirdPersonController>() == null)
                {
                    continue;
                }

                if (player != null)
                {
                    throw new InvalidOperationException("Multiple Chapter players found.");
                }

                player = candidate;
            }
        }

        if (player == null)
        {
            throw new InvalidOperationException("Chapter player is missing.");
        }

        ChapterSceneBindings bindings = ChapterSceneBindings.FindIn(scene);
        if (bindings == null)
        {
            GameObject host = new GameObject("ChapterSaveBindings");
            SceneManager.MoveGameObjectToScene(host, scene);
            bindings = host.AddComponent<ChapterSceneBindings>();
        }

        Transform spawn = bindings.transform.Find("DefaultSpawn");
        if (spawn == null)
        {
            spawn = new GameObject("DefaultSpawn").transform;
            spawn.SetParent(bindings.transform);
            spawn.SetPositionAndRotation(player.transform.position, player.transform.rotation);
        }

        SerializedObject settingsObject = new SerializedObject(bindings);
        settingsObject.FindProperty("chapterId").intValue = (int)chapter.ChapterId;
        settingsObject.FindProperty("sceneId").intValue = (int)chapter.SceneId;
        settingsObject.FindProperty("player").objectReferenceValue = player;
        settingsObject.FindProperty("fallbackSpawn").objectReferenceValue = spawn;
        SerializedProperty targets = settingsObject.FindProperty("movableObjects");
        targets.arraySize = objects.Count;
        for (int i = 0; i < objects.Count; i++)
        {
            targets.GetArrayElementAtIndex(i).objectReferenceValue = objects[i];
        }

        settingsObject.ApplyModifiedPropertiesWithoutUndo();
        EditorSceneManager.MarkSceneDirty(scene);
        if (!EditorSceneManager.SaveScene(scene))
        {
            throw new InvalidOperationException("Chapter save bindings could not be saved.");
        }

        Debug.Log("Configured Chapter save bindings: " + chapter.ChapterId + ", movable objects: " + objects.Count);
    }

    private static void RequireEditMode()
    {
        if (EditorApplication.isPlayingOrWillChangePlaymode)
        {
            throw new InvalidOperationException("Configure save bindings in Edit Mode.");
        }
    }
}
