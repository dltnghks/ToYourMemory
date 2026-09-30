using UnityEngine;

[CreateAssetMenu(menuName = "ToYourMemory/Flow/Condition Key", fileName = "FlowConditionKey")]
public sealed class FlowConditionKey : ScriptableObject
{
    [TextArea] [SerializeField] private string description;

    public string Description => description;
}
