using System.Collections.Generic;
using UnityEngine;

[ExecuteAlways]
[DisallowMultipleComponent]
public sealed class PopupTabLayout : MonoBehaviour, UnityEngine.UI.ICanvasElement
{
    [Header("Layers")]
    [SerializeField] private RectTransform backLayer;
    [SerializeField] private RectTransform frontLayer;

    [Header("Tabs")]
    [SerializeField] private UnityEngine.UI.VerticalLayoutGroup slotLayout;
    [SerializeField] private RectTransform[] slots = new RectTransform[0];
    [SerializeField] private PopupTabButton[] tabs = new PopupTabButton[0];
    [SerializeField, Min(0)] private int defaultSelectedIndex;

    [Header("Layout")]
    [SerializeField] private float selectedOffsetX = -18f;
    [SerializeField, Min(0f)] private float followingTabsOffsetY = 2f;

    [Header("Hover")]
    [SerializeField, Min(1f)] private float hoverScale = 1.04f;
    [SerializeField, Min(0f)] private float hoverDuration = 0.1f;

    private PopupTabButton selectedTab;

    public IReadOnlyList<PopupTabButton> Tabs => tabs;
    public PopupTabButton SelectedTab => selectedTab;
    public UnityEngine.UI.VerticalLayoutGroup SlotLayout => slotLayout;
    public float HoverScale => hoverScale;
    public float HoverDuration => hoverDuration;
    public float FollowingTabsOffsetY => followingTabsOffsetY;

    private void OnEnable()
    {
        Canvas.preWillRenderCanvases += RegisterLayoutUpdate;
        RefreshLayout();
    }

    private void OnDisable()
    {
        Canvas.preWillRenderCanvases -= RegisterLayoutUpdate;
        UnityEngine.UI.CanvasUpdateRegistry.UnRegisterCanvasElementForRebuild(this);
    }

    public void Select(PopupTabButton tab)
    {
        if (tab == null || selectedTab == tab)
        {
            return;
        }

        for (int i = 0; i < tabs.Length; i++)
        {
            if (tabs[i] == tab)
            {
                selectedTab = tab;
                RefreshLayout();
                return;
            }
        }
    }

    [ContextMenu("Refresh Tab Layout")]
    public void RefreshLayout()
    {
        if (backLayer == null || frontLayer == null || slotLayout == null
            || tabs == null || slots == null || tabs.Length == 0 || slots.Length != tabs.Length)
        {
            return;
        }

        if (selectedTab == null)
        {
            selectedTab = tabs[Mathf.Clamp(defaultSelectedIndex, 0, tabs.Length - 1)];
        }

        UnityEngine.UI.LayoutRebuilder.ForceRebuildLayoutImmediate((RectTransform)slotLayout.transform);
        for (int i = 0; i < tabs.Length; i++)
        {
            PopupTabButton tab = tabs[i];
            if (tab == null)
            {
                continue;
            }

            bool selected = tab == selectedTab;
            tab.Initialize(this);
            RectTransform rect = (RectTransform)tab.transform;
            rect.SetParent(selected ? frontLayer : backLayer, false);
            rect.anchorMin = new Vector2(0f, 1f);
            rect.anchorMax = rect.anchorMin;
            rect.pivot = new Vector2(0.5f, 0.5f);
            tab.ApplySelection(selected);
        }

        SynchronizeTabTransforms();
    }

    private void SynchronizeTabTransforms()
    {
        if (tabs == null || slots == null || tabs.Length != slots.Length)
        {
            return;
        }

        int selectedIndex = System.Array.IndexOf(tabs, selectedTab);
        for (int i = 0; i < tabs.Length; i++)
        {
            PopupTabButton tab = tabs[i];
            RectTransform slot = slots[i];
            if (tab == null || slot == null)
            {
                continue;
            }

            RectTransform rect = (RectTransform)tab.transform;
            Vector3 position = slot.TransformPoint(slot.rect.center);
            if (tab == selectedTab)
            {
                position += slot.TransformVector(Vector3.right * selectedOffsetX);
            }
            else if (selectedIndex >= 0 && i > selectedIndex)
            {
                position += slot.TransformVector(Vector3.down * followingTabsOffsetY);
            }

            if (rect.sizeDelta != slot.rect.size)
            {
                rect.sizeDelta = slot.rect.size;
            }

            if (rect.position != position)
            {
                rect.position = position;
            }
        }
    }

    private void RegisterLayoutUpdate()
    {
        if (slotLayout != null && tabs != null && tabs.Length > 0)
        {
            UnityEngine.UI.CanvasUpdateRegistry.RegisterCanvasElementForLayoutRebuild(this);
        }
    }

    void UnityEngine.UI.ICanvasElement.Rebuild(UnityEngine.UI.CanvasUpdate executing)
    {
        // Read slot positions only after the Vertical Layout Group has placed them.
        if (executing == UnityEngine.UI.CanvasUpdate.PostLayout)
        {
            SynchronizeTabTransforms();
        }
    }

    void UnityEngine.UI.ICanvasElement.LayoutComplete()
    {
    }

    void UnityEngine.UI.ICanvasElement.GraphicUpdateComplete()
    {
    }

    bool UnityEngine.UI.ICanvasElement.IsDestroyed()
    {
        return this == null;
    }
}
