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
    private bool initialized;

    protected override void Awake()
    {
        base.Awake();

        currentCategory = defaultCategory;
        RebuildReferences();
        BindTabs();
        BindButtons();
        initialized = true;
        ShowCategory(currentCategory);
    }

    private void OnEnable()
    {
        if (!Application.isPlaying || !initialized)
        {
            return;
        }

        RebuildReferences();
        BindTabs();
        BindButtons();
        ShowCategory(currentCategory);
    }

    protected override void OnShow()
    {
        RebuildReferences();
        BindTabs();
        BindButtons();
        ShowCategory(currentCategory);
    }

    private void RebuildReferences()
    {
        titleText = titleText != null ? titleText : FindChildComponent<TMP_Text>("SettingTitleText");
        tabButtons = GetComponentsInChildren<SettingTabButton>(true);
        pages = GetComponentsInChildren<SettingPageView>(true);
        confirmButton = confirmButton != null ? confirmButton : FindChildComponent<Button>("ConfirmButton");
        returnButton = returnButton != null ? returnButton : FindChildComponent<Button>("ReturnButton");
    }

    private T FindChildComponent<T>(string childName) where T : Component
    {
        Transform[] children = GetComponentsInChildren<Transform>(true);
        foreach (Transform child in children)
        {
            if (child.name == childName && child.TryGetComponent(out T component))
            {
                return component;
            }
        }

        return null;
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
                return "\uAC8C\uC784";
            case SettingCategory.Control:
                return "\uC870\uC791";
            case SettingCategory.Graphics:
                return "\uD654\uBA74";
            case SettingCategory.Audio:
                return "\uC18C\uB9AC";
            case SettingCategory.Accessibility:
                return "\uC811\uADFC\uC131";
            default:
                return string.Empty;
        }
    }
}