using UnityEngine;

[DisallowMultipleComponent]
[RequireComponent(typeof(RendererInteractionHighlight))]
public sealed class ChapterOneSebastianInteractable : MonoBehaviour, IPointerInteractable
{
    private ChapterOneDialogueFlow dialogueFlow;

    public string InteractionPrompt => "대화";
    public Transform InteractionTransform => transform;

    public void Configure(ChapterOneDialogueFlow flow)
    {
        dialogueFlow = flow;
        if (GetComponent<RendererInteractionHighlight>() == null)
        {
            gameObject.AddComponent<RendererInteractionHighlight>();
        }
    }

    public bool CanPointerInteract(GameObject actor)
    {
        return dialogueFlow != null && dialogueFlow.CanTalkToSebastian;
    }

    public void PointerInteract(GameObject actor)
    {
        dialogueFlow?.TalkToSebastian(actor);
    }
}
