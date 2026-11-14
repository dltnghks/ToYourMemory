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
            RectTransform[] slots = GetSlots(layout);
            float[] heights = new float[tabCount];
            for (int i = 0; i < tabCount; i++)
            {
                RectTransform rect = (RectTransform)layout.Tabs[i].transform;
                heights[i] = slots[i].TransformPoint(slots[i].rect.center).y;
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
                    float expectedY = heights[i] + (i > selectedIndex
                        ? slots[i].TransformVector(Vector3.down * layout.FollowingTabsOffsetY).y : 0f);
                    Assert.AreEqual(expectedY, tab.transform.position.y, 0.001f,
                        "Only tabs below the selection receive the fixed downward offset.");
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

    [TestCase(1f)]
    [TestCase(0.5f)]
    public void SelectingTabs_OffsetsFollowingTabsByTwoUnitsWithoutAccumulation(float scale)
    {
        GameObject instance = Object.Instantiate(AssetDatabase.LoadAssetAtPath<GameObject>(
            "Assets/04.Prefabs/UI/Popup/UISetting/UISetting.prefab"));
        try
        {
            instance.transform.localScale = Vector3.one * scale;
            PopupTabLayout layout = instance.GetComponentInChildren<PopupTabLayout>(true);
            layout.RefreshLayout();
            RectTransform[] slots = GetSlots(layout);
            Assert.That(layout.FollowingTabsOffsetY, Is.EqualTo(2f));
            Assert.That(layout.SlotLayout.spacing, Is.EqualTo(3f), "Keep the last ESY/Test5 UI commit's spacing.");
            foreach (int selection in new[] { 0, 2, 4, 1, 0 })
            {
                layout.Tabs[selection].Select();
                layout.RefreshLayout();
                layout.RefreshLayout();
                Canvas.ForceUpdateCanvases();
                for (int i = 0; i < layout.Tabs.Count; i++)
                {
                    Vector3 expected = slots[i].TransformPoint(slots[i].rect.center);
                    if (i == selection)
                    {
                        expected += slots[i].TransformVector(Vector3.left * 18f);
                    }
                    else if (i > selection)
                    {
                        expected += slots[i].TransformVector(Vector3.down * 2f);
                    }
                    Vector3 actual = layout.Tabs[i].transform.position;
                    Assert.That(actual.x, Is.EqualTo(expected.x).Within(0.001f));
                    Assert.That(actual.y, Is.EqualTo(expected.y).Within(0.001f));
                }
            }
        }
        finally { Object.DestroyImmediate(instance); }
    }

    private static RectTransform[] GetSlots(PopupTabLayout layout)
    {
        SerializedProperty references = new SerializedObject(layout).FindProperty("slots");
        RectTransform[] slots = new RectTransform[references.arraySize];
        for (int i = 0; i < slots.Length; i++)
        {
            slots[i] = (RectTransform)references.GetArrayElementAtIndex(i).objectReferenceValue;
        }
        return slots;
    }
}
