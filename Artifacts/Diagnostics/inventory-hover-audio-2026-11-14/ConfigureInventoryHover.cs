using System;
using System.IO;
using System.Linq;
using System.Security.Cryptography;
using Newtonsoft.Json;
using UnityEditor;
using UnityEngine;

public static class ConfigureInventoryHover
{
    public static object Apply()
    {
        if (EditorApplication.isPlayingOrWillChangePlaymode)
        {
            throw new InvalidOperationException("Preserve user Play.");
        }
        const string path = "Assets/Resources/UI/Popup/UIInventory/InventoryPopup.prefab";
        const string sharedPath = "Assets/08.ScriptableObjects/UI/Presentation/ButtonDefault.asset";
        const string presetPath = "Assets/08.ScriptableObjects/UI/Presentation/InventorySlot.asset";
        string before = Hash(sharedPath);
        UIButtonMotionPreset shared = AssetDatabase.LoadAssetAtPath<UIButtonMotionPreset>(sharedPath);
        UIButtonMotionPreset preset = AssetDatabase.LoadAssetAtPath<UIButtonMotionPreset>(presetPath);
        if (preset == null)
        {
            preset = UnityEngine.Object.Instantiate(shared);
            preset.name = "InventorySlot";
            AssetDatabase.CreateAsset(preset, presetPath);
        }
        SerializedObject data = new SerializedObject(preset);
        data.FindProperty("hoverScale").floatValue = 1f;
        data.ApplyModifiedPropertiesWithoutUndo();
        GameObject root = PrefabUtility.LoadPrefabContents(path);
        try
        {
            InventorySlotView[] slots = root.GetComponentsInChildren<InventorySlotView>(true);
            foreach (InventorySlotView slot in slots)
            {
                UIButtonMotion motion = slot.GetComponent<UIButtonMotion>();
                if (motion != null)
                {
                    SerializedObject motionData = new SerializedObject(motion);
                    motionData.FindProperty("preset").objectReferenceValue = preset;
                    motionData.FindProperty("bringToFrontOnHover").boolValue = false;
                    motionData.FindProperty("bringMotionTargetToFrontOnHover").boolValue = false;
                    motionData.ApplyModifiedPropertiesWithoutUndo();
                }
                UIButtonStateVisual visual = slot.GetComponent<UIButtonStateVisual>();
                if (visual != null)
                {
                    SerializedObject visualData = new SerializedObject(visual);
                    visualData.FindProperty("hoverSprite").objectReferenceValue = visualData.FindProperty("defaultSprite").objectReferenceValue;
                    visualData.FindProperty("hoverTexture").objectReferenceValue = visualData.FindProperty("defaultTexture").objectReferenceValue;
                    visualData.FindProperty("hoverColor").colorValue = visualData.FindProperty("defaultColor").colorValue;
                    visualData.ApplyModifiedPropertiesWithoutUndo();
                }
            }
            PrefabUtility.SaveAsPrefabAsset(root, path);
            AssetDatabase.SaveAssets();
            object report = new
            {
                slots = slots.Length,
                hoverScale = preset.HoverScale,
                sharedPresetUnchanged = before == Hash(sharedPath),
                pressedScalePreserved = preset.PressedScale == shared.PressedScale,
                clickMotionPreserved = preset.ClickPunch == shared.ClickPunch,
                templateUsesPreset = new SerializedObject(root.GetComponent<InventoryPopup>()).FindProperty("slotPrefab").objectReferenceValue != null
            };
            File.WriteAllText("Artifacts/Diagnostics/inventory-hover-audio-2026-11-14/applied.json", JsonConvert.SerializeObject(report, Formatting.Indented));
            return report;
        }
        finally
        {
            PrefabUtility.UnloadPrefabContents(root);
        }
    }

    private static string Hash(string path)
    {
        using (SHA256 hash = SHA256.Create())
        {
            return BitConverter.ToString(hash.ComputeHash(File.ReadAllBytes(path)));
        }
    }
}
