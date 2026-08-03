using UnityEngine;

[CreateAssetMenu(menuName = "ToYourMemory/Dialogue/Anchor Definition", fileName = "DialogueAnchor")]
public sealed class DialogueAnchorDefinition : ScriptableObject
{
    [SerializeField] private string anchorId;
    [SerializeField] private DialogueAnchorOwnerType ownerType;
    [SerializeField] private string ownerId;
    [SerializeField, TextArea] private string description;
    [SerializeField, TextArea] private string note;

    public string AnchorId => anchorId;
    public DialogueAnchorOwnerType OwnerType => ownerType;
    public string OwnerId => ownerId;
    public string Description => description;
    public string Note => note;

    public void SetData(
        string id,
        DialogueAnchorOwnerType type,
        string owner,
        string anchorDescription,
        string anchorNote)
    {
        anchorId = id;
        ownerType = type;
        ownerId = owner;
        description = anchorDescription;
        note = anchorNote;
    }
}
