using System;
using UnityEngine;

[DisallowMultipleComponent]
[RequireComponent(typeof(Canvas))]
public sealed class UICutsceneVideo : UIBase
{
    [Header("References")]
    [SerializeField] private UnityEngine.UI.RawImage videoImage;
    [SerializeField] private UnityEngine.UI.AspectRatioFitter aspectRatioFitter;
    [SerializeField] private UnityEngine.UI.Button skipButton;

    private bool canSkip;

    public event Action SkipRequested;

    protected override void Awake()
    {
        base.Awake();
        if (skipButton != null)
        {
            skipButton.onClick.AddListener(OnSkipClicked);
        }

        SetSkipAvailable(false);
    }

    private void OnDestroy()
    {
        if (skipButton != null)
        {
            skipButton.onClick.RemoveListener(OnSkipClicked);
        }
    }

    public void Configure(Texture texture, float aspectRatio)
    {
        videoImage.texture = texture;
        aspectRatioFitter.aspectRatio = Mathf.Max(0.01f, aspectRatio);
        SetSkipAvailable(false);
    }

    public void SetSkipAvailable(bool available)
    {
        canSkip = available;
        if (skipButton != null)
        {
            skipButton.interactable = available;
        }
    }

    protected override void OnInitialize()
    {
        RectTransform rect = (RectTransform)transform;
        rect.localScale = Vector3.one;
        rect.anchorMin = Vector2.zero;
        rect.anchorMax = Vector2.one;
        rect.offsetMin = Vector2.zero;
        rect.offsetMax = Vector2.zero;
    }

    protected override void OnShow()
    {
        Canvas canvas = GetComponent<Canvas>();
        canvas.overrideSorting = true;
        canvas.sortingOrder = short.MaxValue - 1;
    }

    protected override void OnHide()
    {
        SetSkipAvailable(false);
        videoImage.texture = null;
    }

    private void OnSkipClicked()
    {
        if (!IsOpen || !canSkip)
        {
            return;
        }

        SetSkipAvailable(false);
        SkipRequested?.Invoke();
    }
}
