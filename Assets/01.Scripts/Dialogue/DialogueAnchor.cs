using UnityEngine;

[DisallowMultipleComponent]
public sealed class DialogueAnchor : MonoBehaviour
{
    [SerializeField] private string ownerId;
    [SerializeField] private DialogueAnchorOwnerType ownerType = DialogueAnchorOwnerType.Scene;
    [SerializeField] private Transform target;

    public string OwnerId => ownerId;
    public DialogueAnchorOwnerType OwnerType => ownerType;
    public Transform Target => target != null ? target : transform;
    public bool IsAvailable => gameObject.activeInHierarchy && IsCanvasVisible();

    private bool IsCanvasVisible()
    {
        CanvasGroup[] groups = GetComponentsInParent<CanvasGroup>(true);
        for (int i = 0; i < groups.Length; i++)
        {
            if (groups[i].alpha <= 0f)
            {
                return false;
            }
        }

        return true;
    }

    private void OnEnable()
    {
        DialogueAnchorResolver.Register(this);
    }

    private void OnDisable()
    {
        DialogueAnchorResolver.Unregister(this);
    }
}
