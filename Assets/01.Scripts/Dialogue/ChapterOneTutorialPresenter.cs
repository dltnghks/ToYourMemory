using System;
using System.Collections;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

[DisallowMultipleComponent]
public sealed class ChapterOneTutorialPresenter : MonoBehaviour, IDialogueEffectReceiver
{
    private const string TutorialResourcesPath = "Data/Tutorials/CH01";
    private const float PopupDropDurationSeconds = 0.45f;
    private const float PopupTopOffset = 72f;
    private const float PopupTopPadding = 32f;

    [SerializeField] private TMP_FontAsset fontAsset;

    private TutorialDefinition[] tutorialDefinitions;
    private GameObject overlay;
    private RectTransform tutorialPanel;
    private CanvasGroup tutorialPanelCanvasGroup;
    private Vector2 tutorialPanelRestPosition;
    private Coroutine popupAnimation;
    private TextMeshProUGUI titleText;
    private TextMeshProUGUI bodyText;
    private TextMeshProUGUI confirmText;
    private Button confirmButton;
    private TutorialPopupView activePopup;
    private GameState stateBeforePause;
    private bool pausedGame;
    private Action tutorialClosedCallback;

    public void Execute(DialogueEffectContext context)
    {
        if (context.Event == null || context.Event.EventType != DialogueEventType.ShowTutorial)
        {
            return;
        }

        ShowTutorial(context.Event.EventId);
    }

    private void OnDestroy()
    {
        StopPopupAnimation();
        RestoreGameState();
        tutorialClosedCallback = null;

        if (overlay != null)
        {
            Destroy(overlay);
        }
    }

    public bool ShowTutorial(string eventId, Action onClosed = null)
    {
        TutorialDefinition definition = FindTutorial(eventId);
        if (definition == null)
        {
            Debug.LogWarning("[ChapterOneTutorialPresenter] Tutorial definition was not found for event: " + eventId, this);
            return false;
        }

        return ShowTutorial(definition, onClosed);
    }

    public bool ShowTutorial(TutorialDefinition definition, Action onClosed = null)
    {
        if (definition == null)
        {
            Debug.LogWarning("[ChapterOneTutorialPresenter] Tutorial definition is missing.", this);
            return false;
        }

        if (!EnsureOverlay())
        {
            return false;
        }

        bool hasCustomPrefab = definition.PopupPrefab != null;
        if (!hasCustomPrefab && !EnsureLegacyPopup())
        {
            return false;
        }

        StopPopupAnimation();
        if (activePopup != null)
        {
            Destroy(activePopup.gameObject);
            activePopup = null;
        }

        tutorialClosedCallback = onClosed;
        PauseGameIfNeeded();
        overlay.SetActive(true);
        overlay.transform.SetAsLastSibling();

        if (tutorialPanel != null)
        {
            tutorialPanel.gameObject.SetActive(!hasCustomPrefab);
        }

        if (hasCustomPrefab)
        {
            activePopup = Instantiate(definition.PopupPrefab, overlay.transform, false);
            activePopup.transform.SetAsLastSibling();
            activePopup.Present(CloseTutorial);
            return true;
        }

        titleText.text = definition.Title;
        bodyText.text = definition.Body;
        confirmText.text = string.IsNullOrWhiteSpace(definition.ConfirmLabel) ? "확인" : definition.ConfirmLabel;
        PlayPopupEntry();
        return true;
    }

    private TutorialDefinition FindTutorial(string tutorialId)
    {
        if (tutorialDefinitions == null || tutorialDefinitions.Length == 0)
        {
            tutorialDefinitions = Resources.LoadAll<TutorialDefinition>(TutorialResourcesPath);
        }

        if (tutorialDefinitions == null)
        {
            return null;
        }

        for (int i = 0; i < tutorialDefinitions.Length; i++)
        {
            TutorialDefinition definition = tutorialDefinitions[i];
            if (definition != null && string.Equals(definition.TutorialId, tutorialId, StringComparison.Ordinal))
            {
                return definition;
            }
        }

        return null;
    }

    private bool EnsureOverlay()
    {
        if (overlay != null)
        {
            return true;
        }

        UIManager uiManager = GameServices.UI;
        if (uiManager == null || uiManager.OverlayRoot == null)
        {
            Debug.LogWarning("[ChapterOneTutorialPresenter] UIManager overlay root is unavailable.", this);
            return false;
        }

        overlay = new GameObject("ChapterOneTutorialOverlay", typeof(RectTransform), typeof(CanvasGroup), typeof(Image));
        RectTransform overlayRect = (RectTransform)overlay.transform;
        overlayRect.SetParent(uiManager.OverlayRoot, false);
        overlayRect.anchorMin = Vector2.zero;
        overlayRect.anchorMax = Vector2.one;
        overlayRect.offsetMin = Vector2.zero;
        overlayRect.offsetMax = Vector2.zero;

        Image dimmer = overlay.GetComponent<Image>();
        dimmer.color = Color.clear;
        dimmer.raycastTarget = true;

        CanvasGroup canvasGroup = overlay.GetComponent<CanvasGroup>();
        canvasGroup.interactable = true;
        canvasGroup.blocksRaycasts = true;

        overlay.SetActive(false);
        return true;
    }

    private bool EnsureLegacyPopup()
    {
        if (tutorialPanel != null)
        {
            return true;
        }

        if (overlay == null)
        {
            return false;
        }

        GameObject panel = new GameObject("Panel", typeof(RectTransform), typeof(CanvasGroup), typeof(Image));
        RectTransform panelRect = (RectTransform)panel.transform;
        panelRect.SetParent(overlay.transform, false);
        panelRect.anchorMin = new Vector2(0.5f, 1f);
        panelRect.anchorMax = new Vector2(0.5f, 1f);
        panelRect.pivot = new Vector2(0.5f, 1f);
        panelRect.sizeDelta = new Vector2(760f, 430f);

        tutorialPanel = panelRect;
        tutorialPanelRestPosition = new Vector2(0f, -PopupTopOffset);
        panelRect.anchoredPosition = tutorialPanelRestPosition;
        tutorialPanelCanvasGroup = panel.GetComponent<CanvasGroup>();
        tutorialPanelCanvasGroup.alpha = 1f;
        tutorialPanelCanvasGroup.interactable = true;
        tutorialPanelCanvasGroup.blocksRaycasts = true;

        Image panelImage = panel.GetComponent<Image>();
        panelImage.color = new Color32(244, 237, 220, 255);
        panelImage.raycastTarget = true;

        titleText = CreateText(
            "Title",
            panel.transform,
            new Vector2(0.08f, 0.72f),
            new Vector2(0.92f, 0.92f),
            42f,
            FontStyles.Bold,
            TextAlignmentOptions.Center);

        bodyText = CreateText(
            "Instructions",
            panel.transform,
            new Vector2(0.1f, 0.28f),
            new Vector2(0.9f, 0.72f),
            30f,
            FontStyles.Normal,
            TextAlignmentOptions.Center);

        CreateConfirmButton(panel.transform);
        panel.SetActive(false);
        return true;
    }

    private void PlayPopupEntry()
    {
        StopPopupAnimation();

        if (tutorialPanel == null || tutorialPanelCanvasGroup == null)
        {
            if (confirmButton != null)
            {
                confirmButton.Select();
            }

            return;
        }

        float startY = tutorialPanel.rect.height + PopupTopPadding;
        Vector2 startPosition = tutorialPanelRestPosition + Vector2.up * startY;

        tutorialPanel.anchoredPosition = startPosition;
        tutorialPanelCanvasGroup.alpha = 0f;
        tutorialPanelCanvasGroup.interactable = false;
        tutorialPanelCanvasGroup.blocksRaycasts = false;
        popupAnimation = StartCoroutine(AnimatePopupEntry(startPosition, tutorialPanelRestPosition));
    }

    private IEnumerator AnimatePopupEntry(Vector2 startPosition, Vector2 targetPosition)
    {
        float elapsed = 0f;
        while (elapsed < PopupDropDurationSeconds)
        {
            elapsed += Time.unscaledDeltaTime;
            float progress = Mathf.Clamp01(elapsed / PopupDropDurationSeconds);
            float easedProgress = 1f - Mathf.Pow(1f - progress, 3f);

            tutorialPanel.anchoredPosition = Vector2.LerpUnclamped(startPosition, targetPosition, easedProgress);
            tutorialPanelCanvasGroup.alpha = easedProgress;
            yield return null;
        }

        tutorialPanel.anchoredPosition = targetPosition;
        tutorialPanelCanvasGroup.alpha = 1f;
        tutorialPanelCanvasGroup.interactable = true;
        tutorialPanelCanvasGroup.blocksRaycasts = true;
        popupAnimation = null;

        if (confirmButton != null)
        {
            confirmButton.Select();
        }
    }

    private void StopPopupAnimation()
    {
        if (popupAnimation == null)
        {
            return;
        }

        StopCoroutine(popupAnimation);
        popupAnimation = null;
    }

    private TextMeshProUGUI CreateText(
        string objectName,
        Transform parent,
        Vector2 anchorMin,
        Vector2 anchorMax,
        float size,
        FontStyles style,
        TextAlignmentOptions alignment)
    {
        GameObject textObject = new GameObject(objectName, typeof(RectTransform), typeof(TextMeshProUGUI));
        RectTransform rect = (RectTransform)textObject.transform;
        rect.SetParent(parent, false);
        rect.anchorMin = anchorMin;
        rect.anchorMax = anchorMax;
        rect.offsetMin = Vector2.zero;
        rect.offsetMax = Vector2.zero;

        TextMeshProUGUI text = textObject.GetComponent<TextMeshProUGUI>();
        text.font = fontAsset != null ? fontAsset : TMP_Settings.defaultFontAsset;
        text.fontSize = size;
        text.fontStyle = style;
        text.alignment = alignment;
        text.color = new Color32(54, 49, 42, 255);
        text.raycastTarget = false;
        text.enableWordWrapping = true;
        return text;
    }

    private void CreateConfirmButton(Transform parent)
    {
        GameObject buttonObject = new GameObject("ConfirmButton", typeof(RectTransform), typeof(Image), typeof(Button));
        RectTransform buttonRect = (RectTransform)buttonObject.transform;
        buttonRect.SetParent(parent, false);
        buttonRect.anchorMin = new Vector2(0.5f, 0f);
        buttonRect.anchorMax = new Vector2(0.5f, 0f);
        buttonRect.pivot = new Vector2(0.5f, 0f);
        buttonRect.sizeDelta = new Vector2(220f, 62f);
        buttonRect.anchoredPosition = new Vector2(0f, 34f);

        Image buttonImage = buttonObject.GetComponent<Image>();
        buttonImage.color = new Color32(82, 91, 67, 255);

        confirmButton = buttonObject.GetComponent<Button>();
        confirmButton.targetGraphic = buttonImage;
        confirmButton.onClick.AddListener(CloseTutorial);
        ColorBlock colors = confirmButton.colors;
        colors.normalColor = new Color32(82, 91, 67, 255);
        colors.highlightedColor = new Color32(105, 116, 84, 255);
        colors.pressedColor = new Color32(57, 66, 47, 255);
        colors.selectedColor = new Color32(105, 116, 84, 255);
        confirmButton.colors = colors;

        confirmText = CreateText(
            "Label",
            buttonObject.transform,
            Vector2.zero,
            Vector2.one,
            26f,
            FontStyles.Bold,
            TextAlignmentOptions.Center);
        confirmText.color = Color.white;
    }

    private void PauseGameIfNeeded()
    {
        if (pausedGame)
        {
            return;
        }

        GameManager gameManager = GameServices.Manager;
        if (gameManager == null ||
            (gameManager.CurrentState != GameState.Playing && gameManager.CurrentState != GameState.Puzzle))
        {
            return;
        }

        stateBeforePause = gameManager.CurrentState;
        pausedGame = true;
        gameManager.SetState(GameState.Paused);
    }

    private void CloseTutorial()
    {
        StopPopupAnimation();

        if (activePopup != null)
        {
            Destroy(activePopup.gameObject);
            activePopup = null;
        }

        if (overlay != null)
        {
            overlay.SetActive(false);
        }

        if (tutorialPanel != null)
        {
            tutorialPanel.gameObject.SetActive(false);
        }

        RestoreGameState();

        Action closed = tutorialClosedCallback;
        tutorialClosedCallback = null;
        closed?.Invoke();
    }

    private void RestoreGameState()
    {
        if (!pausedGame)
        {
            return;
        }

        GameManager gameManager = GameServices.Manager;
        if (gameManager != null && gameManager.CurrentState == GameState.Paused)
        {
            gameManager.SetState(stateBeforePause);
        }

        pausedGame = false;
    }
}
