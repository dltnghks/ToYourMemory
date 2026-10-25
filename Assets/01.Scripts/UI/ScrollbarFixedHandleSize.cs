using UnityEngine;

[ExecuteAlways]
[DisallowMultipleComponent]
[RequireComponent(typeof(UnityEngine.UI.Scrollbar))]
[DefaultExecutionOrder(1000)]
public sealed class ScrollbarFixedHandleSize : MonoBehaviour
{
    private UnityEngine.UI.Scrollbar scrollbar;
    private UnityEngine.UI.Image handleImage;

    private void OnEnable()
    {
        Canvas.willRenderCanvases += Refresh;
        Refresh();
    }

    private void OnDisable()
    {
        Canvas.willRenderCanvases -= Refresh;
    }

    private void LateUpdate()
    {
        Refresh();
    }

    private void OnRectTransformDimensionsChange()
    {
        Refresh();
    }

    public void Refresh()
    {
        if (scrollbar == null)
        {
            scrollbar = GetComponent<UnityEngine.UI.Scrollbar>();
        }

        RectTransform handle = scrollbar != null ? scrollbar.handleRect : null;
        RectTransform slidingArea = handle != null ? handle.parent as RectTransform : null;
        if (handle == null || slidingArea == null)
        {
            return;
        }

        if (handleImage == null || handleImage.rectTransform != handle)
        {
            handleImage = handle.GetComponent<UnityEngine.UI.Image>();
        }

        if (handleImage == null || handleImage.sprite == null)
        {
            return;
        }

        bool isVertical = scrollbar.direction == UnityEngine.UI.Scrollbar.Direction.BottomToTop
            || scrollbar.direction == UnityEngine.UI.Scrollbar.Direction.TopToBottom;
        float trackLength = isVertical ? slidingArea.rect.height : slidingArea.rect.width;
        float handleLength = isVertical ? handleImage.preferredHeight : handleImage.preferredWidth;
        if (trackLength <= 0f || handleLength <= 0f)
        {
            return;
        }

        // ScrollRect also updates this size after layout and while scrolling.
        scrollbar.size = Mathf.Clamp01(handleLength / trackLength);
    }
}
