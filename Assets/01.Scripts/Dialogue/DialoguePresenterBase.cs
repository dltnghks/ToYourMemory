using System;
using System.Globalization;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

[RequireComponent(typeof(RectTransform))]
[RequireComponent(typeof(CanvasGroup))]
[RequireComponent(typeof(UIPresentation))]
public abstract class DialoguePresenterBase : MonoBehaviour
{
    private const float SlowCharactersPerSecond = 28f;
    private const float NormalCharactersPerSecond = 52f;
    private const float FastCharactersPerSecond = 88f;
    private const float TypewriterSoundGraceSeconds = 0.06f;

    [SerializeField] private RectTransform root;
    [SerializeField] private CanvasGroup canvasGroup;
    [SerializeField] private TMP_Text speakerText;
    [SerializeField] private TMP_Text dialogueText;
    [SerializeField] private Button advanceButton;
    [SerializeField] private UIPresentation presentation;
    [SerializeField] private DialoguePortraitView portraitView;

    private readonly DialogueTypewriter typewriter = new DialogueTypewriter();
    private GameObject presenterObject;
    private bool isVisible;
    private float defaultDialogueFontSize;
    private float defaultSpeakerFontSize;
    private FontSizeLevel appliedFontSize = (FontSizeLevel)(-1);
    private IDisposable typewriterSound;
    private float typewriterSoundStopTime;

    public bool IsVisible => isVisible;
    public bool IsTyping => typewriter.IsRevealing;

    protected RectTransform Root => root;
    protected DialoguePortraitView PortraitView => portraitView;

    protected virtual void Awake()
    {
        EnsureView();
        HideImmediately();
    }

    protected virtual void Update()
    {
        ApplyFontSize();
        UpdateTypewriter();
    }

    protected virtual void OnDisable()
    {
        StopTypewriterSound();
    }

    protected virtual void OnDestroy()
    {
        StopTypewriterSound();
    }

    public void ShowLine(DialogueLineDefinition line, string text, string displayName = null, Sprite portrait = null)
    {
        StopTypewriterSound();
        EnsureView();
        if (line == null || dialogueText == null || canvasGroup == null || presenterObject == null)
        {
            return;
        }

        bool wasVisible = isVisible;
        isVisible = true;
        presenterObject.SetActive(true);
        presenterObject.transform.SetAsLastSibling();
        canvasGroup.blocksRaycasts = true;
        canvasGroup.interactable = true;

        if (speakerText != null)
        {
            speakerText.text = !string.IsNullOrWhiteSpace(displayName)
                ? displayName
                : !string.IsNullOrWhiteSpace(line.Name) ? line.Name : line.SpeakerId;
        }

        ShowPortrait(line, portrait);

        OnBeforeShowLine(line);
        UpdateEmotionIndicators(line.Emotion);
        ApplyFontSize();
        dialogueText.richText = true;
        dialogueText.text = DialogueTextFormatter.WrapWords(text);
        dialogueText.ForceMeshUpdate();
        typewriter.Begin(dialogueText.textInfo.characterCount);
        ApplyVisibleCharacterCount();

        if (!wasVisible)
        {
            if (presentation != null)
            {
                presentation.PlayEnter(canvasGroup, null);
            }
            else
            {
                canvasGroup.alpha = 1f;
            }
        }
        else
        {
            canvasGroup.alpha = 1f;
        }
    }

    public bool TryCompleteCurrentLine()
    {
        if (!typewriter.IsRevealing)
        {
            return false;
        }

        typewriter.Complete();
        StopTypewriterSound();
        ApplyVisibleCharacterCount();
        return true;
    }

    public void SetTemporarilyHidden(bool hidden)
    {
        EnsureView();
        if (!isVisible || canvasGroup == null || presenterObject == null)
        {
            return;
        }

        if (hidden)
        {
            StopTypewriterSound();
            presentation?.Stop();
            presentation?.RestoreRestingPose();
            canvasGroup.blocksRaycasts = false;
            canvasGroup.interactable = false;
            presenterObject.SetActive(false);
            return;
        }

        presenterObject.SetActive(true);
        canvasGroup.alpha = 1f;
        canvasGroup.blocksRaycasts = true;
        canvasGroup.interactable = true;
    }

    public void Hide()
    {
        StopTypewriterSound();
        EnsureView();
        if (canvasGroup == null || presenterObject == null)
        {
            return;
        }

        isVisible = false;
        typewriter.Complete();
        canvasGroup.blocksRaycasts = false;
        canvasGroup.interactable = false;

        if (!presenterObject.activeSelf)
        {
            return;
        }

        if (presentation != null)
        {
            presentation.PlayExit(canvasGroup, DeactivatePresenterObject);
            return;
        }

        canvasGroup.alpha = 0f;
        DeactivatePresenterObject();
    }

    protected virtual void OnBeforeShowLine(DialogueLineDefinition line)
    {
    }

    protected virtual void ShowPortrait(DialogueLineDefinition line, Sprite portrait)
    {
        portraitView?.ShowPortrait(portrait);
    }

    private void UpdateEmotionIndicators(string emotion)
    {
        Transform questionIndicator = FindChildByName(root, "EmotionQuestionBubble");
        Transform exclamationIndicator = FindChildByName(root, "EmotionExclamationBubble");
        bool showQuestion = string.Equals(emotion?.Trim(), "confused", StringComparison.OrdinalIgnoreCase);
        bool showExclamation = string.Equals(emotion?.Trim(), "angry", StringComparison.OrdinalIgnoreCase);

        if (questionIndicator != null)
        {
            questionIndicator.gameObject.SetActive(showQuestion);
        }

        if (exclamationIndicator != null)
        {
            exclamationIndicator.gameObject.SetActive(showExclamation);
        }
    }

    private void UpdateTypewriter()
    {
        if (!isVisible || dialogueText == null)
        {
            StopTypewriterSound();
            return;
        }

        if (!typewriter.IsRevealing)
        {
            StopTypewriterSound();
            return;
        }

        int previousCharacterCount = typewriter.VisibleCharacterCount;
        typewriter.Tick(Time.unscaledDeltaTime, GetCharactersPerSecond());
        ApplyVisibleCharacterCount();
        PlayTypewriterSound(previousCharacterCount);
    }

    private void PlayTypewriterSound(int previousCharacterCount)
    {
        if (!HasTypedTextCharacters(previousCharacterCount))
        {
            if (Time.unscaledTime >= typewriterSoundStopTime)
            {
                StopTypewriterSound();
            }

            return;
        }

        typewriterSoundStopTime = Time.unscaledTime + TypewriterSoundGraceSeconds;
        if (typewriterSound == null)
        {
            typewriterSound = GameServices.Audio?.PlayLoop(SoundId.UiDialogueText);
        }
    }

    private void StopTypewriterSound()
    {
        typewriterSound?.Dispose();
        typewriterSound = null;
        typewriterSoundStopTime = 0f;
    }

    private bool HasTypedTextCharacters(int previousCharacterCount)
    {
        TMP_TextInfo textInfo = dialogueText.textInfo;
        int visibleCharacterCount = Mathf.Min(typewriter.VisibleCharacterCount, textInfo.characterCount);
        for (int i = previousCharacterCount; i < visibleCharacterCount; i++)
        {
            TMP_CharacterInfo characterInfo = textInfo.characterInfo[i];
            // TMP mesh visibility still describes the previous reveal count during Update.
            if (characterInfo.elementType == TMP_TextElementType.Character &&
                !char.IsWhiteSpace(characterInfo.character) && !char.IsControl(characterInfo.character) &&
                char.GetUnicodeCategory(characterInfo.character) != UnicodeCategory.Format)
            {
                return true;
            }
        }

        return false;
    }

    private float GetCharactersPerSecond()
    {
        SettingsManager settingsManager = GameServices.Settings;
        DialogueSpeed speed = settingsManager != null
            ? settingsManager.Current.Game.DialogueSpeed
            : DialogueSpeed.Normal;

        switch (speed)
        {
            case DialogueSpeed.Slow:
                return SlowCharactersPerSecond;
            case DialogueSpeed.Fast:
                return FastCharactersPerSecond;
            default:
                return NormalCharactersPerSecond;
        }
    }

    private void ApplyFontSize()
    {
        SettingsManager settings = GameServices.Settings;
        FontSizeLevel level = settings != null ? settings.Current.Accessibility.FontSize : FontSizeLevel.Normal;
        if (dialogueText == null || level == appliedFontSize)
        {
            return;
        }

        appliedFontSize = level;
        float scale = level == FontSizeLevel.Small ? 0.85f : level == FontSizeLevel.Large ? 1.2f : 1f;
        dialogueText.enableAutoSizing = false;
        dialogueText.fontSize = defaultDialogueFontSize * scale;
        if (speakerText != null)
        {
            speakerText.enableAutoSizing = false;
            speakerText.fontSize = defaultSpeakerFontSize * scale;
        }
    }

    private void ApplyVisibleCharacterCount()
    {
        if (dialogueText != null)
        {
            dialogueText.maxVisibleCharacters = typewriter.VisibleCharacterCount;
        }
    }

    private void EnsureView()
    {
        if (presenterObject != null)
        {
            return;
        }

        root = root != null ? root : GetComponent<RectTransform>();
        if (root == null)
        {
            Debug.LogError("Dialogue UI root is missing.", this);
            return;
        }

        presenterObject = root.gameObject;
        canvasGroup = canvasGroup != null ? canvasGroup : root.GetComponent<CanvasGroup>();
        if (canvasGroup == null)
        {
            canvasGroup = root.gameObject.AddComponent<CanvasGroup>();
        }

        presentation = presentation != null ? presentation : root.GetComponent<UIPresentation>();
        speakerText = speakerText != null ? speakerText : FindText("SpeakerNameText", "SpeakerNameText ");
        dialogueText = dialogueText != null ? dialogueText : FindText("DialogueText");
        defaultDialogueFontSize = dialogueText != null ? dialogueText.fontSize : 0f;
        defaultSpeakerFontSize = speakerText != null ? speakerText.fontSize : 0f;

        if (advanceButton == null)
        {
            Transform panel = root.Find("Panel");
            if (panel != null)
            {
                advanceButton = panel.GetComponent<Button>();
                if (advanceButton == null)
                {
                    advanceButton = panel.gameObject.AddComponent<Button>();
                }

                Image background = panel.GetComponent<Image>();
                if (background != null)
                {
                    advanceButton.targetGraphic = background;
                }
            }
        }

        if (advanceButton != null)
        {
            UIButtonSound.Configure(advanceButton, SoundId.None);
            advanceButton.onClick.RemoveListener(HandleAdvanceClicked);
            advanceButton.onClick.AddListener(HandleAdvanceClicked);
        }
    }

    private void HideImmediately()
    {
        if (canvasGroup == null || presenterObject == null)
        {
            return;
        }

        isVisible = false;
        typewriter.Complete();
        canvasGroup.alpha = 0f;
        canvasGroup.blocksRaycasts = false;
        canvasGroup.interactable = false;

        if (presentation != null)
        {
            presentation.Stop();
            presentation.RestoreRestingPose();
        }

        presenterObject.SetActive(false);
    }

    private TMP_Text FindText(params string[] objectNames)
    {
        for (int i = 0; i < objectNames.Length; i++)
        {
            Transform child = FindChildByName(root, objectNames[i]);
            if (child != null && child.TryGetComponent(out TMP_Text text))
            {
                return text;
            }
        }

        return null;
    }

    private static Transform FindChildByName(Transform parent, string objectName)
    {
        if (parent == null)
        {
            return null;
        }

        if (parent.name == objectName)
        {
            return parent;
        }

        for (int i = 0; i < parent.childCount; i++)
        {
            Transform child = FindChildByName(parent.GetChild(i), objectName);
            if (child != null)
            {
                return child;
            }
        }

        return null;
    }

    private void DeactivatePresenterObject()
    {
        if (presenterObject != null && !isVisible)
        {
            presenterObject.SetActive(false);
        }
    }

    private void HandleAdvanceClicked()
    {
        if (DialogueManager.Instance != null)
        {
            DialogueManager.Instance.Advance();
        }
    }
}
