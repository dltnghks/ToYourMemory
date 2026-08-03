using TMPro;
using UnityEngine;
using UnityEngine.UI;

[DisallowMultipleComponent]
public sealed class BubbleDialoguePresenter : DialoguePresenterBase
{
    [SerializeField] private RectTransform root;
    [SerializeField] private CanvasGroup canvasGroup;
    [SerializeField] private TMP_Text speakerText;
    [SerializeField] private TMP_Text dialogueText;
    [SerializeField] private Button advanceButton;
    [SerializeField] private Vector2 defaultAnchoredPosition = new Vector2(0f, -100f);

    private GameObject bubbleObject;
    private DialogueAnchor anchor;

    public override bool IsVisible => canvasGroup != null && canvasGroup.alpha > 0f && bubbleObject != null && bubbleObject.activeSelf;

    private void Update()
    {
        if (IsVisible)
        {
            UpdateAnchorPosition();
        }
    }

    private void Awake()
    {
        EnsureView();
        Hide();
    }

    public override void ShowLine(DialogueLineDefinition line, string text)
    {
        EnsureView();
        if (line == null || dialogueText == null || canvasGroup == null || bubbleObject == null)
        {
            return;
        }

        if (speakerText != null)
        {
            speakerText.text = line.SpeakerId;
        }

        dialogueText.text = text;
        UpdateAnchorPosition();
        canvasGroup.alpha = 1f;
        canvasGroup.blocksRaycasts = true;
        canvasGroup.interactable = true;
        bubbleObject.SetActive(true);
        bubbleObject.transform.SetAsLastSibling();
    }

    public void SetAnchor(DialogueAnchor dialogueAnchor)
    {
        anchor = dialogueAnchor;
    }

    public override void Hide()
    {
        if (canvasGroup == null || bubbleObject == null)
        {
            return;
        }

        canvasGroup.alpha = 0f;
        canvasGroup.blocksRaycasts = false;
        canvasGroup.interactable = false;
        bubbleObject.SetActive(false);
    }

    private void UpdateAnchorPosition()
    {
        if (root == null)
        {
            return;
        }

        if (anchor == null || anchor.Target == null)
        {
            root.anchoredPosition = defaultAnchoredPosition;
            return;
        }

        Transform target = anchor.Target;
        if (anchor.Definition.OwnerType == DialogueAnchorOwnerType.PuzzleUI)
        {
            root.position = target.position;
            return;
        }

        Canvas canvas = root.GetComponentInParent<Canvas>();
        Camera worldCamera = canvas != null && canvas.renderMode != RenderMode.ScreenSpaceOverlay
            ? canvas.worldCamera
            : Camera.main;
        Vector3 screenPosition = worldCamera != null
            ? worldCamera.WorldToScreenPoint(target.position)
            : target.position;
        RectTransform parent = root.parent as RectTransform;
        if (parent != null && RectTransformUtility.ScreenPointToLocalPointInRectangle(parent, screenPosition, worldCamera, out Vector2 localPosition))
        {
            root.anchoredPosition = localPosition;
        }
    }

    private void EnsureView()
    {
        if (bubbleObject != null)
        {
            return;
        }

        root = root != null ? root : GetComponent<RectTransform>();
        if (root == null)
        {
            Debug.LogError("Dialogue bubble UI root is missing.", this);
            return;
        }

        bubbleObject = root.gameObject;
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
