using System;
using System.IO;
using System.Linq;
using System.Reflection;
using System.Threading.Tasks;
using Newtonsoft.Json;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.Rendering.Universal;
using UnityEngine.SceneManagement;

public static class VerifyMirrorAlignment
{
    private const string Output = "Artifacts/Diagnostics/mirror-alignment-2026-11-14/";
    private const string Key = "ToYourMemory.MirrorCompletionVerification";

    public static object Prepare()
    {
        if (EditorApplication.isPlaying || Enumerable.Range(0, SceneManager.sceneCount).Select(SceneManager.GetSceneAt).Any(s => s.isDirty))
        {
            throw new InvalidOperationException("Preserve user Play and unsaved scenes.");
        }
        File.WriteAllText(Output + "original-scenes.json", JsonConvert.SerializeObject(EditorSceneManager.GetSceneManagerSetup()));
        File.WriteAllText(Output + "background.json", JsonConvert.SerializeObject(Application.runInBackground));
        EditorSceneManager.NewScene(NewSceneSetup.EmptyScene, NewSceneMode.Single);
        GameManager core = new GameObject("MirrorCompletionVerificationCore").AddComponent<GameManager>();
        SerializedObject settings = new SerializedObject(core);
        settings.FindProperty("loadTitleOnStart").boolValue = false;
        settings.ApplyModifiedPropertiesWithoutUndo();
        core.enabled = false;
        GameObject save = new GameObject("Save");
        save.transform.SetParent(core.transform);
        save.AddComponent<SaveManager>().enabled = false;
        string marker = "MirrorCompletionVerification_" + Guid.NewGuid().ToString("N");
        new GameObject(marker).transform.SetParent(core.transform);
        SessionState.SetString(Key, marker);
        return marker;
    }

    public static async Task<object> Run()
    {
        string marker = SessionState.GetString(Key, string.Empty);
        if (!Application.isPlaying || marker.Length == 0 || GameObject.Find(marker) == null || GameServices.Save.enabled)
        {
            throw new InvalidOperationException("Owned Play session with disabled save writer required.");
        }
        Application.runInBackground = true;
        GameServices.Manager.SetState(GameState.Playing);
        foreach (ItemAcquiredPopupPresenter presenter in UnityEngine.Object.FindObjectsByType<ItemAcquiredPopupPresenter>(FindObjectsInactive.Include))
        {
            presenter.enabled = false;
        }
        GameObject source = AssetDatabase.LoadAssetAtPath<GameObject>("Assets/04.Prefabs/Chapter01/Gameplay/Puzzles/CH01_Mirror.prefab");
        GameObject mirror = UnityEngine.Object.Instantiate(source);
        PuzzleController[] controllers = mirror.GetComponentsInChildren<PuzzleController>(true);
        PuzzleController cleaning = controllers.Single(p => p.PuzzleId == "attic_mirror_cleaning");
        PuzzleController rotation = controllers.Single(p => p.PuzzleId == "attic_mirror");
        await Task.Delay(100);
        if (!cleaning.OpenPuzzle(null)) { throw new InvalidOperationException("Actual cleaning popup did not open."); }
        MirrorCleaningPuzzlePopup popup = GameServices.UI.TopPopup as MirrorCleaningPuzzlePopup;
        Camera camera = new GameObject("MirrorCompletionDiagnosticCamera", typeof(Camera), typeof(UniversalAdditionalCameraData)).GetComponent<Camera>();
        camera.cullingMask = 1 << 5;
        camera.clearFlags = CameraClearFlags.SolidColor;
        camera.backgroundColor = new Color(0.08f, 0.07f, 0.07f);
        camera.transform.position = new Vector3(0f, 0f, -10f);
        RenderTexture target = new RenderTexture(1920, 1080, 24);
        target.Create();
        camera.targetTexture = target;
        Canvas canvas = GameServices.UI.RootCanvas;
        RenderMode oldMode = canvas.renderMode;
        Camera oldCamera = canvas.worldCamera;
        canvas.renderMode = RenderMode.ScreenSpaceCamera;
        canvas.worldCamera = camera;
        canvas.planeDistance = 1f;
        foreach (Transform child in canvas.GetComponentsInChildren<Transform>(true)) { child.gameObject.layer = 5; }
        try
        {
            await Task.Delay(300);
            Capture(camera, target, "cleaning-before.png");
            MirrorStainTarget[] stains = popup.GetComponentsInChildren<MirrorStainTarget>(true);
            ItemDefinition tool = (ItemDefinition)new SerializedObject(stains[0]).FindProperty("acceptedItem").objectReferenceValue;
            GameServices.Inventory.AddItem(tool);
            popup.GetComponent<PuzzleItemUseController>().BeginUse(tool);
            if (!stains[0].UseItem(tool) || !stains[1].UseItem(tool)) { throw new InvalidOperationException("Synthetic cleaning completion failed."); }
            double completedAt = Time.realtimeSinceStartupAsDouble;
            MirrorCompletionHighlight effect = popup.GetComponentInChildren<MirrorCompletionHighlight>(true);
            await Task.Delay(550);
            bool emphasisVisible = effect.IsPlaying && effect.GetComponent<UnityEngine.UI.Image>().enabled;
            bool cleaningStayedOpen = cleaning.IsPuzzleOpen && !rotation.IsPuzzleOpen;
            Capture(camera, target, "emphasis-1.png");
            await Task.Delay(450);
            Capture(camera, target, "emphasis-2.png");
            double deadline = EditorApplication.timeSinceStartup + 8d;
            while (!rotation.IsPuzzleOpen && EditorApplication.timeSinceStartup < deadline) { await Task.Delay(15); }
            double rotationOpenedAfter = Time.realtimeSinceStartupAsDouble - completedAt;
            MirrorPuzzlePopup rotationPopup = GameServices.UI.TopPopup as MirrorPuzzlePopup;
            foreach (Transform child in canvas.GetComponentsInChildren<Transform>(true)) { child.gameObject.layer = 5; }
            await Task.Delay(100);
            Capture(camera, target, "reveal-after.png");
            await Task.Delay(700);
            Capture(camera, target, "rotation-after.png");
            bool canRotate = rotationPopup != null && rotationPopup.IsRotating;
            SerializedObject rotationSerialized = new SerializedObject(rotationPopup);
            Transform pivot = (Transform)rotationSerialized.FindProperty("mirrorPivot").objectReferenceValue;
            Transform marks = pivot.GetComponentsInChildren<Transform>(true).First(child => child.name == "StainOverlay");
            float beforeYaw = pivot.localEulerAngles.y;
            float expectedDragDegrees = rotationSerialized.FindProperty("degreesPerDragPixel").floatValue * 60f;
            UnityEngine.EventSystems.PointerEventData drag = new UnityEngine.EventSystems.PointerEventData(UnityEngine.EventSystems.EventSystem.current);
            drag.delta = new Vector2(60f, 0f);
            rotationPopup.OnBeginDrag(drag);
            rotationPopup.OnDrag(drag);
            float dragDegrees = Mathf.DeltaAngle(beforeYaw, pivot.localEulerAngles.y);
            bool markRotatesWithMirror = marks.parent == pivot && Mathf.Abs(dragDegrees) > 0.1f && Mathf.Abs(dragDegrees - expectedDragDegrees) < 0.1f;
            await Task.Delay(100);
            Capture(camera, target, "rotation-drag.png");
            object report = new
            {
                emphasisVisible,
                cleaningStayedOpen,
                cleaningSolved = cleaning.IsSolved,
                rotationOpen = rotation.IsPuzzleOpen,
                rotationOpenedAfter,
                canRotate,
                dragDegrees,
                expectedDragDegrees,
                markRotatesWithMirror,
                selectedToolCleared = popup.GetComponent<PuzzleItemUseController>().SelectedItem == null,
                toolPreserved = GameServices.Inventory.HasItem(tool),
                completionEffectReset = !effect.IsPlaying,
                saveWriterDisabled = !GameServices.Save.enabled,
                passed = emphasisVisible && cleaningStayedOpen && cleaning.IsSolved && rotation.IsPuzzleOpen &&
                    rotationOpenedAfter >= 2d && canRotate && markRotatesWithMirror && GameServices.Inventory.HasItem(tool) && !effect.IsPlaying
            };
            File.WriteAllText(Output + "play-transition.json", JsonConvert.SerializeObject(report, Formatting.Indented));
            return report;
        }
        finally
        {
            GameServices.UI.CloseAllPopups();
            canvas.renderMode = oldMode;
            canvas.worldCamera = oldCamera;
            camera.targetTexture = null;
            target.Release();
            UnityEngine.Object.Destroy(target);
            UnityEngine.Object.Destroy(camera.gameObject);
            UnityEngine.Object.Destroy(mirror);
        }
    }

    public static object Restore()
    {
        if (EditorApplication.isPlaying) { throw new InvalidOperationException("Stop the owned Play session first."); }
        EditorSceneManager.RestoreSceneManagerSetup(JsonConvert.DeserializeObject<SceneSetup[]>(File.ReadAllText(Output + "original-scenes.json")));
        Application.runInBackground = JsonConvert.DeserializeObject<bool>(File.ReadAllText(Output + "background.json"));
        SessionState.EraseString(Key);
        return new { scene = SceneManager.GetActiveScene().path, dirty = SceneManager.GetActiveScene().isDirty };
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
            int visiblePixels = pixels.GetPixels32().Count(p => p.r > 40 || p.g > 40 || p.b > 40);
            if (visiblePixels < 10000) { throw new InvalidOperationException("The diagnostic camera did not render the actual UI."); }
            File.WriteAllBytes(Output + name, pixels.EncodeToPNG());
        }
        finally
        {
            RenderTexture.active = previous;
            UnityEngine.Object.Destroy(pixels);
        }
    }
}
