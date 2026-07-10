public abstract class UISceneBase : UIBase
{
    protected override void Awake()
    {
        base.Awake();
        AttachToSceneRoot();
    }

    private void AttachToSceneRoot()
    {
        UIManager uiManager = GameServices.UI;
        if (uiManager == null)
        {
            return;
        }

        uiManager.AttachSceneUI(this);
    }
}
