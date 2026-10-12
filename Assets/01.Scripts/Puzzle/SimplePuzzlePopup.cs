using TMPro;
using UnityEngine;
using UnityEngine.UI;

[DisallowMultipleComponent]
public sealed class SimplePuzzlePopup : PuzzlePopupBase
{
    [SerializeField] private Button completeButton;
    [Tooltip("Complete this inspection puzzle once its popup is fully visible.")]
    [SerializeField] private bool completeWhenViewed;

    protected override void Awake()
    {
        base.Awake();
        RebuildReferences();
        BindButtons();
    }

    protected override void OnPuzzleInitialized(PuzzleController controller)
    {
        base.OnPuzzleInitialized(controller);
        RefreshState();
    }

    protected override void OnShow()
    {
        base.OnShow();
        RefreshState();
    }

    private void LateUpdate()
    {
        if (!completeWhenViewed || !IsOpen || PresentationState != UIPresentationState.Visible ||
            Controller == null || !Controller.IsPuzzleOpen || Controller.State != PuzzleState.InProgress)
        {
            return;
        }

        if (CompletePuzzle())
        {
            RefreshState();
        }
    }

    public static SimplePuzzlePopup Create(RectTransform parent)
    {
        GameObject root = CreateRect("SimplePuzzlePopup", parent, Vector2.zero, Vector2.one, Vector2.zero, Vector2.zero);
        root.AddComponent<CanvasGroup>();
        Image dim = root.AddComponent<Image>();
        dim.color = new Color(0f, 0f, 0f, 0.68f);
        dim.raycastTarget = true;

        GameObject panel = CreateRect("Panel", root.transform, new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), new Vector2(520f, 320f), Vector2.zero);
        Image panelImage = panel.AddComponent<Image>();
        panelImage.color = new Color(0.08f, 0.09f, 0.11f, 0.96f);

        CreateText("TitleText", panel.transform, new Vector2(0.5f, 1f), new Vector2(0.5f, 1f), new Vector2(440f, 48f), new Vector2(0f, -42f), "Puzzle", 28f);
        CreateText("BodyText", panel.transform, new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), new Vector2(420f, 80f), new Vector2(0f, 30f), "Prototype puzzle popup", 20f);
        CreateButton("CompleteButton", panel.transform, new Vector2(0.5f, 0f), new Vector2(0.5f, 0f), new Vector2(180f, 44f), new Vector2(-100f, 70f), "Complete");
        CreateButton("CloseButton", panel.transform, new Vector2(1f, 1f), new Vector2(1f, 1f), new Vector2(40f, 40f), new Vector2(-28f, -28f), "X");

        return root.AddComponent<SimplePuzzlePopup>();
    }

    private void HandleCompleteClicked()
    {
        CompletePuzzle();
        RefreshState();
    }

    private void RefreshState()
    {
        RebuildReferences();
        if (completeButton != null)
        {
            bool canComplete = Controller != null && Controller.State == PuzzleState.InProgress;
            completeButton.gameObject.SetActive(canComplete);
            completeButton.interactable = canComplete;
        }

        RefreshCommonState();
    }

    private void BindButtons()
    {
        if (completeButton != null)
        {
            completeButton.onClick.RemoveListener(HandleCompleteClicked);
            completeButton.onClick.AddListener(HandleCompleteClicked);
        }
    }

    private void RebuildReferences()
    {
        completeButton = completeButton != null ? completeButton : FindChildComponent<Button>("CompleteButton");
    }

    private static GameObject CreateRect(
        string name,
        Transform parent,
        Vector2 anchorMin,
        Vector2 anchorMax,
        Vector2 sizeDelta,
        Vector2 anchoredPosition)
    {
        GameObject gameObject = new GameObject(name, typeof(RectTransform));
        RectTransform rectTransform = gameObject.GetComponent<RectTransform>();
        rectTransform.SetParent(parent, false);
        rectTransform.anchorMin = anchorMin;
        rectTransform.anchorMax = anchorMax;
        rectTransform.sizeDelta = sizeDelta;
        rectTransform.anchoredPosition = anchoredPosition;
        return gameObject;
    }

    private static TMP_Text CreateText(
        string name,
        Transform parent,
        Vector2 anchorMin,
        Vector2 anchorMax,
        Vector2 sizeDelta,
        Vector2 anchoredPosition,
        string text,
        float fontSize)
    {
        GameObject gameObject = CreateRect(name, parent, anchorMin, anchorMax, sizeDelta, anchoredPosition);
        TMP_Text label = gameObject.AddComponent<TextMeshProUGUI>();
        label.text = text;
        label.fontSize = fontSize;
        label.color = Color.white;
        label.alignment = TextAlignmentOptions.Center;
        label.raycastTarget = false;
        return label;
    }

    private static Button CreateButton(
        string name,
        Transform parent,
        Vector2 anchorMin,
        Vector2 anchorMax,
        Vector2 sizeDelta,
        Vector2 anchoredPosition,
        string labelText)
    {
        GameObject gameObject = CreateRect(name, parent, anchorMin, anchorMax, sizeDelta, anchoredPosition);
        Image image = gameObject.AddComponent<Image>();
        image.color = new Color(0.24f, 0.29f, 0.34f, 1f);
        Button button = gameObject.AddComponent<Button>();
        button.targetGraphic = image;

        TMP_Text label = CreateText("Label", gameObject.transform, Vector2.zero, Vector2.one, Vector2.zero, Vector2.zero, labelText, 18f);
        label.color = Color.white;
        return button;
    }

    private T FindChildComponent<T>(string childName) where T : Component
    {
        Transform[] children = GetComponentsInChildren<Transform>(true);
        for (int i = 0; i < children.Length; i++)
        {
            Transform child = children[i];
            if (child.name == childName && child.TryGetComponent(out T component))
            {
                return component;
            }
        }

        return null;
    }
}
