using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.UI;

[DisallowMultipleComponent]
public sealed class SettingOptionFocus : MonoBehaviour, IPointerDownHandler
{
    private UISettingPopup popup;
    private SettingOptionFocus parentRow;
    private Selectable[] controls = new Selectable[0];

    public void Initialize(UISettingPopup owner)
    {
        popup = owner;
        controls = GetComponentsInChildren<Selectable>(true);
        foreach (Selectable control in controls)
        {
            SettingOptionFocus focus = control.GetComponent<SettingOptionFocus>();
            if (focus == null)
            {
                focus = control.gameObject.AddComponent<SettingOptionFocus>();
            }
            focus.popup = owner;
            focus.parentRow = this;
        }
        Transform background = transform.Find("Background");
        if (background != null && background.TryGetComponent(out UnityEngine.UI.Graphic graphic))
        {
            graphic.raycastTarget = true;
        }
    }

    public void OnPointerDown(PointerEventData eventData)
    {
        if (eventData == null || eventData.button != PointerEventData.InputButton.Left ||
            popup == null || !popup.IsOpen || popup.IsTransitioning)
        {
            return;
        }

        SettingOptionFocus row = parentRow != null ? parentRow : this;
        foreach (Selectable control in row.controls)
        {
            if (control != null && control.isActiveAndEnabled && control.IsInteractable())
            {
                popup.HighlightOption(row);
                return;
            }
        }
    }
}
