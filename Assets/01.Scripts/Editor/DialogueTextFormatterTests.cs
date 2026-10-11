using NUnit.Framework;
using TMPro;
using UnityEditor;
using UnityEngine;

public sealed class DialogueTextFormatterTests
{
    [TestCase(null, "")]
    [TestCase("", "")]
    [TestCase("  \r\n\t", "  \r\n\t")]
    [TestCase("단어가 잘리지 않도록!", "<nobr>단어가</nobr> <nobr>잘리지</nobr> <nobr>않도록!</nobr>")]
    [TestCase("앞  뒤\r\n다음\t단어", "<nobr>앞</nobr>  <nobr>뒤</nobr>\r\n<nobr>다음</nobr>\t<nobr>단어</nobr>")]
    [TestCase("첫줄<br>다음줄", "<nobr>첫줄</nobr><br><nobr>다음줄</nobr>")]
    [TestCase("<b>강조</b> <color=#ff0000>색상</color>", "<nobr><b>강조</b></nobr> <nobr><color=#ff0000>색상</color></nobr>")]
    [TestCase("<link=\"two words\">링크</link>", "<nobr><link=\"two words\">링크</link></nobr>")]
    [TestCase("<nobr>보관해<nobr> <nobr>두었던<nobr>", "<nobr>보관해</nobr> <nobr>두었던</nobr>")]
    [TestCase("<noparse><b>그대로 표시</b></noparse> 다음", "<noparse><b>그대로 표시</b></noparse> <nobr>다음</nobr>")]
    public void Formatting_PreservesTextWhitespaceAndRichText(string text, string expected)
    {
        Assert.AreEqual(expected, DialogueTextFormatter.WrapWords(text));
        Assert.AreEqual(expected, DialogueTextFormatter.WrapWords(expected));
    }

    [TestCase(false)]
    [TestCase(true)]
    public void Rendering_MovesTheWholeKoreanWordToTheNextLine(bool useRichText)
    {
        bool previousHangulRules = TMP_Settings.useModernHangulLineBreakingRules;
        TMP_FontAsset font = TMP_FontAsset.CreateFontAsset(
            AssetDatabase.LoadAssetAtPath<Font>("Assets/06.UI/Fonts/OkDanDan-Bold.ttf"));
        GameObject root = new GameObject("DialogueWordWrappingTests", typeof(RectTransform), typeof(Canvas));
        GameObject textRoot = new GameObject("Text", typeof(RectTransform), typeof(TextMeshProUGUI));
        textRoot.transform.SetParent(root.transform, false);
        try
        {
            TMP_Settings.useModernHangulLineBreakingRules = false;
            TMP_Text text = textRoot.GetComponent<TMP_Text>();
            text.font = font;
            text.fontSize = 32f;
            text.enableAutoSizing = false;
            text.textWrappingMode = TextWrappingModes.Normal;
            text.rectTransform.sizeDelta = new Vector2(text.GetPreferredValues("가나다").x * 1.6f, 500f);
            text.text = "가나다 라마바";
            text.ForceMeshUpdate();
            Assert.AreNotEqual(text.textInfo.characterInfo[4].lineNumber, text.textInfo.characterInfo[6].lineNumber);

            string input = useRichText ? "<color=#ff0000><b>가나다 라마바</b></color>" : "가나다 라마바";
            text.text = DialogueTextFormatter.WrapWords(input);
            text.ForceMeshUpdate();
            Assert.AreEqual(7, text.textInfo.characterCount);
            Assert.AreEqual(text.textInfo.characterInfo[0].lineNumber, text.textInfo.characterInfo[2].lineNumber);
            Assert.AreEqual(text.textInfo.characterInfo[4].lineNumber, text.textInfo.characterInfo[6].lineNumber);
            Assert.AreNotEqual(text.textInfo.characterInfo[0].lineNumber, text.textInfo.characterInfo[4].lineNumber);
            if (useRichText)
            {
                Assert.AreEqual((Color32)Color.red, text.textInfo.characterInfo[0].color);
                Assert.AreEqual((Color32)Color.red, text.textInfo.characterInfo[6].color);
                Assert.IsTrue((text.textInfo.characterInfo[6].style & FontStyles.Bold) != 0);
            }
        }
        finally
        {
            TMP_Settings.useModernHangulLineBreakingRules = previousHangulRules;
            Object.DestroyImmediate(root);
            foreach (Texture2D atlas in font.atlasTextures)
            {
                Object.DestroyImmediate(atlas);
            }
            Object.DestroyImmediate(font.material);
            Object.DestroyImmediate(font);
        }
    }

    [TestCase("Assets/Resources/UI/Dialogue/FixedDialoguePresenter.prefab")]
    [TestCase("Assets/Resources/UI/Dialogue/BubbleDialoguePresenter.prefab")]
    public void Presenter_UsesNoBreakTagsWithoutCountingThemAsTypedCharacters(string path)
    {
        GameObject root = PrefabUtility.LoadPrefabContents(path);
        try
        {
            root.AddComponent<Canvas>();
            DialoguePresenterBase presenter = root.GetComponent<DialoguePresenterBase>();
            SerializedObject settings = new SerializedObject(presenter);
            TMP_Text text = (TMP_Text)settings.FindProperty("dialogueText").objectReferenceValue;
            root.GetComponent<UIPresentation>().Stop();
            SerializedObject presentation = new SerializedObject(root.GetComponent<UIPresentation>());
            presentation.FindProperty("preset").objectReferenceValue = null;
            presentation.ApplyModifiedPropertiesWithoutUndo();
            text.font = TMP_Settings.defaultFontAsset;
            text.richText = false;
            presenter.ShowLine(new DialogueLineDefinition(), "First second\nthird");
            Assert.IsTrue(text.richText);
            Assert.AreEqual("<nobr>First</nobr> <nobr>second</nobr>\n<nobr>third</nobr>", text.text);
            Assert.AreEqual(18, text.textInfo.characterCount);
            Assert.AreEqual(0, text.maxVisibleCharacters);
            Assert.IsTrue(presenter.IsTyping);
            Assert.IsTrue(presenter.TryCompleteCurrentLine());
            Assert.AreEqual(18, text.maxVisibleCharacters);
            Assert.IsFalse(presenter.IsTyping);
        }
        finally
        {
            root.GetComponent<UIPresentation>().Stop();
            PrefabUtility.UnloadPrefabContents(root);
        }
    }
}
