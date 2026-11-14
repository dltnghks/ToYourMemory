using System;
using System.IO;
using System.Linq;
using System.Threading.Tasks;
using Newtonsoft.Json;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.Rendering.Universal;
using UnityEngine.SceneManagement;
using UnityEngine.UI;

public static class VerifyUnlockedMap
{
    private const string Output = "Artifacts/Diagnostics/progress-map-unlocked-2026-11-14/";
    private const string Key = "ToYourMemory.UnlockedMapVerification";

    public static object Prepare()
    {
        if (EditorApplication.isPlayingOrWillChangePlaymode || Enumerable.Range(0, SceneManager.sceneCount).Any(i => SceneManager.GetSceneAt(i).isDirty))
        {
            throw new InvalidOperationException("Preserve user Play and unsaved scenes.");
        }
        File.WriteAllText(Output + "original-scenes.json", JsonConvert.SerializeObject(EditorSceneManager.GetSceneManagerSetup()));
        File.WriteAllText(Output + "background.json", JsonConvert.SerializeObject(Application.runInBackground));
        EditorSceneManager.NewScene(NewSceneSetup.EmptyScene, NewSceneMode.Single);
        GameManager core = new GameObject("UnlockedMapVerificationCore").AddComponent<GameManager>();
        SerializedObject settings = new SerializedObject(core);
        settings.FindProperty("loadTitleOnStart").boolValue = false;
        settings.ApplyModifiedPropertiesWithoutUndo();
        core.enabled = false;
        GameObject save = new GameObject("Save");
        save.transform.SetParent(core.transform);
        save.AddComponent<SaveManager>().enabled = false;
        string marker = "UnlockedMapVerification_" + Guid.NewGuid().ToString("N");
        new GameObject(marker).transform.SetParent(core.transform);
        SessionState.SetString(Key, marker);
        return marker;
    }

    public static async Task<object> Run()
    {
        string marker = SessionState.GetString(Key, string.Empty);
        if (!Application.isPlaying || marker.Length == 0 || GameObject.Find(marker) == null || GameServices.Save.enabled)
        {
            throw new InvalidOperationException("Owned Play with disabled save writer required.");
        }
        Application.runInBackground = true;
        GameServices.Manager.SetState(GameState.Playing);
        GameServices.SceneFlow.ResetChapterProgress();
        GameServices.SceneFlow.InitializeSceneAudio(SceneId.Chapter02Stairs);
        GameServices.SceneFlow.InitializeSceneAudio(SceneId.Chapter01Attic);
        ProgressMapPopup prefab = AssetDatabase.LoadAssetAtPath<ProgressMapPopup>("Assets/Resources/UI/Popup/InGame/ProgressMapPopup.prefab");
        ProgressMapPopup map = GameServices.UI.GetPopup(prefab);
        GameServices.UI.OpenPopup(map);
        await Task.Delay(400);
        Canvas canvas = GameServices.UI.RootCanvas;
        RenderMode oldMode = canvas.renderMode;
        Camera oldCamera = canvas.worldCamera;
        float oldTimeScale = Time.timeScale;
        Camera camera = new GameObject("MapDiagnosticCamera", typeof(Camera), typeof(UniversalAdditionalCameraData)).GetComponent<Camera>();
        camera.cullingMask = 1 << 5;
        camera.transform.position = new Vector3(0f, 0f, -10f);
        camera.clearFlags = CameraClearFlags.SolidColor;
        camera.backgroundColor = new Color(0.14f, 0.1f, 0.07f);
        RenderTexture target = new RenderTexture(1920, 1080, 24);
        target.Create();
        camera.targetTexture = target;
        canvas.renderMode = RenderMode.ScreenSpaceCamera;
        canvas.worldCamera = camera;
        canvas.planeDistance = 1f;
        foreach (Transform child in canvas.GetComponentsInChildren<Transform>(true)) { child.gameObject.layer = 5; }
        try
        {
            Button lockedSlot = DestinationButton(map, ChapterId.LivingRoom, "slotButton");
            Button lockedLabel = DestinationButton(map, ChapterId.LivingRoom, "indexButton");
            Button unlockedSlot = DestinationButton(map, ChapterId.Stairs, "slotButton");
            Vector3 labelScale = lockedLabel.transform.localScale;
            Vector3 slotScale = lockedSlot.transform.localScale;
            ExecuteEvents.Execute(lockedSlot.gameObject, new PointerEventData(EventSystem.current), ExecuteEvents.pointerEnterHandler);
            await Task.Delay(200);
            bool onlyNameHovered = lockedLabel.transform.localScale.x > labelScale.x && lockedSlot.transform.localScale == slotScale;
            Click(canvas, camera, lockedSlot);
            GameObject bubble = (GameObject)new SerializedObject(map).FindProperty("lockedMessageRoot").objectReferenceValue;
            await Task.Delay(100);
            bool lockedClickShowsBubble = bubble.activeSelf && GameServices.UI.TopPopup == map && !GameServices.SceneFlow.IsTransitioning;
            Capture(camera, target, "locked-message.png");
            Time.timeScale = 0f;
            await Task.Delay(1700);
            Click(canvas, camera, lockedLabel);
            await Task.Delay(1600);
            bool repeatedClickRestartsDelay = bubble.activeSelf;
            await Task.Delay(1600);
            bool hidesWhilePaused = !bubble.activeSelf;
            Time.timeScale = oldTimeScale;
            Click(canvas, camera, lockedSlot);
            bool bubbleShownAgain = bubble.activeSelf;
            Click(canvas, camera, unlockedSlot);
            await Task.Delay(350);
            ChapterTravelConfirmationPopup confirmation = GameServices.UI.TopPopup as ChapterTravelConfirmationPopup;
            double confirmationDeadline = EditorApplication.timeSinceStartup + 4d;
            while (confirmation != null && confirmation.PresentationState != UIPresentationState.Visible && EditorApplication.timeSinceStartup < confirmationDeadline)
            {
                await Task.Delay(20);
            }
            foreach (Transform child in canvas.GetComponentsInChildren<Transform>(true)) { child.gameObject.layer = 5; }
            bool unlockedIncomplete = GameServices.SceneFlow.IsChapterUnlocked(ChapterId.Stairs) && !GameServices.SceneFlow.IsChapterCompleted(ChapterId.Stairs);
            bool opensConfirmation = confirmation != null && confirmation.IsOpen && confirmation.Destination == ChapterId.Stairs;
            bool clearsMessage = !bubble.activeSelf;
            Capture(camera, target, "unlocked-confirmation.png");
            Button confirm = (Button)new SerializedObject(confirmation).FindProperty("confirmButton").objectReferenceValue;
            Click(canvas, camera, confirm);
            double deadline = EditorApplication.timeSinceStartup + 25d;
            while ((SceneManager.GetActiveScene().path != "Assets/00.Scenes/Chap_02/Chap_02.unity" || GameServices.SceneFlow.IsTransitioning) && EditorApplication.timeSinceStartup < deadline)
            {
                await Task.Delay(30);
            }
            bool travelled = SceneManager.GetActiveScene().path == "Assets/00.Scenes/Chap_02/Chap_02.unity" && !GameServices.SceneFlow.IsTransitioning;
            object report = new
            {
                onlyNameHovered,
                lockedClickShowsBubble,
                repeatedClickRestartsDelay,
                hidesWhilePaused,
                bubbleShownAgain,
                unlockedIncomplete,
                opensConfirmation,
                clearsMessage,
                travelled,
                scene = SceneManager.GetActiveScene().path,
                saveWriterDisabled = !GameServices.Save.enabled,
                passed = onlyNameHovered && lockedClickShowsBubble && repeatedClickRestartsDelay && hidesWhilePaused && bubbleShownAgain &&
                    unlockedIncomplete && opensConfirmation && clearsMessage && travelled && !GameServices.Save.enabled
            };
            File.WriteAllText(Output + "play.json", JsonConvert.SerializeObject(report, Formatting.Indented));
            return report;
        }
        finally
        {
            Time.timeScale = oldTimeScale;
            if (GameServices.UI != null) { GameServices.UI.CloseAllPopups(); }
            if (canvas != null) { canvas.renderMode = oldMode; canvas.worldCamera = oldCamera; }
            if (camera != null) { camera.targetTexture = null; }
            target.Release();
            UnityEngine.Object.Destroy(target);
            if (camera != null) { UnityEngine.Object.Destroy(camera.gameObject); }
        }
    }

    public static object Restore()
    {
        if (EditorApplication.isPlayingOrWillChangePlaymode) { throw new InvalidOperationException("Stop owned Play first."); }
        EditorSceneManager.RestoreSceneManagerSetup(JsonConvert.DeserializeObject<SceneSetup[]>(File.ReadAllText(Output + "original-scenes.json")));
        Application.runInBackground = JsonConvert.DeserializeObject<bool>(File.ReadAllText(Output + "background.json"));
        SessionState.EraseString(Key);
        return new { scene = SceneManager.GetActiveScene().path, dirty = SceneManager.GetActiveScene().isDirty };
    }

    private static Button DestinationButton(ProgressMapPopup map, ChapterId chapter, string field)
    {
        SerializedProperty destinations = new SerializedObject(map).FindProperty("destinations");
        for (int i = 0; i < destinations.arraySize; i++)
        {
            SerializedProperty destination = destinations.GetArrayElementAtIndex(i);
            if ((ChapterId)destination.FindPropertyRelative("chapterId").enumValueIndex == chapter)
            {
                return (Button)destination.FindPropertyRelative(field).objectReferenceValue;
            }
        }
        throw new InvalidOperationException("Missing destination " + chapter);
    }

    private static void Click(Canvas canvas, Camera camera, Button button)
    {
        Canvas.ForceUpdateCanvases();
        RectTransform rect = (RectTransform)button.transform;
        PointerEventData pointer = new PointerEventData(EventSystem.current);
        pointer.position = RectTransformUtility.WorldToScreenPoint(camera, rect.TransformPoint(rect.rect.center));
        System.Collections.Generic.List<RaycastResult> hits = new System.Collections.Generic.List<RaycastResult>();
        EventSystem.current.RaycastAll(pointer, hits);
        File.WriteAllText(Output + "raycast-" + button.name + ".json", JsonConvert.SerializeObject(new
        {
            button = button.name,
            position = pointer.position.ToString(),
            interactable = button.IsInteractable(),
            hits = hits.Take(10).Select(hit => new
            {
                path = AnimationUtility.CalculateTransformPath(hit.gameObject.transform, canvas.transform),
                handler = ExecuteEvents.GetEventHandler<IPointerClickHandler>(hit.gameObject) != null ? ExecuteEvents.GetEventHandler<IPointerClickHandler>(hit.gameObject).name : null
            }).ToArray()
        }, Formatting.Indented));
        if (hits.Count == 0 || ExecuteEvents.GetEventHandler<IPointerClickHandler>(hits[0].gameObject) != button.gameObject)
        {
            throw new InvalidOperationException("Actual UI raycast did not reach " + button.name);
        }
        pointer.button = PointerEventData.InputButton.Left;
        ExecuteEvents.Execute(button.gameObject, pointer, ExecuteEvents.pointerClickHandler);
    }

    private static void Capture(Camera camera, RenderTexture target, string name)
    {
        Canvas.ForceUpdateCanvases();
        camera.Render();
        RenderTexture previous = RenderTexture.active;
        Texture2D pixels = new Texture2D(target.width, target.height, TextureFormat.RGBA32, false);
        try
        {
            RenderTexture.active = target;
            pixels.ReadPixels(new Rect(0f, 0f, target.width, target.height), 0, 0);
            pixels.Apply();
            File.WriteAllBytes(Output + name, pixels.EncodeToPNG());
        }
        finally
        {
            RenderTexture.active = previous;
            UnityEngine.Object.Destroy(pixels);
        }
    }
}
