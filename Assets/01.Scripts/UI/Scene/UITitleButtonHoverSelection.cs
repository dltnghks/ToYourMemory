using UnityEngine;
using UnityEngine.EventSystems;

[DisallowMultipleComponent]
[RequireComponent(typeof(UnityEngine.UI.Button))]
public sealed class UITitleButtonHoverSelection : MonoBehaviour, IPointerEnterHandler
{
    [SerializeField] private UITitleScene titleScene;
    [SerializeField] private UnityEngine.UI.Button button;

    private void Awake()
    {
        CacheReferences();
    }

    public void OnPointerEnter(PointerEventData eventData)
    {
        CacheReferences();
        if (titleScene != null)
        {
            titleScene.SelectHoveredButton(button);
        }
    }

    private void CacheReferences()
    {
        titleScene = titleScene != null ? titleScene : GetComponentInParent<UITitleScene>();
        button = button != null ? button : GetComponent<UnityEngine.UI.Button>();
    }
}
