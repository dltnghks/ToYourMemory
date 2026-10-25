using TMPro;
using UnityEngine;

[DisallowMultipleComponent]
[RequireComponent(typeof(RectTransform), typeof(CanvasGroup))]
public sealed class UIHoverTooltip : MonoBehaviour
{
    [SerializeField] private TMP_Text label;
    [SerializeField, Min(0f)] private float horizontalPadding = 34f;
    [SerializeField, Min(0f)] private float minimumWidth = 80f;
    [SerializeField, Min(0f)] private float gap = 20f;

    private RectTransform rectTransform;
    private CanvasGroup canvasGroup;
    private RectTransform currentSource;

    private void Awake()
    {
        CacheReferences();
        Hide();
    }

    private void OnDisable()
    {
        Hide();
    }

    public void Show(RectTransform source, string text)
    {
        CacheReferences();
        if (source == null || label == null || string.IsNullOrWhiteSpace(text))
        {
            return;
        }

        currentSource = source;
        label.text = text;
        float width = Mathf.Max(minimumWidth, label.GetPreferredValues(text).x + horizontalPadding);
        rectTransform.SetSizeWithCurrentAnchors(RectTransform.Axis.Horizontal, width);

        Vector3 leftCenter = source.TransformPoint(new Vector3(source.rect.xMin, source.rect.center.y, 0f));
        rectTransform.localPosition = rectTransform.parent.InverseTransformPoint(leftCenter) + Vector3.left * gap;
        rectTransform.SetAsLastSibling();
        canvasGroup.alpha = 1f;
    }

    public void Hide(RectTransform source)
    {
        if (currentSource == source)
        {
            Hide();
        }
    }

    public void Hide()
    {
        CacheReferences();
        currentSource = null;
        canvasGroup.alpha = 0f;
    }

    private void CacheReferences()
    {
        if (rectTransform == null)
        {
            rectTransform = GetComponent<RectTransform>();
        }
        if (canvasGroup == null)
        {
            canvasGroup = GetComponent<CanvasGroup>();
            canvasGroup.interactable = false;
            canvasGroup.blocksRaycasts = false;
        }
    }
}
