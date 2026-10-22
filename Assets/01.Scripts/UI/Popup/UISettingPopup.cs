using System;
using System.Collections.Generic;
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
    [SerializeField] private Vector2 keyboardHighlightDistance = new Vector2(3f, -3f);

    [Header("Audio")]
    [SerializeField] private SoundId selectSoundId = SoundId.UiSelect;
    [SerializeField] private SoundId confirmSoundId = SoundId.UiConfirm;
    [SerializeField] private SoundId cancelSoundId = SoundId.UiCancel;

    private readonly Dictionary<Graphic, Outline> keyboardOutlines = new Dictionary<Graphic, Outline>();
    private SettingCategory currentCategory;
    private bool initialized;
    private GameObject currentKeyboardSelectedObject;
    private Outline currentKeyboardOutline;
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
        ClearPopupSelection();
        ClearKeyboardHighlight();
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

        HandleKeyboardInput();
        if (IsOpen)
        {
            RefreshKeyboardHighlight();
        }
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
        ClearPopupSelection();
        ClearKeyboardHighlight();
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

    private void SelectFirstPageControl(SettingPageView selectedPage)
    {
        if (selectedPage == null || EventSystem.current == null)
        {
            return;
        }

        Selectable selectable = selectedPage.GetFirstSelectable();
        if (selectable == null)
        {
            return;
        }

        EventSystem.current.SetSelectedGameObject(selectable.gameObject);
    }

    private void HandleKeyboardInput()
    {
        Keyboard keyboard = Keyboard.current;
        if (keyboard == null || EventSystem.current == null)
        {
            return;
        }

        if (keyboard.escapeKey.wasPressedThisFrame)
        {
            CloseWithCancelSound();
            return;
        }

        if (TryGetNavigationDirection(keyboard, out Vector2 direction))
        {
            MoveSelection(direction);
        }

        if (keyboard.enterKey.wasPressedThisFrame || keyboard.numpadEnterKey.wasPressedThisFrame || keyboard.spaceKey.wasPressedThisFrame)
        {
            SubmitSelection();
        }
    }

    private bool TryGetNavigationDirection(Keyboard keyboard, out Vector2 direction)
    {
        if (keyboard.upArrowKey.wasPressedThisFrame || keyboard.wKey.wasPressedThisFrame)
        {
            direction = Vector2.up;
            return true;
        }

        if (keyboard.downArrowKey.wasPressedThisFrame || keyboard.sKey.wasPressedThisFrame)
        {
            direction = Vector2.down;
            return true;
        }

        if (keyboard.leftArrowKey.wasPressedThisFrame || keyboard.aKey.wasPressedThisFrame)
        {
            direction = Vector2.left;
            return true;
        }

        if (keyboard.rightArrowKey.wasPressedThisFrame || keyboard.dKey.wasPressedThisFrame)
        {
            direction = Vector2.right;
            return true;
        }

        direction = Vector2.zero;
        return false;
    }

    private void MoveSelection(Vector2 direction)
    {
        EventSystem eventSystem = EventSystem.current;
        if (eventSystem == null)
        {
            return;
        }

        GameObject selectedObject = eventSystem.currentSelectedGameObject;
        if (selectedObject == null || !selectedObject.transform.IsChildOf(transform))
        {
            SelectFirstPageControl(GetCurrentPage());
            return;
        }

        Selectable current = selectedObject.GetComponent<Selectable>();
        if (current == null)
        {
            return;
        }

        Selectable next = GetNextSelectable(current, direction);
        if (next == null || !next.gameObject.activeInHierarchy || !next.IsInteractable())
        {
            return;
        }

        eventSystem.SetSelectedGameObject(next.gameObject);
        PlayUiSound(selectSoundId);
    }

    private Selectable GetNextSelectable(Selectable current, Vector2 direction)
    {
        if (direction == Vector2.up)
        {
            return current.FindSelectableOnUp();
        }

        if (direction == Vector2.down)
        {
            return current.FindSelectableOnDown();
        }

        if (direction == Vector2.left)
        {
            return current.FindSelectableOnLeft();
        }

        if (direction == Vector2.right)
        {
            return current.FindSelectableOnRight();
        }

        return null;
    }

    private void SubmitSelection()
    {
        EventSystem eventSystem = EventSystem.current;
        GameObject selectedObject = eventSystem != null ? eventSystem.currentSelectedGameObject : null;
        if (selectedObject == null || !selectedObject.transform.IsChildOf(transform))
        {
            return;
        }

        Button button = selectedObject.GetComponent<Button>();
        if (button == null || !button.IsInteractable())
        {
            return;
        }

        button.onClick.Invoke();
    }

    private SettingPageView GetCurrentPage()
    {
        if (pages == null)
        {
            return null;
        }

        foreach (SettingPageView page in pages)
        {
            if (page != null && page.Category == currentCategory)
            {
                return page;
            }
        }

        return null;
    }

    private void RefreshKeyboardHighlight()
    {
        EventSystem eventSystem = EventSystem.current;
        GameObject selectedObject = eventSystem != null ? eventSystem.currentSelectedGameObject : null;
        if (selectedObject == currentKeyboardSelectedObject)
        {
            return;
        }

        ClearKeyboardHighlight();
        currentKeyboardSelectedObject = selectedObject;

        if (selectedObject == null || !selectedObject.transform.IsChildOf(transform))
        {
            return;
        }

        Graphic highlightGraphic = FindHighlightGraphic(selectedObject);
        if (highlightGraphic == null)
        {
            return;
        }

        SetOptionOutline(highlightGraphic);
    }

    public void HighlightOption(Component option)
    {
        ClearKeyboardHighlight();
        currentKeyboardSelectedObject = EventSystem.current != null
            ? EventSystem.current.currentSelectedGameObject : null;

        Transform optionRoot = option != null ? FindOptionRoot(option.transform) : null;
        if (optionRoot == null || !optionRoot.gameObject.activeInHierarchy)
        {
            return;
        }

        Graphic highlightGraphic = FindChildGraphic(optionRoot, "Background");
        if (highlightGraphic != null)
        {
            SetOptionOutline(highlightGraphic);
        }
    }

    private void SetOptionOutline(Graphic highlightGraphic)
    {
        Transform optionRoot = FindOptionRoot(highlightGraphic.transform);
        if (optionRoot != null && optionRoot.parent != null)
        {
            highlightedOptionRoot = optionRoot;
            highlightedOptionParent = optionRoot.parent;
            highlightedOptionSiblingIndex = optionRoot.GetSiblingIndex();
            optionRoot.SetAsLastSibling();
        }

        currentKeyboardOutline = GetOrCreateKeyboardOutline(highlightGraphic);
        currentKeyboardOutline.effectColor = keyboardHighlightColor;
        currentKeyboardOutline.effectDistance = keyboardHighlightDistance;
        currentKeyboardOutline.useGraphicAlpha = true;
        currentKeyboardOutline.enabled = true;
    }

    private void ClearKeyboardHighlight()
    {
        if (currentKeyboardOutline != null)
        {
            currentKeyboardOutline.enabled = false;
        }

        if (highlightedOptionRoot != null && highlightedOptionRoot.parent == highlightedOptionParent &&
            highlightedOptionSiblingIndex >= 0)
        {
            highlightedOptionRoot.SetSiblingIndex(highlightedOptionSiblingIndex);
        }

        highlightedOptionRoot = null;
        highlightedOptionParent = null;
        highlightedOptionSiblingIndex = -1;
        currentKeyboardOutline = null;
        currentKeyboardSelectedObject = null;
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

    private Outline GetOrCreateKeyboardOutline(Graphic graphic)
    {
        if (!keyboardOutlines.TryGetValue(graphic, out Outline outline) || outline == null)
        {
            outline = graphic.GetComponent<UnityEngine.UI.Outline>();
            if (outline == null)
            {
                outline = graphic.gameObject.AddComponent<UnityEngine.UI.Outline>();
            }
            outline.enabled = false;
            keyboardOutlines[graphic] = outline;
        }

        return outline;
    }

    private Graphic FindHighlightGraphic(GameObject selectedObject)
    {
        if (!selectedObject.activeInHierarchy)
        {
            return null;
        }

        Selectable selectable = selectedObject.GetComponent<Selectable>();
        if (selectable == null || !selectable.IsInteractable())
        {
            return null;
        }

        Transform optionRoot = FindOptionRoot(selectedObject.transform);
        return optionRoot != null ? FindChildGraphic(optionRoot, "Background") : null;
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
        ClearPopupSelection();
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
