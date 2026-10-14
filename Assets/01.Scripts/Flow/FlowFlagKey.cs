using UnityEngine;

[CreateAssetMenu(menuName = "ToYourMemory/Flow/Flag Key", fileName = "FlowFlagKey")]
public sealed class FlowFlagKey : ScriptableObject
{
    [SerializeField] private string flagId;
    [TextArea] [SerializeField] private string description;

    public string FlagId => flagId;
    public string Description => description;
}
