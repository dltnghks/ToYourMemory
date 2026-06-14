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
        if (firstSelectable != null)
        {
            return firstSelectable;
        }

        return GetComponentInChildren<Selectable>(true);
    }
}
