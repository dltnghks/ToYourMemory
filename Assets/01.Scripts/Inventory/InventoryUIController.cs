using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.InputSystem.Controls;

[DisallowMultipleComponent]
public sealed class InventoryUIController : MonoBehaviour
{
    [SerializeField] private InventoryManager inventory;
    [SerializeField] private Key openKey = Key.R;
    [SerializeField] private bool allowKeyboardToggle = true;

    private InventoryPopup popup;

    private void Awake()
    {
        GetInventory();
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
        UIManager uiManager = GameServices.UI;
        if (uiManager == null)
        {
            return;
        }

        if (popup == null)
        {
            popup = uiManager.OpenPopup<InventoryPopup>();
        }
        else
        {
            uiManager.OpenPopup((UIPopupBase)popup);
        }

        if (popup == null)
        {
            return;
        }

        popup.SetInventory(GetInventory());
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

}
