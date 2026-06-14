public abstract class UISceneBase : UIBase
{
    protected override void Awake()
    {
        base.Awake();
        AttachToSceneRoot();
    }

    private void AttachToSceneRoot()
    {
        if (GameManager.Instance == null || GameManager.Instance.UI == null)
        {
            return;
        }

        GameManager.Instance.UI.AttachSceneUI(this);
    }
}
