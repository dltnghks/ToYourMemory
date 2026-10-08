using System;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

[RequireComponent(typeof(Button))]
public sealed class SettingTabButton : MonoBehaviour
{
    [SerializeField] private SettingCategory category;
    [SerializeField] private Image iconImage;
    [SerializeField] private GameObject selectedObject;
    [SerializeField] private Color normalColor = Color.white;
    [SerializeField] private Color selectedColor = Color.white;
    [SerializeField] private TMP_Text labelText;
    [SerializeField] private Color normalTextColor = Color.white;
    [SerializeField] private Color selectedTextColor = Color.white;

    [Header("Selected Icon")]
    [SerializeField, Min(1f)] private float selectedIconScale = 1.2f;
    [SerializeField] private bool growSelectedIconUpward = true;

    [Header("Audio")]
    [SerializeField] private SoundId clickSoundId = SoundId.UiConfirm;

    private Button button;
    private UIButtonMotion buttonMotion;
    private Action<SettingCategory> onClick;
    private RectTransform iconRectTransform;
    private Vector3 normalIconScale;
    private Vector2 normalIconAnchoredPosition;
    private bool hasCachedIconTransform;

    public SettingCategory Category => category;

    private void Awake()
    {
        button = GetComponent<Button>();
        buttonMotion = GetComponent<UIButtonMotion>();
        CacheIconTransform();
    }

    public void Initialize(Action<SettingCategory> clickHandler)
    {
        onClick = clickHandler;

        if (button == null)
        {
            button = GetComponent<Button>();
        }

        CacheIconTransform();
        UIButtonSound.Configure(button, clickSoundId == SoundId.UiSelect ? SoundId.UiConfirm : clickSoundId);
        button.onClick.RemoveListener(HandleClick);
        button.onClick.AddListener(HandleClick);
    }

    public void SetSelected(bool selected)
    {
        if (buttonMotion == null)
        {
            buttonMotion = GetComponent<UIButtonMotion>();
        }

        if (buttonMotion != null)
        {
            buttonMotion.SetSelected(selected);
        }

        if (selectedObject != null)
        {
            selectedObject.SetActive(selected);
        }

        if (iconImage != null)
        {
            iconImage.color = selected ? selectedColor : normalColor;
        }

        if (labelText != null)
        {
            labelText.color = selected ? selectedTextColor : normalTextColor;
        }

        ApplyIconScale(selected);
    }

    private void CacheIconTransform()
    {
        if (hasCachedIconTransform)
        {
            return;
        }

        if (iconImage == null)
        {
            iconImage = GetComponent<Image>();
        }

        iconRectTransform = iconImage != null ? iconImage.rectTransform : transform as RectTransform;
        if (iconRectTransform == null)
        {
            return;
        }

        normalIconScale = iconRectTransform.localScale;
        normalIconAnchoredPosition = iconRectTransform.anchoredPosition;
        hasCachedIconTransform = true;
    }

    private void ApplyIconScale(bool selected)
    {
        CacheIconTransform();
        if (!hasCachedIconTransform)
        {
            return;
        }

        if (!selected)
        {
            iconRectTransform.localScale = normalIconScale;
            iconRectTransform.anchoredPosition = normalIconAnchoredPosition;
            return;
        }

        float scaleOffset = selectedIconScale - 1f;
        Vector2 selectedPosition = normalIconAnchoredPosition;
        if (growSelectedIconUpward)
        {
            selectedPosition.y += iconRectTransform.rect.height * normalIconScale.y * iconRectTransform.pivot.y * scaleOffset;
        }

        iconRectTransform.localScale = normalIconScale * selectedIconScale;
        iconRectTransform.anchoredPosition = selectedPosition;
    }

    private void HandleClick()
    {
        onClick?.Invoke(category);
    }
}
