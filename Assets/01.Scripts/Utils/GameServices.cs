using UnityEngine;

public static class GameServices
{
    public static GameManager Manager => GameManager.Instance;

    public static UIManager UI
    {
        get
        {
            if (Manager != null && Manager.UI != null)
            {
                return Manager.UI;
            }

            return UIManager.Instance != null ? UIManager.Instance : Object.FindAnyObjectByType<UIManager>();
        }
    }

    public static InventoryManager Inventory
    {
        get
        {
            if (Manager != null && Manager.Inventory != null)
            {
                return Manager.Inventory;
            }

            return Object.FindAnyObjectByType<InventoryManager>();
        }
    }

    public static AudioManager Audio
    {
        get
        {
            if (Manager != null && Manager.Audio != null)
            {
                return Manager.Audio;
            }

            return Object.FindAnyObjectByType<AudioManager>();
        }
    }

    public static ResourceManager Resources
    {
        get
        {
            if (Manager != null && Manager.Resources != null)
            {
                return Manager.Resources;
            }

            return Object.FindAnyObjectByType<ResourceManager>();
        }
    }

    public static LocalizationManager Localization
    {
        get
        {
            if (Manager != null && Manager.Localization != null)
            {
                return Manager.Localization;
            }

            return Object.FindAnyObjectByType<LocalizationManager>();
        }
    }
}
