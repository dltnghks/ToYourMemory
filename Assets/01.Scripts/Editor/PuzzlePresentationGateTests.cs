using System.Collections.Generic;
using System.Reflection;
using DG.Tweening;
using NUnit.Framework;
using UnityEditor;
using UnityEngine;

[Category("CH1")]
public sealed class PuzzlePresentationGateTests
{
    private const string CurtainId = "attic_curtains";
    private const BindingFlags PrivateInstance = BindingFlags.Instance | BindingFlags.NonPublic;
    private ChapterOneFlowTestFixture fixture;
    private GameObject root;
    private PuzzlePresentationGate gate;
    private InGameMenu menu;
    private InGameMenuPresenter presenter;
    private readonly List<RendererInteractionHighlight> highlights = new List<RendererInteractionHighlight>();

    [SetUp]
    public void SetUp()
    {
        fixture = new ChapterOneFlowTestFixture();
        fixture.SeedPuzzleState(CurtainId, PuzzleState.Available);
        root = new GameObject("PuzzlePresentationGateTests");
        gate = root.AddComponent<PuzzlePresentationGate>();
        SetReference(gate, "unlockPuzzle", fixture.Puzzle(CurtainId));
        GameObject prefab = AssetDatabase.LoadAssetAtPath<GameObject>("Assets/Resources/UI/InGame/InGameMenu.prefab");
        menu = Object.Instantiate(prefab, root.transform).GetComponent<InGameMenu>();
        Invoke(menu, "Awake");
        menu.SetChapterTitle("EP. 1 - Test");
        menu.SetHintChapter(ChapterId.Attic);
        presenter = root.AddComponent<InGameMenuPresenter>();
        typeof(InGameMenuPresenter).GetField("menu", PrivateInstance).SetValue(presenter, menu);
        Invoke(presenter, "OnDisable");
        Invoke(presenter, "OnEnable");
        menu.Show();
    }

    [TearDown]
    public void TearDown()
    {
        try
        {
            foreach (RendererInteractionHighlight highlight in highlights)
            {
                if (highlight != null)
                {
                    Invoke(highlight, "OnDisable");
                }
            }
            highlights.Clear();

            if (presenter != null)
            {
                Invoke(presenter, "OnDisable");
                // Edit Mode does not run this runtime presenter's destruction callback.
                typeof(InGameMenuPresenter).GetField("menu", PrivateInstance).SetValue(presenter, null);
            }

            if (menu != null)
            {
                Invoke(menu, "OnDisable");
            }

            Object.DestroyImmediate(root);
        }
        finally
        {
            fixture?.Dispose();
        }
    }

    [Test]
    public void CurtainCompletionAndReset_KeepControlsAndHeaderVisible()
    {
        Assert.That(gate.IsUnlocked, Is.False);
        AssertControls(true);
        Assert.That(menu.transform.Find("ChapterHeader").gameObject.activeSelf, Is.True);
        Assert.That(fixture.Puzzle(CurtainId).CanOpenPuzzle(root), Is.True);

        fixture.Puzzle(CurtainId).CompletePuzzle();

        AssertControls(true);
        Assert.That(menu.transform.Find("ChapterHeader").gameObject.activeSelf, Is.True);

        fixture.Puzzle(CurtainId).ResetProgressToAvailable();

        Assert.That(gate.IsUnlocked, Is.False);
        AssertControls(true);
        Assert.That(menu.transform.Find("ChapterHeader").gameObject.activeSelf, Is.True);
    }

    [TestCase(PuzzleState.Completed)]
    [TestCase(PuzzleState.Rewarded)]
    public void ReentryWithCompletedCurtain_ShowsControlsWithoutANewCompletionEvent(PuzzleState state)
    {
        fixture.SeedPuzzleState(CurtainId, state);

        Invoke(presenter, "OnDisable");
        Invoke(presenter, "OnEnable");

        AssertControls(true);
    }

    [Test]
    public void LockedGate_HintAndMenuRefreshKeepControlsVisible()
    {
        menu.SetHintChapter(ChapterId.Attic);
        Invoke(menu, "Start");
        Invoke(menu, "OnDisable");
        Invoke(menu, "OnEnable");

        AssertControls(true);
        Assert.That(menu.transform.Find("HintChecklist").gameObject.activeSelf, Is.True);
    }

    [Test]
    public void LockedGate_InitialChecklistCanBeClosedWhileMenuControlsStayVisible()
    {
        Assert.That(gate.IsUnlocked, Is.False);
        HintChecklist view = menu.GetComponentInChildren<HintChecklist>(true);
        Assert.That(view.gameObject.activeInHierarchy, Is.True);
        if (!Application.isPlaying)
        {
            // The menu is shown after its presenter hides it during setup; simulate
            // the child's runtime re-enable so it rebinds the tab and schedules refresh.
            Invoke(view, "OnEnable");
        }
        int remaining = 12;
        Tween refresh;
        while ((refresh = (Tween)typeof(HintChecklist).GetField("presentationRefreshTween", PrivateInstance).GetValue(view)) != null && remaining-- > 0)
        {
            refresh.Complete(true);
        }
        Assert.That(remaining, Is.GreaterThan(0));
        Assert.That(view.IsExpanded, Is.True);
        AssertControls(true);

        UnityEngine.UI.Button tab = (UnityEngine.UI.Button)new SerializedObject(view)
            .FindProperty("toggleButton").objectReferenceValue;
        Assert.That(tab.IsInteractable(), Is.True);
        tab.onClick.Invoke();

        Assert.That(view.IsExpanded, Is.False);
        Assert.That(view.gameObject.activeInHierarchy, Is.True, "The tab must remain available for reopening.");
        Assert.That(gate.IsUnlocked, Is.False);
        AssertControls(true);
    }

    [Test]
    public void MissingGate_RestoresControlsForOtherScenes()
    {
        Object.DestroyImmediate(gate);
        Invoke(presenter, "OnDisable");
        Invoke(presenter, "OnEnable");

        AssertControls(true);
    }

    [Test]
    public void OtherPuzzleCompletion_KeepsControlsVisible()
    {
        fixture.Puzzle("attic_repair").CompletePuzzle();

        Assert.That(gate.IsUnlocked, Is.False);
        AssertControls(true);
    }

    [Test]
    public void Gate_HidesNearbyOutlinesWhileKeepingObjectInteractionAvailable()
    {
        GameObject target = GameObject.CreatePrimitive(PrimitiveType.Cube);
        target.transform.SetParent(root.transform);
        target.transform.localPosition = Vector3.right;
        MovableObject movable = target.AddComponent<MovableObject>();
        Invoke(movable, "Awake");
        RegisterHighlight(target);
        PointerInteractionController pointer = root.AddComponent<PointerInteractionController>();
        SetReference(pointer, "playerTransform", root.transform);
        SetReference(pointer, "presentationGate", gate);

        Invoke(pointer, "RefreshNearbyHighlights");

        AssertHighlight(target.GetComponent<Renderer>(), false);
        Assert.That(movable.CanForwardInteract(root), Is.True);
        Assert.That((bool)Invoke(pointer, "CanProcessInteraction"), Is.True);

        fixture.SeedPuzzleState(CurtainId, PuzzleState.Completed);
        Invoke(pointer, "RefreshNearbyHighlights");

        AssertHighlight(target.GetComponent<Renderer>(), true);

        fixture.SeedPuzzleState(CurtainId, PuzzleState.Available);
        Invoke(pointer, "RefreshNearbyHighlights");

        AssertHighlight(target.GetComponent<Renderer>(), false);
    }

    [Test]
    public void LockedGate_HighlightsOnlyItsUnlockPuzzle()
    {
        GameObject curtain = CreatePuzzleTarget(CurtainId, Vector3.right);
        GameObject otherPuzzle = CreatePuzzleTarget("attic_desklock", Vector3.left);
        GameObject movableTarget = GameObject.CreatePrimitive(PrimitiveType.Cube);
        movableTarget.transform.SetParent(root.transform);
        movableTarget.transform.localPosition = Vector3.forward;
        MovableObject movable = movableTarget.AddComponent<MovableObject>();
        Invoke(movable, "Awake");
        RendererInteractionHighlight movableHighlight = RegisterHighlight(movableTarget);
        movableHighlight.SetHighlighted(true);
        PointerInteractionController pointer = CreatePointer();

        Invoke(pointer, "RefreshNearbyHighlights");

        Assert.That(gate.IsUnlocked, Is.False);
        AssertHighlight(curtain.GetComponent<Renderer>(), true);
        AssertHighlight(otherPuzzle.GetComponent<Renderer>(), false);
        AssertHighlight(movableTarget.GetComponent<Renderer>(), false);
        Assert.That(movable.CanForwardInteract(root), Is.True);
    }

    [TestCase(5f, true, true)]
    [TestCase(1f, false, false)]
    [TestCase(5f, false, false)]
    public void LockedGate_CurtainHighlightIgnoresDistanceButRequiresCollider(float distance, bool colliderEnabled, bool expected)
    {
        GameObject curtain = CreatePuzzleTarget(CurtainId, Vector3.right * distance);
        curtain.GetComponent<Collider>().enabled = colliderEnabled;
        PointerInteractionController pointer = CreatePointer();

        Invoke(pointer, "RefreshNearbyHighlights");

        AssertHighlight(curtain.GetComponent<Renderer>(), expected);
        if (distance > 2.5f)
        {
            object[] arguments = { curtain.GetComponent<PuzzleInteractable>(), 0f };
            bool inRange = (bool)typeof(PointerInteractionController).GetMethod("IsTargetInPlayerRange", PrivateInstance)
                .Invoke(pointer, arguments);
            Assert.That(inRange, Is.False, "Showing the initial guide must not extend click range.");
            Assert.That((float)arguments[1], Is.EqualTo(distance).Within(0.001f));
        }
    }

    [Test]
    public void CurtainGuide_DoesNotExtendOtherObjectsRangeWhenGateUnlocks()
    {
        GameObject curtain = CreatePuzzleTarget(CurtainId, Vector3.right * 5f);
        GameObject movableTarget = GameObject.CreatePrimitive(PrimitiveType.Cube);
        movableTarget.transform.SetParent(root.transform);
        movableTarget.transform.localPosition = Vector3.left * 5f;
        MovableObject movable = movableTarget.AddComponent<MovableObject>();
        Invoke(movable, "Awake");
        RegisterHighlight(movableTarget);
        PointerInteractionController pointer = CreatePointer();

        Invoke(pointer, "RefreshNearbyHighlights");

        AssertHighlight(curtain.GetComponent<Renderer>(), true);
        AssertHighlight(movableTarget.GetComponent<Renderer>(), false);

        fixture.SeedPuzzleState(CurtainId, PuzzleState.Completed);
        Invoke(pointer, "RefreshNearbyHighlights");

        AssertHighlight(curtain.GetComponent<Renderer>(), false);
        AssertHighlight(movableTarget.GetComponent<Renderer>(), false);
        movableTarget.transform.localPosition = Vector3.left;
        Invoke(pointer, "RefreshNearbyHighlights");
        AssertHighlight(movableTarget.GetComponent<Renderer>(), true);
    }

    [Test]
    public void CurtainGuide_StillHidesOutsidePlayingAndDuringDialogue()
    {
        GameObject curtain = CreatePuzzleTarget(CurtainId, Vector3.right * 5f);
        PointerInteractionController pointer = CreatePointer();
        GameObject managerObject = new GameObject("CurtainGuideTestGameManager");
        managerObject.transform.SetParent(root.transform);
        managerObject.SetActive(false);
        GameManager manager = managerObject.AddComponent<GameManager>();
        FieldInfo instance = typeof(GameManager).GetField("<Instance>k__BackingField", BindingFlags.Static | BindingFlags.NonPublic);
        FieldInfo state = typeof(GameManager).GetField("<CurrentState>k__BackingField", PrivateInstance);
        FieldInfo currentGroup = typeof(DialogueManager).GetField("currentGroup", PrivateInstance);
        GameManager previousManager = GameManager.Instance;
        DialogueGroupAsset group = ScriptableObject.CreateInstance<DialogueGroupAsset>();
        try
        {
            instance.SetValue(null, manager);
            state.SetValue(manager, GameState.Cutscene);
            Invoke(pointer, "RefreshNearbyHighlights");
            AssertHighlight(curtain.GetComponent<Renderer>(), false);

            state.SetValue(manager, GameState.Playing);
            Invoke(pointer, "RefreshNearbyHighlights");
            AssertHighlight(curtain.GetComponent<Renderer>(), true);

            currentGroup.SetValue(fixture.Dialogue, group);
            Invoke(pointer, "RefreshNearbyHighlights");
            AssertHighlight(curtain.GetComponent<Renderer>(), false);

            currentGroup.SetValue(fixture.Dialogue, null);
            Invoke(pointer, "RefreshNearbyHighlights");
            AssertHighlight(curtain.GetComponent<Renderer>(), true);
        }
        finally
        {
            currentGroup.SetValue(fixture.Dialogue, null);
            instance.SetValue(null, previousManager);
            Object.DestroyImmediate(group);
            Object.DestroyImmediate(managerObject);
        }
    }

    [Test]
    public void LockedGate_CurtainExceptionStillRespectsDisabledHighlights()
    {
        GameObject curtain = CreatePuzzleTarget(CurtainId, Vector3.right);
        PointerInteractionController pointer = CreatePointer();
        PointerInteractionSettings settings = ScriptableObject.CreateInstance<PointerInteractionSettings>();
        try
        {
            SerializedObject settingsData = new SerializedObject(settings);
            settingsData.FindProperty("enableNearbyHighlights").boolValue = false;
            settingsData.ApplyModifiedPropertiesWithoutUndo();
            SetReference(pointer, "settings", settings);

            Invoke(pointer, "RefreshNearbyHighlights");

            AssertHighlight(curtain.GetComponent<Renderer>(), false);
        }
        finally
        {
            Object.DestroyImmediate(settings);
        }
    }

    [Test]
    public void CurtainGuide_StillRespectsInteractionLayers()
    {
        GameObject curtain = CreatePuzzleTarget(CurtainId, Vector3.right * 5f);
        PointerInteractionController pointer = CreatePointer();
        PointerInteractionSettings settings = ScriptableObject.CreateInstance<PointerInteractionSettings>();
        try
        {
            SerializedObject settingsData = new SerializedObject(settings);
            settingsData.FindProperty("interactableLayers").intValue = 1 << 1;
            settingsData.ApplyModifiedPropertiesWithoutUndo();
            SetReference(pointer, "settings", settings);

            Invoke(pointer, "RefreshNearbyHighlights");
            AssertHighlight(curtain.GetComponent<Renderer>(), false);
        }
        finally
        {
            Object.DestroyImmediate(settings);
        }
    }

    [Test]
    public void CurtainGuide_StillHidesWhilePopupIsOnTheStack()
    {
        GameObject curtain = CreatePuzzleTarget(CurtainId, Vector3.right * 5f);
        PointerInteractionController pointer = CreatePointer();
        GameObject uiObject = new GameObject("CurtainGuideTestUI", typeof(RectTransform));
        uiObject.transform.SetParent(root.transform);
        uiObject.SetActive(false);
        UIManager ui = uiObject.AddComponent<UIManager>();
        InventoryPopup popup = uiObject.AddComponent<InventoryPopup>();
        FieldInfo service = typeof(GameServices).GetField("ui", BindingFlags.Static | BindingFlags.NonPublic);
        object previousService = service.GetValue(null);
        List<UIPopupBase> stack = (List<UIPopupBase>)typeof(UIManager).GetField("popupStack", PrivateInstance).GetValue(ui);
        try
        {
            service.SetValue(null, ui);
            Invoke(pointer, "RefreshNearbyHighlights");
            AssertHighlight(curtain.GetComponent<Renderer>(), true);

            stack.Add(popup);
            Assert.That(ui.HasOpenPopup, Is.True);
            Invoke(pointer, "RefreshNearbyHighlights");
            AssertHighlight(curtain.GetComponent<Renderer>(), false);

            stack.Clear();
            Invoke(pointer, "RefreshNearbyHighlights");
            AssertHighlight(curtain.GetComponent<Renderer>(), true);
        }
        finally
        {
            stack.Clear();
            service.SetValue(null, previousService);
            Object.DestroyImmediate(uiObject);
        }
    }

    [Test]
    public void UnlockingControls_RespectsDisabledAutoHintSetting()
    {
        GameObject settingsRoot = new GameObject("Settings");
        settingsRoot.transform.SetParent(root.transform);
        settingsRoot.SetActive(false);
        SettingsManager settings = settingsRoot.AddComponent<SettingsManager>();
        SettingsData defaults = SettingsData.CreateDefault();
        defaults.Game.AutoHint = false;
        typeof(SettingsManager).GetField("currentSettings", PrivateInstance).SetValue(settings, defaults);
        typeof(SettingsManager).GetField("initialized", PrivateInstance).SetValue(settings, true);
        typeof(GameServices).GetField("settings", BindingFlags.Static | BindingFlags.NonPublic).SetValue(null, settings);
        Invoke(menu, "Start");

        fixture.Puzzle(CurtainId).CompletePuzzle();

        Assert.That(menu.transform.Find("MenuIcon").gameObject.activeSelf, Is.True);
        Assert.That(menu.transform.Find("HintChecklist").gameObject.activeSelf, Is.False);
    }

    private GameObject CreatePuzzleTarget(string puzzleId, Vector3 localPosition)
    {
        GameObject target = GameObject.CreatePrimitive(PrimitiveType.Cube);
        target.transform.SetParent(root.transform);
        target.transform.localPosition = localPosition;
        PuzzleInteractable interactable = target.AddComponent<PuzzleInteractable>();
        interactable.SetPuzzleController(fixture.Puzzle(puzzleId));
        RegisterHighlight(target);
        return target;
    }

    private RendererInteractionHighlight RegisterHighlight(GameObject target)
    {
        RendererInteractionHighlight highlight = target.GetComponent<RendererInteractionHighlight>();
        if (highlight == null)
        {
            highlight = target.AddComponent<RendererInteractionHighlight>();
        }
        Invoke(highlight, "Awake");
        Invoke(highlight, "OnDisable");
        Invoke(highlight, "OnEnable");
        highlights.Add(highlight);
        return highlight;
    }

    private PointerInteractionController CreatePointer()
    {
        PointerInteractionController pointer = root.AddComponent<PointerInteractionController>();
        SetReference(pointer, "playerTransform", root.transform);
        SetReference(pointer, "presentationGate", gate);
        return pointer;
    }

    private void AssertControls(bool expected)
    {
        foreach (Transform child in menu.transform)
        {
            if (child.name != "ChapterHeader" && child.name != "HintChecklist")
            {
                Assert.That(child.gameObject.activeSelf, Is.EqualTo(expected), child.name);
            }
        }
    }

    private static void AssertHighlight(Renderer renderer, bool expected)
    {
        MaterialPropertyBlock block = new MaterialPropertyBlock();
        renderer.GetPropertyBlock(block, 0);
        Assert.That(block.GetFloat("_InteractionHighlightStrength") > 0f, Is.EqualTo(expected));
    }

    private static void SetReference(Object target, string field, Object value)
    {
        SerializedObject settings = new SerializedObject(target);
        settings.FindProperty(field).objectReferenceValue = value;
        settings.ApplyModifiedPropertiesWithoutUndo();
    }

    private static object Invoke(object target, string method)
    {
        return target.GetType().GetMethod(method, PrivateInstance).Invoke(target, null);
    }
}
