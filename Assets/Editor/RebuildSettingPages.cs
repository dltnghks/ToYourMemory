using System;
using TMPro;
using UnityEditor;
using UnityEngine;
using UnityEngine.UI;

public static class RebuildSettingPages
{
    private const string BasePath = "Assets/04.Prefabs/UI/Popup/UISetting/";
    private const string SelectElementPath = BasePath + "SelectElement.prefab";
    private const string ToggleElementPath = BasePath + "ToggleElement.prefab";
    private const string RowSprite01Path = "Assets/06.UI/MainUI/Setting/Element/GUI_UI_SettingList_01.png";
    private const string RowSprite02Path = "Assets/06.UI/MainUI/Setting/Element/GUI_UI_SettingList_02.png";

    [MenuItem("ToYourMemory/Setup/UI/Rebuild Setting Pages", false, 640)]
    public static void Rebuild()
    {
        GameObject selectPrefab = AssetDatabase.LoadAssetAtPath<GameObject>(SelectElementPath);
        GameObject togglePrefab = AssetDatabase.LoadAssetAtPath<GameObject>(ToggleElementPath);
        Sprite row01 = AssetDatabase.LoadAssetAtPath<Sprite>(RowSprite01Path);
        Sprite row02 = AssetDatabase.LoadAssetAtPath<Sprite>(RowSprite02Path);

        if (selectPrefab == null || togglePrefab == null || row01 == null || row02 == null)
        {
            throw new InvalidOperationException("Setting page source prefab or row sprite is missing.");
        }

        RebuildPage("GamePage.prefab", new RowSpec[]
        {
            Select("화면 형식", "전체 화면", row02),
            Select("해상도", "1920x1080", row01),
            Select("언어", "한국어", row02),
            Select("화면 밝기", "보통", row01),
            Toggle("자동 저장", row02),
        }, selectPrefab, togglePrefab);

        RebuildPage("ControlPage.prefab", new RowSpec[]
        {
            Toggle("자동 힌트", row02),
            Toggle("진행 경로 표시", row01),
            Select("글자 크기", "높음", row02),
            Select("대사 속도", "보통", row01),
            Toggle("음향 효과 시각화", row02),
        }, selectPrefab, togglePrefab);

        RebuildPage("GraphicsPage.prefab", new RowSpec[]
        {
            Select("프레임 제한", "60 FPS", row02),
            Toggle("그림자", row01),
            Toggle("파티클 효과", row02),
            Select("카메라 줌 속도", "높음", row01),
        }, selectPrefab, togglePrefab);

        RebuildPage("AudioPage.prefab", new RowSpec[]
        {
            Toggle("전체 음량", row02),
            Toggle("배경 음악", row01),
            Toggle("효과음", row02),
            Toggle("주변 소리", row01),
        }, selectPrefab, togglePrefab);

        RebuildPage("AccessibilityPage.prefab", new RowSpec[]
        {
            Select("키 설정", "Interact-Shift", row02),
            Select(string.Empty, "편집", row02),
            Select("마우스 감도", "높음", row01),
            Toggle("컨트롤러 설정", row02),
            Select(string.Empty, "높음", row02),
        }, selectPrefab, togglePrefab);

        AssetDatabase.SaveAssets();
        AssetDatabase.Refresh();
    }

    private static void RebuildPage(string pageFile, RowSpec[] rows, GameObject selectPrefab, GameObject togglePrefab)
    {
        string path = BasePath + pageFile;
        GameObject root = PrefabUtility.LoadPrefabContents(path);

        try
        {
            Transform titleGroup = root.transform.childCount > 0 ? root.transform.GetChild(0) : null;

            for (int i = root.transform.childCount - 1; i >= 0; i--)
            {
                Transform child = root.transform.GetChild(i);
                if (child == titleGroup)
                {
                    continue;
                }

                UnityEngine.Object.DestroyImmediate(child.gameObject);
            }

            foreach (RowSpec row in rows)
            {
                GameObject source = row.Kind == RowKind.Select ? selectPrefab : togglePrefab;
                GameObject instance = (GameObject)PrefabUtility.InstantiatePrefab(source, root.transform);
                instance.name = $"{row.Kind}Element - {row.Label}";
                instance.SetActive(true);

                SetChildText(instance.transform, "ElementTitle", row.Label);

                if (row.Kind == RowKind.Select)
                {
                    SetChildText(instance.transform, "Text (TMP)", row.Value);
                    SetChoiceOptions(instance, row.Value);
                }

                Image background = FindDirectChild<Image>(instance.transform, "Background");
                if (background != null)
                {
                    background.sprite = row.Background;
                }
            }

            PrefabUtility.SaveAsPrefabAsset(root, path);
        }
        finally
        {
            PrefabUtility.UnloadPrefabContents(root);
        }
    }

    private static void SetChildText(Transform root, string childName, string text)
    {
        TMP_Text textComponent = FindDirectOrNestedChild<TMP_Text>(root, childName);
        if (textComponent != null)
        {
            textComponent.text = text;
        }
    }

    private static void SetChoiceOptions(GameObject instance, string value)
    {
        SettingChoiceOption choiceOption = instance.GetComponentInChildren<SettingChoiceOption>(true);
        if (choiceOption == null)
        {
            return;
        }

        SerializedObject serializedObject = new SerializedObject(choiceOption);
        SerializedProperty options = serializedObject.FindProperty("options");
        SerializedProperty index = serializedObject.FindProperty("index");

        if (options != null)
        {
            options.arraySize = 1;
            options.GetArrayElementAtIndex(0).stringValue = value;
        }

        if (index != null)
        {
            index.intValue = 0;
        }

        serializedObject.ApplyModifiedPropertiesWithoutUndo();
    }

    private static T FindDirectChild<T>(Transform root, string childName) where T : Component
    {
        for (int i = 0; i < root.childCount; i++)
        {
            Transform child = root.GetChild(i);
            if (child.name == childName && child.TryGetComponent(out T component))
            {
                return component;
            }
        }

        return null;
    }

    private static T FindDirectOrNestedChild<T>(Transform root, string childName) where T : Component
    {
        Transform[] children = root.GetComponentsInChildren<Transform>(true);
        foreach (Transform child in children)
        {
            if (child.name == childName && child.TryGetComponent(out T component))
            {
                return component;
            }
        }

        return null;
    }

    private static RowSpec Select(string label, string value, Sprite background)
    {
        return new RowSpec(RowKind.Select, label, value, background);
    }

    private static RowSpec Toggle(string label, Sprite background)
    {
        return new RowSpec(RowKind.Toggle, label, string.Empty, background);
    }

    private readonly struct RowSpec
    {
        public RowSpec(RowKind kind, string label, string value, Sprite background)
        {
            Kind = kind;
            Label = label;
            Value = value;
            Background = background;
        }

        public RowKind Kind { get; }
        public string Label { get; }
        public string Value { get; }
        public Sprite Background { get; }
    }

    private enum RowKind
    {
        Select,
        Toggle,
    }
}
