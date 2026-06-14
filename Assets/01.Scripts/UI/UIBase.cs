using UnityEngine;

[RequireComponent(typeof(RectTransform))]
public abstract class UIBase : MonoBehaviour
{
    [SerializeField] private bool hideOnAwake;
    [SerializeField] private CanvasGroup canvasGroup;

    public UIManager Manager { get; private set; }
    public bool IsOpen { get; private set; }

    protected virtual void Awake()
    {
        if (canvasGroup == null)
        {
            canvasGroup = GetComponent<CanvasGroup>();
        }

        if (hideOnAwake)
        {
            SetVisible(false, true);
        }
    }

    public void Initialize(UIManager manager)
    {
        Manager = manager;
        OnInitialize();
    }

    public void Show()
    {
        if (IsOpen && gameObject.activeSelf)
        {
            return;
        }

        IsOpen = true;
        SetVisible(true, true);
        OnShow();
    }

    public void Hide()
    {
        if (!IsOpen && !gameObject.activeSelf)
        {
            return;
        }

        IsOpen = false;
        OnHide();
        SetVisible(false, true);
    }

    public void Close()
    {
        if (Manager != null)
        {
            Manager.Close(this);
            return;
        }

        Hide();
    }

    protected virtual void OnInitialize()
    {
    }

    protected virtual void OnShow()
    {
    }

    protected virtual void OnHide()
    {
    }

    private void SetVisible(bool visible, bool blocksRaycasts)
    {
        gameObject.SetActive(visible);

        if (canvasGroup == null)
        {
            return;
        }

        canvasGroup.alpha = visible ? 1f : 0f;
        canvasGroup.interactable = visible;
        canvasGroup.blocksRaycasts = visible && blocksRaycasts;
    }
}
