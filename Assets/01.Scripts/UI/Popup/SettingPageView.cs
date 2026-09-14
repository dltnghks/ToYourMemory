using UnityEngine;
using UnityEngine.UI;

public sealed class SettingPageView : MonoBehaviour
{
    [SerializeField] private SettingCategory category;
    [SerializeField] private Selectable firstSelectable;

    public SettingCategory Category => category;

    public void SetVisible(bool visible)
    {
        gameObject.SetActive(visible);
    }

    public Selectable GetFirstSelectable()
    {
        if (firstSelectable != null && firstSelectable.gameObject.activeInHierarchy && firstSelectable.IsInteractable())
        {
            return firstSelectable;
        }

        foreach (Selectable selectable in GetComponentsInChildren<Selectable>())
        {
            if (selectable.IsInteractable())
            {
                return selectable;
            }
        }

        return null;
    }
}
