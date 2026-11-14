using System;
using System.Linq;
using System.Reflection;
using NUnit.Framework;
using UnityEditor;
using UnityEngine;
using UnityEngine.UI;

public sealed class SettingsRuntimePreviewTests
{
    private const string PreferencesKey = "ToYourMemory.Settings.v1";
    private const BindingFlags PrivateInstance = BindingFlags.Instance | BindingFlags.NonPublic;
    private SettingsAudioPreviewTests fixture;
    private SettingsManager settings;
    private UISettingPopup popup;
    private GameObject popupObject;
    private string currentJson;
    private bool hadSavedSettings;
    private string savedSettings;
    private GameObject menuRoot;
    private InGameMenu menu;

    [SetUp]
    public void SetUp()
    {
        fixture = new SettingsAudioPreviewTests();
        fixture.SetUp();
        settings = Get<SettingsManager>(fixture, "settings");
        popup = Get<UISettingPopup>(fixture, "popup");
        popupObject = Get<GameObject>(fixture, "popupObject");
        currentJson = JsonUtility.ToJson(settings.Current);
        hadSavedSettings = PlayerPrefs.HasKey(PreferencesKey);
        savedSettings = PlayerPrefs.GetString(PreferencesKey, string.Empty);
    }

    [TearDown]
    public void TearDown()
    {
        try
        {
            if (menu != null)
            {
                Invoke(menu, "OnDisable");
                foreach (HintChecklist checklist in menu.GetComponentsInChildren<HintChecklist>(true))
                {
                    checklist.DisposeProgressTracking();
                }
            }
            if (menuRoot != null) { UnityEngine.Object.DestroyImmediate(menuRoot); }
        }
        finally { fixture?.TearDown(); }
    }

    [Test]
    public void EveryAvailableOption_PreviewsRuntimeImmediatelyWithoutSaving()
    {
        int previewEvents = 0;
        int appliedEvents = 0;
        settings.SettingsPreviewed += () => previewEvents++;
        settings.SettingsApplied += () => appliedEvents++;
        int changed = 0;

        foreach (SettingChoiceOption option in popupObject.GetComponentsInChildren<SettingChoiceOption>(true)
            .Where(option => option.Definition != null && option.Definition.IsAvailable))
        {
            string before = JsonUtility.ToJson(settings.Runtime);
            int previousEvents = previewEvents;
            option.SelectNext();
            Assert.That(JsonUtility.ToJson(settings.Runtime), Is.Not.EqualTo(before), option.OptionId.ToString());
            AssertPreview(previousEvents, previewEvents, appliedEvents, option.OptionId);
            changed++;
        }

        foreach (SettingSliderOption option in popupObject.GetComponentsInChildren<SettingSliderOption>(true)
            .Where(option => option.Definition != null && option.Definition.IsAvailable))
        {
            Slider slider = option.GetComponentInChildren<Slider>(true);
            Assert.That(slider, Is.Not.Null, option.OptionId.ToString());
            string before = JsonUtility.ToJson(settings.Runtime);
            int previousEvents = previewEvents;
            slider.value = Mathf.Approximately(slider.value, slider.minValue) ? slider.maxValue : slider.minValue;
            Assert.That(JsonUtility.ToJson(settings.Runtime), Is.Not.EqualTo(before), option.OptionId.ToString());
            AssertPreview(previousEvents, previewEvents, appliedEvents, option.OptionId);
            changed++;
        }

        foreach (SettingToggleOption option in popupObject.GetComponentsInChildren<SettingToggleOption>(true)
            .Where(option => option.Definition != null && option.Definition.IsAvailable))
        {
            string before = JsonUtility.ToJson(settings.Runtime);
            int previousEvents = previewEvents;
            option.SetValue(!option.Value);
            Assert.That(JsonUtility.ToJson(settings.Runtime), Is.Not.EqualTo(before), option.OptionId.ToString());
            AssertPreview(previousEvents, previewEvents, appliedEvents, option.OptionId);
            changed++;
        }

        Assert.That(changed, Is.EqualTo(13), "The real prefab currently has thirteen available settings.");
    }

    [Test]
    public void ResetAndCancel_PreviewDefaultsAndRestoreAppliedValues()
    {
        SettingToggleOption toggle = Toggle(SettingOptionId.AutoHint);
        SettingSliderOption volume = SliderOption(SettingOptionId.MasterVolume);
        toggle.SetValue(false);
        volume.SetValue(0.25f);
        Assert.That(settings.Runtime.Game.AutoHint, Is.False);
        Assert.That(settings.Runtime.Audio.MasterVolume, Is.EqualTo(0.25f).Within(0.0001f));

        Button reset = popupObject.GetComponentsInChildren<Button>(true).Single(button => button.name == "ResetButton");
        reset.onClick.Invoke();
        Assert.That(JsonUtility.ToJson(settings.Runtime), Is.EqualTo(JsonUtility.ToJson(SettingsData.CreateDefault())));
        Assert.That(toggle.Value, Is.True);
        Assert.That(volume.Value, Is.EqualTo(1f).Within(0.0001f));
        AssertCurrentAndPreferencesUnchanged();

        toggle.SetValue(false);
        volume.SetValue(0.4f);
        Assert.That(settings.Runtime.Game.AutoHint, Is.False);
        Assert.That(settings.Runtime.Audio.MasterVolume, Is.EqualTo(0.4f).Within(0.0001f));
        settings.Cancel();
        Assert.That(JsonUtility.ToJson(settings.Runtime), Is.EqualTo(currentJson));
        Assert.That(JsonUtility.ToJson(settings.Working), Is.EqualTo(currentJson));
        AssertCurrentAndPreferencesUnchanged();
    }

    [Test]
    public void Close_AppliesOnceAndReopeningUsesSavedPreview()
    {
        int applyEvents = 0;
        settings.SettingsApplied += () => applyEvents++;
        Toggle(SettingOptionId.AutoHint).SetValue(false);
        Toggle(SettingOptionId.OutlineEffects).SetValue(false);
        SliderOption(SettingOptionId.MasterVolume).SetValue(0.35f);
        string preview = JsonUtility.ToJson(settings.Runtime);
        AssertCurrentAndPreferencesUnchanged();

        popup.Close();
        Invoke(popup, "OnDisable");
        Assert.That(applyEvents, Is.EqualTo(1));
        Assert.That(JsonUtility.ToJson(settings.Current), Is.EqualTo(preview));
        Assert.That(JsonUtility.ToJson(settings.Runtime), Is.EqualTo(preview));
        Assert.That(PlayerPrefs.GetString(PreferencesKey), Is.EqualTo(preview));
        Assert.That(settings.HasPendingChanges, Is.False);

        popup.Show();
        Assert.That(Toggle(SettingOptionId.AutoHint).Value, Is.False);
        Assert.That(Toggle(SettingOptionId.OutlineEffects).Value, Is.False);
        Assert.That(SliderOption(SettingOptionId.MasterVolume).Value, Is.EqualTo(0.35f).Within(0.0001f));
        Assert.That(applyEvents, Is.EqualTo(1));
    }

    [Test]
    public void OldBindings_CannotChangeRuntimeOrNewWorkingEdit()
    {
        SettingToggleOption toggle = Toggle(SettingOptionId.AutoHint);
        Action<bool> stale = (Action<bool>)typeof(SettingToggleOption).GetField("onValueChanged", PrivateInstance).GetValue(toggle);
        toggle.SetValue(false);
        popupObject.GetComponentsInChildren<Button>(true).Single(button => button.name == "ResetButton").onClick.Invoke();
        string resetWorking = JsonUtility.ToJson(settings.Working);
        string resetRuntime = JsonUtility.ToJson(settings.Runtime);
        stale(false);
        Assert.That(JsonUtility.ToJson(settings.Working), Is.EqualTo(resetWorking));
        Assert.That(JsonUtility.ToJson(settings.Runtime), Is.EqualTo(resetRuntime));

        popup.Close();
        string saved = PlayerPrefs.GetString(PreferencesKey);
        settings.BeginEdit();
        settings.Working.Game.AutoHint = false;
        settings.PreviewSettings();
        string nextWorking = JsonUtility.ToJson(settings.Working);
        string nextRuntime = JsonUtility.ToJson(settings.Runtime);
        stale(true);
        Assert.That(JsonUtility.ToJson(settings.Working), Is.EqualTo(nextWorking));
        Assert.That(JsonUtility.ToJson(settings.Runtime), Is.EqualTo(nextRuntime));
        Assert.That(PlayerPrefs.GetString(PreferencesKey), Is.EqualTo(saved));
    }

    [Test]
    public void AutoHintPreview_ImmediatelyUpdatesActualInGameChecklist()
    {
        menuRoot = new GameObject("SettingsPreviewMenu");
        GameObject prefab = AssetDatabase.LoadAssetAtPath<GameObject>("Assets/Resources/UI/InGame/InGameMenu.prefab");
        menu = UnityEngine.Object.Instantiate(prefab, menuRoot.transform).GetComponent<InGameMenu>();
        Invoke(menu, "Awake");
        menu.Show();
        Invoke(menu, "OnDisable");
        Invoke(menu, "OnEnable");
        menu.SetHintChapter(ChapterId.Attic);
        HintChecklist checklist = menu.GetComponentInChildren<HintChecklist>(true);
        Assert.That(checklist.gameObject.activeSelf, Is.True);

        Toggle(SettingOptionId.AutoHint).SetValue(false);
        Assert.That(settings.Current.Game.AutoHint, Is.True);
        Assert.That(settings.Runtime.Game.AutoHint, Is.False);
        Assert.That(checklist.gameObject.activeSelf, Is.False);
        Invoke(checklist, "OnDisable");
        Toggle(SettingOptionId.AutoHint).SetValue(true);
        Assert.That(checklist.gameObject.activeSelf, Is.True);
        Assert.That(settings.Runtime.Game.AutoHint, Is.True);
        AssertCurrentAndPreferencesUnchanged();
    }

    [Test]
    public void OutlineEffectsOff_ClearsExistingWorldHighlightAndRejectsNewRequests()
    {
        GameObject target = GameObject.CreatePrimitive(PrimitiveType.Cube);
        try
        {
            RendererInteractionHighlight highlight = target.AddComponent<RendererInteractionHighlight>();
            Invoke(highlight, "Awake");
            Renderer renderer = target.GetComponent<Renderer>();
            MaterialPropertyBlock block = new MaterialPropertyBlock();
            highlight.SetHighlighted(true);
            renderer.GetPropertyBlock(block, 0);
            Assert.That(block.GetFloat("_InteractionHighlightStrength"), Is.GreaterThan(0f));

            Toggle(SettingOptionId.OutlineEffects).SetValue(false);
            Assert.That(settings.Current.Game.OutlineEffects, Is.True);
            Assert.That(settings.Runtime.Game.OutlineEffects, Is.False);
            Invoke(highlight, "LateUpdate");
            renderer.GetPropertyBlock(block, 0);
            Assert.That(block.isEmpty, Is.True, "Turning Off restores the renderer's original properties.");
            highlight.SetHighlighted(true);
            renderer.GetPropertyBlock(block, 0);
            Assert.That(block.isEmpty, Is.True, "Hover and curtain guidance cannot override Off.");

            Toggle(SettingOptionId.OutlineEffects).SetValue(true);
            highlight.SetHighlighted(true);
            renderer.GetPropertyBlock(block, 0);
            Assert.That(block.GetFloat("_InteractionHighlightStrength"), Is.GreaterThan(0f));
            AssertCurrentAndPreferencesUnchanged();
        }
        finally { UnityEngine.Object.DestroyImmediate(target); }
    }

    [Test]
    public void OutlineEffectsOff_DisablesPickupSilhouetteWithoutDisablingTheImage()
    {
        GameObject target = new GameObject("SettingsPickupOutline", typeof(RectTransform), typeof(Image), typeof(UIPickupOutline));
        Material outlineMaterial = new Material(Shader.Find("UI/Default"));
        Material baseMaterial = target.GetComponent<Image>().defaultMaterial;
        try
        {
            UIPickupOutline outline = target.GetComponent<UIPickupOutline>();
            SerializedObject serialized = new SerializedObject(outline);
            serialized.FindProperty("outlineMaterial").objectReferenceValue = outlineMaterial;
            serialized.ApplyModifiedPropertiesWithoutUndo();
            outline.SetHighlighted(true);
            Assert.That(outline.GetModifiedMaterial(baseMaterial), Is.Not.SameAs(baseMaterial));
            Toggle(SettingOptionId.OutlineEffects).SetValue(false);
            outline.SetHighlighted(true);
            Assert.That(outline.GetModifiedMaterial(baseMaterial), Is.SameAs(baseMaterial));
            Assert.That(target.GetComponent<Image>().enabled && target.activeSelf, Is.True);
            Toggle(SettingOptionId.OutlineEffects).SetValue(true);
            outline.SetHighlighted(true);
            Assert.That(outline.GetModifiedMaterial(baseMaterial), Is.Not.SameAs(baseMaterial));
        }
        finally
        {
            UnityEngine.Object.DestroyImmediate(target);
            UnityEngine.Object.DestroyImmediate(outlineMaterial);
        }
    }

    private void AssertPreview(int previousEvents, int previewEvents, int appliedEvents, SettingOptionId id)
    {
        Assert.That(previewEvents, Is.EqualTo(previousEvents + 1), id.ToString());
        Assert.That(appliedEvents, Is.Zero, id.ToString());
        Assert.That(JsonUtility.ToJson(settings.Runtime), Is.EqualTo(JsonUtility.ToJson(settings.Working)), id.ToString());
        AssertCurrentAndPreferencesUnchanged();
    }

    private void AssertCurrentAndPreferencesUnchanged()
    {
        Assert.That(JsonUtility.ToJson(settings.Current), Is.EqualTo(currentJson));
        Assert.That(PlayerPrefs.HasKey(PreferencesKey), Is.EqualTo(hadSavedSettings));
        Assert.That(PlayerPrefs.GetString(PreferencesKey, string.Empty), Is.EqualTo(savedSettings));
    }

    private SettingToggleOption Toggle(SettingOptionId id)
    {
        return popupObject.GetComponentsInChildren<SettingToggleOption>(true).Single(option => option.OptionId == id);
    }

    private SettingSliderOption SliderOption(SettingOptionId id)
    {
        return popupObject.GetComponentsInChildren<SettingSliderOption>(true).Single(option => option.OptionId == id);
    }

    private static T Get<T>(object target, string name)
    {
        return (T)target.GetType().GetField(name, PrivateInstance).GetValue(target);
    }

    private static void Invoke(object target, string name)
    {
        target.GetType().GetMethod(name, PrivateInstance).Invoke(target, null);
    }
}
