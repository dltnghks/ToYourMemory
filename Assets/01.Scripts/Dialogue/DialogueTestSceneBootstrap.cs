using UnityEngine;

[DisallowMultipleComponent]
public sealed class DialogueTestSceneBootstrap : MonoBehaviour
{
    [SerializeField] private FixedDialoguePresenter presenterPrefab;
    [SerializeField] private DialogueDatabase database;
    [SerializeField] private bool playOnStart = true;

    private void Start()
    {
        if (!playOnStart)
        {
            return;
        }

        UIManager uiManager = GameServices.UI;
        DialogueManager dialogueManager = GameServices.Dialogue;
        ResourceManager resourceManager = GameServices.Resources;
        if (uiManager == null || uiManager.OverlayRoot == null || dialogueManager == null || resourceManager == null)
        {
            Debug.LogError("Dialogue test bootstrap could not resolve required services.", this);
            return;
        }

        if (database == null)
        {
            Debug.LogError("Dialogue test database is not assigned.", this);
            return;
        }

        if (presenterPrefab == null)
        {
            Debug.LogError("Dialogue test presenter prefab is not assigned.", this);
            return;
        }

        FixedDialoguePresenter presenter = resourceManager.InstantiatePrefab(presenterPrefab, uiManager.OverlayRoot);
        if (presenter == null)
        {
            return;
        }

        dialogueManager.SetPresenter(presenter);
        dialogueManager.SetDatabase(database);
        DialogueGroupAsset group = database.FindGroup("ch01.mailo_room.wakeup");
        EventBus.Publish(new DialogueStartRequestedEvent(group));
    }
}
