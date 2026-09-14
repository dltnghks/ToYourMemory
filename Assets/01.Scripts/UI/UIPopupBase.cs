using UnityEngine;

[RequireComponent(typeof(UIPresentation))]
public abstract class UIPopupBase : UIBase
{
    [SerializeField] private bool pauseWhileOpen;

    [Header("Backdrop")]
    [SerializeField] private PopupBackdrop backdropPrefab;

    public bool PauseWhileOpen => pauseWhileOpen;
    public PopupBackdrop BackdropPrefab => backdropPrefab;

    public virtual bool HandleBack()
    {
        Close();
        return true;
    }
}
