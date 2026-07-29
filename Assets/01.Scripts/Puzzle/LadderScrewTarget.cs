using System.Collections;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.UI;

[DisallowMultipleComponent]
public sealed class LadderScrewTarget : MonoBehaviour, IPointerClickHandler, IPuzzleItemUseTarget
{
    [SerializeField] private ItemDefinition acceptedItem;
    [SerializeField] private float tightenDuration = 0.25f;
    [SerializeField] private float tightenScale = 1.15f;

    private LadderPuzzlePopup popup;
    private RectTransform rectTransform;
    private Image image;
    private bool isTightened;
    private bool isTightening;
    private Vector3 initialScale;

    public bool ConsumeItem => false;
    public bool IsTightened => isTightened;

    private void Awake()
    {
        popup = GetComponentInParent<LadderPuzzlePopup>();
        rectTransform = GetComponent<RectTransform>();
        image = GetComponent<Image>();
        initialScale = rectTransform.localScale;
    }

    public void OnPointerClick(PointerEventData eventData)
    {
        PuzzleItemUseController controller = GetComponentInParent<PuzzleItemUseController>();
        controller?.TryUseOnTarget(this);
    }

    public bool CanUseItem(ItemDefinition item)
    {
        return item != null &&
            item == acceptedItem &&
            popup != null &&
            popup.CanTightenScrew(this) &&
            !isTightened &&
            !isTightening;
    }

    public bool UseItem(ItemDefinition item)
    {
        if (!CanUseItem(item))
        {
            return false;
        }

        StartCoroutine(TightenRoutine());
        return true;
    }

    internal void ResetTarget()
    {
        StopAllCoroutines();
        isTightened = false;
        isTightening = false;
        rectTransform.localScale = initialScale;
        if (image != null)
        {
            image.raycastTarget = true;
        }
    }

    private IEnumerator TightenRoutine()
    {
        isTightening = true;
        float elapsed = 0f;

        while (elapsed < tightenDuration)
        {
            elapsed += Time.deltaTime;
            float normalizedTime = Mathf.Clamp01(elapsed / tightenDuration);
            float scaleOffset = Mathf.Sin(normalizedTime * Mathf.PI) * (tightenScale - 1f);
            rectTransform.localScale = initialScale * (1f + scaleOffset);
            rectTransform.Rotate(0f, 0f, 720f * Time.deltaTime / tightenDuration);
            yield return null;
        }

        rectTransform.localScale = initialScale;
        isTightening = false;
        isTightened = true;
        if (image != null)
        {
            image.raycastTarget = false;
        }

        popup.NotifyScrewTightened(this);
    }
}
