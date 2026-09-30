using UnityEngine;

[CreateAssetMenu(menuName = "ToYourMemory/Flow/Flag Key", fileName = "FlowFlagKey")]
public sealed class FlowFlagKey : ScriptableObject
{
    [TextArea] [SerializeField] private string description;

    public string Description => description;
}
