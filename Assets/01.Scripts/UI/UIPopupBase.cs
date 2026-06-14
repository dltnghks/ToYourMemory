using UnityEngine;

public abstract class UIPopupBase : UIBase
{
    [SerializeField] private bool pauseWhileOpen;

    public bool PauseWhileOpen => pauseWhileOpen;

    public virtual bool HandleBack()
    {
        Close();
        return true;
    }
}
