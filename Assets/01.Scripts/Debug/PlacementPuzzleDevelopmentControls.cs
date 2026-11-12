#if UNITY_EDITOR || DEVELOPMENT_BUILD
using TMPro;
using UnityEngine;
using UnityEngine.EventSystems;

[DisallowMultipleComponent]
public sealed class PlacementPuzzleDevelopmentControls : MonoBehaviour, IPointerClickHandler
{
    private const int RequiredTitleClicks = 5;
    private PlacementPuzzlePopup popup;
    private UnityEngine.UI.Graphic titleGraphic;
    private TMP_FontAsset font;
    private UnityEngine.UI.Button clearButton;
    private int titleClicks;
    private bool originalRaycastTarget;

    public static PlacementPuzzleDevelopmentControls Attach(PlacementPuzzlePopup popup, TMP_Text title)
    {
        PlacementPuzzleDevelopmentControls existing = popup.GetComponentInChildren<PlacementPuzzleDevelopmentControls>(true);
        if (existing != null)
        {
            existing.ResetForPuzzle();
            return existing;
        }

        GameObject target = title != null ? title.gameObject : CreateClickArea(popup);
        PlacementPuzzleDevelopmentControls controls = target.AddComponent<PlacementPuzzleDevelopmentControls>();
        controls.popup = popup;
        controls.titleGraphic = target.GetComponent<UnityEngine.UI.Graphic>();
        controls.font = title != null ? title.font : TMP_Settings.defaultFontAsset;
        controls.originalRaycastTarget = controls.titleGraphic.raycastTarget;
        controls.titleGraphic.raycastTarget = true;
        return controls;
    }

    private void OnEnable()
    {
        EventBus.Subscribe<PuzzleStateChangedEvent>(HandlePuzzleStateChanged);
    }

    private void OnDisable()
    {
        EventBus.Unsubscribe<PuzzleStateChangedEvent>(HandlePuzzleStateChanged);
        ResetForPuzzle();
    }

    private void OnDestroy()
    {
        if (clearButton != null)
        {
            clearButton.onClick.RemoveListener(HandleClear);
        }

        if (titleGraphic != null)
        {
            titleGraphic.raycastTarget = originalRaycastTarget;
        }
    }

    public void OnPointerClick(PointerEventData eventData)
    {
        if (eventData == null || eventData.button != PointerEventData.InputButton.Left ||
            popup == null || !popup.CanClearForDevelopment)
        {
            return;
        }

        titleClicks = Mathf.Min(RequiredTitleClicks, titleClicks + 1);
        if (titleClicks < RequiredTitleClicks)
        {
            return;
        }

        EnsureButton();
        clearButton.gameObject.SetActive(true);
        clearButton.interactable = popup.CanClearForDevelopment;
    }

    public void ResetForPuzzle()
    {
        titleClicks = 0;
        if (clearButton != null)
        {
            clearButton.gameObject.SetActive(false);
        }
    }

    private void HandleClear()
    {
        if (popup != null)
        {
            popup.ClearForDevelopment();
            if (this != null && clearButton != null && popup != null)
            {
                clearButton.interactable = popup.CanClearForDevelopment;
            }
        }
    }

    private void HandlePuzzleStateChanged(PuzzleStateChangedEvent eventData)
    {
        if (clearButton != null && popup != null)
        {
            clearButton.interactable = popup.CanClearForDevelopment;
        }
    }

    private void EnsureButton()
    {
        if (clearButton != null)
        {
            return;
        }

        GameObject buttonObject = new GameObject("DevelopmentClearButton", typeof(RectTransform), typeof(UnityEngine.UI.Image), typeof(UnityEngine.UI.Button));
        RectTransform rect = buttonObject.GetComponent<RectTransform>();
        rect.SetParent(transform, false);
        rect.anchorMin = rect.anchorMax = new Vector2(1f, 0.5f);
        rect.pivot = new Vector2(0f, 0.5f);
        rect.anchoredPosition = new Vector2(12f, 0f);
        rect.sizeDelta = new Vector2(150f, 38f);
        UnityEngine.UI.Image image = buttonObject.GetComponent<UnityEngine.UI.Image>();
        image.color = new Color(0.18f, 0.25f, 0.35f, 1f);
        image.raycastTarget = true;
        clearButton = buttonObject.GetComponent<UnityEngine.UI.Button>();
        clearButton.targetGraphic = image;
        clearButton.navigation = new UnityEngine.UI.Navigation { mode = UnityEngine.UI.Navigation.Mode.None };
        clearButton.onClick.AddListener(HandleClear);
        CreateLabel(rect, "퍼즐 클리어", font);
    }

    private static GameObject CreateClickArea(PlacementPuzzlePopup popup)
    {
        Transform frame = popup.transform.Find("PuzzleFrame");
        GameObject clickArea = new GameObject("DevelopmentPuzzleClickArea", typeof(RectTransform), typeof(UnityEngine.UI.Image));
        RectTransform rect = clickArea.GetComponent<RectTransform>();
        rect.SetParent(frame != null ? frame : popup.transform, false);
        rect.anchorMin = rect.anchorMax = new Vector2(0.5f, 1f);
        rect.pivot = new Vector2(0.5f, frame != null ? 0f : 1f);
        rect.anchoredPosition = new Vector2(0f, frame != null ? 8f : -12f);
        rect.sizeDelta = new Vector2(300f, 38f);
        clickArea.GetComponent<UnityEngine.UI.Image>().color = Color.clear;
        return clickArea;
    }

    private static void CreateLabel(RectTransform parent, string text, TMP_FontAsset font)
    {
        GameObject labelObject = new GameObject("Label", typeof(RectTransform), typeof(TextMeshProUGUI));
        RectTransform rect = labelObject.GetComponent<RectTransform>();
        rect.SetParent(parent, false);
        rect.anchorMin = Vector2.zero;
        rect.anchorMax = Vector2.one;
        rect.offsetMin = new Vector2(8f, 2f);
        rect.offsetMax = new Vector2(-8f, -2f);
        TextMeshProUGUI label = labelObject.GetComponent<TextMeshProUGUI>();
        label.font = font;
        label.fontSize = 22f;
        label.color = Color.white;
        label.alignment = TextAlignmentOptions.Center;
        label.raycastTarget = false;
        label.text = text;
    }
}
#endif
