using System.Collections.Generic;
using UnityEngine;

[CreateAssetMenu(menuName = "ToYourMemory/UI/Prefab Catalog")]
public sealed class UIPrefabCatalog : ScriptableObject
{
    [SerializeField] private List<GameObject> prefabs = new List<GameObject>();

    public IReadOnlyList<GameObject> Prefabs => prefabs;

    public T GetPrefab<T>() where T : Component
    {
        T result = null;
        for (int i = 0; i < prefabs.Count; i++)
        {
            T candidate = prefabs[i] != null ? prefabs[i].GetComponent<T>() : null;
            if (candidate == null)
            {
                continue;
            }

            if (result != null)
            {
                Debug.LogError($"Multiple UI prefabs registered for {typeof(T).Name}.", this);
                return null;
            }

            result = candidate;
        }

        if (result == null)
        {
            Debug.LogError($"UI prefab is not registered for {typeof(T).Name}.", this);
        }

        return result;
    }

    public static UIPrefabCatalog GetDefault()
    {
        // The project catalog is included in Player Settings > Preloaded Assets.
        UIPrefabCatalog[] catalogs = Resources.FindObjectsOfTypeAll<UIPrefabCatalog>();
        if (catalogs.Length != 1)
        {
            Debug.LogError("Exactly one preloaded UIPrefabCatalog is required. Assign a catalog explicitly when using multiple catalogs.");
            return null;
        }

        return catalogs[0];
    }
}
