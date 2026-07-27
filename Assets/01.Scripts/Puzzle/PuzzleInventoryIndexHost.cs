using UnityEngine;

[DisallowMultipleComponent]
public sealed class PuzzleInventoryIndexHost : MonoBehaviour
{
    [SerializeField] private PuzzleInventoryIndex indexPrefab;

    private PuzzleInventoryIndex indexInstance;

    private void Awake()
    {
        if (indexPrefab == null)
        {
            Debug.LogWarning("Puzzle inventory index prefab is not assigned.", this);
            return;
        }

        indexInstance = Instantiate(indexPrefab, transform, false);
        indexInstance.name = indexPrefab.name;
    }

    private void OnDestroy()
    {
        if (indexInstance != null)
        {
            Destroy(indexInstance.gameObject);
        }
    }
}
