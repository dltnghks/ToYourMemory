using System;
using UnityEngine;
using UnityEngine.UI;

[RequireComponent(typeof(RectTransform))]
[RequireComponent(typeof(CanvasGroup))]
public abstract class UIBase : MonoBehaviour
{
    [SerializeField] private bool hideOnAwake;
    [SerializeField] private CanvasGroup canvasGroup;
    [SerializeField] private UIPresentation presentation;

    public UIManager Manager { get; private set; }
    public bool IsOpen { get; private set; }
    public UIPresentationState PresentationState { get; private set; } = UIPresentationState.Hidden;
    public bool IsTransitioning => PresentationState == UIPresentationState.Entering || PresentationState == UIPresentationState.Exiting;
    public event Action<UIBase, bool> VisibilityChanged;

    protected virtual void Awake()
    {
        CacheReferences();
        ConfigureButtonSounds();

        if (hideOnAwake)
        {
            SetHiddenImmediately();
        }
    }

    public void Initialize(UIManager manager)
    {
        Manager = manager;
        OnInitialize();
    }

    public void Show()
    {
        if (PresentationState == UIPresentationState.Entering || PresentationState == UIPresentationState.Visible)
        {
            return;
        }

        CacheReferences();
        ConfigureButtonSounds();
        gameObject.SetActive(true);

        IsOpen = true;
        PresentationState = UIPresentationState.Entering;
        SetCanvasGroupState(0f, false, false);
        OnShow();

        if (presentation != null && presentation.HasPreset)
        {
            presentation.PlayEnter(canvasGroup, CompleteShow);
            return;
        }

        CompleteShow();
    }

    public void Hide()
    {
        if (PresentationState == UIPresentationState.Hidden)
        {
            if (gameObject.activeSelf)
            {
                OnHide();
                SetHiddenImmediately();
                VisibilityChanged?.Invoke(this, false);
            }

            return;
        }

        if (PresentationState == UIPresentationState.Exiting)
        {
            return;
        }

        PresentationState = UIPresentationState.Exiting;
        SetCanvasGroupState(canvasGroup != null ? canvasGroup.alpha : 1f, false, false);

        if (presentation != null && presentation.HasPreset)
        {
            presentation.PlayExit(canvasGroup, CompleteHide);
            return;
        }

        CompleteHide();
    }

    public void Close()
    {
        if (Manager != null)
        {
            Manager.Close(this);
            return;
        }

        Hide();
    }

    protected virtual void OnInitialize()
    {
    }

    protected virtual void OnShow()
    {
    }

    protected virtual void OnHide()
    {
    }

    private void ConfigureButtonSounds()
    {
        Button[] buttons = GetComponentsInChildren<Button>(true);
        for (int i = 0; i < buttons.Length; i++)
        {
            UIButtonSound.ConfigureDefault(buttons[i]);
        }
    }

    private void CompleteShow()
    {
        if (PresentationState != UIPresentationState.Entering)
        {
            return;
        }

        PresentationState = UIPresentationState.Visible;
        SetCanvasGroupState(1f, true, true);
        VisibilityChanged?.Invoke(this, true);
    }

    private void CompleteHide()
    {
        if (PresentationState != UIPresentationState.Exiting)
        {
            return;
        }

        presentation?.RestoreRestingPose();
        IsOpen = false;
        PresentationState = UIPresentationState.Hidden;
        OnHide();
        SetHiddenImmediately();
        VisibilityChanged?.Invoke(this, false);
    }

    private void SetHiddenImmediately()
    {
        presentation?.Stop();
        presentation?.RestoreRestingPose();
        IsOpen = false;
        PresentationState = UIPresentationState.Hidden;
        SetCanvasGroupState(0f, false, false);
        gameObject.SetActive(false);
    }

    private void CacheReferences()
    {
        if (canvasGroup == null)
        {
            canvasGroup = GetComponent<CanvasGroup>();
        }

        if (presentation == null)
        {
            presentation = GetComponent<UIPresentation>();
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
