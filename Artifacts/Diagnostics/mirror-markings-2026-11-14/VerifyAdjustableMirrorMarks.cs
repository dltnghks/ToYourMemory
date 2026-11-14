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

public static class VerifyAdjustableMirrorMarks
{
    private const string Output = "Artifacts/Diagnostics/mirror-markings-2026-11-14/";
    private const string Key = "ToYourMemory.MirrorCompletionVerification";

    public static object Prepare()
    {
        if (EditorApplication.isPlaying || Enumerable.Range(0, SceneManager.sceneCount).Select(SceneManager.GetSceneAt).Any(s => s.isDirty))
        {
            throw new InvalidOperationException("Preserve user Play and unsaved scenes.");
        }
        File.WriteAllText(Output + "original-scenes.json", JsonConvert.SerializeObject(EditorSceneManager.GetSceneManagerSetup()));
        File.WriteAllText(Output + "background.json", JsonConvert.SerializeObject(Application.runInBackground));
        UnityEngine.Rendering.Volume volume = UnityEngine.Object.FindObjectsByType<UnityEngine.Rendering.Volume>().First(v => v.isGlobal && v.sharedProfile != null);
        Camera chapterCamera = Camera.main;
        UniversalAdditionalCameraData chapterData = chapterCamera.GetComponent<UniversalAdditionalCameraData>();
        File.WriteAllText(Output + "chapter-atmosphere.json", JsonConvert.SerializeObject(new
        {
            ambientMode = (int)RenderSettings.ambientMode,
            ambientLight = new[] { RenderSettings.ambientLight.r, RenderSettings.ambientLight.g, RenderSettings.ambientLight.b },
            ambientIntensity = RenderSettings.ambientIntensity,
            skybox = AssetDatabase.GetAssetPath(RenderSettings.skybox),
            volumeProfile = AssetDatabase.GetAssetPath(volume.sharedProfile),
            volumeWeight = volume.weight,
            postProcessing = chapterData.renderPostProcessing,
            volumeMask = chapterData.volumeLayerMask.value
        }, Formatting.Indented));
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
        Newtonsoft.Json.Linq.JObject atmosphere = Newtonsoft.Json.Linq.JObject.Parse(File.ReadAllText(Output + "chapter-atmosphere.json"));
        RenderSettings.ambientMode = (UnityEngine.Rendering.AmbientMode)(int)atmosphere["ambientMode"];
        float[] ambient = atmosphere["ambientLight"].ToObject<float[]>();
        RenderSettings.ambientLight = new Color(ambient[0], ambient[1], ambient[2]);
        RenderSettings.ambientIntensity = (float)atmosphere["ambientIntensity"];
        RenderSettings.skybox = AssetDatabase.LoadAssetAtPath<Material>((string)atmosphere["skybox"]);
        UnityEngine.Rendering.Volume volume = new GameObject("Chapter atmosphere snapshot").AddComponent<UnityEngine.Rendering.Volume>();
        volume.isGlobal = true;
        volume.sharedProfile = AssetDatabase.LoadAssetAtPath<UnityEngine.Rendering.VolumeProfile>((string)atmosphere["volumeProfile"]);
        volume.weight = (float)atmosphere["volumeWeight"];
        Camera chapterCamera = new GameObject("Chapter camera snapshot", typeof(Camera), typeof(UniversalAdditionalCameraData)).GetComponent<Camera>();
        chapterCamera.tag = "MainCamera";
        chapterCamera.cullingMask = 0;
        chapterCamera.depth = -100f;
        UniversalAdditionalCameraData chapterData = chapterCamera.GetComponent<UniversalAdditionalCameraData>();
        chapterData.renderPostProcessing = (bool)atmosphere["postProcessing"];
        chapterData.volumeLayerMask = (int)atmosphere["volumeMask"];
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
            Camera reflectionCamera = (Camera)rotationSerialized.FindProperty("reflectionCamera").objectReferenceValue;
            UniversalAdditionalCameraData reflectionData = reflectionCamera.GetComponent<UniversalAdditionalCameraData>();
            Camera stageCamera = (Camera)rotationSerialized.FindProperty("stageCamera").objectReferenceValue;
            Transform stagePivot = (Transform)rotationSerialized.FindProperty("mirrorPivot").objectReferenceValue;
            int linePixelCount = MarkPixelCount(stageCamera, stagePivot.Find("StainOverlay/Line"), true);
            int dotPixelCount = MarkPixelCount(stageCamera, stagePivot.Find("StainOverlay/Dot"), false);
            bool marksVisible = linePixelCount >= 10 && dotPixelCount >= 50;
            File.WriteAllText(Output + "runtime-mark-geometry.json", JsonConvert.SerializeObject(new
            {
                stagePosition = stageCamera.transform.position.ToString("F5"),
                cameraMask = stageCamera.cullingMask,
                pivot = stagePivot.position.ToString("F5"),
                marks = stagePivot.Find("StainOverlay").Cast<Transform>().Select(child => new
                {
                    name = child.name,
                    layer = child.gameObject.layer,
                    active = child.gameObject.activeInHierarchy,
                    position = child.localPosition.ToString("F5"),
                    world = child.position.ToString("F5"),
                    rotation = child.localEulerAngles.ToString("F5"),
                    scale = child.lossyScale.ToString("F5"),
                    viewport = stageCamera.WorldToViewportPoint(child.position).ToString("F5"),
                    visible = child.GetComponent<Renderer>().isVisible,
                    rendererEnabled = child.GetComponent<Renderer>().enabled,
                    corners = child.GetComponent<MeshFilter>().sharedMesh.vertices.Select(vertex => stageCamera.WorldToViewportPoint(child.TransformPoint(vertex)).ToString("F5")).ToArray()
                }).ToArray()
            }, Formatting.Indented));
            bool atmosphereMatches = reflectionData.renderPostProcessing == chapterData.renderPostProcessing &&
                reflectionData.volumeLayerMask.value == chapterData.volumeLayerMask.value && reflectionData.volumeTrigger == chapterCamera.transform;
            Light[] roomLights = ((GameObject)typeof(MirrorPuzzlePopup).GetField("fixedStageInstance", BindingFlags.Instance | BindingFlags.NonPublic).GetValue(rotationPopup))
                .GetComponentsInChildren<Light>(true);
            int activeRoomLights = roomLights.Count(light => light.isActiveAndEnabled);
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
                atmosphereMatches,
                activeRoomLights,
                linePixelCount,
                dotPixelCount,
                marksVisible,
                dragDegrees,
                expectedDragDegrees,
                markRotatesWithMirror,
                selectedToolCleared = popup.GetComponent<PuzzleItemUseController>().SelectedItem == null,
                toolPreserved = GameServices.Inventory.HasItem(tool),
                completionEffectReset = !effect.IsPlaying,
                saveWriterDisabled = !GameServices.Save.enabled,
                passed = emphasisVisible && cleaningStayedOpen && cleaning.IsSolved && rotation.IsPuzzleOpen &&
                    rotationOpenedAfter >= 2d && canRotate && markRotatesWithMirror && marksVisible && atmosphereMatches && activeRoomLights == 8 && GameServices.Inventory.HasItem(tool) && !effect.IsPlaying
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

    private static int MarkPixelCount(Camera camera, Transform mark, bool line)
    {
        RenderTexture target = camera.targetTexture;
        RenderTexture previous = RenderTexture.active;
        Texture2D pixels = new Texture2D(target.width, target.height, TextureFormat.RGBA32, false);
        try
        {
            RenderTexture.active = target;
            pixels.ReadPixels(new Rect(0f, 0f, target.width, target.height), 0, 0);
            pixels.Apply();
            Color32[] colors = pixels.GetPixels32();
            Vector3 center = camera.WorldToViewportPoint(mark.position);
            int count = 0;
            int cx = Mathf.RoundToInt(center.x * target.width);
            int cy = Mathf.RoundToInt(center.y * target.height);
            for (int y = Mathf.Max(0, cy - 45); y < Mathf.Min(target.height, cy + 45); y++)
            {
                for (int x = Mathf.Max(0, cx - 45); x < Mathf.Min(target.width, cx + 45); x++)
                {
                    Color32 color = colors[y * target.width + x];
                    bool found = line ? color.b > 25 && color.b > color.r * 1.5f && color.b > color.g * 1.5f :
                        color.r > 30 && color.g > 30 && color.b < color.g * 0.35f && Mathf.Abs(color.r - color.g) < 30;
                    if (found) { count++; }
                }
            }
            return count;
        }
        finally
        {
            RenderTexture.active = previous;
            UnityEngine.Object.Destroy(pixels);
        }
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
