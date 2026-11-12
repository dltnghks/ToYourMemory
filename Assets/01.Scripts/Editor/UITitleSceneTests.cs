using System;
using System.Collections.Generic;
using System.IO;
using System.Reflection;
using NUnit.Framework;
using TMPro;
using UnityEditor;
using UnityEngine;
using UnityEngine.EventSystems;
using Object = UnityEngine.Object;

public sealed class UITitleSceneTests
{
    private const BindingFlags PrivateInstance = BindingFlags.Instance | BindingFlags.NonPublic;
    private const BindingFlags PrivateStatic = BindingFlags.Static | BindingFlags.NonPublic;
    private readonly Dictionary<FieldInfo, object> savedServices = new Dictionary<FieldInfo, object>();
    private Dictionary<Type, Delegate> subscribers;
    private Dictionary<Type, Delegate> savedSubscribers;
    private List<EventSystem> registeredEventSystems;
    private List<EventSystem> previousEventSystems;
    private GameObject root;
    private EventSystem eventSystem;
    private UIManager ui;
    private SaveManager save;
    private SaveFileStorage storage;
    private string directory;
    private UITitleScene title;
    private UnityEngine.UI.Button start;
    private UnityEngine.UI.Button load;
    private UnityEngine.UI.Button album;
    private TMP_Text loadText;
    private GameObject loadIcon;
    private Color originalLoadColor;
    private int blockedEvents;

    [SetUp]
    public void SetUp()
    {
        registeredEventSystems = (List<EventSystem>)typeof(EventSystem).GetField("m_EventSystems", PrivateStatic).GetValue(null);
        previousEventSystems = new List<EventSystem>(registeredEventSystems);
        subscribers = (Dictionary<Type, Delegate>)typeof(EventBus).GetField("Subscribers", PrivateStatic).GetValue(null);
        savedSubscribers = new Dictionary<Type, Delegate>(subscribers);
        subscribers.Clear();
        foreach (FieldInfo field in typeof(GameServices).GetFields(PrivateStatic))
        {
            savedServices.Add(field, field.GetValue(null));
            field.SetValue(null, null);
        }

        directory = Path.Combine(Path.GetDirectoryName(Application.dataPath), "Temp", "TitleSceneTests", Guid.NewGuid().ToString("N"));
        storage = new SaveFileStorage(directory);
        root = new GameObject("UITitleSceneTests", typeof(RectTransform), typeof(Canvas), typeof(UnityEngine.UI.GraphicRaycaster));
        GameObject serviceObject = new GameObject("Services", typeof(RectTransform));
        serviceObject.transform.SetParent(root.transform, false);
        serviceObject.SetActive(false);
        save = serviceObject.AddComponent<SaveManager>();
        typeof(SaveManager).GetField("storage", PrivateInstance).SetValue(save, storage);
        ui = serviceObject.AddComponent<UIManager>();
        typeof(GameServices).GetField("save", PrivateStatic).SetValue(null, save);
        typeof(GameServices).GetField("ui", PrivateStatic).SetValue(null, ui);

        GameObject eventObject = new GameObject("EventSystem", typeof(EventSystem));
        eventObject.transform.SetParent(root.transform, false);
        eventSystem = eventObject.GetComponent<EventSystem>();
        if (!registeredEventSystems.Contains(eventSystem))
        {
            // Edit Mode does not call this callback for the temporary component.
            Invoke(eventSystem, "OnEnable");
        }
        EventSystem.current = eventSystem;

        GameObject prefab = AssetDatabase.LoadAssetAtPath<GameObject>("Assets/04.Prefabs/UI/Scene/TitleScene.prefab");
        Assert.That(prefab, Is.Not.Null);
        title = Object.Instantiate(prefab, root.transform).GetComponent<UITitleScene>();
        Assert.That(title, Is.Not.Null);
        foreach (UIPresentation presentation in title.GetComponentsInChildren<UIPresentation>(true))
        {
            SerializedObject settings = new SerializedObject(presentation);
            settings.FindProperty("preset").objectReferenceValue = null;
            settings.ApplyModifiedPropertiesWithoutUndo();
        }

        SerializedObject titleData = new SerializedObject(title);
        start = (UnityEngine.UI.Button)titleData.FindProperty("gameStartButton").objectReferenceValue;
        load = (UnityEngine.UI.Button)titleData.FindProperty("loadButton").objectReferenceValue;
        album = (UnityEngine.UI.Button)titleData.FindProperty("albumButton").objectReferenceValue;
        loadText = (TMP_Text)titleData.FindProperty("loadText").objectReferenceValue;
        loadIcon = (GameObject)titleData.FindProperty("loadSelectIcon").objectReferenceValue;
        Assert.That(start, Is.Not.Null);
        Assert.That(load, Is.Not.Null);
        Assert.That(album, Is.Not.Null);
        Assert.That(loadText, Is.Not.Null);
        Assert.That(loadIcon, Is.Not.Null);
        originalLoadColor = loadText.color;

        title.Show();
        Invoke(title, "OnDisable");
        Invoke(title, "OnEnable");
        EventBus.Subscribe<InteractionBlockedEvent>(OnBlocked);
    }

    [TearDown]
    public void TearDown()
    {
        try
        {
            EventBus.Unsubscribe<InteractionBlockedEvent>(OnBlocked);
            if (title != null)
            {
                Invoke(title, "OnDisable");
            }
            if (eventSystem != null && registeredEventSystems.Contains(eventSystem))
            {
                Invoke(eventSystem, "OnDisable");
            }
            registeredEventSystems.Clear();
            registeredEventSystems.AddRange(previousEventSystems);
            Object.DestroyImmediate(root);
        }
        finally
        {
            subscribers.Clear();
            foreach (KeyValuePair<Type, Delegate> pair in savedSubscribers)
            {
                subscribers.Add(pair.Key, pair.Value);
            }
            foreach (KeyValuePair<FieldInfo, object> pair in savedServices)
            {
                pair.Key.SetValue(null, pair.Value);
            }
            savedServices.Clear();
            if (Directory.Exists(directory))
            {
                foreach (string path in Directory.GetFiles(directory))
                {
                    File.Delete(path);
                }
                Directory.Delete(directory);
            }
        }
    }

    [Test]
    public void NoSave_DisablesLoadAndSkipsItForKeyboardAndHover()
    {
        Assert.That(save.GetLatestSave(), Is.Null);
        Assert.That(load.interactable, Is.False);
        Assert.That(loadText.color, Is.EqualTo(new Color(0.5f, 0.5f, 0.5f, 1f)));
        Assert.That(loadIcon.activeSelf, Is.False);
        Assert.That(eventSystem.currentSelectedGameObject, Is.SameAs(start.gameObject));

        Move(start, MoveDirection.Down);
        Assert.That(eventSystem.currentSelectedGameObject, Is.SameAs(album.gameObject));
        Move(album, MoveDirection.Up);
        Assert.That(eventSystem.currentSelectedGameObject, Is.SameAs(start.gameObject));

        ExecuteEvents.Execute<IPointerEnterHandler>(load.gameObject, new PointerEventData(eventSystem), ExecuteEvents.pointerEnterHandler);
        Assert.That(eventSystem.currentSelectedGameObject, Is.SameAs(start.gameObject));
        Assert.That(loadIcon.activeSelf, Is.False);
    }

    [Test]
    public void NoSave_PointerSubmitAndDirectClickCannotLoad()
    {
        int clickCallbacks = 0;
        load.onClick.AddListener(() => clickCallbacks++);
        ExecuteEvents.Execute<IPointerClickHandler>(load.gameObject,
            new PointerEventData(eventSystem) { button = PointerEventData.InputButton.Left }, ExecuteEvents.pointerClickHandler);
        ExecuteEvents.Execute<ISubmitHandler>(load.gameObject, new BaseEventData(eventSystem), ExecuteEvents.submitHandler);
        Assert.That(clickCallbacks, Is.Zero);
        Assert.That(blockedEvents, Is.Zero);

        load.onClick.Invoke();
        Assert.That(clickCallbacks, Is.EqualTo(1), "The direct invocation exercises the load handler's own guard.");
        Assert.That(blockedEvents, Is.Zero);
        Assert.That(save.IsBusy, Is.False);
    }

    [Test]
    public void StaleEnabledLoad_DoesNotLoadWhileBusyOrAfterSaveDisappears()
    {
        WriteValidSave();
        Invoke(title, "RefreshLoadAvailability");
        Assert.That(load.IsInteractable(), Is.True);
        FieldInfo isBusy = typeof(SaveManager).GetField("<IsBusy>k__BackingField", PrivateInstance);
        try
        {
            isBusy.SetValue(save, true);
            load.onClick.Invoke();
            Assert.That(blockedEvents, Is.Zero);

            isBusy.SetValue(save, false);
            File.Delete(storage.GetPath(SaveManager.ManualSlot));
            Assert.That(load.IsInteractable(), Is.True, "The handler must recheck even before UI refresh.");
            load.onClick.Invoke();
            Assert.That(blockedEvents, Is.Zero);
            Assert.That(save.IsBusy, Is.False);
        }
        finally
        {
            isBusy.SetValue(save, false);
        }
    }

    [Test]
    public void ForcedDisabledSelection_ReturnsToStartWithoutShowingLoadIcon()
    {
        eventSystem.SetSelectedGameObject(load.gameObject);
        Invoke(title, "Update");

        Assert.That(eventSystem.currentSelectedGameObject, Is.SameAs(start.gameObject));
        Assert.That(loadIcon.activeSelf, Is.False);
        Assert.That(loadText.color, Is.EqualTo(new Color(0.5f, 0.5f, 0.5f, 1f)));
    }

    [Test]
    public void ValidSave_RestoresLoadNavigationAndText()
    {
        WriteValidSave();
        Invoke(title, "RefreshLoadAvailability");
        Assert.That(save.GetLatestSave(), Is.Not.Null);
        Assert.That(load.IsInteractable(), Is.True);
        Assert.That(loadText.color, Is.EqualTo(originalLoadColor));

        eventSystem.SetSelectedGameObject(start.gameObject);
        Move(start, MoveDirection.Down);
        Assert.That(eventSystem.currentSelectedGameObject, Is.SameAs(load.gameObject));
        Invoke(title, "Update");
        Assert.That(loadIcon.activeSelf, Is.True);
        Move(load, MoveDirection.Down);
        Assert.That(eventSystem.currentSelectedGameObject, Is.SameAs(album.gameObject));
        Move(album, MoveDirection.Up);
        Assert.That(eventSystem.currentSelectedGameObject, Is.SameAs(load.gameObject));
        Move(load, MoveDirection.Up);
        Assert.That(eventSystem.currentSelectedGameObject, Is.SameAs(start.gameObject));
    }

    [Test]
    public void SelectedLoadBecomesUnavailable_ImmediatelyReturnsToStart()
    {
        WriteValidSave();
        Invoke(title, "RefreshLoadAvailability");
        eventSystem.SetSelectedGameObject(load.gameObject);
        Invoke(title, "Update");
        Assert.That(loadIcon.activeSelf, Is.True);
        File.Delete(storage.GetPath(SaveManager.ManualSlot));

        Invoke(title, "HandleSaveCompleted", new SaveResult(true, string.Empty));

        Assert.That(load.IsInteractable(), Is.False);
        Assert.That(eventSystem.currentSelectedGameObject, Is.SameAs(start.gameObject));
        Assert.That(loadIcon.activeSelf, Is.False);
    }

    [Test]
    public void BusySave_UsesDisabledNavigationUntilOperationCompleted()
    {
        WriteValidSave();
        Invoke(title, "RefreshLoadAvailability");
        eventSystem.SetSelectedGameObject(load.gameObject);
        Invoke(title, "Update");
        FieldInfo isBusy = typeof(SaveManager).GetField("<IsBusy>k__BackingField", PrivateInstance);
        try
        {
            isBusy.SetValue(save, true);
            Invoke(title, "RefreshLoadAvailability");
            Assert.That(load.IsInteractable(), Is.False);
            Assert.That(loadText.color, Is.EqualTo(new Color(0.5f, 0.5f, 0.5f, 1f)));
            Assert.That(loadIcon.activeSelf, Is.False);
            Assert.That(eventSystem.currentSelectedGameObject, Is.SameAs(start.gameObject));
            Move(start, MoveDirection.Down);
            Assert.That(eventSystem.currentSelectedGameObject, Is.SameAs(album.gameObject));
            Move(album, MoveDirection.Up);
            Assert.That(eventSystem.currentSelectedGameObject, Is.SameAs(start.gameObject));

            Invoke(save, "Finish", new SaveResult(true, string.Empty));
            Assert.That(save.IsBusy, Is.False);
            Assert.That(load.IsInteractable(), Is.True);
            Assert.That(loadText.color, Is.EqualTo(originalLoadColor));
            Move(start, MoveDirection.Down);
            Assert.That(eventSystem.currentSelectedGameObject, Is.SameAs(load.gameObject));
            Move(load, MoveDirection.Down);
            Assert.That(eventSystem.currentSelectedGameObject, Is.SameAs(album.gameObject));
        }
        finally
        {
            isBusy.SetValue(save, false);
        }
    }

    [Test]
    public void PopupSelection_IsPreservedWhenLoadAvailabilityChanges()
    {
        WriteValidSave();
        Invoke(title, "RefreshLoadAvailability");
        GameObject popupObject = new GameObject("Popup", typeof(RectTransform));
        popupObject.transform.SetParent(root.transform, false);
        InventoryPopup popup = popupObject.AddComponent<InventoryPopup>();
        GameObject selection = new GameObject("PopupSelection", typeof(RectTransform), typeof(UnityEngine.UI.Button));
        selection.transform.SetParent(popupObject.transform, false);
        List<UIPopupBase> stack = (List<UIPopupBase>)typeof(UIManager).GetField("popupStack", PrivateInstance).GetValue(ui);
        try
        {
            stack.Add(popup);
            eventSystem.SetSelectedGameObject(selection);
            File.Delete(storage.GetPath(SaveManager.ManualSlot));
            Invoke(title, "HandleSaveCompleted", new SaveResult(true, string.Empty));
            Invoke(title, "Update");
            Assert.That(load.IsInteractable(), Is.False);
            Assert.That(eventSystem.currentSelectedGameObject, Is.SameAs(selection));
        }
        finally
        {
            stack.Clear();
            Object.DestroyImmediate(popupObject);
        }
    }

    private void WriteValidSave()
    {
        storage.Write(SaveManager.ManualSlot, JsonUtility.ToJson(SaveSystemTests.CreateData()));
        Assert.That(save.GetLatestSave(), Is.Not.Null, "The temporary save must pass normal validation.");
    }

    private void Move(UnityEngine.UI.Button button, MoveDirection direction)
    {
        AxisEventData data = new AxisEventData(eventSystem) { moveDir = direction };
        ExecuteEvents.Execute<IMoveHandler>(button.gameObject, data, ExecuteEvents.moveHandler);
    }

    private void OnBlocked(InteractionBlockedEvent eventData)
    {
        blockedEvents++;
    }

    private static object Invoke(object target, string method, params object[] arguments)
    {
        return target.GetType().GetMethod(method, PrivateInstance).Invoke(target, arguments);
    }
}
