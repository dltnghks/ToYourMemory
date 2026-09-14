using UnityEngine;

[CreateAssetMenu(menuName = "ToYourMemory/Debug/Feature Test Case", fileName = "FeatureTestCase")]
public sealed class FeatureTestCase : ScriptableObject
{
    [SerializeField] private string category = "Gameplay";
    [SerializeField] private string displayName = "New Feature Test";
    [TextArea]
    [SerializeField] private string instructions;
    [SerializeField] private SceneId targetScene = SceneId.Chapter01Attic;
    [SerializeField] private FeatureTestProfile profile;

    public string Category => category;
    public string DisplayName => string.IsNullOrWhiteSpace(displayName) ? name : displayName;
    public string Instructions => instructions;
    public SceneId TargetScene => targetScene;
    public FeatureTestProfile Profile => profile;
}
