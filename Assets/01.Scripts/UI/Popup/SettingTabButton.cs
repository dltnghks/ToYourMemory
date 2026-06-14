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

    private Button button;
    private Action<SettingCategory> onClick;

    public SettingCategory Category => category;

    private void Awake()
    {
        button = GetComponent<Button>();
    }

    public void Initialize(Action<SettingCategory> clickHandler)
    {
        onClick = clickHandler;

        if (button == null)
        {
            button = GetComponent<Button>();
        }

        button.onClick.RemoveListener(HandleClick);
        button.onClick.AddListener(HandleClick);
    }

    public void SetSelected(bool selected)
    {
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
    }

    private void HandleClick()
    {
        onClick?.Invoke(category);
    }
}
