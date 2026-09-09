using UnityEngine;
using UnityEngine.UI;

[DisallowMultipleComponent]
[RequireComponent(typeof(Image))]
[RequireComponent(typeof(CanvasGroup))]
[RequireComponent(typeof(UIPresentation))]
public sealed class PopupBackdrop : MonoBehaviour
{
    [SerializeField] private Image blockerImage;
    [SerializeField] private CanvasGroup canvasGroup;
    [SerializeField] private UIPresentation presentation;

    private bool isVisible;

    private void Awake()
    {
        CacheReferences();
    }

    public void SetVisible(bool visible)
    {
        CacheReferences();

        if (visible)
        {
            Show();
            return;
        }

        Hide();
    }

    private void Show()
    {
        if (isVisible && gameObject.activeSelf)
        {
            return;
        }

        isVisible = true;
        gameObject.SetActive(true);
        SetInputBlocking(true);
        SetCanvasGroupState(0f, false, true);

        if (presentation != null && presentation.HasPreset)
        {
            presentation.PlayEnter(canvasGroup, CompleteShow);
            return;
        }

        CompleteShow();
    }

    private void Hide()
    {
        if (!isVisible && !gameObject.activeSelf)
        {
            return;
        }

        isVisible = false;
        SetInputBlocking(true);
        SetCanvasGroupState(canvasGroup != null ? canvasGroup.alpha : 1f, false, true);

        if (presentation != null && presentation.HasPreset)
        {
            presentation.PlayExit(canvasGroup, CompleteHide);
            return;
        }

        CompleteHide();
    }

    private void CompleteShow()
    {
        if (!isVisible)
        {
            return;
        }

        SetInputBlocking(true);
        SetCanvasGroupState(1f, false, true);
    }

    private void CompleteHide()
    {
        if (isVisible)
        {
            return;
        }

        presentation?.RestoreRestingPose();
        SetInputBlocking(false);
        SetCanvasGroupState(0f, false, false);
        gameObject.SetActive(false);
    }

    private void CacheReferences()
    {
        if (blockerImage == null)
        {
            blockerImage = GetComponent<Image>();
        }

        if (canvasGroup == null)
        {
            canvasGroup = GetComponent<CanvasGroup>();
        }

        if (presentation == null)
        {
            presentation = GetComponent<UIPresentation>();
        }
    }

    private void SetInputBlocking(bool blocksInput)
    {
        if (blockerImage != null)
        {
            blockerImage.raycastTarget = blocksInput;
        }
    }

    private void SetCanvasGroupState(float alpha, bool interactable, bool blocksRaycasts)
    {
        if (canvasGroup == null)
        {
            return;
        }

        canvasGroup.alpha = alpha;
        canvasGroup.interactable = interactable;
        canvasGroup.blocksRaycasts = blocksRaycasts;
    }
}