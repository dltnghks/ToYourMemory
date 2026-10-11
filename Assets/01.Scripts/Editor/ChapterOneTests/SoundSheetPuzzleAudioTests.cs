using System.Collections;
using System.Collections.Generic;
using System.Linq;
using System.Reflection;
using NUnit.Framework;
using UnityEditor;
using UnityEngine;
using UnityEngine.EventSystems;
using Object = UnityEngine.Object;

[Category("CH1")]
public sealed class SoundSheetPuzzleAudioTests
{
    private readonly List<Object> ownedAssets = new List<Object>();
    private readonly Dictionary<SoundId, AudioClip> clips = new Dictionary<SoundId, AudioClip>();
    private ChapterOneFlowTestFixture fixture;
    private GameObject root;
    private AudioManager audio;

    [SetUp]
    public void SetUp()
    {
        fixture = new ChapterOneFlowTestFixture();
        root = new GameObject("SoundSheetPuzzleAudioTests");
        root.SetActive(false);
        audio = root.AddComponent<AudioManager>();
        List<SoundDefinition> definitions = new List<SoundDefinition>();
        SoundId[] soundIds =
        {
            SoundId.MusicBoxOpen, SoundId.PlacementClear, SoundId.FabricSew,
            SoundId.ItemPlaced, SoundId.UiObjectClick
        };
        foreach (SoundId soundId in soundIds)
        {
            AudioClip clip = AudioClip.Create(soundId.ToString(), 24000, 1, 24000, false);
            SoundDefinition definition = ScriptableObject.CreateInstance<SoundDefinition>();
            SetField(definition, "soundId", soundId);
            SetField(definition, "clips", new[] { clip });
            definitions.Add(definition);
            clips.Add(soundId, clip);
            ownedAssets.Add(definition);
            ownedAssets.Add(clip);
        }

        SetField(audio, "resourcesDefinitionPath", string.Empty);
        SetField(audio, "soundDefinitions", definitions);
        Invoke(audio, "Awake");
        root.SetActive(true);
        typeof(GameServices).GetField("audio", BindingFlags.Static | BindingFlags.NonPublic).SetValue(null, audio);
    }

    [TearDown]
    public void TearDown()
    {
        if (audio != null)
        {
            Invoke(audio, "OnDisable");
        }

        if (root != null)
        {
            Object.DestroyImmediate(root);
        }

        foreach (Object asset in ownedAssets)
        {
            Object.DestroyImmediate(asset);
        }

        ownedAssets.Clear();
        clips.Clear();
        fixture?.Dispose();
        fixture = null;
    }

    [Test]
    public void MusicBoxOpeningStep_PlaysWhenOpenedVisualAppearsAndRestorationIsSilent()
    {
        PuzzleClearPresentation presentation = CreatePresentation(out GameObject closed, out GameObject opened);
        IEnumerator sequence = presentation.Play();
        Assert.That(sequence.MoveNext(), Is.True);
        Drain((IEnumerator)sequence.Current);
        Assert.That(closed.activeSelf, Is.True);
        Assert.That(opened.activeSelf, Is.False);
        Assert.That(PlaybackCount(SoundId.MusicBoxOpen), Is.Zero);

        Assert.That(sequence.MoveNext(), Is.True);
        Drain((IEnumerator)sequence.Current);
        Assert.That(closed.activeSelf, Is.False);
        Assert.That(opened.activeSelf, Is.True);
        Assert.That(PlaybackCount(SoundId.MusicBoxOpen), Is.EqualTo(1));
        Assert.That(sequence.MoveNext(), Is.False);

        presentation.ResetPresentation();
        presentation.ShowCompleted();
        presentation.ShowCompleted();
        Assert.That(opened.activeSelf, Is.True);
        Assert.That(PlaybackCount(SoundId.MusicBoxOpen), Is.EqualTo(1));
    }

    [Test]
    public void MissingOpeningVisual_DoesNotPlayTheOpeningSound()
    {
        PuzzleClearPresentation presentation = CreatePresentation(out _, out _);
        SerializedObject settings = new SerializedObject(presentation);
        settings.FindProperty("steps").GetArrayElementAtIndex(1).FindPropertyRelative("visual").objectReferenceValue = null;
        settings.ApplyModifiedPropertiesWithoutUndo();

        Drain(presentation.Play());

        Assert.That(PlaybackCount(SoundId.MusicBoxOpen), Is.Zero);
    }

    [Test]
    public void ClutterClear_PlaysOnlyAfterAllRequiredPiecesAndBeforeAnyItemPickup()
    {
        ClutterPuzzlePopup popup = CreatePopup<ClutterPuzzlePopup>(out PuzzleController controller);
        PlacementPuzzlePiece first = CreatePiece(popup, "first", 0f);
        PlacementPuzzlePiece last = CreatePiece(popup, "last", 70f);
        PlacementPuzzleSlot firstSlot = CreateSlot(popup, "first", 250f);
        PlacementPuzzleSlot lastSlot = CreateSlot(popup, "last", 400f);
        Invoke(popup, "Awake");
        popup.InitializePuzzle(controller);

        Drop(first, firstSlot);
        Assert.That(controller.State, Is.EqualTo(PuzzleState.InProgress));
        Assert.That(PlaybackCount(SoundId.PlacementClear), Is.Zero);
        Drop(last, lastSlot);

        Assert.That(controller.State, Is.EqualTo(PuzzleState.Solved));
        Assert.That(PlaybackCount(SoundId.PlacementClear), Is.EqualTo(1));
        popup.InitializePuzzle(controller);
        Invoke(popup, "OnPlacementCompleted");
        Assert.That(PlaybackCount(SoundId.PlacementClear), Is.EqualTo(1));
    }

    [Test]
    public void RepairPlacement_DoesNotPlayClutterClearSound()
    {
        RepairPuzzlePopup popup = CreatePopup<RepairPuzzlePopup>(out PuzzleController controller);
        PlacementPuzzlePiece piece = CreatePiece(popup, "fabric", 0f);
        PlacementPuzzleSlot slot = CreateSlot(popup, "fabric", 250f);
        Invoke(popup, "Awake");
        popup.InitializePuzzle(controller);

        Drop(piece, slot);

        Assert.That(controller.State, Is.EqualTo(PuzzleState.InProgress));
        Assert.That(PlaybackCount(SoundId.PlacementClear), Is.Zero);
    }

    [Test]
    public void SewingWithoutAnimation_PlaysOnceAfterAcceptedUseAndDoesNotRepeatOnCompletedTarget()
    {
        RepairSewTarget target = CreateSewingTarget(out PuzzleItemUseController itemUse, out ItemDefinition tool);
        SetField(target.CutTarget, "isComplete", true);
        Assert.That(itemUse.BeginUse(tool), Is.True);

        target.OnPointerDown(null);
        target.OnPointerClick(null);
        target.OnPointerDown(null);
        target.OnPointerClick(null);

        Assert.That(target.IsComplete, Is.True);
        Assert.That(PlaybackCount(SoundId.FabricSew), Is.EqualTo(1));
        Assert.That(itemUse.TryUseOnTarget(target), Is.False);
        Assert.That(PlaybackCount(SoundId.FabricSew), Is.EqualTo(1));
    }

    [Test]
    public void SewingBeforeCutOrWithWrongTool_AndRestoredSewing_AreSilent()
    {
        RepairSewTarget target = CreateSewingTarget(out PuzzleItemUseController itemUse, out ItemDefinition tool);
        Assert.That(itemUse.BeginUse(tool), Is.True);
        Assert.That(itemUse.TryUseOnTarget(target), Is.False);
        SetField(target.CutTarget, "isComplete", true);
        ItemDefinition wrongTool = ScriptableObject.CreateInstance<ItemDefinition>();
        ownedAssets.Add(wrongTool);
        fixture.Inventory.AddItem(wrongTool);
        Assert.That(itemUse.BeginUse(wrongTool), Is.True);
        Assert.That(itemUse.TryUseOnTarget(target), Is.False);
        Invoke(target, "CompleteSewing");

        Assert.That(PlaybackCount(SoundId.FabricSew), Is.Zero);
    }

    private PuzzleClearPresentation CreatePresentation(out GameObject closed, out GameObject opened)
    {
        GameObject presentationObject = Child(root.transform, "ClearPresentation", typeof(RectTransform), typeof(CanvasGroup));
        PuzzleClearPresentation presentation = presentationObject.AddComponent<PuzzleClearPresentation>();
        closed = Child(presentation.transform, "ClosedMusicBox", typeof(RectTransform));
        opened = Child(presentation.transform, "OpenedMusicBox", typeof(RectTransform));
        SerializedObject settings = new SerializedObject(presentation);
        settings.FindProperty("canvasGroup").objectReferenceValue = presentationObject.GetComponent<CanvasGroup>();
        settings.FindProperty("completeHoldDuration").floatValue = 0f;
        SerializedProperty steps = settings.FindProperty("steps");
        steps.arraySize = 2;
        steps.GetArrayElementAtIndex(0).FindPropertyRelative("visual").objectReferenceValue = closed;
        SerializedProperty opening = steps.GetArrayElementAtIndex(1);
        opening.FindPropertyRelative("visual").objectReferenceValue = opened;
        opening.FindPropertyRelative("hidePreviouslyShownVisuals").boolValue = true;
        opening.FindPropertyRelative("sound").intValue = (int)SoundId.MusicBoxOpen;
        settings.ApplyModifiedPropertiesWithoutUndo();
        return presentation;
    }

    private T CreatePopup<T>(out PuzzleController controller) where T : PlacementPuzzlePopup
    {
        PuzzleDefinition definition = ScriptableObject.CreateInstance<PuzzleDefinition>();
        ownedAssets.Add(definition);
        SetField(definition, "completionTiming", PuzzleCompletionTiming.AfterItemPickup);
        SetField(definition, "autoGrantRewardsOnComplete", false);
        controller = Child(root.transform, "PuzzleController").AddComponent<PuzzleController>();
        SetField(controller, "definition", definition);
        SetField(controller, "state", PuzzleState.InProgress);
        T popup = Child(root.transform, typeof(T).Name, typeof(RectTransform)).AddComponent<T>();
        SetField(popup, "pieces", new PlacementPuzzlePiece[0]);
        SetField(popup, "slots", new PlacementPuzzleSlot[0]);
        SetField(popup, "initialPoints", new PlacementPuzzleInitialPoint[0]);
        if (popup is RepairPuzzlePopup)
        {
            SetField(popup, "cutTargets", new RepairCutTarget[0]);
            SetField(popup, "sewTargets", new RepairSewTarget[0]);
        }

        return popup;
    }

    private RepairSewTarget CreateSewingTarget(out PuzzleItemUseController itemUse, out ItemDefinition tool)
    {
        RepairPuzzlePopup popup = CreatePopup<RepairPuzzlePopup>(out PuzzleController controller);
        Invoke(popup, "Awake");
        popup.InitializePuzzle(controller);
        itemUse = popup.gameObject.AddComponent<PuzzleItemUseController>();
        Invoke(itemUse, "Awake");
        tool = ScriptableObject.CreateInstance<ItemDefinition>();
        ownedAssets.Add(tool);
        fixture.Inventory.AddItem(tool);
        GameObject targetObject = Child(popup.transform, "Garment", typeof(RectTransform));
        RepairSewTarget target = targetObject.AddComponent<RepairSewTarget>();
        SetField(target, "acceptedTool", tool);
        Invoke(target, "Awake");
        PlacementPuzzleSlot slot = targetObject.AddComponent<PlacementPuzzleSlot>();
        PlacementPuzzlePiece fabric = CreatePiece(popup, "fabric", 0f);
        fabric.transform.SetParent(target.transform, false);
        SetField(fabric, "currentSlot", slot);
        return target;
    }

    private PlacementPuzzlePiece CreatePiece(PlacementPuzzlePopup popup, string id, float x)
    {
        GameObject pieceObject = Child(popup.transform, id, typeof(RectTransform));
        pieceObject.GetComponent<RectTransform>().anchoredPosition = new Vector2(x, 0f);
        PlacementPuzzlePiece piece = pieceObject.AddComponent<PlacementPuzzlePiece>();
        SetField(piece, "placementId", id);
        Invoke(piece, "Awake");
        return piece;
    }

    private PlacementPuzzleSlot CreateSlot(PlacementPuzzlePopup popup, string id, float x)
    {
        GameObject slotObject = Child(popup.transform, id + "Slot", typeof(RectTransform));
        RectTransform rect = slotObject.GetComponent<RectTransform>();
        rect.anchoredPosition = new Vector2(x, 0f);
        rect.sizeDelta = new Vector2(40f, 40f);
        PlacementPuzzleSlot slot = slotObject.AddComponent<PlacementPuzzleSlot>();
        SetField(slot, "acceptedPlacementId", id);
        Invoke(slot, "Awake");
        return slot;
    }

    private static void Drop(PlacementPuzzlePiece piece, PlacementPuzzleSlot slot)
    {
        PointerEventData pointer = new PointerEventData(null) { pointerDrag = piece.gameObject };
        piece.OnBeginDrag(pointer);
        slot.OnDrop(pointer);
        piece.OnEndDrag(pointer);
        Assert.That(piece.CurrentSlot, Is.EqualTo(slot));
    }

    private int PlaybackCount(SoundId sound)
    {
        return root.GetComponentsInChildren<AudioSource>(true).Count(source => source.clip == clips[sound]);
    }

    private static GameObject Child(Transform parent, string name, params System.Type[] components)
    {
        GameObject child = new GameObject(name, components);
        child.transform.SetParent(parent, false);
        return child;
    }

    private static void Drain(IEnumerator sequence)
    {
        while (sequence.MoveNext())
        {
            if (sequence.Current is IEnumerator nested)
            {
                Drain(nested);
            }
        }
    }

    private static void SetField(object target, string name, object value)
    {
        System.Type type = target.GetType();
        while (type != null)
        {
            FieldInfo field = type.GetField(name, BindingFlags.Instance | BindingFlags.NonPublic | BindingFlags.DeclaredOnly);
            if (field != null)
            {
                field.SetValue(target, value);
                return;
            }

            type = type.BaseType;
        }

        Assert.Fail("Missing field: " + name);
    }

    private static object Invoke(object target, string name)
    {
        return target.GetType().GetMethod(name, BindingFlags.Instance | BindingFlags.NonPublic).Invoke(target, null);
    }
}
