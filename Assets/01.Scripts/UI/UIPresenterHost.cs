using System.Collections.Generic;
using UnityEngine;

[DisallowMultipleComponent]
public sealed class UIPresenterHost : MonoBehaviour
{
    [SerializeField] private List<UIPresenterBase> presenterPrefabs = new List<UIPresenterBase>();

    private readonly List<UIPresenterBase> presenters = new List<UIPresenterBase>();
    private bool initialized;

    public void Initialize(UIManager uiManager)
    {
        if (initialized)
        {
            return;
        }

        initialized = true;
        ResourceManager resourceManager = GameServices.Resources;
        if (resourceManager == null)
        {
            Debug.LogError("ResourceManager is missing.", this);
            return;
        }

        for (int i = 0; i < presenterPrefabs.Count; i++)
        {
            UIPresenterBase presenterPrefab = presenterPrefabs[i];
            if (presenterPrefab == null)
            {
                continue;
            }

            UIPresenterBase presenter = resourceManager.InstantiatePrefab(presenterPrefab, transform);
            if (presenter == null)
            {
                continue;
            }

            presenter.Initialize(uiManager);
            presenters.Add(presenter);
        }
    }
}
