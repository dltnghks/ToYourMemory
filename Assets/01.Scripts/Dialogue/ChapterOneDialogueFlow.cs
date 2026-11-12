using System;
using UnityEngine;

[DisallowMultipleComponent]
public sealed class ChapterOneDialogueFlow : MonoBehaviour, IFlowExtension
{
    [SerializeField] private GameObject sebastian;
    [SerializeField] private GameObject sebastianCasualAttire;
    [SerializeField] private GameObject sebastianFormalAttire;
    [SerializeField] private FlowObjectDefinition sebastianFlowObject;
    [SerializeField] private PuzzleDefinition curtainPuzzleDefinition;
    [SerializeField] private RepairPuzzleDefinition repairPuzzleDefinition;
    [SerializeField] private ItemDefinition repairedSuitItem;
    [SerializeField] private ItemDefinition doorknobItem;
    [SerializeField] private FlowConditionKey repairSuitCorrectCondition;
    [SerializeField] private FlowConditionKey repairSuitIncorrectCondition;
    [SerializeField] private FlowConditionKey ladderTopCondition;
    [SerializeField] private ChapterOneLadderPlacement ladderPlacement;
    [SerializeField] private FlowActionKey showSebastianAction;
    [SerializeField] private FlowActionKey unlockPuzzlesAction;
    [SerializeField] private FlowActionKey resetRepairAction;
    [SerializeField] private FlowActionKey dressSebastianAction;
    [SerializeField] private FlowFlagKey repairedSuitAcceptedFlag;

    private bool hasSebastianAppeared;
    private bool hasReceivedDoorknob;
    private bool hasStarted;

    public bool CanTalkToSebastian
    {
        get
        {
            DialogueManager dialogueManager = GameServices.Dialogue;
            return hasSebastianAppeared &&
                sebastian != null &&
                sebastian.activeInHierarchy &&
                !hasReceivedDoorknob &&
                GameServices.Flow != null &&
                sebastianFlowObject != null &&
                dialogueManager != null &&
                !dialogueManager.IsPlaying;
        }
    }

    private void OnEnable()
    {
        EventBus.Subscribe<ItemAcquiredEvent>(HandleItemAcquired);
        EventBus.Subscribe<FlowProgressChangedEvent>(HandleFlowProgressChanged);
        if (hasStarted)
        {
            RefreshSebastianAttire();
        }
    }

    private void OnDisable()
    {
        EventBus.Unsubscribe<ItemAcquiredEvent>(HandleItemAcquired);
        EventBus.Unsubscribe<FlowProgressChangedEvent>(HandleFlowProgressChanged);
    }

    private void Start()
    {
        ConfigureSebastian();
        hasStarted = true;
        RefreshSebastianAttire();

        InventoryManager inventory = GameServices.Inventory;
        hasReceivedDoorknob = inventory != null &&
            doorknobItem != null && (inventory.HasItem(doorknobItem) ||
                (GameServices.FlowProgress != null && GameServices.FlowProgress.WasItemAcquired(doorknobItem)));

        PuzzleController curtainPuzzle = FindPuzzle(curtainPuzzleDefinition);
        if (curtainPuzzle != null &&
            (curtainPuzzle.State == PuzzleState.Completed ||
             curtainPuzzle.State == PuzzleState.Rewarded))
        {
            SetSebastianVisible(true);
        }
    }

    public void TalkToSebastian(GameObject actor)
    {
        if (!CanTalkToSebastian)
        {
            return;
        }

        GameServices.Flow.TryCheckInteraction(
            sebastianFlowObject,
            FlowInteractionType.Interact,
            sebastian,
            actor);
    }

    public bool EvaluateCondition(FlowConditionKey conditionKey)
    {
        if (conditionKey == null)
        {
            return false;
        }

        if (conditionKey == repairSuitCorrectCondition)
        {
            return IsRepairSuitCorrect();
        }

        if (conditionKey == repairSuitIncorrectCondition)
        {
            return !IsRepairSuitCorrect();
        }

        if (conditionKey == ladderTopCondition)
        {
            return ladderPlacement != null && ladderPlacement.IsPlayerOnTop;
        }

        Debug.LogWarning("[ChapterOneDialogueFlow] Unknown flow condition: " + conditionKey.name, this);
        return false;
    }

    public bool ExecuteAction(FlowActionKey actionKey)
    {
        if (actionKey == null)
        {
            return false;
        }

        if (actionKey == showSebastianAction)
        {
            SetSebastianVisible(true);
            return sebastian != null;
        }

        if (actionKey == resetRepairAction)
        {
            return ResetRepairPuzzle();
        }

        if (actionKey == dressSebastianAction)
        {
            return DressSebastian();
        }

        if (actionKey == unlockPuzzlesAction)
        {
            return UnlockScenePuzzles();
        }

        Debug.LogWarning("[ChapterOneDialogueFlow] Unknown flow action: " + actionKey.name, this);
        return false;
    }

    public bool ShowTutorial(TutorialDefinition tutorialDefinition, Action onClosed)
    {
        ChapterOneTutorialPresenter presenter = FindAnyObjectByType<ChapterOneTutorialPresenter>();
        return presenter != null && presenter.ShowTutorial(tutorialDefinition, onClosed);
    }

    private void HandleItemAcquired(ItemAcquiredEvent eventData)
    {
        if (eventData.Item == doorknobItem)
        {
            hasReceivedDoorknob = true;
        }
    }

    private bool IsRepairSuitCorrect()
    {
        InventoryManager inventory = GameServices.Inventory;
        return repairPuzzleDefinition != null &&
            repairedSuitItem != null &&
            inventory != null &&
            inventory.TryGetItemData(repairedSuitItem, out RepairedSuitFabricData suitData) &&
            repairPuzzleDefinition.IsCorrect(suitData);
    }

    private bool DressSebastian()
    {
        FlowSystem flow = GameServices.Flow;
        FlowProgressManager progress = GameServices.FlowProgress;
        InventoryManager inventory = GameServices.Inventory;
        if (inventory == null || !IsRepairSuitCorrect() ||
            sebastianCasualAttire == null || sebastianFormalAttire == null ||
            flow == null || flow.Definition == null ||
            progress == null || repairedSuitAcceptedFlag == null)
        {
            return false;
        }

        if (!inventory.RemoveItem(repairedSuitItem))
        {
            return false;
        }

        progress.SetFlag(flow.Definition, repairedSuitAcceptedFlag, true);
        SetSebastianAttire(true);
        return true;
    }

    private void HandleFlowProgressChanged(FlowProgressChangedEvent eventData)
    {
        if (hasStarted && eventData.IsReset && eventData.Progress == GameServices.FlowProgress)
        {
            RefreshSebastianAttire();
        }
    }

    private void RefreshSebastianAttire()
    {
        FlowSystem flow = GameServices.Flow;
        FlowProgressManager progress = GameServices.FlowProgress;
        bool accepted = flow != null && progress != null &&
            progress.GetFlag(flow.Definition, repairedSuitAcceptedFlag);
        SetSebastianAttire(accepted);
    }

    private void SetSebastianAttire(bool formal)
    {
        if (sebastianCasualAttire == null || sebastianFormalAttire == null)
        {
            return;
        }

        sebastianCasualAttire.SetActive(!formal);
        sebastianFormalAttire.SetActive(formal);
    }

    private bool ResetRepairPuzzle()
    {
        PuzzleController repairPuzzle = FindPuzzle(repairPuzzleDefinition);
        if (repairPuzzle == null)
        {
            Debug.LogWarning("[ChapterOneDialogueFlow] Repair puzzle controller was not found.", this);
            return false;
        }

        InventoryManager inventory = GameServices.Inventory;
        if (repairedSuitItem != null && inventory != null && inventory.HasItem(repairedSuitItem))
        {
            inventory.RemoveItem(repairedSuitItem);
        }

        repairPuzzle.ResetProgressToAvailable();
        return true;
    }

    private bool UnlockScenePuzzles()
    {
        GameObject[] roots = gameObject.scene.GetRootGameObjects();
        for (int i = 0; i < roots.Length; i++)
        {
            PuzzleController[] controllers = roots[i].GetComponentsInChildren<PuzzleController>(true);
            for (int j = 0; j < controllers.Length; j++)
            {
                controllers[j].SetAvailable();
            }
        }

        return true;
    }

    private PuzzleController FindPuzzle(PuzzleDefinition definition)
    {
        if (definition == null)
        {
            return null;
        }

        PuzzleController[] controllers = FindObjectsByType<PuzzleController>(FindObjectsSortMode.None);
        for (int i = 0; i < controllers.Length; i++)
        {
            PuzzleController controller = controllers[i];
            if (controller != null && controller.Definition == definition)
            {
                return controller;
            }
        }

        return null;
    }

    private void ConfigureSebastian()
    {
        if (sebastian == null)
        {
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
}
