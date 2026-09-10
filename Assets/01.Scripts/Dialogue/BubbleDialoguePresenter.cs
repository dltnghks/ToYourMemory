using UnityEngine;

[DisallowMultipleComponent]
public sealed class BubbleDialoguePresenter : DialoguePresenterBase
{
    [SerializeField] private Vector2 defaultAnchoredPosition = new Vector2(0f, -100f);

    private DialogueAnchor anchor;

    protected override void Update()
    {
        base.Update();

        if (IsVisible)
        {
            UpdateAnchorPosition();
        }
    }

    public void SetAnchor(DialogueAnchor dialogueAnchor)
    {
        anchor = dialogueAnchor;
    }

    protected override void OnBeforeShowLine(DialogueLineDefinition line)
    {
        UpdateAnchorPosition();
    }

    private void UpdateAnchorPosition()
    {
        RectTransform root = Root;
        if (root == null)
        {
            return;
        }

        if (anchor == null || anchor.Target == null)
        {
            root.anchoredPosition = defaultAnchoredPosition;
            return;
        }

        Transform target = anchor.Target;
        if (anchor.Definition.OwnerType == DialogueAnchorOwnerType.PuzzleUI)
        {
            root.position = target.position;
            return;
        }

        Canvas canvas = root.GetComponentInParent<Canvas>();
        Camera worldCamera = canvas != null && canvas.renderMode != RenderMode.ScreenSpaceOverlay
            ? canvas.worldCamera
            : Camera.main;
        Vector3 screenPosition = worldCamera != null
            ? worldCamera.WorldToScreenPoint(target.position)
            : target.position;
        RectTransform parent = root.parent as RectTransform;
        if (parent != null && RectTransformUtility.ScreenPointToLocalPointInRectangle(parent, screenPosition, worldCamera, out Vector2 localPosition))
        {
            root.anchoredPosition = localPosition;
        }
    }
}