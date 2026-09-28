using System;
using UnityEngine;
using UnityEngine.UI;

[DisallowMultipleComponent]
public sealed class BubbleDialoguePresenter : DialoguePresenterBase
{
    [SerializeField] private Vector2 defaultAnchoredPosition = new Vector2(0f, -100f);
    [SerializeField] private Image bubbleBackground;
    [SerializeField] private Sprite playerBubbleSprite;
    [SerializeField] private Sprite characterBubbleSprite;

    private DialogueAnchor anchor;

    protected override void Awake()
    {
        base.Awake();

        if (bubbleBackground == null)
        {
            Transform background = transform.Find("Dialogue/BG");
            if (background != null)
            {
                bubbleBackground = background.GetComponent<Image>();
            }
        }
    }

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

        if (bubbleBackground == null || line == null)
        {
            return;
        }

        bool isPlayerSpeaker = string.Equals(line.SpeakerId, "lolo", StringComparison.OrdinalIgnoreCase);
        Sprite bubbleSprite = isPlayerSpeaker ? playerBubbleSprite : characterBubbleSprite;
        if (bubbleSprite != null)
        {
            bubbleBackground.sprite = bubbleSprite;
            bubbleBackground.color = Color.white;
            bubbleBackground.raycastTarget = false;
        }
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