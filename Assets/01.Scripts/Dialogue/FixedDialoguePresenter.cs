using TMPro;
using UnityEngine;
using UnityEngine.UI;

[DisallowMultipleComponent]
public sealed class FixedDialoguePresenter : MonoBehaviour
{
    [SerializeField] private RectTransform root;
    [SerializeField] private CanvasGroup canvasGroup;
    [SerializeField] private TMP_Text speakerText;
    [SerializeField] private TMP_Text dialogueText;
    [SerializeField] private Button advanceButton;

    private GameObject panelObject;

    public bool IsVisible => canvasGroup != null && canvasGroup.alpha > 0f && panelObject != null && panelObject.activeSelf;

    public void ShowLine(DialogueLineDefinition line, string text)
    {
        EnsureView();
        if (line == null || dialogueText == null)
        {
            return;
        }

        speakerText.text = line.SpeakerId;
        dialogueText.text = text;
        canvasGroup.alpha = 1f;
        canvasGroup.blocksRaycasts = true;
        canvasGroup.interactable = true;
        panelObject.SetActive(true);
        panelObject.transform.SetAsLastSibling();
    }

    public void Hide()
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

        RectTransform parent = root != null ? root : GameServices.UI != null ? GameServices.UI.OverlayRoot : null;
        if (parent == null)
        {
            Debug.LogError("Dialogue UI root is missing.", this);
            return;
        }

        panelObject = new GameObject("FixedDialoguePanel", typeof(RectTransform), typeof(Image), typeof(CanvasGroup), typeof(Button));
        panelObject.transform.SetParent(parent, false);
        RectTransform panelRect = panelObject.GetComponent<RectTransform>();
        panelRect.anchorMin = new Vector2(0.1f, 0.04f);
        panelRect.anchorMax = new Vector2(0.9f, 0.24f);
        panelRect.offsetMin = Vector2.zero;
        panelRect.offsetMax = Vector2.zero;

        Image background = panelObject.GetComponent<Image>();
        background.color = new Color(0.03f, 0.03f, 0.05f, 0.94f);
        background.raycastTarget = true;

        canvasGroup = panelObject.GetComponent<CanvasGroup>();
        advanceButton = panelObject.GetComponent<Button>();
        advanceButton.targetGraphic = background;
        advanceButton.onClick.AddListener(HandleAdvanceClicked);

        speakerText = CreateText("Speaker", panelRect, new Vector2(0.05f, 0.62f), new Vector2(0.95f, 0.9f), 28f);
        dialogueText = CreateText("Dialogue", panelRect, new Vector2(0.05f, 0.12f), new Vector2(0.95f, 0.62f), 30f);
        Hide();
    }

    private static TMP_Text CreateText(string objectName, RectTransform parent, Vector2 anchorMin, Vector2 anchorMax, float fontSize)
    {
        GameObject textObject = new GameObject(objectName, typeof(RectTransform));
        textObject.transform.SetParent(parent, false);
        RectTransform rect = textObject.GetComponent<RectTransform>();
        rect.anchorMin = anchorMin;
        rect.anchorMax = anchorMax;
        rect.offsetMin = new Vector2(0f, 0f);
        rect.offsetMax = new Vector2(0f, 0f);

        TMP_Text text = textObject.AddComponent<TextMeshProUGUI>();
        text.fontSize = fontSize;
        text.color = Color.white;
        text.alignment = TextAlignmentOptions.TopLeft;
        text.textWrappingMode = TextWrappingModes.Normal;
        text.raycastTarget = false;
        return text;
    }

    private void HandleAdvanceClicked()
    {
        if (DialogueManager.Instance != null)
        {
            DialogueManager.Instance.Advance();
        }
    }
}
