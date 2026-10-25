using UnityEngine;
using UnityEngine.EventSystems;

[DisallowMultipleComponent]
[RequireComponent(typeof(UnityEngine.UI.Button))]
public sealed class UIButtonTooltip : MonoBehaviour, IPointerEnterHandler, IPointerExitHandler, IPointerClickHandler
{
    [SerializeField] private UIHoverTooltip tooltip;
    [SerializeField] private string label;

    private UnityEngine.UI.Button button;
    private RectTransform rectTransform;
    private CanvasGroup canvasGroup;

    private void Awake()
    {
        CacheReferences();
    }

    private void OnDisable()
    {
        tooltip?.Hide(rectTransform);
    }

    private void OnCanvasGroupChanged()
    {
        CacheReferences();
        if (!CanShowTooltip())
        {
            tooltip?.Hide(rectTransform);
        }
    }

    public void OnPointerEnter(PointerEventData eventData)
    {
        CacheReferences();
        if (CanShowTooltip())
        {
            tooltip?.Show(rectTransform, label);
        }
    }

    public void OnPointerExit(PointerEventData eventData)
    {
        tooltip?.Hide(rectTransform);
    }

    public void OnPointerClick(PointerEventData eventData)
    {
        tooltip?.Hide(rectTransform);
    }

    private bool CanShowTooltip()
    {
        return isActiveAndEnabled && button != null && button.IsActive() && button.IsInteractable()
            && (canvasGroup == null || (canvasGroup.interactable && canvasGroup.blocksRaycasts));
    }

    private void CacheReferences()
    {
        if (button == null)
        {
            button = GetComponent<UnityEngine.UI.Button>();
            rectTransform = GetComponent<RectTransform>();
            canvasGroup = GetComponent<CanvasGroup>();
        }
    }
}
