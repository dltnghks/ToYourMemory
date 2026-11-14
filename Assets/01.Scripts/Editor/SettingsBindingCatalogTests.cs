using System;
using System.Collections.Generic;
using System.Linq;
using NUnit.Framework;
using UnityEditor;
using UnityEngine;

public sealed class SettingsBindingCatalogTests
{
    private const string ChoiceOptionsFolder = "Assets/08.ScriptableObjects/UI/Settings/Options/Choice";
    private const string PopupPrefabPath = "Assets/04.Prefabs/UI/Popup/UISetting/UISetting.prefab";

    [Test]
    public void GamePage_HasThreeActiveRowsInRequestedOrder()
    {
        GameObject popup = PrefabUtility.LoadPrefabContents(PopupPrefabPath);
        try
        {
            SettingPageView page = popup.GetComponentsInChildren<SettingPageView>(true).Single(view => view.name == "GamePage");
            Transform[] rows = Enumerable.Range(0, page.transform.childCount).Select(index => page.transform.GetChild(index))
                .Where(child => child.gameObject.activeSelf).ToArray();
            Assert.That(rows.Length, Is.EqualTo(3));
            Assert.That(rows[0].GetComponent<SettingToggleOption>().OptionId, Is.EqualTo(SettingOptionId.OutlineEffects));
            Assert.That(rows[1].GetComponent<SettingToggleOption>().OptionId, Is.EqualTo(SettingOptionId.AutoHint));
            Assert.That(rows[2].GetComponent<SettingChoiceOption>().OptionId, Is.EqualTo(SettingOptionId.DialogueSpeed));
            CollectionAssert.AreEqual(new[] { "아웃라인 효과", "할 일 목록", "대사 속도" }, rows.Select(row =>
                row.GetComponentsInChildren<TMPro.TMP_Text>(true).Single(text => text.name == "ElementTitle").text).ToArray());
            Assert.That(rows.Take(2).All(row => PrefabUtility.GetPrefabAssetPathOfNearestInstanceRoot(row.gameObject)
                .EndsWith("/Elements/SettingToggleElement.prefab")), Is.True);
            UnityEngine.UI.LayoutRebuilder.ForceRebuildLayoutImmediate((RectTransform)page.transform);
            float gap = ((RectTransform)rows[0]).anchoredPosition.y - ((RectTransform)rows[1]).anchoredPosition.y;
            Assert.That(gap, Is.GreaterThan(0f));
            Assert.That(((RectTransform)rows[1]).anchoredPosition.y - ((RectTransform)rows[2]).anchoredPosition.y,
                Is.EqualTo(gap).Within(0.01f));
            SettingsData current = SettingsData.CreateDefault();
            SettingsData working = current.Clone();
            SettingsPopupBindings.Bind(popup.GetComponent<UISettingPopup>(), working);
            SettingToggleOption outline = rows[0].GetComponent<SettingToggleOption>();
            Assert.That(outline.Definition.IsAvailable && outline.Value, Is.True);
            outline.SetValue(false);
            Assert.That(working.Game.OutlineEffects, Is.False);
            Assert.That(current.Game.OutlineEffects, Is.True);
            Assert.That(working.Game.AutoHint, Is.True);
        }
        finally { PrefabUtility.UnloadPrefabContents(popup); }
    }

    [Test]
    public void UISettingPopup_AllRowsReferenceMatchingDefinitions()
    {
        GameObject popup = PrefabUtility.LoadPrefabContents(PopupPrefabPath);
        HashSet<SettingOptionId> optionIds = new HashSet<SettingOptionId>();

        try
        {
            Assert.IsTrue(typeof(SettingOptionDefinition).IsAbstract);

            foreach (SettingChoiceOption option in popup.GetComponentsInChildren<SettingChoiceOption>(true))
            {
                Assert.IsNotNull(option.Definition, option.name);
                Assert.AreEqual(option.OptionId, option.Definition.OptionId, option.name);
                optionIds.Add(option.OptionId);
            }

            foreach (SettingSliderOption option in popup.GetComponentsInChildren<SettingSliderOption>(true))
            {
                Assert.IsNotNull(option.Definition, option.name);
                Assert.AreEqual(option.OptionId, option.Definition.OptionId, option.name);
                optionIds.Add(option.OptionId);
            }

            foreach (SettingToggleOption option in popup.GetComponentsInChildren<SettingToggleOption>(true))
            {
                Assert.IsNotNull(option.Definition, option.name);
                Assert.AreEqual(option.OptionId, option.Definition.OptionId, option.name);
                optionIds.Add(option.OptionId);
            }
        }
        finally
        {
            PrefabUtility.UnloadPrefabContents(popup);
        }

        Assert.AreEqual(Enum.GetValues(typeof(SettingOptionId)).Length - 1, optionIds.Count);
    }

    [Test]
    public void SettingsBindingCatalog_MapsSupportedValuesAndQualityChoices()
    {
        SettingsData settings = SettingsData.CreateDefault();

        Assert.IsTrue(SettingsBindingCatalog.TryCreateChoiceBinding(SettingOptionId.DialogueSpeed,
            settings, out int dialogueIndex, out Action<int> setDialogueSpeed));
        Assert.AreEqual((int)DialogueSpeed.Normal, dialogueIndex);
        setDialogueSpeed((int)DialogueSpeed.Fast);
        Assert.AreEqual(DialogueSpeed.Fast, settings.Game.DialogueSpeed);

        Assert.IsTrue(SettingsBindingCatalog.TryCreateSliderBinding(SettingOptionId.MasterVolume,
            settings, out float volume, out Action<float> setVolume));
        Assert.AreEqual(1f, volume);
        setVolume(0.3f);
        Assert.AreEqual(0.3f, settings.Audio.MasterVolume);

        ChoiceSettingOptionDefinition qualityDefinition = AssetDatabase.LoadAssetAtPath<ChoiceSettingOptionDefinition>(
            ChoiceOptionsFolder + "/QualityLevel.asset");
        Assert.IsNotNull(qualityDefinition);
        CollectionAssert.AreEqual(new[] { "낮음", "보통", "높음" }, SettingsBindingCatalog.GetChoiceOptions(qualityDefinition));
        Assert.IsTrue(SettingsBindingCatalog.IsChoiceOptionCountSupported(SettingOptionId.QualityLevel, 3));
        Assert.IsFalse(SettingsBindingCatalog.IsChoiceOptionCountSupported(SettingOptionId.QualityLevel, 2));

        Assert.IsTrue(SettingsBindingCatalog.TryCreateChoiceBinding(SettingOptionId.QualityLevel,
            settings, out int qualityIndex, out Action<int> setQuality));
        Assert.That(qualityIndex, Is.InRange(0, 2));
        setQuality(2);
        Assert.AreEqual(2, settings.Graphics.QualityLevel);
        string[] profileNames = { "Low", "Medium", "High" };
        for (int i = 0; i < profileNames.Length; i++)
        {
            Assert.AreEqual(profileNames[i], QualitySettings.names[SettingsBindingCatalog.GetRuntimeQualityLevel(i)]);
        }
    }

    [Test]
    public void AutoHintToggle_IsAvailable_AndUpdatesOnlyTheWorkingSettings()
    {
        GameObject popupObject = PrefabUtility.LoadPrefabContents(PopupPrefabPath);
        try
        {
            SettingsData current = SettingsData.CreateDefault();
            SettingsData working = current.Clone();
            UISettingPopup popup = popupObject.GetComponent<UISettingPopup>();
            SettingsPopupBindings.Bind(popup, working);
            SettingToggleOption autoHint = popupObject.GetComponentsInChildren<SettingToggleOption>(true)
                .Single(option => option.OptionId == SettingOptionId.AutoHint);
            Assert.That(autoHint.Definition.IsAvailable, Is.True);
            Assert.That(autoHint.Value, Is.True);
            Assert.That(autoHint.GetComponentsInChildren<UnityEngine.UI.Button>(true)
                .All(button => button.interactable), Is.True);
            autoHint.SetValue(false);
            Assert.That(working.Game.AutoHint, Is.False);
            Assert.That(current.Game.AutoHint, Is.True);
            SettingsPopupBindings.Bind(popup, current.Clone());
            Assert.That(autoHint.Value, Is.True);
        }
        finally
        {
            PrefabUtility.UnloadPrefabContents(popupObject);
        }
    }

    [Test]
    public void ChangingOptions_KeepsLayoutOrderAndHighlightsOneRow()
    {
        GameObject popupObject = PrefabUtility.LoadPrefabContents(PopupPrefabPath);
        try
        {
            popupObject.SetActive(true);
            UISettingPopup popup = popupObject.GetComponent<UISettingPopup>();
            foreach (SettingPageView page in popupObject.GetComponentsInChildren<SettingPageView>(true))
            {
                page.SetVisible(true);
            }

            SettingSliderOption mouse = popupObject.GetComponentsInChildren<SettingSliderOption>(true)
                .Single(option => option.OptionId == SettingOptionId.MouseSensitivity);
            SettingChoiceOption quality = popupObject.GetComponentsInChildren<SettingChoiceOption>(true)
                .Single(option => option.OptionId == SettingOptionId.QualityLevel);
            SettingSliderOption brightness = popupObject.GetComponentsInChildren<SettingSliderOption>(true)
                .Single(option => option.OptionId == SettingOptionId.Brightness);
            typeof(SettingSliderOption).GetMethod("Awake",
                System.Reflection.BindingFlags.Instance | System.Reflection.BindingFlags.NonPublic).Invoke(mouse, null);
            SettingsData settings = SettingsData.CreateDefault();
            SettingsPopupBindings.Bind(popup, settings);

            int mouseSiblingIndex = mouse.transform.GetSiblingIndex();
            int qualitySiblingIndex = quality.transform.GetSiblingIndex();
            int brightnessSiblingIndex = brightness.transform.GetSiblingIndex();
            Vector2 mousePosition = ((RectTransform)mouse.transform).anchoredPosition;
            Vector2 qualityPosition = ((RectTransform)quality.transform).anchoredPosition;
            Assert.That(mouse.transform.parent.GetComponent<UnityEngine.UI.VerticalLayoutGroup>().enabled, Is.True);
            Assert.That(quality.transform.parent.GetComponent<UnityEngine.UI.VerticalLayoutGroup>().enabled, Is.True);
            UnityEngine.UI.VerticalLayoutGroup graphicsLayout = quality.transform.parent.GetComponent<UnityEngine.UI.VerticalLayoutGroup>();
            Assert.That(graphicsLayout.padding.left, Is.EqualTo(218));
            Assert.That(graphicsLayout.padding.top, Is.EqualTo(241));
            Assert.That(graphicsLayout.spacing, Is.Zero);
            Assert.That(graphicsLayout.childControlWidth || graphicsLayout.childControlHeight ||
                graphicsLayout.childForceExpandWidth || graphicsLayout.childForceExpandHeight, Is.False);
            SettingChoiceOption screenMode = popupObject.GetComponentsInChildren<SettingChoiceOption>(true)
                .Single(option => option.OptionId == SettingOptionId.ScreenMode);
            SettingChoiceOption frameRate = popupObject.GetComponentsInChildren<SettingChoiceOption>(true)
                .Single(option => option.OptionId == SettingOptionId.FrameRateLimit);
            Assert.That(screenMode.transform.GetSiblingIndex(), Is.LessThan(qualitySiblingIndex));
            Assert.That(qualitySiblingIndex, Is.LessThan(brightnessSiblingIndex));
            Assert.That(brightnessSiblingIndex, Is.LessThan(frameRate.transform.GetSiblingIndex()));
            mouse.SetValue(0.35f);
            UnityEngine.UI.Image mouseBorder = mouse.transform.Find("Background/HighlightBorder").GetComponent<UnityEngine.UI.Image>();
            Assert.AreEqual(0.35f, settings.Control.MouseSensitivity);
            Assert.IsNotNull(mouseBorder);
            Assert.IsTrue(mouseBorder.gameObject.activeSelf);
            Assert.AreEqual(mouseSiblingIndex, mouse.transform.GetSiblingIndex());
            Assert.AreEqual(mousePosition, ((RectTransform)mouse.transform).anchoredPosition);

            RectTransform mouseRect = (RectTransform)mouse.transform;
            Vector2 originalSize = mouseRect.rect.size;
            mouseRect.SetSizeWithCurrentAnchors(RectTransform.Axis.Horizontal, 600f);
            mouseRect.SetSizeWithCurrentAnchors(RectTransform.Axis.Vertical, 110f);
            Assert.AreEqual(new Vector2(600f, 110f), mouse.transform.Find("Background").GetComponent<RectTransform>().rect.size);
            Assert.AreEqual(new Vector2(592f, 110f), mouseBorder.rectTransform.rect.size);
            Assert.IsFalse(mouseBorder.fillCenter);
            mouseRect.SetSizeWithCurrentAnchors(RectTransform.Axis.Horizontal, originalSize.x);
            mouseRect.SetSizeWithCurrentAnchors(RectTransform.Axis.Vertical, originalSize.y);

            quality.name = "QualityElement";
            quality.SelectNext();
            UnityEngine.UI.Image qualityBorder = quality.transform.Find("Background/HighlightBorder").GetComponent<UnityEngine.UI.Image>();
            Assert.AreEqual(quality.Index, settings.Graphics.QualityLevel);
            Assert.IsNotNull(qualityBorder);
            Assert.IsTrue(qualityBorder.gameObject.activeSelf);
            Assert.IsFalse(mouseBorder.gameObject.activeSelf);
            Assert.AreEqual(new Color(1f, 134f / 255f, 0f, 1f), qualityBorder.color);
            Assert.AreSame(mouseBorder.sprite, qualityBorder.sprite);
            Assert.AreEqual(UnityEngine.UI.Image.Type.Sliced, qualityBorder.type);
            Assert.IsFalse(qualityBorder.raycastTarget);
            Assert.AreEqual(mouseSiblingIndex, mouse.transform.GetSiblingIndex());
            Assert.AreEqual(qualitySiblingIndex, quality.transform.GetSiblingIndex());
            Assert.AreEqual(qualityPosition, ((RectTransform)quality.transform).anchoredPosition);
            Assert.AreEqual(1, popupObject.GetComponentsInChildren<UnityEngine.UI.Image>(true)
                .Count(image => image.name == "HighlightBorder" && image.gameObject.activeSelf));

            quality.SelectNext();
            Assert.AreEqual(qualitySiblingIndex, quality.transform.GetSiblingIndex());
            popup.HighlightOption(brightness);
            Assert.AreEqual(qualitySiblingIndex, quality.transform.GetSiblingIndex());
            Assert.AreEqual(brightnessSiblingIndex, brightness.transform.GetSiblingIndex());
            Assert.IsFalse(qualityBorder.gameObject.activeSelf);
            Assert.AreEqual(1, popupObject.GetComponentsInChildren<UnityEngine.UI.Image>(true)
                .Count(image => image.name == "HighlightBorder" && image.gameObject.activeSelf));

            typeof(UISettingPopup).GetMethod("ClearKeyboardHighlight",
                System.Reflection.BindingFlags.Instance | System.Reflection.BindingFlags.NonPublic).Invoke(popup, null);
            Assert.AreEqual(brightnessSiblingIndex, brightness.transform.GetSiblingIndex());
            Assert.AreEqual(qualitySiblingIndex, quality.transform.GetSiblingIndex());
            Assert.AreEqual(mouseSiblingIndex, mouse.transform.GetSiblingIndex());
            Assert.AreEqual(0, popupObject.GetComponentsInChildren<UnityEngine.UI.Image>(true)
                .Count(image => image.name == "HighlightBorder" && image.gameObject.activeSelf));
            Assert.IsEmpty(popupObject.GetComponentsInChildren<UnityEngine.UI.Outline>(true));
        }
        finally
        {
            PrefabUtility.UnloadPrefabContents(popupObject);
        }
    }
}
