using NUnit.Framework;
using UnityEditor;
using UnityEngine;
using UnityEngine.EventSystems;

public sealed class PopupTabLayoutTests
{
    [TestCase("Assets/04.Prefabs/UI/Popup/UISetting/UISetting.prefab", 5)]
    [TestCase("Assets/Resources/UI/Popup/InGame/AlbumPopup.prefab", 2)]
    [TestCase("Assets/Resources/UI/Popup/UIInventory/InventoryPopup.prefab", 1)]
    [TestCase("Assets/04.Prefabs/UI/Popup/TitleSettingPopup.prefab", 5)]
    [TestCase("Assets/04.Prefabs/UI/Popup/TitleAlbumPopup.prefab", 2)]
    public void Tabs_ShareSelectionHoverAndSpacingRules(string prefabPath, int tabCount)
    {
        GameObject instance = Object.Instantiate(AssetDatabase.LoadAssetAtPath<GameObject>(prefabPath));
        try
        {
            PopupTabLayout layout = instance.GetComponentInChildren<PopupTabLayout>(true);
            Assert.IsNotNull(layout);
            Assert.AreEqual(tabCount, layout.Tabs.Count);
            Assert.IsNotNull(layout.SlotLayout);
            Assert.AreEqual(tabCount, layout.SlotLayout.transform.childCount);
            layout.RefreshLayout();
            float[] heights = new float[tabCount];
            for (int i = 0; i < tabCount; i++)
            {
                RectTransform rect = (RectTransform)layout.Tabs[i].transform;
                heights[i] = rect.position.y;
                Assert.AreEqual(new Vector2(0.5f, 0.5f), rect.pivot);
                Assert.IsNull(rect.GetComponent<UIButtonMotion>(), "A tab must have only the common hover handler.");
            }

            if (tabCount > 1)
            {
                float interval = heights[0] - heights[1];
                for (int i = 2; i < tabCount; i++)
                {
                    Assert.AreEqual(interval, heights[i - 1] - heights[i], 0.001f);
                }
            }

            for (int selectedIndex = 0; selectedIndex < tabCount; selectedIndex++)
            {
                PopupTabButton selected = layout.Tabs[selectedIndex];
                selected.Select();
                Assert.AreSame(selected, layout.SelectedTab);
                Assert.AreEqual(tabCount, layout.SlotLayout.transform.childCount, "Selecting a tab removed its layout slot.");
                Sprite selectedSprite = selected.GetComponent<UnityEngine.UI.Image>().sprite;
                ExecuteEvents.Execute(selected.gameObject, new PointerEventData(null), ExecuteEvents.pointerEnterHandler);
                Assert.AreEqual(Vector3.one, selected.transform.localScale, "Selected tab changed size on hover.");
                Assert.AreSame(selectedSprite, selected.GetComponent<UnityEngine.UI.Image>().sprite);

                for (int i = 0; i < tabCount; i++)
                {
                    PopupTabButton tab = layout.Tabs[i];
                    Assert.AreEqual(i == selectedIndex, tab.IsSelected);
                    Assert.AreEqual(heights[i], tab.transform.position.y, 0.001f, "Selection moved the tab vertically.");
                    if (i == selectedIndex)
                    {
                        continue;
                    }

                    Vector3 center = tab.transform.position;
                    ExecuteEvents.Execute(tab.gameObject, new PointerEventData(null), ExecuteEvents.pointerEnterHandler);
                    Assert.AreEqual(Vector3.one * layout.HoverScale, tab.transform.localScale);
                    Assert.AreEqual(center, tab.transform.position, "Hover moved the tab center.");
                    ExecuteEvents.Execute(tab.gameObject, new PointerEventData(null), ExecuteEvents.pointerExitHandler);
                    Assert.AreEqual(Vector3.one, tab.transform.localScale);
                }
            }

            if (tabCount > 1)
            {
                float previousInterval = layout.Tabs[0].transform.position.y - layout.Tabs[1].transform.position.y;
                layout.SlotLayout.spacing += 11f;
                Canvas.ForceUpdateCanvases();
                float updatedInterval = layout.Tabs[0].transform.position.y - layout.Tabs[1].transform.position.y;
                Assert.AreEqual(previousInterval + 11f, updatedInterval, 0.001f,
                    "The Vertical Layout Group spacing must control tab positions.");
            }
        }
        finally
        {
            Object.DestroyImmediate(instance);
        }
    }
}
