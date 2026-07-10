#if UNITY_EDITOR
using UnityEditor;
#endif
using UnityEngine;

[CreateAssetMenu(menuName = "ToYourMemory/Scene Definition", fileName = "SceneDefinition")]
public sealed class SceneDefinition : ScriptableObject
{
    [SerializeField] private SceneId sceneId;

#if UNITY_EDITOR
    [SerializeField] private SceneAsset sceneAsset;
#endif

    [SerializeField] private string sceneName;
    [SerializeField] private string scenePath;

    public SceneId SceneId => sceneId;
    public string SceneName => sceneName;
    public string ScenePath => scenePath;
    public string LoadName => string.IsNullOrWhiteSpace(scenePath) ? sceneName : scenePath;

#if UNITY_EDITOR
    private void OnValidate()
    {
        if (sceneAsset == null)
        {
            return;
        }

        sceneName = sceneAsset.name;
        scenePath = AssetDatabase.GetAssetPath(sceneAsset);
    }
#endif
}

