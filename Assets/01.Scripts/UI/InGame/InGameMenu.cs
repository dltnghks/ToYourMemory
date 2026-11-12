using System;
using DG.Tweening;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

public enum InGameMenuSection
{
    None,
    ProgressMap,
    Album,
    Inventory,
    Settings,
}

[DisallowMultipleComponent]
public sealed class InGameMenu : UIBase
{
    [Header("Chapter")]
    [SerializeField] private GameObject chapterHeader;
    [SerializeField] private TMP_Text chapterNameText;
    [SerializeField] private HintChecklist hintChecklist;

    [Header("Menu")]
    [SerializeField] private UnityEngine.UI.Button menuIconButton;
    [SerializeField] private UnityEngine.UI.RawImage menuString;
    [SerializeField] private Button progressMapButton;
    [SerializeField] private Button albumButton;
    [SerializeField] private Button inventoryButton;
    [SerializeField] private Button settingButton;
    [SerializeField] private Button exitButton;
    [SerializeField] private UIHoverTooltip menuTooltip;
    [Tooltip("Menu objects controlled by SetControlsVisible. Exclude the chapter header.")]
    [SerializeField] private GameObject[] controlsObjects = new GameObject[0];

    [Header("State Visuals")]
    [SerializeField] private UIButtonStateVisual progressMapVisual;
    [SerializeField] private UIButtonStateVisual albumVisual;
    [SerializeField] private UIButtonStateVisual inventoryVisual;
    [SerializeField] private UIButtonStateVisual settingVisual;

    [Header("Menu Animation")]
    [SerializeField, Min(1f)] private float buttonSlideSpeed = 1200f;
    [SerializeField, Min(0f)] private float collapsedStringHeight = 160f;

    private Action openProgressMap;
    private Action openAlbum;
    private Action openInventory;
    private Action openSettings;
    private Action exitGame;
    private RectTransform[] menuButtonRects;
    private CanvasGroup[] menuButtonGroups;
    private Vector2[] expandedButtonPositions;
    private Vector2 collapsedButtonPosition;
    private Rect expandedStringUv;
    private float expandedStringHeight;
    private Sequence menuSequence;
    private bool isExpanded;
    private ChapterId hintChapterId;
    private SettingsManager settingsManager;
    private bool controlsVisible = true;

    protected override void Awake()
    {
        hintChecklist = hintChecklist != null ? hintChecklist : GetComponentInChildren<HintChecklist>(true);
        hintChecklist?.InitializeProgressTracking();
        CacheMenuAnimation();
        SetMenuExpandedImmediately(false);
        base.Awake();
        BindButtons();
    }

    private void OnEnable()
    {
        BindButtons();
        BindSettings();
        RefreshControlsObjects();
        RefreshHintVisibility();
    }

    private void Start()
    {
        BindSettings();
        RefreshHintVisibility();
    }

    private void OnDisable()
    {
        UnbindSettings();
        StopMenuAnimation();
        SetMenuExpandedImmediately(false);
    }

    protected override void OnHide()
    {
        menuTooltip?.Hide();
    }

    private void OnDestroy()
    {
        // A checklist hidden before its first activation might not receive OnDestroy.
        hintChecklist?.DisposeProgressTracking();
    }

    public void Configure(
        Action progressMapAction,
        Action albumAction,
        Action inventoryAction,
        Action settingAction,
        Action exitAction)
    {
        openProgressMap = progressMapAction;
        openAlbum = albumAction;
        openInventory = inventoryAction;
        openSettings = settingAction;
        exitGame = exitAction;
        BindButtons();
    }

    public void SetChapterTitle(string title)
    {
        bool shouldShow = !string.IsNullOrWhiteSpace(title);

        if (chapterHeader != null)
        {
            chapterHeader.SetActive(shouldShow);
        }

        if (chapterNameText != null)
        {
            chapterNameText.text = shouldShow ? title : string.Empty;
        }
    }

    public void SetSelectedSection(InGameMenuSection section)
    {
        SetSelected(progressMapVisual, section == InGameMenuSection.ProgressMap);
        SetSelected(albumVisual, section == InGameMenuSection.Album);
        SetSelected(inventoryVisual, section == InGameMenuSection.Inventory);
        SetSelected(settingVisual, section == InGameMenuSection.Settings);
    }

    public void SetHintChapter(ChapterId chapterId)
    {
        hintChapterId = chapterId;
        RefreshHintVisibility();
    }

    public void SetHintInteractable(bool interactable)
    {
        hintChecklist?.SetInteractable(interactable);
    }

    public void SetControlsVisible(bool visible)
    {
        controlsVisible = visible;
        RefreshControlsObjects();
        RefreshHintVisibility();
    }

    private void RefreshControlsObjects()
    {
        if (!controlsVisible)
        {
            StopMenuAnimation();
            SetMenuExpandedImmediately(false);
            menuTooltip?.Hide();
        }

        foreach (GameObject target in controlsObjects)
        {
            if (target != null && target != chapterHeader && target != gameObject &&
                !transform.IsChildOf(target.transform) &&
                (hintChecklist == null || target != hintChecklist.gameObject))
            {
                target.SetActive(controlsVisible);
            }
        }
    }

    private void BindSettings()
    {
        SettingsManager currentManager = GameServices.Settings;
        if (settingsManager == currentManager)
        {
            return;
        }

        UnbindSettings();
        settingsManager = currentManager;
        if (settingsManager != null)
        {
            settingsManager.SettingsApplied += RefreshHintVisibility;
            settingsManager.SettingsPreviewed += RefreshHintVisibility;
        }
    }

    private void UnbindSettings()
    {
        if (settingsManager != null)
        {
            settingsManager.SettingsApplied -= RefreshHintVisibility;
            settingsManager.SettingsPreviewed -= RefreshHintVisibility;
        }
        settingsManager = null;
    }

    private void RefreshHintVisibility()
    {
        bool showHint = settingsManager == null || settingsManager.Runtime.Game.AutoHint;
        hintChecklist?.ConfigureChapter(hintChapterId, showHint);
    }

    public void SetButtonSounds(SoundId confirmSoundId, SoundId cancelSoundId)
    {
        UIButtonSound.Configure(menuIconButton, confirmSoundId);
        UIButtonSound.Configure(progressMapButton, confirmSoundId);
        UIButtonSound.Configure(albumButton, confirmSoundId);
        UIButtonSound.Configure(inventoryButton, confirmSoundId);
        UIButtonSound.Configure(settingButton, confirmSoundId);
        UIButtonSound.Configure(exitButton, cancelSoundId);
    }

    private void BindButtons()
    {
        BindButton(menuIconButton, ToggleMenu);
        BindButton(progressMapButton, OpenProgressMap);
        BindButton(albumButton, OpenAlbum);
        BindButton(inventoryButton, OpenInventory);
        BindButton(settingButton, OpenSettings);
        BindButton(exitButton, ExitGame);
    }

    private void BindButton(Button button, UnityEngine.Events.UnityAction action)
    {
        if (button == null)
        {
            return;
        }

        button.onClick.RemoveListener(action);
        button.onClick.AddListener(action);
    }

    private void SetSelected(UIButtonStateVisual visual, bool selected)
    {
        if (visual != null)
        {
            visual.SetSelected(selected);
        }
    }

    private void CacheMenuAnimation()
    {
        Button[] buttons = { progressMapButton, albumButton, inventoryButton, settingButton, exitButton };
        menuButtonRects = new RectTransform[buttons.Length];
        menuButtonGroups = new CanvasGroup[buttons.Length];
        expandedButtonPositions = new Vector2[buttons.Length];

        for (int i = 0; i < buttons.Length; i++)
        {
            if (buttons[i] == null)
            {
                continue;
            }

            menuButtonRects[i] = buttons[i].GetComponent<RectTransform>();
            menuButtonGroups[i] = buttons[i].GetComponent<CanvasGroup>();
            expandedButtonPositions[i] = menuButtonRects[i].anchoredPosition;
        }

        if (menuIconButton != null && menuButtonRects[0] != null)
        {
            RectTransform buttonParent = menuButtonRects[0].parent as RectTransform;
            if (buttonParent != null)
            {
                Vector3 iconPosition = buttonParent.InverseTransformPoint(menuIconButton.transform.position);
                collapsedButtonPosition = new Vector2(expandedButtonPositions[0].x, iconPosition.y);
            }
        }

        if (menuString != null)
        {
            expandedStringHeight = menuString.rectTransform.sizeDelta.y;
            expandedStringUv = menuString.uvRect;
        }
    }

    private void ToggleMenu()
    {
        PlayMenuAnimation(!isExpanded);
    }

    private void PlayMenuAnimation(bool expand)
    {
        bool isReversing = menuSequence != null;
        StopMenuAnimation();
        isExpanded = expand;
        SetButtonInputState(true, false);

        float speed = Mathf.Max(1f, buttonSlideSpeed);
        float lastDistance = collapsedButtonPosition.y - expandedButtonPositions[menuButtonRects.Length - 1].y;
        Sequence sequence = DOTween.Sequence()
            .SetUpdate(true)
            .SetLink(gameObject, LinkBehaviour.KillOnDisable);

        for (int i = 0; i < menuButtonRects.Length; i++)
        {
            RectTransform buttonRect = menuButtonRects[i];
            if (buttonRect == null)
            {
                continue;
            }

            float distance = collapsedButtonPosition.y - expandedButtonPositions[i].y;
            float delay = expand
                ? (i == 0 ? 0f : (collapsedButtonPosition.y - expandedButtonPositions[i - 1].y) / speed)
                : (lastDistance - distance) / speed;
            Vector2 target = expand
                ? expandedButtonPositions[i]
                : new Vector2(expandedButtonPositions[i].x, collapsedButtonPosition.y);
            float duration = Mathf.Abs(buttonRect.anchoredPosition.y - target.y) / speed;
            sequence.Insert(isReversing ? 0f : Mathf.Max(0f, delay),
                buttonRect.DOAnchorPos(target, duration).SetEase(Ease.Linear));
        }

        sequence.OnUpdate(UpdateMenuStringFromButtons);

        sequence.OnComplete(() =>
        {
            menuSequence = null;
            UpdateMenuStringFromButtons();
            SetButtonInputState(expand, expand);
        });
        menuSequence = sequence;
    }

    private void SetMenuExpandedImmediately(bool expand)
    {
        isExpanded = expand;

        if (menuButtonRects == null)
        {
            return;
        }

        for (int i = 0; i < menuButtonRects.Length; i++)
        {
            if (menuButtonRects[i] != null)
            {
                menuButtonRects[i].anchoredPosition = expand
                    ? expandedButtonPositions[i]
                    : new Vector2(expandedButtonPositions[i].x, collapsedButtonPosition.y);
            }

            if (menuButtonGroups[i] != null)
            {
                menuButtonGroups[i].alpha = 1f;
            }
        }

        SetButtonInputState(expand, expand);
        UpdateMenuStringFromButtons();
    }

    private void SetButtonInputState(bool interactable, bool blocksRaycasts)
    {
        if (!interactable || !blocksRaycasts)
        {
            menuTooltip?.Hide();
        }

        for (int i = 0; i < menuButtonGroups.Length; i++)
        {
            CanvasGroup group = menuButtonGroups[i];
            if (group == null)
            {
                continue;
            }

            group.interactable = interactable;
            group.blocksRaycasts = blocksRaycasts;
        }
    }

    private void UpdateMenuStringFromButtons()
    {
        if (menuString == null || menuButtonRects == null || menuButtonRects.Length == 0)
        {
            return;
        }

        float furthestButtonY = collapsedButtonPosition.y;
        for (int i = 0; i < menuButtonRects.Length; i++)
        {
            if (menuButtonRects[i] != null)
            {
                furthestButtonY = Mathf.Min(furthestButtonY, menuButtonRects[i].anchoredPosition.y);
            }
        }

        float lastButtonY = expandedButtonPositions[menuButtonRects.Length - 1].y;
        float progress = Mathf.InverseLerp(collapsedButtonPosition.y, lastButtonY, furthestButtonY);
        float minimumHeight = Mathf.Min(collapsedStringHeight, expandedStringHeight);
        SetMenuStringHeight(Mathf.Lerp(minimumHeight, expandedStringHeight, progress));
    }

    private void SetMenuStringHeight(float height)
    {
        if (menuString == null || expandedStringHeight <= 0f)
        {
            return;
        }

        RectTransform stringRect = menuString.rectTransform;
        stringRect.sizeDelta = new Vector2(stringRect.sizeDelta.x, height);
        float fraction = height / expandedStringHeight;
        menuString.uvRect = new Rect(
            expandedStringUv.x,
            expandedStringUv.y + expandedStringUv.height * (1f - fraction),
            expandedStringUv.width,
            expandedStringUv.height * fraction);
    }

    private void StopMenuAnimation()
    {
        if (menuSequence == null)
        {
            return;
        }

        menuSequence.Kill();
        menuSequence = null;
    }

    private void OpenProgressMap()
    {
        openProgressMap?.Invoke();
    }

    private void OpenAlbum()
    {
        openAlbum?.Invoke();
    }

    private void OpenInventory()
    {
        openInventory?.Invoke();
    }

    private void OpenSettings()
    {
        openSettings?.Invoke();
    }

    private void ExitGame()
    {
        exitGame?.Invoke();
    }
}
