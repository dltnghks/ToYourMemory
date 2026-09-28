using System.Collections.Generic;
using UnityEngine;

[DisallowMultipleComponent]
public sealed class ChapterOneDialogueFlow : MonoBehaviour
{
    private const string CurtainPuzzleId = "attic_curtains";
    private const string DoorPuzzleId = "attic_door";
    private const string RepairPuzzleId = "attic_repair";
    private const string CurtainIntroductionGroupId = "ch01.room.curtain";
    private const string GuideAfterGroupId = "ch01.room.guide_after";
    private const string RepairSuccessGroupId = "ch01.room.repair_suit";
    private const string RepairFailureGroupId = "ch01.room.repair_suit_fail";
    private const string RepairedSuitItemId = "attic_repaired_suit";
    private const string DoorknobItemId = "attic_doorknob";

    private bool hasShownDoorIntroduction;
    private bool hasSebastianAppeared;
    private bool hasReceivedDoorknob;
    private bool hasStartedSebastianIntroduction;
    private GameObject sebastian;

    public bool CanTalkToSebastian
    {
        get
        {
            DialogueManager dialogueManager = GameServices.Dialogue;
            return hasSebastianAppeared &&
                   sebastian != null &&
                   sebastian.activeInHierarchy &&
                   !hasReceivedDoorknob &&
                   dialogueManager != null &&
                   !dialogueManager.IsPlaying;
        }
    }

    private void OnEnable()
    {
        EventBus.Subscribe<PuzzleStartedEvent>(HandlePuzzleStarted);
        EventBus.Subscribe<PuzzleCompletedEvent>(HandlePuzzleCompleted);
        EventBus.Subscribe<PuzzleStateChangedEvent>(HandlePuzzleStateChanged);
        EventBus.Subscribe<DialogueFinishedEvent>(HandleDialogueFinished);
        EventBus.Subscribe<DialogueEventTriggeredEvent>(HandleDialogueEventTriggered);
    }

    private void OnDisable()
    {
        EventBus.Unsubscribe<PuzzleStartedEvent>(HandlePuzzleStarted);
        EventBus.Unsubscribe<PuzzleCompletedEvent>(HandlePuzzleCompleted);
        EventBus.Unsubscribe<PuzzleStateChangedEvent>(HandlePuzzleStateChanged);
        EventBus.Unsubscribe<DialogueFinishedEvent>(HandleDialogueFinished);
        EventBus.Unsubscribe<DialogueEventTriggeredEvent>(HandleDialogueEventTriggered);
    }

    private void Start()
    {
        ConfigureSebastian();
        hasReceivedDoorknob = HasItem(DoorknobItemId);

        PuzzleController curtainPuzzle = FindPuzzle(CurtainPuzzleId);
        if (curtainPuzzle != null &&
            (curtainPuzzle.State == PuzzleState.Completed || curtainPuzzle.State == PuzzleState.Rewarded))
        {
            SetSebastianVisible(true);
        }
    }

    private void HandlePuzzleStarted(PuzzleStartedEvent eventData)
    {
        if (eventData.PuzzleId != DoorPuzzleId || hasShownDoorIntroduction)
        {
            return;
        }

        hasShownDoorIntroduction = true;
        PlayDialogue("ch01.room.door");
    }

    private void HandlePuzzleCompleted(PuzzleCompletedEvent eventData)
    {
        if (eventData.PuzzleId != CurtainPuzzleId)
        {
            return;
        }

        SetSebastianVisible(true);
    }

    private void HandlePuzzleStateChanged(PuzzleStateChangedEvent eventData)
    {
        if (eventData.Puzzle == null ||
            eventData.Puzzle.PuzzleId != DoorPuzzleId ||
            eventData.PreviousState != PuzzleState.InProgress ||
            eventData.CurrentState != PuzzleState.Available)
        {
            return;
        }

        PlayDialogue("ch01.room.door_miss");
    }

    private void HandleDialogueFinished(DialogueFinishedEvent eventData)
    {
        if (eventData.Group == null || eventData.Group.GroupId != CurtainIntroductionGroupId)
        {
            return;
        }

        ChapterOneTutorialPresenter presenter = FindAnyObjectByType<ChapterOneTutorialPresenter>();
        if (presenter != null &&
            presenter.ShowTutorial("show_tutorial_action", () => PlayDialogue(GuideAfterGroupId)))
        {
            return;
        }

        PlayDialogue(GuideAfterGroupId);
    }

    private void HandleDialogueEventTriggered(DialogueEventTriggeredEvent eventData)
    {
        if (eventData.Event == null || eventData.Event.EventType != DialogueEventType.AcquireItem)
        {
            return;
        }

        string itemId = eventData.Event.Parameter;
        ItemDefinition item = FindItemDefinition(itemId);
        InventoryManager inventory = GameServices.Inventory;

        if (item == null || inventory == null)
        {
            Debug.LogWarning(
                "[ChapterOneDialogueFlow] Could not resolve dialogue reward item: " + itemId,
                this);
            return;
        }

        if (inventory.HasItem(item))
        {
            if (item.ItemId == DoorknobItemId)
            {
                hasReceivedDoorknob = true;
            }

            return;
        }

        if (!inventory.AddItem(item))
        {
            Debug.LogWarning(
                "[ChapterOneDialogueFlow] Could not add dialogue reward item: " + itemId,
                this);
            return;
        }

        if (item.ItemId == DoorknobItemId)
        {
            hasReceivedDoorknob = true;
        }
    }

    public void TalkToSebastian()
    {
        if (!CanTalkToSebastian)
        {
            return;
        }

        ItemDefinition suitItem = FindItemDefinition(RepairedSuitItemId);
        InventoryManager inventory = GameServices.Inventory;
        if (suitItem != null && inventory != null && inventory.HasItem(suitItem))
        {
            PuzzleController repairPuzzle = FindPuzzle(RepairPuzzleId);
            RepairPuzzleDefinition repairDefinition = repairPuzzle != null
                ? repairPuzzle.Definition as RepairPuzzleDefinition
                : null;
            if (repairDefinition == null)
            {
                Debug.LogError("[ChapterOneDialogueFlow] Repair puzzle definition is missing.", this);
                return;
            }

            if (inventory.TryGetItemData(suitItem, out RepairedSuitFabricData suitData) &&
                repairDefinition.IsCorrect(suitData))
            {
                PlayDialogue(RepairSuccessGroupId);
            }
            else
            {
                PlayDialogue(RepairFailureGroupId);
                ResetRepairPuzzle();
            }

            return;
        }

        if (!hasStartedSebastianIntroduction && PlayDialogue(CurtainIntroductionGroupId))
        {
            hasStartedSebastianIntroduction = true;
        }
    }

    private void ConfigureSebastian()
    {
        sebastian = null;
        Transform[] sceneTransforms = FindObjectsByType<Transform>(
            FindObjectsInactive.Include,
            FindObjectsSortMode.None);
        for (int i = 0; i < sceneTransforms.Length; i++)
        {
            Transform candidate = sceneTransforms[i];
            if (candidate != null &&
                candidate.name == "Sebastian" &&
                candidate.gameObject.scene == gameObject.scene)
            {
                sebastian = candidate.gameObject;
                break;
            }
        }

        if (sebastian == null)
        {
            Debug.LogWarning("[ChapterOneDialogueFlow] Sebastian actor was not found.", this);
            return;
        }

        EnsureInteractionCollider(sebastian);

        ChapterOneSebastianInteractable interactable =
            sebastian.GetComponent<ChapterOneSebastianInteractable>();
        if (interactable == null)
        {
            interactable = sebastian.AddComponent<ChapterOneSebastianInteractable>();
        }

        interactable.Configure(this);
        SetSebastianVisible(false);
    }

    private void SetSebastianVisible(bool visible)
    {
        if (sebastian == null)
        {
            return;
        }

        hasSebastianAppeared = visible;
        if (sebastian.activeSelf != visible)
        {
            sebastian.SetActive(visible);
        }
    }

    private void EnsureInteractionCollider(GameObject target)
    {
        if (target.GetComponentInChildren<Collider>(true) != null)
        {
            return;
        }

        BoxCollider interactionCollider = target.AddComponent<BoxCollider>();
        Renderer[] renderers = target.GetComponentsInChildren<Renderer>(true);
        bool hasBounds = false;
        Bounds worldBounds = default;

        for (int i = 0; i < renderers.Length; i++)
        {
            Renderer renderer = renderers[i];
            if (renderer == null)
            {
                continue;
            }

            if (!hasBounds)
            {
                worldBounds = renderer.bounds;
                hasBounds = true;
            }
            else
            {
                worldBounds.Encapsulate(renderer.bounds);
            }
        }

        if (!hasBounds)
        {
            interactionCollider.center = Vector3.up;
            interactionCollider.size = new Vector3(1f, 2f, 1f);
            return;
        }

        Vector3 lossyScale = target.transform.lossyScale;
        interactionCollider.center = target.transform.InverseTransformPoint(worldBounds.center);
        interactionCollider.size = new Vector3(
            DivideByScale(worldBounds.size.x, lossyScale.x),
            DivideByScale(worldBounds.size.y, lossyScale.y),
            DivideByScale(worldBounds.size.z, lossyScale.z));
    }

    private static float DivideByScale(float value, float scale)
    {
        return value / Mathf.Max(Mathf.Abs(scale), 0.0001f);
    }

    private void ResetRepairPuzzle()
    {
        PuzzleController repairPuzzle = FindPuzzle(RepairPuzzleId);
        if (repairPuzzle == null)
        {
            Debug.LogWarning("[ChapterOneDialogueFlow] Repair puzzle controller was not found.", this);
            return;
        }

        ItemDefinition suitItem = FindItemDefinition(RepairedSuitItemId);
        InventoryManager inventory = GameServices.Inventory;
        if (suitItem != null && inventory != null && inventory.HasItem(suitItem))
        {
            inventory.RemoveItem(suitItem);
        }

        repairPuzzle.ResetProgressToAvailable();
    }

    private bool HasItem(string itemId)
    {
        ItemDefinition item = FindItemDefinition(itemId);
        InventoryManager inventory = GameServices.Inventory;
        return item != null && inventory != null && inventory.HasItem(item);
    }

    private ItemDefinition FindItemDefinition(string itemId)
    {
        if (string.IsNullOrWhiteSpace(itemId))
        {
            return null;
        }

        DataRegistry dataRegistry = GameServices.Data;
        if (dataRegistry != null)
        {
            IReadOnlyList<ChapterDefinition> chapters = dataRegistry.Chapters;
            for (int i = 0; i < chapters.Count; i++)
            {
                ChapterDefinition chapter = chapters[i];
                if (chapter == null)
                {
                    continue;
                }

                IReadOnlyList<ItemDefinition> items = chapter.Items;
                for (int j = 0; j < items.Count; j++)
                {
                    ItemDefinition item = items[j];
                    if (item != null && item.ItemId == itemId)
                    {
                        return item;
                    }
                }
            }
        }

        ItemDefinition[] loadedItems = Resources.FindObjectsOfTypeAll<ItemDefinition>();
        for (int i = 0; i < loadedItems.Length; i++)
        {
            ItemDefinition item = loadedItems[i];
            if (item != null && item.ItemId == itemId)
            {
                return item;
            }
        }

        return null;
    }

    private PuzzleController FindPuzzle(string puzzleId)
    {
        PuzzleController[] controllers = FindObjectsByType<PuzzleController>();
        for (int i = 0; i < controllers.Length; i++)
        {
            PuzzleController controller = controllers[i];
            if (controller != null && controller.PuzzleId == puzzleId)
            {
                return controller;
            }
        }

        return null;
    }

    private bool PlayDialogue(string groupId)
    {
        DialogueManager dialogueManager = GameServices.Dialogue;
        if (dialogueManager == null || !dialogueManager.Play(groupId))
        {
            Debug.LogWarning("[ChapterOneDialogueFlow] Could not start dialogue group: " + groupId, this);
            return false;
        }

        return true;
    }
}
