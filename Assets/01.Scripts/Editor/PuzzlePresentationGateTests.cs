using System.Reflection;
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
    private RendererInteractionHighlight highlight;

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
            if (highlight != null)
            {
                Invoke(highlight, "OnDisable");
            }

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
    public void CurtainCompletionAndReset_ToggleControlsAndKeepHeader()
    {
        AssertControls(false);
        Assert.That(menu.transform.Find("ChapterHeader").gameObject.activeSelf, Is.True);
        Assert.That(fixture.Puzzle(CurtainId).CanOpenPuzzle(root), Is.True);

        fixture.Puzzle(CurtainId).CompletePuzzle();

        AssertControls(true);
        Assert.That(menu.transform.Find("ChapterHeader").gameObject.activeSelf, Is.True);

        fixture.Puzzle(CurtainId).ResetProgressToAvailable();

        AssertControls(false);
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
    public void LockedGate_HintAndMenuRefreshCannotReactivateControls()
    {
        menu.SetHintChapter(ChapterId.Attic);
        Invoke(menu, "Start");
        Invoke(menu, "OnDisable");
        Invoke(menu, "OnEnable");

        AssertControls(false);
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
    public void OtherPuzzleCompletion_DoesNotUnlockControls()
    {
        fixture.Puzzle("attic_repair").CompletePuzzle();

        AssertControls(false);
    }

    [Test]
    public void Gate_HidesNearbyOutlinesWhileKeepingObjectInteractionAvailable()
    {
        GameObject target = GameObject.CreatePrimitive(PrimitiveType.Cube);
        target.transform.SetParent(root.transform);
        target.transform.localPosition = Vector3.right;
        MovableObject movable = target.AddComponent<MovableObject>();
        Invoke(movable, "Awake");
        highlight = target.GetComponent<RendererInteractionHighlight>();
        Invoke(highlight, "Awake");
        Invoke(highlight, "OnDisable");
        Invoke(highlight, "OnEnable");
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

    private void AssertControls(bool expected)
    {
        foreach (Transform child in menu.transform)
        {
            if (child.name != "ChapterHeader")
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
