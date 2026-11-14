using System;
using System.IO;
using System.Reflection;
using System.Threading.Tasks;
using Newtonsoft.Json;
using UnityEditor;
using UnityEngine;
using UnityEngine.SceneManagement;

public static class VerifyDoorCloseSequence
{
    public static async Task<object> Run()
    {
        string marker = SessionState.GetString("ToYourMemory.DoorVerification", string.Empty);
        if (!Application.isPlaying || marker.Length == 0 || GameObject.Find(marker) == null || GameServices.Save.enabled)
        {
            throw new InvalidOperationException("Owned Play session with disabled save writer required.");
        }
        Application.runInBackground = true;
        GameServices.Manager.SetState(GameState.Playing);
        GameServices.SceneFlow.InitializeSceneAudio(SceneId.Chapter01Attic);
        FlowDefinition definition = UnityEngine.Object.Instantiate(AssetDatabase.LoadAssetAtPath<FlowDefinition>(
            "Assets/08.ScriptableObjects/Core/Flow/Chapter1FlowDefinition.asset"));
        SerializedObject flowSettings = new SerializedObject(definition);
        SerializedProperty rules = flowSettings.FindProperty("rules");
        for (int i = rules.arraySize - 1; i >= 0; i--)
        {
            if (rules.GetArrayElementAtIndex(i).FindPropertyRelative("ruleId").stringValue != "ch01.chapter.complete")
            {
                rules.DeleteArrayElementAtIndex(i);
            }
        }
        flowSettings.ApplyModifiedPropertiesWithoutUndo();
        GameObject flowHost = new GameObject("DoorCompletionFlowVerification");
        flowHost.transform.SetParent(GameServices.Manager.transform);
        flowHost.SetActive(false);
        FlowSystem flow = flowHost.AddComponent<FlowSystem>();
        typeof(FlowSystem).GetField("definition", BindingFlags.Instance | BindingFlags.NonPublic).SetValue(flow, definition);
        typeof(FlowSystem).GetMethod("SkipSceneStart", BindingFlags.Instance | BindingFlags.NonPublic).Invoke(flow, null);
        flowHost.SetActive(true);
        GameServices.PuzzleProgress.SetState("attic_door", PuzzleState.Available);
        GameObject source = AssetDatabase.LoadAssetAtPath<GameObject>(
            "Assets/04.Prefabs/Chapter01/Gameplay/Puzzles/CH01_Door.prefab");
        GameObject door = UnityEngine.Object.Instantiate(source);
        PuzzleController controller = door.GetComponent<PuzzleController>();
        if (!controller.OpenPuzzle(null)) { throw new InvalidOperationException("Door did not open."); }
        DoorPuzzlePopup popup = GameServices.UI.TopPopup as DoorPuzzlePopup;
        if (popup == null) { throw new InvalidOperationException("Actual door popup missing."); }
        await Task.Delay(350);
        ItemDefinition knob = (ItemDefinition)new SerializedObject(popup).FindProperty("doorknobItem").objectReferenceValue;
        ItemDefinition driver = (ItemDefinition)new SerializedObject(popup).FindProperty("driverItem").objectReferenceValue;
        if (!popup.GetComponentInChildren<DoorKnobInstallTarget>(true).UseItem(knob))
        {
            throw new InvalidOperationException("Installation failed.");
        }
        DoorKnobPoint[] screws = popup.GetComponentsInChildren<DoorKnobPoint>(true);
        screws[0].UseItem(driver);
        double completedAt = Time.realtimeSinceStartupAsDouble;
        double hiddenAt = -1d;
        double cutsceneAt = -1d;
        int loads = 0;
        Action<UIBase, bool> onVisibility = (ui, visible) => { if (!visible) { hiddenAt = Time.realtimeSinceStartupAsDouble; } };
        Action<GameStateChangedEvent> onState = e =>
        {
            if (e.CurrentState == GameState.Cutscene && cutsceneAt < 0d) { cutsceneAt = Time.realtimeSinceStartupAsDouble; }
        };
        Action<ChapterLoadRequestedEvent> onLoad = e => { loads++; };
        popup.VisibilityChanged += onVisibility;
        EventBus.Subscribe(onState);
        EventBus.Subscribe(onLoad);
        try
        {
            if (!screws[1].UseItem(driver)) { throw new InvalidOperationException("Final screw failed."); }
            await Task.Delay(1000);
            bool openDuringDelay = controller.IsPuzzleOpen && popup.IsOpen;
            bool noCutsceneDuringDelay = GameServices.Manager.CurrentState == GameState.Puzzle && cutsceneAt < 0d;
            double deadline = EditorApplication.timeSinceStartup + 20d;
            while ((SceneManager.GetActiveScene().name != "Chap_02" || GameServices.SceneFlow.IsTransitioning) &&
                EditorApplication.timeSinceStartup < deadline)
            {
                await Task.Delay(25);
            }
            object report = new
            {
                configuredDelay = controller != null ? controller.Definition.AutoClosePopupDelay : 2f,
                openDuringDelay,
                noCutsceneDuringDelay,
                hiddenSeconds = hiddenAt - completedAt,
                cutsceneSeconds = cutsceneAt - completedAt,
                loads,
                scene = SceneManager.GetActiveScene().path,
                passed = openDuringDelay && noCutsceneDuringDelay && hiddenAt - completedAt >= 2d &&
                    cutsceneAt >= hiddenAt && loads == 1 && SceneManager.GetActiveScene().name == "Chap_02"
            };
            File.WriteAllText("Artifacts/Diagnostics/door-fixes-2026-11-14/play-auto-close-sequence.json",
                JsonConvert.SerializeObject(report, Formatting.Indented));
            return report;
        }
        finally
        {
            if (popup != null) { popup.VisibilityChanged -= onVisibility; }
            EventBus.Unsubscribe(onState);
            EventBus.Unsubscribe(onLoad);
            UnityEngine.Object.Destroy(flowHost);
            UnityEngine.Object.Destroy(definition);
        }
    }
}
