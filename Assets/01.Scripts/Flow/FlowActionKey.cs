using UnityEngine;

[CreateAssetMenu(menuName = "ToYourMemory/Flow/Action Key", fileName = "FlowActionKey")]
public sealed class FlowActionKey : ScriptableObject
{
    [TextArea] [SerializeField] private string description;

    public string Description => description;
}
