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
        ResolveInventory();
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

        UIManager uiManager = ResolveUIManager();
        if (uiManager == null)
        {
            return;
        }

        popup.SetInventory(ResolveInventory());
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

    private InventoryManager ResolveInventory()
    {
        if (inventory != null)
        {
            return inventory;
        }

        if (GameManager.Instance != null)
        {
            inventory = GameManager.Instance.Inventory;
        }

        if (inventory == null)
        {
            inventory = FindAnyObjectByType<InventoryManager>();
        }

        return inventory;
    }

    private UIManager ResolveUIManager()
    {
        return GameManager.Instance != null ? GameManager.Instance.UI : UIManager.Instance;
    }

    private void EnsurePopup()
    {
        if (popup != null)
        {
            return;
        }

        UIManager uiManager = ResolveUIManager();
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

        popup.SetInventory(ResolveInventory());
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
