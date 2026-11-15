using System;
using System.Collections;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Reflection;
using System.Threading.Tasks;
using Newtonsoft.Json;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.UI;

public static class VerifyTitleLoadCover
{
    private const string Output = "Artifacts/Diagnostics/title-load-cover-2026-11-15/";
    private const string OwnerKey = "ToYourMemory.TitleLoadCoverVerification";
    private const BindingFlags PrivateInstance = BindingFlags.NonPublic | BindingFlags.Instance;

    public static object Prepare()
    {
        if (EditorApplication.isPlayingOrWillChangePlaymode || PrefabStageUtility.GetCurrentPrefabStage() != null || Enumerable.Range(0, SceneManager.sceneCount).Any(index => SceneManager.GetSceneAt(index).isDirty))
        {
            throw new InvalidOperationException("Preserve user Play and unsaved scenes.");
        }
        Directory.CreateDirectory(Output);
        File.WriteAllText(Output + "original-scenes.json", JsonConvert.SerializeObject(EditorSceneManager.GetSceneManagerSetup()));
        File.WriteAllText(Output + "background.json", JsonConvert.SerializeObject(Application.runInBackground));
        EditorSceneManager.OpenScene("Assets/00.Scenes/Title.unity", OpenSceneMode.Single);
        GameObject core = (GameObject)PrefabUtility.InstantiatePrefab(AssetDatabase.LoadAssetAtPath<GameObject>("Assets/04.Prefabs/Core.prefab"));
        GameManager manager = core.GetComponent<GameManager>();
        manager.enabled = false;
        SaveManager save = core.GetComponentInChildren<SaveManager>(true);
        if (save == null)
        {
            GameObject saveObject = new GameObject("Save");
            saveObject.transform.SetParent(core.transform, false);
            save = saveObject.AddComponent<SaveManager>();
        }
        save.enabled = false;
        string marker = "TitleLoadCoverVerification_" + Guid.NewGuid().ToString("N");
        new GameObject(marker).transform.SetParent(core.transform, false);
        SessionState.SetString(OwnerKey, marker);
        return new { marker, scene = SceneManager.GetActiveScene().path };
    }

    public static async Task<object> Run(string label)
    {
        RequireOwnedPlay();
        Application.runInBackground = true;
        EditorWindow.GetWindow(Type.GetType("UnityEditor.GameView,UnityEditor")).Focus();
        await Task.Delay(150);
        SaveManager save = GameServices.Save;
        string directory = Path.GetFullPath(Path.Combine("Temp", "TitleLoadCover", Guid.NewGuid().ToString("N")));
        SaveFileStorage storage = new SaveFileStorage(directory);
        typeof(SaveManager).GetField("storage", PrivateInstance).SetValue(save, storage);
        SerializedObject settings = new SerializedObject(save);
        settings.FindProperty("autoSave").boolValue = false;
        settings.ApplyModifiedPropertiesWithoutUndo();
        save.enabled = true;
        GameServices.Data.Initialize();
        GameServices.Manager.SetState(GameState.Title);
        GameSaveData data = SaveSystemTests.CreateData();
        ChapterDefinition chapter = GameServices.Data.GetChapter(ChapterId.Attic);
        data.currentChapterId = chapter.ChapterId;
        data.currentSceneId = chapter.SceneId;
        data.player.sceneId = chapter.SceneId;
        data.player.rotation = Quaternion.identity;
        SaveDataValidator.Validate(data, SaveAssetCatalog.GetDefault(), GameServices.Data);
        storage.Write(SaveManager.ManualSlot, JsonUtility.ToJson(data));
        UITitleScene title = UnityEngine.Object.FindAnyObjectByType<UITitleScene>();
        typeof(UITitleScene).GetMethod("RefreshLoadAvailability", PrivateInstance).Invoke(title, null);
        Button button = (Button)typeof(UITitleScene).GetField("loadButton", PrivateInstance).GetValue(title);
        if (!button.IsInteractable()) { throw new InvalidOperationException("Title LOAD must be available."); }
        SaveResult result = null;
        Action<SaveResult> completed = value => result = value;
        save.OperationCompleted += completed;
        List<object> changes = new List<object>();
        string previous = null;
        int exposedFrames = 0;
        bool captured = false;
        bool observedLoading = false;
        double started = Time.realtimeSinceStartupAsDouble;
        try
        {
            button.onClick.Invoke();
            while (result == null && Time.realtimeSinceStartupAsDouble - started < 45d)
            {
                await Task.Delay(10);
                CanvasGroup fade = (CanvasGroup)typeof(SceneFlowManager).GetField("fadeCanvasGroup", PrivateInstance).GetValue(GameServices.SceneFlow);
                UILoadingOverlay loading = UnityEngine.Object.FindAnyObjectByType<UILoadingOverlay>();
                bool titleVisible = title != null && title.gameObject.activeInHierarchy;
                float alpha = fade != null && fade.gameObject.activeInHierarchy ? fade.alpha : 0f;
                bool loadingVisible = loading != null && loading.IsVisible;
                bool stillInTitle = SceneManager.GetActiveScene().path == "Assets/00.Scenes/Title.unity";
                bool exposed = stillInTitle && !titleVisible && alpha < 0.999f && !loadingVisible;
                observedLoading |= loadingVisible;
                if (exposed) { exposedFrames++; }
                string state = titleVisible + "/" + (alpha >= 0.999f) + "/" + loadingVisible + "/" + stillInTitle;
                if (state != previous)
                {
                    changes.Add(new { frame = Time.frameCount, elapsed = Time.realtimeSinceStartupAsDouble - started, titleVisible, fadeAlpha = alpha, loadingVisible, stillInTitle, exposed });
                    previous = state;
                }
                if (!captured && ((label == "before" && exposedFrames >= 2) || (label != "before" && titleVisible && alpha > 0.05f && alpha < 0.7f)))
                {
                    GameServices.SceneFlow.StartCoroutine(Capture(label + "-transition.png"));
                    captured = true;
                }
            }
            object report = new
            {
                label,
                exposedFrames,
                observedLoading,
                loadSucceeded = result != null && result.Success,
                loadMessage = result != null ? result.Message : "Timed out",
                scene = SceneManager.GetActiveScene().path,
                state = GameServices.Manager.CurrentState.ToString(),
                isolatedStorage = directory,
                passed = exposedFrames == 0 && observedLoading && result != null && result.Success,
                changes
            };
            File.WriteAllText(Output + label + ".json", JsonConvert.SerializeObject(report, Formatting.Indented));
            return report;
        }
        finally { save.OperationCompleted -= completed; }
    }

    public static object Restore()
    {
        if (EditorApplication.isPlayingOrWillChangePlaymode) { throw new InvalidOperationException("Stop owned Play first."); }
        EditorSceneManager.RestoreSceneManagerSetup(JsonConvert.DeserializeObject<SceneSetup[]>(File.ReadAllText(Output + "original-scenes.json")));
        Application.runInBackground = JsonConvert.DeserializeObject<bool>(File.ReadAllText(Output + "background.json"));
        SessionState.EraseString(OwnerKey);
        return new { scene = SceneManager.GetActiveScene().path, dirty = SceneManager.GetActiveScene().isDirty };
    }

    public static async Task<object> Repeat()
    {
        RequireOwnedPlay();
        GameServices.SceneFlow.LoadTitle();
        double deadline = Time.realtimeSinceStartupAsDouble + 30d;
        while (GameServices.SceneFlow.IsTransitioning && Time.realtimeSinceStartupAsDouble < deadline) { await Task.Delay(10); }
        if (SceneManager.GetActiveScene().path != "Assets/00.Scenes/Title.unity" || GameServices.SceneFlow.IsTransitioning) { throw new InvalidOperationException("Return to Title did not finish."); }
        return await Run("after-repeat");
    }

    private static void RequireOwnedPlay()
    {
        string marker = SessionState.GetString(OwnerKey, string.Empty);
        if (!Application.isPlaying || string.IsNullOrEmpty(marker) || GameObject.Find(marker) == null) { throw new InvalidOperationException("Owned Play required."); }
    }

    private static IEnumerator Capture(string name)
    {
        yield return new WaitForEndOfFrame();
        Texture2D screenshot = ScreenCapture.CaptureScreenshotAsTexture();
        try { File.WriteAllBytes(Output + name, screenshot.EncodeToPNG()); }
        finally { UnityEngine.Object.Destroy(screenshot); }
    }
}
