using UnityEngine;

public abstract class UIPresenterBase : MonoBehaviour
{
    public UIManager Manager { get; private set; }

    public void Initialize(UIManager uiManager)
    {
        Manager = uiManager;
        OnInitialize();
    }

    protected virtual void OnInitialize()
    {
    }
}
