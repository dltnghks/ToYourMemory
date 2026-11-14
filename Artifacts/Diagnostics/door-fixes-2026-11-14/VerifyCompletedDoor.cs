using System;
using System.IO;
using System.Linq;
using System.Reflection;
using System.Threading.Tasks;
using Newtonsoft.Json;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.InputSystem;
using UnityEngine.InputSystem.LowLevel;

public static class VerifyCompletedDoor
{
    private const string Key = "ToYourMemory.DoorVerification";
    private const string Output = "Artifacts/Diagnostics/door-fixes-2026-11-14/";

    public static object Prepare()
    {
        if (EditorApplication.isPlaying)
        {
            throw new InvalidOperationException("Preserve the user's Play session.");
        }
        foreach (SceneSetup entry in EditorSceneManager.GetSceneManagerSetup())
        {
            if (SceneManager.GetSceneByPath(entry.path).isDirty)
            {
                throw new InvalidOperationException("Preserve unsaved scenes.");
            }
        }
        File.WriteAllText(Output + "original-scenes.json", JsonConvert.SerializeObject(EditorSceneManager.GetSceneManagerSetup()));
        File.WriteAllText(Output + "background.json", JsonConvert.SerializeObject(Application.runInBackground));
        EditorSceneManager.NewScene(NewSceneSetup.EmptyScene, NewSceneMode.Single);
        GameManager core = new GameObject("DoorVerificationCore").AddComponent<GameManager>();
        SerializedObject settings = new SerializedObject(core);
        settings.FindProperty("loadTitleOnStart").boolValue = false;
        settings.ApplyModifiedPropertiesWithoutUndo();
        core.enabled = false;
        GameObject saveHost = new GameObject("Save");
        saveHost.transform.SetParent(core.transform);
        saveHost.AddComponent<SaveManager>().enabled = false;
        string marker = "DoorVerification_" + Guid.NewGuid().ToString("N");
        new GameObject(marker).transform.SetParent(core.transform);
        SessionState.SetString(Key, marker);
        return marker;
    }

    public static async Task<object> Run()
    {
        string marker = SessionState.GetString(Key, string.Empty);
        if (!Application.isPlaying || marker.Length == 0 || GameObject.Find(marker) == null ||
            GameServices.Save == null || GameServices.Save.enabled)
        {
            throw new InvalidOperationException("Owned Play session with disabled save writer required.");
        }
        Application.runInBackground = true;
        GameServices.Manager.SetState(GameState.Playing);
        SceneFlowManager flow = GameServices.SceneFlow;
        flow.InitializeSceneAudio(SceneId.Chapter01Attic);
        flow.CompleteChapter(ChapterId.Attic);
        GameServices.PuzzleProgress.SetState("attic_door", PuzzleState.Completed);
        GameObject source = AssetDatabase.LoadAssetAtPath<GameObject>(
            "Assets/04.Prefabs/Chapter01/Gameplay/Puzzles/CH01_Door.prefab");
        GameObject door = UnityEngine.Object.Instantiate(source);
        PuzzleInteractable interaction = door.GetComponentInChildren<PuzzleInteractable>(true);
        door.GetComponent<PuzzleWorldState>().RefreshState();
        await Task.Delay(100);
        Physics.SyncTransforms();
        Collider surface = door.GetComponentsInChildren<Collider>().First(c => c.enabled);
        GameObject pointerHost = new GameObject("DoorVerificationPointer");
        pointerHost.transform.position = interaction.transform.position;
        Camera camera = new GameObject("DoorVerificationCamera").AddComponent<Camera>();
        camera.transform.position = surface.bounds.center - Vector3.forward * 3f;
        camera.transform.LookAt(surface.bounds.center);
        PointerInteractionController pointer = pointerHost.AddComponent<PointerInteractionController>();
        pointer.enabled = false;
        PointerInteractionSettings pointerSettings = ScriptableObject.CreateInstance<PointerInteractionSettings>();
        SerializedObject detection = new SerializedObject(pointerSettings);
        detection.FindProperty("ignoreWhenPointerOverUi").boolValue = false;
        detection.ApplyModifiedPropertiesWithoutUndo();
        SerializedObject pointerReferences = new SerializedObject(pointer);
        pointerReferences.FindProperty("targetCamera").objectReferenceValue = camera;
        pointerReferences.FindProperty("playerTransform").objectReferenceValue = pointerHost.transform;
        pointerReferences.FindProperty("settings").objectReferenceValue = pointerSettings;
        pointerReferences.ApplyModifiedPropertiesWithoutUndo();
        Mouse previousMouse = Mouse.current;
        Mouse mouse = InputSystem.AddDevice<Mouse>();
        mouse.MakeCurrent();
        CursorLockMode previousLock = Cursor.lockState;
        Cursor.lockState = CursorLockMode.None;
        InputSystem.QueueDeltaStateEvent(mouse.position, new Vector2(Screen.width * 0.5f, Screen.height * 0.5f));
        InputSystem.Update();
        int loads = 0;
        ChapterId destination = ChapterId.None;
        Action<ChapterLoadRequestedEvent> onLoad = e => { loads++; destination = e.ChapterId; };
        EventBus.Subscribe(onLoad);
        try
        {
            typeof(PointerInteractionController).GetMethod("RefreshTarget", BindingFlags.Instance | BindingFlags.NonPublic).Invoke(pointer, null);
            bool clickable = interaction.isActiveAndEnabled && pointer.CurrentTarget == interaction;
            typeof(PointerInteractionController).GetMethod("TryPointerInteract", BindingFlags.Instance | BindingFlags.NonPublic).Invoke(pointer, null);
            bool transitionStarted = flow.IsTransitioning;
            double deadline = EditorApplication.timeSinceStartup + 25d;
            while ((SceneManager.GetActiveScene().name != "Chap_02" || flow.IsTransitioning) &&
                EditorApplication.timeSinceStartup < deadline)
            {
                await Task.Delay(50);
            }
            object report = new
            {
                clickable,
                transitionStarted,
                loads,
                destination = destination.ToString(),
                scene = SceneManager.GetActiveScene().path,
                chapter = flow.CurrentChapterId.ToString(),
                flow.IsTransitioning,
                saveWriterDisabled = !GameServices.Save.enabled,
                passed = clickable && transitionStarted && loads == 1 && destination == ChapterId.Stairs &&
                    SceneManager.GetActiveScene().name == "Chap_02" && !flow.IsTransitioning
            };
            File.WriteAllText(Output + "play-pointer-travel.json", JsonConvert.SerializeObject(report, Formatting.Indented));
            return report;
        }
        finally
        {
            EventBus.Unsubscribe(onLoad);
            Cursor.lockState = previousLock;
            InputSystem.RemoveDevice(mouse);
            if (previousMouse != null && previousMouse.added) { previousMouse.MakeCurrent(); }
            if (pointerHost != null) { UnityEngine.Object.Destroy(pointerHost); }
            if (camera != null) { UnityEngine.Object.Destroy(camera.gameObject); }
            UnityEngine.Object.Destroy(pointerSettings);
        }
    }

    public static object Restore()
    {
        if (EditorApplication.isPlaying)
        {
            throw new InvalidOperationException("Stop the owned Play session first.");
        }
        EditorSceneManager.RestoreSceneManagerSetup(JsonConvert.DeserializeObject<SceneSetup[]>(File.ReadAllText(Output + "original-scenes.json")));
        Application.runInBackground = JsonConvert.DeserializeObject<bool>(File.ReadAllText(Output + "background.json"));
        SessionState.EraseString(Key);
        return new { scene = SceneManager.GetActiveScene().path, dirty = SceneManager.GetActiveScene().isDirty };
    }
}
