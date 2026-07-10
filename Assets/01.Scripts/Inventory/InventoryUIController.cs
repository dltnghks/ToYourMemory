using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.InputSystem.Controls;

[DisallowMultipleComponent]
public sealed class InventoryUIController : MonoBehaviour
{
    private const string DefaultPopupResourcePath = "UI/Popup/UIInventory/InventoryPopup";

    [SerializeField] private InventoryManager inventory;
    [SerializeField] private InventoryPopup inventoryPopupPrefab;
    [SerializeField] private string popupResourcePath = DefaultPopupResourcePath;
    [SerializeField] private Key openKey = Key.I;
    [SerializeField] private bool allowKeyboardToggle = true;

    private InventoryPopup popup;

    private void Awake()
    {
        GetInventory();
    }

    private void Start()
    {
        EnsurePopup();
    }

    private void Update()
    {
        if (!allowKeyboardToggle || Keyboard.current == null)
        {
            return;
        }

        KeyControl key = Keyboard.current[openKey];
        if (key != null && key.wasPressedThisFrame)
        {
            ToggleInventory();
        }
    }

    public void OpenInventory()
    {
        EnsurePopup();
        if (popup == null)
        {
            return;
        }

        UIManager uiManager = GameServices.UI;
        if (uiManager == null)
        {
            return;
        }

        popup.SetInventory(GetInventory());
        uiManager.OpenPopup(popup);
    }

    public void CloseInventory()
    {
        if (popup == null || !popup.IsOpen)
        {
            return;
        }

        popup.Close();
    }

    public void ToggleInventory()
    {
        if (popup != null && popup.IsOpen)
        {
            CloseInventory();
            return;
        }

        OpenInventory();
    }

    private InventoryManager GetInventory()
    {
        if (inventory != null)
        {
            return inventory;
        }

        inventory = GameServices.Inventory;

        return inventory;
    }

    private void EnsurePopup()
    {
        if (popup != null)
        {
            return;
        }

        UIManager uiManager = GameServices.UI;
        RectTransform parent = uiManager != null ? uiManager.PopupRoot : null;
        if (parent == null)
        {
            return;
        }

        InventoryPopup prefab = ResolvePopupPrefab();
        if (prefab == null)
        {
            return;
        }

        popup = Instantiate(prefab, parent);
        popup.name = prefab.name;

        RectTransform popupRect = popup.GetComponent<RectTransform>();
        popupRect.anchorMin = Vector2.zero;
        popupRect.anchorMax = Vector2.one;
        popupRect.offsetMin = Vector2.zero;
        popupRect.offsetMax = Vector2.zero;

        popup.SetInventory(GetInventory());
        popup.Hide();
    }

    private InventoryPopup ResolvePopupPrefab()
    {
        if (inventoryPopupPrefab != null)
        {
            return inventoryPopupPrefab;
        }

        string path = string.IsNullOrWhiteSpace(popupResourcePath) ? DefaultPopupResourcePath : popupResourcePath;
        inventoryPopupPrefab = Resources.Load<InventoryPopup>(path);
        if (inventoryPopupPrefab == null)
        {
            Debug.LogError($"Inventory popup prefab not found in Resources: {path}", this);
        }

        return inventoryPopupPrefab;
    }
}
