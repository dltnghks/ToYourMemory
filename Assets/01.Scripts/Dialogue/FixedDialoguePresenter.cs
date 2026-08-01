using TMPro;
using UnityEngine;
using UnityEngine.UI;

[DisallowMultipleComponent]
public sealed class FixedDialoguePresenter : DialoguePresenterBase
{
    [SerializeField] private RectTransform root;
    [SerializeField] private CanvasGroup canvasGroup;
    [SerializeField] private TMP_Text speakerText;
    [SerializeField] private TMP_Text dialogueText;
    [SerializeField] private Button advanceButton;

    private GameObject panelObject;

    public override bool IsVisible => canvasGroup != null && canvasGroup.alpha > 0f && panelObject != null && panelObject.activeSelf;

    private void Awake()
    {
        EnsureView();
        Hide();
    }

    public override void ShowLine(DialogueLineDefinition line, string text)
    {
        EnsureView();
        if (line == null || dialogueText == null || canvasGroup == null || panelObject == null)
        {
            return;
        }

        if (speakerText != null)
        {
            speakerText.text = line.SpeakerId;
        }

        dialogueText.text = text;
        canvasGroup.alpha = 1f;
        canvasGroup.blocksRaycasts = true;
        canvasGroup.interactable = true;
        panelObject.SetActive(true);
        panelObject.transform.SetAsLastSibling();
    }

    public override void Hide()
    {
        if (canvasGroup == null || panelObject == null)
        {
            return;
        }

        canvasGroup.alpha = 0f;
        canvasGroup.blocksRaycasts = false;
        canvasGroup.interactable = false;
        panelObject.SetActive(false);
    }

    private void EnsureView()
    {
        if (panelObject != null)
        {
            return;
        }

        root = root != null ? root : GetComponent<RectTransform>();
        if (root == null)
        {
            Debug.LogError("Dialogue UI root is missing.", this);
            return;
        }

        panelObject = root.gameObject;
        canvasGroup = canvasGroup != null ? canvasGroup : root.GetComponent<CanvasGroup>();
        if (canvasGroup == null)
        {
            canvasGroup = root.gameObject.AddComponent<CanvasGroup>();
        }

        speakerText = speakerText != null ? speakerText : FindText("SpeakerNameText", "SpeakerNameText ");
        dialogueText = dialogueText != null ? dialogueText : FindText("DialogueText");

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
            advanceButton.onClick.RemoveListener(HandleAdvanceClicked);
            advanceButton.onClick.AddListener(HandleAdvanceClicked);
        }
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

    private void HandleAdvanceClicked()
    {
        if (DialogueManager.Instance != null)
        {
            DialogueManager.Instance.Advance();
        }
    }
}

