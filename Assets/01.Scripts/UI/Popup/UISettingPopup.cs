using TMPro;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.UI;

public sealed class UISettingPopup : UIPopupBase
{
    [SerializeField] private TMP_Text titleText;
    [SerializeField] private SettingTabButton[] tabButtons;
    [SerializeField] private SettingPageView[] pages;
    [SerializeField] private Button confirmButton;
    [SerializeField] private Button returnButton;
    [SerializeField] private SettingCategory defaultCategory = SettingCategory.Game;

    private SettingCategory currentCategory;

    protected override void Awake()
    {
        base.Awake();

        BindTabs();
        BindButtons();
        ShowCategory(defaultCategory);
    }

    protected override void OnShow()
    {
        ShowCategory(currentCategory);
    }

    private void BindTabs()
    {
        if (tabButtons == null)
        {
            return;
        }

        foreach (SettingTabButton tabButton in tabButtons)
        {
            if (tabButton == null)
            {
                continue;
            }

            tabButton.Initialize(ShowCategory);
        }
    }

    private void BindButtons()
    {
        if (confirmButton != null)
        {
            confirmButton.onClick.RemoveListener(ApplySettings);
            confirmButton.onClick.AddListener(ApplySettings);
        }

        if (returnButton != null)
        {
            returnButton.onClick.RemoveListener(Close);
            returnButton.onClick.AddListener(Close);
        }
    }

    private void ShowCategory(SettingCategory category)
    {
        currentCategory = category;

        UpdateTitle(category);
        UpdateTabs(category);
        UpdatePages(category);
    }

    private void UpdateTitle(SettingCategory category)
    {
        if (titleText == null)
        {
            return;
        }

        titleText.text = GetTitle(category);
    }

    private void UpdateTabs(SettingCategory category)
    {
        if (tabButtons == null)
        {
            return;
        }

        foreach (SettingTabButton tabButton in tabButtons)
        {
            if (tabButton == null)
            {
                continue;
            }

            tabButton.SetSelected(tabButton.Category == category);
        }
    }

    private void UpdatePages(SettingCategory category)
    {
        if (pages == null)
        {
            return;
        }

        SettingPageView selectedPage = null;

        foreach (SettingPageView page in pages)
        {
            if (page == null)
            {
                continue;
            }

            bool selected = page.Category == category;
            page.SetVisible(selected);

            if (selected)
            {
                selectedPage = page;
            }
        }

        SelectFirstPageControl(selectedPage);
    }

    private void SelectFirstPageControl(SettingPageView selectedPage)
    {
        if (selectedPage == null || EventSystem.current == null)
        {
            return;
        }

        Selectable selectable = selectedPage.GetFirstSelectable();
        if (selectable == null)
        {
            return;
        }

        EventSystem.current.SetSelectedGameObject(selectable.gameObject);
    }

    private void ApplySettings()
    {
        // TODO: Connect this to SettingsManager when persistent setting data is added.
        Close();
    }

    private string GetTitle(SettingCategory category)
    {
        switch (category)
        {
            case SettingCategory.Game:
                return "게임";
            case SettingCategory.Control:
                return "조작";
            case SettingCategory.Graphics:
                return "화면";
            case SettingCategory.Audio:
                return "소리";
            case SettingCategory.Accessibility:
                return "접근성";
            default:
                return string.Empty;
        }
    }
}
