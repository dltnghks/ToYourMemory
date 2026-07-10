using UnityEngine;

[DisallowMultipleComponent]
public sealed class ResourceManager : MonoBehaviour
{
    public T LoadPrefab<T>(string resourcesPath) where T : Object
    {
        if (string.IsNullOrWhiteSpace(resourcesPath))
        {
            Debug.LogError("Prefab resources path is empty.", this);
            return null;
        }

        T prefab = Resources.Load<T>(resourcesPath);
        if (prefab == null)
        {
            Debug.LogError($"Prefab not found in Resources: {resourcesPath}", this);
        }

        return prefab;
    }

    public T InstantiatePrefab<T>(T prefab, Transform parent = null) where T : Object
    {
        if (prefab == null)
        {
            Debug.LogError("Prefab is null.", this);
            return null;
        }

        T instance = Instantiate(prefab, parent);
        if (instance is Component component)
        {
            component.name = prefab.name;
        }
        else if (instance is GameObject gameObject)
        {
            gameObject.name = prefab.name;
        }

        return instance;
    }

    public T InstantiatePrefab<T>(string resourcesPath, Transform parent = null) where T : Object
    {
        T prefab = LoadPrefab<T>(resourcesPath);
        return prefab != null ? InstantiatePrefab(prefab, parent) : null;
    }

    public void Release(Object instance)
    {
        if (instance == null)
        {
            return;
        }

        if (instance is Component component)
        {
            Destroy(component.gameObject);
            return;
        }

        Destroy(instance);
    }
}
