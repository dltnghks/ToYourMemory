using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Reflection;
using System.Threading.Tasks;
using Newtonsoft.Json;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.InputSystem;
using UnityEngine.InputSystem.LowLevel;
using UnityEngine.Rendering;
using UnityEngine.SceneManagement;
using UnityEngine.UI;
using StarterAssets;

public static class VerifyMirrorFixes
{
    private const string Output = "Artifacts/Diagnostics/mirror-close-depth-2026-11-15/";
    private const string OwnerKey = "ToYourMemory.MirrorFixVerification";
    private const BindingFlags PrivateInstance = BindingFlags.Instance | BindingFlags.NonPublic;

    public static object Prepare()
    {
        if (EditorApplication.isPlayingOrWillChangePlaymode || PrefabStageUtility.GetCurrentPrefabStage() != null || Enumerable.Range(0, SceneManager.sceneCount).Any(i => SceneManager.GetSceneAt(i).isDirty)) { throw new InvalidOperationException("Preserve user Play and unsaved scenes."); }
        Directory.CreateDirectory(Output);
        File.WriteAllText(Output + "original-scenes.json", JsonConvert.SerializeObject(EditorSceneManager.GetSceneManagerSetup()));
        File.WriteAllText(Output + "background.json", JsonConvert.SerializeObject(Application.runInBackground));
        File.WriteAllText(Output + "ambient.json", JsonConvert.SerializeObject(new { mode = (int)RenderSettings.ambientMode, color = new[] { RenderSettings.ambientLight.r, RenderSettings.ambientLight.g, RenderSettings.ambientLight.b } }));
        EditorSceneManager.NewScene(NewSceneSetup.EmptyScene, NewSceneMode.Single);
        GameObject core = (GameObject)PrefabUtility.InstantiatePrefab(AssetDatabase.LoadAssetAtPath<GameObject>("Assets/04.Prefabs/Core.prefab"));
        core.GetComponent<GameManager>().enabled = false;
        SaveManager save = core.GetComponentInChildren<SaveManager>(true);
        if (save == null) { GameObject child = new GameObject("Save"); child.transform.SetParent(core.transform); save = child.AddComponent<SaveManager>(); }
        save.enabled = false;
        string marker = "MirrorFixVerification_" + Guid.NewGuid().ToString("N");
        new GameObject(marker).transform.SetParent(core.transform);
        SessionState.SetString(OwnerKey, marker);
        return marker;
    }

    public static async Task<object> Run(string label)
    {
        string marker = SessionState.GetString(OwnerKey, string.Empty);
        if (!Application.isPlaying || string.IsNullOrEmpty(marker) || GameObject.Find(marker) == null || GameServices.Save.enabled) { throw new InvalidOperationException("Owned Play with disabled save required."); }
        Application.runInBackground = true;
        GameServices.Data.Initialize();
        GameServices.Manager.SetState(GameState.Playing);
        Newtonsoft.Json.Linq.JObject ambient = Newtonsoft.Json.Linq.JObject.Parse(File.ReadAllText(Output + "ambient.json"));
        float[] color = ambient["color"].ToObject<float[]>();
        RenderSettings.ambientMode = (UnityEngine.Rendering.AmbientMode)(int)ambient["mode"];
        RenderSettings.ambientLight = new Color(color[0], color[1], color[2]);
        Vector3 origin = new Vector3(720f, 720f, 720f);
        GameObject floor = new GameObject("MirrorFixFloor");
        floor.transform.position = origin - Vector3.up * 0.1f;
        floor.AddComponent<BoxCollider>().size = new Vector3(30f, 0.2f, 30f);
        GameObject player = UnityEngine.Object.Instantiate(AssetDatabase.LoadAssetAtPath<GameObject>("Assets/04.Prefabs/Chapter01/CH01_Player.prefab"));
        ThirdPersonController movement = player.GetComponentInChildren<ThirdPersonController>();
        movement.Motor.Teleport(origin + Vector3.up * 0.05f, Quaternion.identity);
        movement.ResetVerticalVelocity();
        GameObject mirror = UnityEngine.Object.Instantiate(AssetDatabase.LoadAssetAtPath<GameObject>("Assets/04.Prefabs/Chapter01/Gameplay/Puzzles/CH01_Mirror.prefab"));
        mirror.transform.position = origin + Vector3.forward * 5f;
        PuzzleController cleaning = mirror.GetComponentsInChildren<PuzzleController>(true).Single(p => p.PuzzleId == "attic_mirror_cleaning");
        PuzzleController rotation = mirror.GetComponentsInChildren<PuzzleController>(true).Single(p => p.PuzzleId == "attic_mirror");
        await Task.Delay(300);
        if (!cleaning.RequestOpenPuzzle(movement.gameObject)) { throw new InvalidOperationException("Cleaning request did not start."); }
        double openingDeadline = Time.realtimeSinceStartupAsDouble + 5d;
        while (!cleaning.IsPuzzleOpen && Time.realtimeSinceStartupAsDouble < openingDeadline) { await Task.Delay(10); }
        if (!cleaning.IsPuzzleOpen) { throw new InvalidOperationException("Cleaning entry did not open."); }
        MirrorCleaningPuzzlePopup cleaningPopup = GameServices.UI.TopPopup as MirrorCleaningPuzzlePopup;
        bool orderedCameraUpdate = label.Contains("ordered");
        bool cleaningHidden = false;
        int gapRenderedFrames = 0;
        Action<PuzzlePopupBase> hidden = null;
        hidden = closed =>
        {
            cleaningPopup.Hidden -= hidden;
            cleaningHidden = true;
            if (orderedCameraUpdate)
            {
                PuzzleCameraPresentation cue = mirror.GetComponent<PuzzleCameraPresentation>();
                typeof(PuzzleCameraPresentation).GetMethod("Update", PrivateInstance).Invoke(cue, null);
            }
        };
        cleaningPopup.Hidden += hidden;
        Action<ScriptableRenderContext, Camera[]> frameMonitor = (context, cameras) =>
        {
            if (cleaningHidden && !rotation.IsPuzzleOpen && !GameServices.UI.HasOpenPopup) { gapRenderedFrames++; }
        };
        RenderPipelineManager.endFrameRendering += frameMonitor;
        try
        {
            cleaning.CompletePuzzle();
            double deadline = Time.realtimeSinceStartupAsDouble + 8d;
            while (!rotation.IsPuzzleOpen && Time.realtimeSinceStartupAsDouble < deadline) { await Task.Delay(10); }
        }
        finally { RenderPipelineManager.endFrameRendering -= frameMonitor; cleaningPopup.Hidden -= hidden; }
        MirrorPuzzlePopup popup = GameServices.UI.TopPopup as MirrorPuzzlePopup;
        if (popup == null) { throw new InvalidOperationException("Automatic rotation transition did not finish."); }
        await Task.Delay(900);
        object beforeClose = State(movement, rotation, popup);
        object depth = orderedCameraUpdate || label.StartsWith("final") ? null : Sweep(popup, label);
        PointerEventData drag = new PointerEventData(EventSystem.current) { delta = new Vector2(60f, 0f) };
        popup.OnBeginDrag(drag);
        popup.OnDrag(drag);
        Button close = popup.GetComponentsInChildren<Button>(true).First(button => button.name == "CloseButton");
        object closeWiring = new { path = AnimationUtility.CalculateTransformPath(close.transform, popup.transform), persistentCalls = close.onClick.GetPersistentEventCount(), active = close.gameObject.activeInHierarchy, close.interactable };
        ExecuteEvents.Execute(close.gameObject, new PointerEventData(EventSystem.current) { button = PointerEventData.InputButton.Left }, ExecuteEvents.pointerClickHandler);
        await Task.Delay(600);
        object afterClose = State(movement, rotation, popup);
        Vector3 start = movement.Motor.Position;
        movement.GetComponent<StarterAssetsInputs>().MoveInput(Vector2.right);
        await Task.Delay(350);
        movement.GetComponent<StarterAssetsInputs>().MoveInput(Vector2.zero);
        float moved = Vector3.ProjectOnPlane(movement.Motor.Position - start, Vector3.up).magnitude;
        bool returned = GameServices.Manager.CurrentState == GameState.Playing && !GameServices.UI.HasOpenPopup && !rotation.IsPuzzleOpen && !movement.IsMovementBlocked && moved > 0.1f;
        bool keyboardReceived = false;
        float keyboardMoved = 0f;
        bool cameraInputAllowed = false;
        bool backReturned = false;
        if (returned)
        {
            Keyboard keyboard = Keyboard.current;
            Vector3 keyboardStart = movement.Motor.Position;
            try
            {
                Key[] keys = keyboard.allKeys.Where(key => key.isPressed).Select(key => key.keyCode).Concat(new[] { Key.W }).Distinct().ToArray();
                InputSystem.QueueStateEvent(keyboard, new KeyboardState(keys));
                await Task.Delay(250);
                keyboardReceived = movement.GetComponent<StarterAssetsInputs>().move.y > 0.5f;
                keyboardMoved = Vector3.ProjectOnPlane(movement.Motor.Position - keyboardStart, Vector3.up).magnitude;
            }
            finally { InputSystem.QueueStateEvent(keyboard, new KeyboardState(keyboard.allKeys.Where(key => key.isPressed && key.keyCode != Key.W).Select(key => key.keyCode).ToArray())); }
            await Task.Delay(50);
            ThirdPersonCameraController cameraController = movement.GetComponent<ThirdPersonCameraController>();
            if (cameraController != null) { cameraInputAllowed = (bool)typeof(ThirdPersonCameraController).GetMethod("CanReadInput", PrivateInstance).Invoke(cameraController, null); }
            if (rotation.RequestOpenPuzzle(movement.gameObject))
            {
                await Task.Delay(900);
                bool handled = GameServices.UI.HandleBack();
                await Task.Delay(600);
                backReturned = handled && !rotation.IsPuzzleOpen && !GameServices.UI.HasOpenPopup && !movement.IsMovementBlocked && GameServices.Manager.CurrentState == GameState.Playing;
            }
        }
        object report = new { label, orderedCameraUpdate, gapRenderedFrames, beforeClose, depth, closeWiring, afterClose, moved, returned, keyboardReceived, keyboardMoved, cameraInputAllowed, backReturned, saveWriterDisabled = !GameServices.Save.enabled };
        File.WriteAllText(Output + label + "-play.json", JsonConvert.SerializeObject(report, Formatting.Indented));
        return report;
    }

    private static object State(ThirdPersonController movement, PuzzleController rotation, MirrorPuzzlePopup popup)
    {
        PlayerInput input = movement.GetComponent<PlayerInput>();
        CameraPresentationDirector director = UnityEngine.Object.FindAnyObjectByType<CameraPresentationDirector>();
        return new { gameState = GameServices.Manager.CurrentState.ToString(), timeScale = Time.timeScale, hasPopup = GameServices.UI.HasOpenPopup, topPopup = GameServices.UI.TopPopup != null ? GameServices.UI.TopPopup.name : null, puzzleOpen = rotation.IsPuzzleOpen, popupOpen = popup.IsOpen, presentation = popup.PresentationState.ToString(), popupActive = popup.gameObject.activeInHierarchy, movementBlocked = movement.IsMovementBlocked, inputEnabled = input.enabled, inputActive = input.inputIsActive, actionMap = input.currentActionMap?.name, capturedState = typeof(PuzzleController).GetField("stateBeforePuzzle", PrivateInstance).GetValue(rotation).ToString(), cameraPresenting = director != null && director.IsPresenting };
    }

    private static object Sweep(MirrorPuzzlePopup popup, string label)
    {
        SerializedObject data = new SerializedObject(popup);
        Transform pivot = (Transform)data.FindProperty("mirrorPivot").objectReferenceValue;
        Camera camera = (Camera)data.FindProperty("stageCamera").objectReferenceValue;
        Renderer glass = (Renderer)data.FindProperty("mirrorRenderer").objectReferenceValue;
        MethodInfo yaw = typeof(MirrorPuzzlePopup).GetMethod("SetYaw", PrivateInstance);
        MethodInfo render = typeof(MirrorPuzzlePopup).GetMethod("RenderStage", PrivateInstance);
        bool asynchronous = ShaderUtil.allowAsyncCompilation;
        List<object> samples = new List<object>();
        float worst = 1f;
        float worstYaw = 0f;
        try
        {
            ShaderUtil.allowAsyncCompilation = false;
            for (int index = 0; index <= 80; index++)
            {
                float angle = Mathf.Lerp(data.FindProperty("minimumYaw").floatValue, data.FindProperty("maximumYaw").floatValue, index / 80f);
                yaw.Invoke(popup, new object[] { angle });
                render.Invoke(popup, null);
                render.Invoke(popup, null);
                int[] visible = CountMarks(camera, pivot);
                glass.enabled = false;
                render.Invoke(popup, null);
                int[] reference = CountMarks(camera, pivot);
                glass.enabled = true;
                float ratio = Mathf.Min(reference[0] > 0 ? (float)visible[0] / reference[0] : 1f, reference[1] > 0 ? (float)visible[1] / reference[1] : 1f);
                samples.Add(new { angle, line = visible[0], dot = visible[1], referenceLine = reference[0], referenceDot = reference[1], ratio });
                if (ratio < worst) { worst = ratio; worstYaw = angle; }
            }
            yaw.Invoke(popup, new object[] { worstYaw });
            render.Invoke(popup, null);
            SaveTexture(camera.targetTexture, label + "-worst-depth.png");
            File.WriteAllText(Output + label + "-depth-samples.json", JsonConvert.SerializeObject(samples, Formatting.Indented));
            return new { samples = samples.Count, worstRatio = worst, worstYaw, overlayZ = pivot.Find("StainOverlay").localPosition.z };
        }
        finally { glass.enabled = true; ShaderUtil.allowAsyncCompilation = asynchronous; yaw.Invoke(popup, new object[] { 0f }); render.Invoke(popup, null); }
    }

    private static int[] CountMarks(Camera camera, Transform pivot)
    {
        RenderTexture target = camera.targetTexture;
        RenderTexture previous = RenderTexture.active;
        Texture2D pixels = new Texture2D(target.width, target.height, TextureFormat.RGBA32, false);
        try
        {
            RenderTexture.active = target;
            pixels.ReadPixels(new Rect(0, 0, target.width, target.height), 0, 0); pixels.Apply();
            Color32[] colors = pixels.GetPixels32();
            int[] counts = new int[2];
            string[] paths = { "StainOverlay/Line", "StainOverlay/Dot" };
            for (int i = 0; i < 2; i++)
            {
                Transform mark = pivot.Find(paths[i]);
                Vector3[] corners = mark.GetComponent<MeshFilter>().sharedMesh.vertices.Select(v => camera.WorldToViewportPoint(mark.TransformPoint(v))).ToArray();
                int minX = Mathf.Max(0, Mathf.FloorToInt(corners.Min(v => v.x) * target.width) - 2), maxX = Mathf.Min(target.width - 1, Mathf.CeilToInt(corners.Max(v => v.x) * target.width) + 2);
                int minY = Mathf.Max(0, Mathf.FloorToInt(corners.Min(v => v.y) * target.height) - 2), maxY = Mathf.Min(target.height - 1, Mathf.CeilToInt(corners.Max(v => v.y) * target.height) + 2);
                for (int y = minY; y <= maxY; y++) for (int x = minX; x <= maxX; x++)
                {
                    Color32 c = colors[y * target.width + x];
                    bool found = i == 0 ? c.b > 25 && c.b > c.r * 1.5f && c.b > c.g * 1.5f : c.r > 30 && c.g > 30 && c.b < c.g * 0.35f && Mathf.Abs(c.r - c.g) < 30;
                    if (found) { counts[i]++; }
                }
            }
            return counts;
        }
        finally { RenderTexture.active = previous; UnityEngine.Object.Destroy(pixels); }
    }

    private static void SaveTexture(RenderTexture texture, string name)
    {
        RenderTexture previous = RenderTexture.active;
        Texture2D pixels = new Texture2D(texture.width, texture.height, TextureFormat.RGB24, false);
        try { RenderTexture.active = texture; pixels.ReadPixels(new Rect(0, 0, texture.width, texture.height), 0, 0); pixels.Apply(); File.WriteAllBytes(Output + name, pixels.EncodeToPNG()); }
        finally { RenderTexture.active = previous; UnityEngine.Object.Destroy(pixels); }
    }

    public static object CaptureComparison()
    {
        string marker = SessionState.GetString(OwnerKey, string.Empty);
        if (!Application.isPlaying || string.IsNullOrEmpty(marker) || GameObject.Find(marker) == null) { throw new InvalidOperationException("Owned Play required."); }
        MirrorPuzzlePopup popup = UnityEngine.Object.FindAnyObjectByType<MirrorPuzzlePopup>(FindObjectsInactive.Include);
        SerializedObject data = new SerializedObject(popup);
        GameObject stage = (GameObject)data.FindProperty("stageRoot").objectReferenceValue;
        Camera camera = (Camera)data.FindProperty("stageCamera").objectReferenceValue;
        bool wasActive = stage.activeSelf;
        float yaw = (float)typeof(MirrorPuzzlePopup).GetField("currentYaw", PrivateInstance).GetValue(popup);
        try
        {
            stage.SetActive(true);
            typeof(MirrorPuzzlePopup).GetMethod("SetYaw", PrivateInstance).Invoke(popup, new object[] { 14.5f });
            typeof(MirrorPuzzlePopup).GetMethod("RenderStage", PrivateInstance).Invoke(popup, null);
            SaveTexture(camera.targetTexture, "after-14_5-depth.png");
            return new { angle = 14.5f, path = Output + "after-14_5-depth.png" };
        }
        finally
        {
            typeof(MirrorPuzzlePopup).GetMethod("SetYaw", PrivateInstance).Invoke(popup, new object[] { yaw });
            stage.SetActive(wasActive);
        }
    }

    public static object Restore()
    {
        if (EditorApplication.isPlayingOrWillChangePlaymode) { throw new InvalidOperationException("Stop the owned Play first."); }
        EditorSceneManager.RestoreSceneManagerSetup(JsonConvert.DeserializeObject<SceneSetup[]>(File.ReadAllText(Output + "original-scenes.json")));
        Application.runInBackground = JsonConvert.DeserializeObject<bool>(File.ReadAllText(Output + "background.json"));
        SessionState.EraseString(OwnerKey);
        return new { scene = SceneManager.GetActiveScene().path, dirty = SceneManager.GetActiveScene().isDirty };
    }
}
