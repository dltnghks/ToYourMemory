using UnityEngine;

[DisallowMultipleComponent]
public sealed class FixedDialoguePresenter : DialoguePresenterBase
{
    [SerializeField] private DialoguePortraitView rightPortraitView;

    protected override void ShowPortrait(DialogueLineDefinition line, Sprite portrait)
    {
        bool showRight = line.PortraitSide == DialoguePortraitSide.Right && rightPortraitView != null;
        PortraitView?.ShowPortrait(showRight ? null : portrait);
        rightPortraitView?.ShowPortrait(showRight ? portrait : null);
    }
}
