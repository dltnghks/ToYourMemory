using System;
using TMPro;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.InputSystem;
using UnityEngine.UI;

public sealed class UISettingPopup : UIPopupBase
{
    [SerializeField] private TMP_Text titleText;
    [SerializeField] private SettingTabButton[] tabButtons;
    [SerializeField] private SettingPageView[] pages;
    [SerializeField] private Button confirmButton;
    [SerializeField, UnityEngine.Serialization.FormerlySerializedAs("returnButton")] private Button resetButton;
    [SerializeField] private SettingCategory defaultCategory = SettingCategory.Game;

    [Header("Active Option Highlight")]
    [SerializeField] private Color keyboardHighlightColor = new Color(1f, 134f / 255f, 0f, 1f);

    [Header("Audio")]
    [SerializeField] private SoundId selectSoundId = SoundId.UiSelect;
    [SerializeField] private SoundId confirmSoundId = SoundId.UiConfirm;
    [SerializeField] private SoundId cancelSoundId = SoundId.UiCancel;

    private SettingCategory currentCategory;
    private bool initialized;
    private UnityEngine.UI.Image currentKeyboardHighlight;
    private Selectable[] highlightedOptionControls;
    private Transform highlightedOptionRoot;
    private Transform highlightedOptionParent;
    private int highlightedOptionSiblingIndex = -1;
    private SettingsManager settingsManager;
    private bool isEditingSettings;

    protected override void Awake()
    {
        base.Awake();

        currentCategory = defaultCategory;
        RebuildReferences();
        BindTabs();
        BindButtons();
        initialized = true;
        ShowCategory(currentCategory);
    }

    private void OnEnable()
    {
        if (!Application.isPlaying || !initialized)
        {
            return;
        }

        RebuildReferences();
        BindTabs();
        BindButtons();
        ShowCategory(currentCategory);
    }

    private void OnDisable()
    {
        ApplySettingsEdit();
        ClearKeyboardHighlight();
        ClearPopupSelection();
    }

    private void Update()
    {
        if (!IsOpen)
        {
            return;
        }

        if (currentKeyboardHighlight != null &&
            (!currentKeyboardHighlight.gameObject.activeInHierarchy || !HasInteractableControl(highlightedOptionControls)))
        {
            ClearKeyboardHighlight();
        }

        MaintainMouseInputTarget();
        HandleKeyboardInput();
    }

    protected override void OnShow()
    {
        settingsManager = GameServices.Settings;
        if (settingsManager != null)
        {
            settingsManager.BeginEdit();
            isEditingSettings = true;
            SettingsPopupBindings.Bind(this, settingsManager.Working);
        }
        else
        {
            Debug.LogError("SettingsManager is missing. Settings cannot be edited.", this);
        }
        RebuildReferences();
        BindTabs();
        BindButtons();
        ShowCategory(currentCategory);
    }

    protected override void OnHide()
    {
        ApplySettingsEdit();
        ClearKeyboardHighlight();
        ClearPopupSelection();
    }

    private void RebuildReferences()
    {
        titleText = titleText != null ? titleText : FindChildComponent<TMP_Text>("SettingTitleText");
        tabButtons = GetComponentsInChildren<SettingTabButton>(true);
        pages = GetComponentsInChildren<SettingPageView>(true);
        confirmButton = confirmButton != null ? confirmButton : FindChildComponent<Button>("ConfirmButton");
        resetButton = resetButton != null ? resetButton : FindChildComponent<Button>("ResetButton");
        resetButton = resetButton != null ? resetButton : FindChildComponent<Button>("ReturnButton");
        ConfigureMouseSelection();
    }

    private T FindChildComponent<T>(string childName) where T : Component
    {
        Transform[] children = GetComponentsInChildren<Transform>(true);
        foreach (Transform child in children)
        {
            if (child.name == childName && child.TryGetComponent(out T component))
            {
                return component;
            }
        }

        return null;
    }

    private void BindTabs()
    {
        if (tabButtons == null)
        {
            return;
        }

        foreach (SettingTabButton tabButton in tabButtons)
        {
            if (tabButton == null)
            {
                continue;
            }

            tabButton.Initialize(ShowCategory);
        }
    }

    private void BindButtons()
    {
        if (confirmButton != null)
        {
            UIButtonSound.Configure(confirmButton, confirmSoundId);
            confirmButton.onClick.RemoveListener(ApplySettings);
            confirmButton.onClick.AddListener(ApplySettings);
        }

        if (resetButton != null)
        {
            UIButtonSound.Configure(resetButton, confirmSoundId);
            resetButton.onClick.RemoveListener(CloseWithCancelSound);
            resetButton.onClick.RemoveListener(ResetSettings);
            resetButton.onClick.AddListener(ResetSettings);
        }
    }

    private void ShowCategory(SettingCategory category)
    {
        ClearKeyboardHighlight();
        currentCategory = category;

        UpdateTitle(category);
        UpdateTabs(category);
        UpdatePages(category);
        FocusMouseInputTarget();
    }

    private void UpdateTitle(SettingCategory category)
    {
        if (titleText == null)
        {
            return;
        }

        titleText.text = GetTitle(category);
    }

    private void UpdateTabs(SettingCategory category)
    {
        if (tabButtons == null)
        {
            return;
        }

        foreach (SettingTabButton tabButton in tabButtons)
        {
            if (tabButton == null)
            {
                continue;
            }

            if (tabButton.Category == category)
            {
                tabButton.SetSelected(true);
                break;
            }
        }
    }

    private void UpdatePages(SettingCategory category)
    {
        if (pages == null)
        {
            return;
        }

        foreach (SettingPageView page in pages)
        {
            if (page == null)
            {
                continue;
            }

            page.SetVisible(page.Category == category);
        }
    }

    private void ConfigureMouseSelection()
    {
        foreach (Selectable control in GetComponentsInChildren<Selectable>(true))
        {
            control.navigation = new Navigation { mode = Navigation.Mode.None };
        }
        foreach (MonoBehaviour component in GetComponentsInChildren<MonoBehaviour>(true))
        {
            if (!(component is SettingChoiceOption) && !(component is SettingSliderOption) &&
                !(component is SettingToggleOption))
            {
                continue;
            }
            SettingOptionFocus row = component.GetComponent<SettingOptionFocus>();
            if (row == null)
            {
                row = component.gameObject.AddComponent<SettingOptionFocus>();
            }
            row.Initialize(this);
        }
    }

    private void HandleKeyboardInput()
    {
        Keyboard keyboard = Keyboard.current;
        if (keyboard != null && keyboard.escapeKey.wasPressedThisFrame)
        {
            CloseWithCancelSound();
        }
    }

    private void FocusMouseInputTarget()
    {
        if (IsOpen && EventSystem.current != null)
        {
            // A non-interactive target prevents keyboard events reaching the UI underneath the popup.
            EventSystem.current.SetSelectedGameObject(gameObject);
        }
    }

    private void MaintainMouseInputTarget()
    {
        EventSystem eventSystem = EventSystem.current;
        if (eventSystem == null || IsTransitioning || (Manager != null && Manager.TopPopup != this))
        {
            return;
        }
        GameObject selected = eventSystem.currentSelectedGameObject;
        if (selected == null || !selected.activeInHierarchy || selected.transform.IsChildOf(transform))
        {
            FocusMouseInputTarget();
        }
    }

    public void HighlightOption(Component option)
    {
        Transform optionRoot = option != null ? FindOptionRoot(option.transform) : null;
        if (optionRoot == null || !optionRoot.IsChildOf(transform) || !optionRoot.gameObject.activeInHierarchy)
        {
            return;
        }

        Selectable[] controls = optionRoot.GetComponentsInChildren<Selectable>(true);
        if (!HasInteractableControl(controls))
        {
            return;
        }

        Graphic highlightGraphic = FindChildGraphic(optionRoot, "Background");
        if (highlightGraphic != null)
        {
            ClearKeyboardHighlight();
            SetOptionHighlight(highlightGraphic, controls);
        }
    }

    private static bool HasInteractableControl(Selectable[] controls)
    {
        if (controls == null)
        {
            return false;
        }

        foreach (Selectable control in controls)
        {
            if (control != null && control.isActiveAndEnabled && control.IsInteractable())
            {
                return true;
            }
        }

        return false;
    }

    private void SetOptionHighlight(Graphic highlightGraphic, Selectable[] controls)
    {
        Transform border = highlightGraphic.transform.Find("HighlightBorder");
        if (border == null || !border.TryGetComponent(out UnityEngine.UI.Image highlightImage))
        {
            return;
        }

        Transform optionRoot = FindOptionRoot(highlightGraphic.transform);
        if (optionRoot != null && optionRoot.parent != null)
        {
            UnityEngine.UI.LayoutGroup layout = optionRoot.parent.GetComponent<UnityEngine.UI.LayoutGroup>();
            if (layout == null || !layout.isActiveAndEnabled)
            {
                highlightedOptionRoot = optionRoot;
                highlightedOptionParent = optionRoot.parent;
                highlightedOptionSiblingIndex = optionRoot.GetSiblingIndex();
                optionRoot.SetAsLastSibling();
            }
        }

        currentKeyboardHighlight = highlightImage;
        highlightedOptionControls = controls;
        currentKeyboardHighlight.color = keyboardHighlightColor;
        currentKeyboardHighlight.gameObject.SetActive(true);
    }

    private void ClearKeyboardHighlight()
    {
        foreach (UnityEngine.UI.Image border in GetComponentsInChildren<UnityEngine.UI.Image>(true))
        {
            if (border.name == "HighlightBorder" && border.gameObject.activeSelf)
            {
                border.gameObject.SetActive(false);
            }
        }

        if (highlightedOptionRoot != null && highlightedOptionRoot.parent == highlightedOptionParent &&
            highlightedOptionSiblingIndex >= 0)
        {
            highlightedOptionRoot.SetSiblingIndex(highlightedOptionSiblingIndex);
        }

        highlightedOptionRoot = null;
        highlightedOptionParent = null;
        highlightedOptionSiblingIndex = -1;
        currentKeyboardHighlight = null;
        highlightedOptionControls = null;
    }

    private void ClearPopupSelection()
    {
        EventSystem eventSystem = EventSystem.current;
        if (eventSystem == null)
        {
            return;
        }

        GameObject selectedObject = eventSystem.currentSelectedGameObject;
        if (selectedObject != null && selectedObject.transform.IsChildOf(transform))
        {
            eventSystem.SetSelectedGameObject(null);
        }
    }

    private Transform FindOptionRoot(Transform selectedTransform)
    {
        Transform cursor = selectedTransform;
        while (cursor != null && cursor != transform)
        {
            if (cursor.GetComponent<SettingChoiceOption>() != null ||
                cursor.GetComponent<SettingSliderOption>() != null ||
                cursor.GetComponent<SettingToggleOption>() != null)
            {
                return cursor;
            }

            cursor = cursor.parent;
        }

        return null;
    }

    private Graphic FindChildGraphic(Transform root, string childName)
    {
        Transform[] children = root.GetComponentsInChildren<Transform>(true);

        foreach (Transform child in children)
        {
            if (child.parent == root && child.name == childName && child.TryGetComponent(out Graphic graphic))
            {
                return graphic;
            }
        }

        return null;
    }

    private void ApplySettings()
    {
        Close();
    }

    private void ResetSettings()
    {
        if (!isEditingSettings || settingsManager == null)
        {
            return;
        }

        settingsManager.ResetWorkingToDefaults();
        SettingsPopupBindings.Bind(this, settingsManager.Working);
        ClearKeyboardHighlight();
        FocusMouseInputTarget();
    }

    private void CloseWithCancelSound()
    {
        PlayUiSound(cancelSoundId);
        Close();
    }

    public void PreviewAudioSettings()
    {
        if (isEditingSettings && settingsManager != null)
        {
            settingsManager.PreviewAudioSettings();
        }
    }

    public void PreviewSettings()
    {
        if (isEditingSettings && settingsManager != null)
        {
            settingsManager.PreviewSettings();
        }
    }

    private void ApplySettingsEdit()
    {
        if (!isEditingSettings)
        {
            return;
        }

        isEditingSettings = false;
        settingsManager?.Apply();
    }

    private void PlayUiSound(SoundId soundId)
    {
        AudioManager audioManager = GameServices.Audio;
        if (audioManager == null || soundId == SoundId.None)
        {
            return;
        }

        audioManager.Play(soundId);
    }

    private string GetTitle(SettingCategory category)
    {
        switch (category)
        {
            case SettingCategory.Game:
                return "\uAC8C\uC784";
            case SettingCategory.Control:
                return "\uC870\uC791";
            case SettingCategory.Graphics:
                return "\uD654\uBA74";
            case SettingCategory.Audio:
                return "\uC18C\uB9AC";
            case SettingCategory.Accessibility:
                return "\uC811\uADFC\uC131";
            default:
                return string.Empty;
        }
    }
}
