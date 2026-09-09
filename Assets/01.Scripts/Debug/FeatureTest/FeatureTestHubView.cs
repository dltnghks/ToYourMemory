using System.Collections.Generic;
using UnityEngine;
using UnityEngine.UI;

[DisallowMultipleComponent]
public sealed class FeatureTestHubView : MonoBehaviour
{
    [SerializeField] private List<FeatureTestCase> testCases = new List<FeatureTestCase>();

    public IReadOnlyList<FeatureTestCase> TestCases => testCases;

    private Font font;
    private Text statusLabel;
    private bool isBuilt;

    private void Start()
    {
        Build();

        Transform panel = transform.Find("Panel");
        if (panel != null)
        {
            panel.gameObject.SetActive(false);
        }

        UnityEngine.UI.Image rootImage = GetComponent<UnityEngine.UI.Image>();
        if (rootImage != null)
        {
            rootImage.enabled = false;
        }
    }

    private void Build()
    {
        if (isBuilt)
        {
            return;
        }

        Transform existingPanel = transform.Find("Panel");
        if (existingPanel != null)
        {
            isBuilt = true;
            return;
        }

        isBuilt = true;
        font = Resources.GetBuiltinResource<Font>("LegacyRuntime.ttf");

        RectTransform root = transform as RectTransform;
        if (root == null)
        {
            Debug.LogError("[FeatureTestHubView] A RectTransform is required.", this);
            return;
        }

        root.anchorMin = Vector2.zero;
        root.anchorMax = Vector2.one;
        root.offsetMin = Vector2.zero;
        root.offsetMax = Vector2.zero;

        Image rootImage = gameObject.GetComponent<Image>();
        if (rootImage == null)
        {
            rootImage = gameObject.AddComponent<Image>();
        }

        rootImage.color = new Color(0.035f, 0.047f, 0.075f, 0.96f);

        RectTransform panel = CreateRect("Panel", transform);
        panel.anchorMin = new Vector2(0.5f, 0.5f);
        panel.anchorMax = new Vector2(0.5f, 0.5f);
        panel.pivot = new Vector2(0.5f, 0.5f);
        panel.sizeDelta = new Vector2(960f, 820f);

        Image panelImage = panel.gameObject.AddComponent<Image>();
        panelImage.color = new Color(0.105f, 0.13f, 0.2f, 1f);

        Text title = CreateText("Title", panel, "FEATURE TEST HUB", 32, TextAnchor.MiddleLeft, Color.white);
        SetAnchors(title.rectTransform, new Vector2(0.06f, 0.89f), new Vector2(0.68f, 0.98f));

        Button resetButton = CreateButton("ResetStateButton", panel, "Reset all test state", new Color(0.34f, 0.22f, 0.22f, 1f));
        SetAnchors(resetButton.GetComponent<RectTransform>(), new Vector2(0.7f, 0.9f), new Vector2(0.94f, 0.97f));

        statusLabel = CreateText("Status", panel, "1. Select a case below.  2. The hub applies its state and loads Chapter 1.  3. Follow the case instruction.", 17, TextAnchor.MiddleLeft, new Color(0.77f, 0.85f, 0.96f, 1f));
        statusLabel.horizontalOverflow = HorizontalWrapMode.Wrap;
        statusLabel.verticalOverflow = VerticalWrapMode.Overflow;
        SetAnchors(statusLabel.rectTransform, new Vector2(0.06f, 0.81f), new Vector2(0.94f, 0.88f));

        ScrollRect scrollRect = CreateScrollView(panel);
        SetAnchors(scrollRect.GetComponent<RectTransform>(), new Vector2(0.06f, 0.08f), new Vector2(0.94f, 0.77f));
        PopulateCases(scrollRect.content);
    }

    private void BindButtons()
    {
        Transform panel = transform.Find("Panel");
        if (panel == null)
        {
            return;
        }

        statusLabel = panel.Find("Status")?.GetComponent<Text>();

        Button resetButton = panel.Find("ResetStateButton")?.GetComponent<Button>();
        if (resetButton != null)
        {
            resetButton.onClick.RemoveAllListeners();
            resetButton.onClick.AddListener(ResetState);
        }

        Transform content = panel.Find("CaseScrollView/Viewport/Content");
        if (content == null)
        {
            return;
        }

        for (int i = 0; i < testCases.Count; i++)
        {
            FeatureTestCase testCase = testCases[i];
            if (testCase == null)
            {
                continue;
            }

            Button button = content.Find(testCase.name)?.GetComponent<Button>();
            if (button == null)
            {
                continue;
            }

            FeatureTestCase capturedCase = testCase;
            button.onClick.RemoveAllListeners();
            button.onClick.AddListener(() => ApplyAndLoad(capturedCase));
        }
    }

#if UNITY_EDITOR
    [ContextMenu("Rebuild Feature Test Layout")]
    private void RebuildLayoutInEditor()
    {
        if (Application.isPlaying)
        {
            return;
        }

        Transform panel = transform.Find("Panel");
        if (panel != null)
        {
            DestroyImmediate(panel.gameObject);
        }

        isBuilt = false;
        Build();
        BindButtons();

        UnityEditor.EditorUtility.SetDirty(gameObject);
        UnityEditor.SceneManagement.EditorSceneManager.MarkSceneDirty(gameObject.scene);
    }
#endif

    private ScrollRect CreateScrollView(RectTransform parent)
    {
        RectTransform scrollRoot = CreateRect("CaseScrollView", parent);
        Image scrollImage = scrollRoot.gameObject.AddComponent<Image>();
        scrollImage.color = new Color(0.055f, 0.07f, 0.11f, 1f);

        ScrollRect scrollRect = scrollRoot.gameObject.AddComponent<ScrollRect>();
        scrollRect.horizontal = false;
        scrollRect.movementType = ScrollRect.MovementType.Clamped;
        scrollRect.scrollSensitivity = 28f;

        RectTransform viewport = CreateRect("Viewport", scrollRoot);
        SetAnchors(viewport, Vector2.zero, Vector2.one);
        Image viewportImage = viewport.gameObject.AddComponent<Image>();
        viewportImage.color = Color.white;
        viewportImage.raycastTarget = true;
        viewport.gameObject.AddComponent<Mask>().showMaskGraphic = false;

        RectTransform content = CreateRect("Content", viewport);
        content.anchorMin = new Vector2(0f, 1f);
        content.anchorMax = new Vector2(1f, 1f);
        content.pivot = new Vector2(0.5f, 1f);
        content.anchoredPosition = Vector2.zero;
        content.sizeDelta = new Vector2(-24f, 0f);

        VerticalLayoutGroup layout = content.gameObject.AddComponent<VerticalLayoutGroup>();
        layout.padding = new RectOffset(14, 14, 14, 14);
        layout.spacing = 10f;
        layout.childAlignment = TextAnchor.UpperCenter;
        layout.childControlWidth = true;
        layout.childControlHeight = true;
        layout.childForceExpandWidth = true;
        layout.childForceExpandHeight = false;

        ContentSizeFitter fitter = content.gameObject.AddComponent<ContentSizeFitter>();
        fitter.horizontalFit = ContentSizeFitter.FitMode.Unconstrained;
        fitter.verticalFit = ContentSizeFitter.FitMode.PreferredSize;

        scrollRect.viewport = viewport;
        scrollRect.content = content;
        return scrollRect;
    }

    private void PopulateCases(RectTransform content)
    {
        for (int i = 0; i < testCases.Count; i++)
        {
            FeatureTestCase testCase = testCases[i];
            if (testCase == null)
            {
                continue;
            }

            string label = string.IsNullOrWhiteSpace(testCase.Instructions)
                ? string.Format("[{0}] {1}", testCase.Category, testCase.DisplayName)
                : string.Format("[{0}] {1}\n{2}", testCase.Category, testCase.DisplayName, testCase.Instructions);

            Button button = CreateButton(testCase.name, content, label, new Color(0.18f, 0.31f, 0.44f, 1f));
            LayoutElement element = button.gameObject.AddComponent<LayoutElement>();
            element.preferredHeight = 104f;
        }

        if (content.childCount == 0)
        {
            Text empty = CreateText("EmptyState", content, "No FeatureTestCase assets are assigned.", 20, TextAnchor.MiddleCenter, Color.white);
            empty.gameObject.AddComponent<LayoutElement>().preferredHeight = 72f;
        }
    }

    private void ApplyAndLoad(FeatureTestCase testCase)
    {
        bool didStart = FeatureTestRunner.ApplyAndLoad(testCase);
        if (statusLabel != null)
        {
            statusLabel.text = didStart
                ? string.Format("Loading {0} with {1}.", testCase.TargetScene, testCase.DisplayName)
                : "Could not start the case. Check the Console for the missing reference.";
        }
    }

    private void ResetState()
    {
        bool didReset = FeatureTestRunner.ResetState();
        if (statusLabel != null)
        {
            statusLabel.text = didReset
                ? "All inventory, album, and puzzle progress test state was reset."
                : "Could not reset state. Check the Console for the missing core service.";
        }
    }

    private Button CreateButton(string name, Transform parent, string label, Color color)
    {
        RectTransform rect = CreateRect(name, parent);
        Image image = rect.gameObject.AddComponent<Image>();
        image.color = color;

        Button button = rect.gameObject.AddComponent<Button>();
        button.targetGraphic = image;
        ColorBlock colors = button.colors;
        colors.normalColor = Color.white;
        colors.highlightedColor = new Color(1f, 1f, 1f, 0.9f);
        colors.pressedColor = new Color(0.82f, 0.9f, 1f, 1f);
        colors.selectedColor = colors.highlightedColor;
        button.colors = colors;

        Text text = CreateText("Label", rect, label, 18, TextAnchor.MiddleLeft, Color.white);
        text.horizontalOverflow = HorizontalWrapMode.Wrap;
        text.verticalOverflow = VerticalWrapMode.Overflow;
        SetAnchors(text.rectTransform, new Vector2(0.04f, 0.08f), new Vector2(0.96f, 0.92f));
        return button;
    }

    private Text CreateText(string name, Transform parent, string value, int fontSize, TextAnchor alignment, Color color)
    {
        RectTransform rect = CreateRect(name, parent);
        Text text = rect.gameObject.AddComponent<Text>();
        text.font = font;
        text.text = value;
        text.fontSize = fontSize;
        text.alignment = alignment;
        text.color = color;
        text.supportRichText = false;
        return text;
    }

    private static RectTransform CreateRect(string name, Transform parent)
    {
        GameObject gameObject = new GameObject(name, typeof(RectTransform));
        RectTransform rect = gameObject.GetComponent<RectTransform>();
        rect.SetParent(parent, false);
        return rect;
    }

    private static void SetAnchors(RectTransform rect, Vector2 anchorMin, Vector2 anchorMax)
    {
        rect.anchorMin = anchorMin;
        rect.anchorMax = anchorMax;
        rect.offsetMin = Vector2.zero;
        rect.offsetMax = Vector2.zero;
    }
}

