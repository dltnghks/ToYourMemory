using System;
using UnityEditor;
using UnityEngine;
using TMPro;

public static class ConfigureLockedMapMessage
{
    private const string MapPath = "Assets/Resources/UI/Popup/InGame/ProgressMapPopup.prefab";

    public static object Apply()
    {
        if (EditorApplication.isPlayingOrWillChangePlaymode)
        {
            throw new InvalidOperationException("Preserve user Play.");
        }
        GameObject root = PrefabUtility.LoadPrefabContents(MapPath);
        try
        {
            RectTransform panel = (RectTransform)root.transform.Find("MapPanel");
            if (panel.Find("LockedMapMessage") != null)
            {
                throw new InvalidOperationException("The message already exists; inspect it before modifying.");
            }
            RectTransform bubble = CreateRect(panel, "LockedMapMessage");
            bubble.anchorMin = Vector2.one;
            bubble.anchorMax = Vector2.one;
            bubble.pivot = new Vector2(1f, 0f);
            bubble.anchoredPosition = new Vector2(-90f, -90f);
            bubble.sizeDelta = new Vector2(380f, 217f);
            CanvasGroup group = bubble.gameObject.AddComponent<CanvasGroup>();
            group.interactable = false;
            group.blocksRaycasts = false;
            RectTransform background = CreateRect(bubble, "Background");
            Stretch(background, Vector2.zero, Vector2.one);
            UnityEngine.UI.Image image = background.gameObject.AddComponent<UnityEngine.UI.Image>();
            image.sprite = AssetDatabase.LoadAssetAtPath<Sprite>("Assets/06.UI/MainUI/Speech/GUI_UI_SpeechBubble_01.png");
            image.raycastTarget = false;
            image.preserveAspect = true;
            TMP_FontAsset font = AssetDatabase.LoadAssetAtPath<TMP_FontAsset>("Assets/06.UI/Fonts/OkDanDan-Bold SDF.asset");
            TextMeshProUGUI speaker = CreateText(bubble, "SpeakerName", font, "로로", 23f);
            Stretch(speaker.rectTransform, new Vector2(0.58f, 0.72f), new Vector2(0.91f, 0.9f));
            TextMeshProUGUI message = CreateText(bubble, "Message", font, "아직 이곳엔 갈 수 없어...", 22f);
            Stretch(message.rectTransform, new Vector2(0.1f, 0.35f), new Vector2(0.91f, 0.69f));
            bubble.gameObject.SetActive(false);
            SerializedObject popup = new SerializedObject(root.GetComponent<ProgressMapPopup>());
            popup.FindProperty("lockedMessageRoot").objectReferenceValue = bubble.gameObject;
            popup.FindProperty("lockedMessageDuration").floatValue = 3f;
            popup.ApplyModifiedPropertiesWithoutUndo();
            PrefabUtility.SaveAsPrefabAsset(root, MapPath);
            return new { map = MapPath, bubble = bubble.name, size = bubble.sizeDelta.ToString(), duration = 3f, message = message.text };
        }
        finally
        {
            PrefabUtility.UnloadPrefabContents(root);
        }
    }

    private static RectTransform CreateRect(Transform parent, string name)
    {
        RectTransform rect = new GameObject(name, typeof(RectTransform)).GetComponent<RectTransform>();
        rect.SetParent(parent, false);
        rect.gameObject.layer = parent.gameObject.layer;
        return rect;
    }

    private static void Stretch(RectTransform rect, Vector2 minimum, Vector2 maximum)
    {
        rect.anchorMin = minimum;
        rect.anchorMax = maximum;
        rect.offsetMin = Vector2.zero;
        rect.offsetMax = Vector2.zero;
    }

    private static TextMeshProUGUI CreateText(Transform parent, string name, TMP_FontAsset font, string text, float size)
    {
        TextMeshProUGUI label = CreateRect(parent, name).gameObject.AddComponent<TextMeshProUGUI>();
        label.font = font;
        label.text = text;
        label.fontSize = size;
        label.color = new Color32(50, 44, 39, 255);
        label.alignment = TextAlignmentOptions.Center;
        label.raycastTarget = false;
        label.enableAutoSizing = false;
        return label;
    }
}
