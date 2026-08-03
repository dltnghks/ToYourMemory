using UnityEngine;

[CreateAssetMenu(menuName = "ToYourMemory/Flow/Flow Object", fileName = "FlowObject")]
public sealed class FlowObjectDefinition : ScriptableObject
{
    [SerializeField] private string objectId;
    [SerializeField] private string displayName;

    public string ObjectId => objectId;
    public string DisplayName => displayName;
}
