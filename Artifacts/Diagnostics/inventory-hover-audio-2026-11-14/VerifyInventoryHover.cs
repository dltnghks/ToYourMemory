using System;
using System.IO;
using System.Linq;
using System.Threading.Tasks;
using Newtonsoft.Json;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.SceneManagement;
using UnityEngine.UI;

public static class VerifyInventoryHover
{
    private const string Output = "Artifacts/Diagnostics/inventory-hover-audio-2026-11-14/";
    private const string Key = "ToYourMemory.InventoryHoverVerification";

    public static object Prepare()
    {
        if (EditorApplication.isPlayingOrWillChangePlaymode || Enumerable.Range(0, SceneManager.sceneCount).Any(i => SceneManager.GetSceneAt(i).isDirty))
        {
            throw new InvalidOperationException("Preserve user Play and unsaved scenes.");
        }
        File.WriteAllText(Output + "original-scenes.json", JsonConvert.SerializeObject(EditorSceneManager.GetSceneManagerSetup()));
        File.WriteAllText(Output + "background.json", JsonConvert.SerializeObject(Application.runInBackground));
        EditorSceneManager.NewScene(NewSceneSetup.EmptyScene, NewSceneMode.Single);
        GameManager core = new GameObject("InventoryHoverVerificationCore").AddComponent<GameManager>();
        SerializedObject settings = new SerializedObject(core);
        settings.FindProperty("loadTitleOnStart").boolValue = false;
        settings.ApplyModifiedPropertiesWithoutUndo();
        core.enabled = false;
        GameObject save = new GameObject("Save");
        save.transform.SetParent(core.transform);
        save.AddComponent<SaveManager>().enabled = false;
        string marker = "InventoryHoverVerification_" + Guid.NewGuid().ToString("N");
        new GameObject(marker).transform.SetParent(core.transform);
        SessionState.SetString(Key, marker);
        return marker;
    }

    public static async Task<object> Run()
    {
        string marker = SessionState.GetString(Key, string.Empty);
        if (!Application.isPlaying || GameObject.Find(marker) == null || GameServices.Save.enabled)
        {
            throw new InvalidOperationException("Owned Play with disabled save required.");
        }
        Application.runInBackground = true;
        GameServices.Manager.SetState(GameState.Playing);
        foreach (ItemAcquiredPopupPresenter presenter in UnityEngine.Object.FindObjectsByType<ItemAcquiredPopupPresenter>(FindObjectsInactive.Include))
        {
            presenter.enabled = false;
        }
        ItemDefinition item = AssetDatabase.FindAssets("t:ItemDefinition").Select(guid => AssetDatabase.LoadAssetAtPath<ItemDefinition>(AssetDatabase.GUIDToAssetPath(guid)))
            .First(definition => definition != null && definition.Icon != null);
        GameServices.Inventory.AddItem(item);
        InventoryPopup popup = GameServices.UI.GetPopup(AssetDatabase.LoadAssetAtPath<InventoryPopup>("Assets/Resources/UI/Popup/UIInventory/InventoryPopup.prefab"));
        popup.SetInventory(GameServices.Inventory);
        GameServices.UI.OpenPopup(popup);
        await Task.Delay(450);
        InventorySlotView slot = popup.GetComponentsInChildren<InventorySlotView>(true).First(view => view.Item == item);
        Vector3 scale = slot.transform.localScale;
        int sibling = slot.transform.GetSiblingIndex();
        UnityEngine.UI.Image image = slot.GetComponent<UnityEngine.UI.Image>();
        Sprite sprite = image.sprite;
        Color color = image.color;
        bool soundConfigured = slot.GetComponent<UIButtonSound>() != null &&
            (SoundId)new SerializedObject(slot.GetComponent<UIButtonSound>()).FindProperty("hoverSoundId").enumValueIndex == SoundId.UiSelect;
        SoundDefinition hoverDefinition = Resources.LoadAll<SoundDefinition>(string.Empty).First(definition => definition.SoundId == SoundId.UiSelect);
        SerializedProperty clips = new SerializedObject(hoverDefinition).FindProperty("clips");
        AudioClip[] hoverClips = Enumerable.Range(0, clips.arraySize).Select(index => (AudioClip)clips.GetArrayElementAtIndex(index).objectReferenceValue).ToArray();
        ExecuteEvents.Execute(slot.gameObject, new PointerEventData(EventSystem.current), ExecuteEvents.pointerEnterHandler);
        bool soundPlayed = GameServices.Audio.GetComponentsInChildren<AudioSource>(true).Any(source => source.isPlaying && hoverClips.Contains(source.clip));
        await Task.Delay(180);
        bool hoverUnchanged = slot.transform.localScale == scale && slot.transform.GetSiblingIndex() == sibling && image.sprite == sprite && image.color == color;
        ExecuteEvents.Execute(slot.gameObject, new PointerEventData(EventSystem.current), ExecuteEvents.pointerExitHandler);
        await Task.Delay(150);
        bool exitUnchanged = slot.transform.localScale == scale && image.sprite == sprite && image.color == color;
        slot.GetComponent<Button>().onClick.Invoke();
        InventorySelectionBorder border = slot.GetComponentInChildren<InventorySelectionBorder>(true);
        bool selectionPreserved = border != null && border.enabled;
        object report = new
        {
            soundConfigured,
            soundPlayed,
            hoverUnchanged,
            exitUnchanged,
            selectionPreserved,
            slots = popup.GetComponentsInChildren<InventorySlotView>(true).Length,
            saveWriterDisabled = !GameServices.Save.enabled,
            passed = soundConfigured && soundPlayed && hoverUnchanged && exitUnchanged && selectionPreserved && !GameServices.Save.enabled
        };
        File.WriteAllText(Output + "play.json", JsonConvert.SerializeObject(report, Formatting.Indented));
        GameServices.UI.CloseAllPopups();
        return report;
    }

    public static object Restore()
    {
        if (EditorApplication.isPlayingOrWillChangePlaymode) { throw new InvalidOperationException("Stop owned Play first."); }
        EditorSceneManager.RestoreSceneManagerSetup(JsonConvert.DeserializeObject<SceneSetup[]>(File.ReadAllText(Output + "original-scenes.json")));
        Application.runInBackground = JsonConvert.DeserializeObject<bool>(File.ReadAllText(Output + "background.json"));
        SessionState.EraseString(Key);
        return new { scene = SceneManager.GetActiveScene().path, dirty = SceneManager.GetActiveScene().isDirty };
    }
}
