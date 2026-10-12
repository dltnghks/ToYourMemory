using UnityEngine;

[DisallowMultipleComponent]
public sealed class ChapterOneLadderPlacement : MonoBehaviour
{
    private const string PlacementProgressId = "attic_ladder_world";
    private const string PlacementPieceId = "ladder";
    private const string PlacementSlotId = "installed";

    [SerializeField] private PuzzleController ladderPuzzle;
    [SerializeField] private ItemDefinition ladderItem;
    [SerializeField] private GameObject brokenParts;
    [SerializeField] private GameObject completeLadder;
    [SerializeField] private WorldObjectActivationGuard placementGuard;

    [Header("Door Placement")]
    [SerializeField] private Transform placementAnchor;
    [Min(0f)]
    [SerializeField] private float placementRange = 2.5f;
    [SerializeField] private FlowDefinition flowDefinition;
    [SerializeField] private FlowFlagKey ladderPlacedFlag;

    private bool hasStarted;
    private Transform playerTransform;
    private bool pendingActivation;
    private float nextActivationRetry;

    private bool IsPuzzleCompleted => ladderPuzzle != null &&
        (ladderPuzzle.State == PuzzleState.Completed || ladderPuzzle.State == PuzzleState.Rewarded);

    public bool IsPlaced
    {
        get
        {
            PuzzleProgressManager progress = GameServices.PuzzleProgress;
            return progress != null &&
                progress.TryGetPlacement(PlacementProgressId, PlacementPieceId, out string slotId) &&
                slotId == PlacementSlotId;
        }
    }

    private void OnEnable()
    {
        EventBus.Subscribe<PuzzleStateChangedEvent>(HandlePuzzleStateChanged);
        EventBus.Subscribe<InventoryItemUseRequest>(HandleItemUse);
        if (hasStarted)
        {
            RefreshState();
        }
    }

    private void Start()
    {
        hasStarted = true;
        RefreshState();
    }

    private void OnDisable()
    {
        EventBus.Unsubscribe<PuzzleStateChangedEvent>(HandlePuzzleStateChanged);
        EventBus.Unsubscribe<InventoryItemUseRequest>(HandleItemUse);
    }

    private void Update()
    {
        if (pendingActivation && Time.realtimeSinceStartup >= nextActivationRetry)
        {
            nextActivationRetry = Time.realtimeSinceStartup + 0.2f;
            RefreshState();
        }
    }

    public void RefreshState()
    {
        bool completed = IsPuzzleCompleted;
        bool placed = completed && IsPlaced;
        bool canActivate = !placed || placementGuard == null || placementGuard.TryPrepareActivation();
        pendingActivation = placed && !canActivate;

        if (brokenParts != null)
        {
            brokenParts.SetActive(!completed);
        }

        if (completeLadder != null)
        {
            completeLadder.SetActive(placed && canActivate);
        }

        GameServices.FlowProgress?.SetFlag(flowDefinition, ladderPlacedFlag, placed && canActivate);
    }

    private void HandlePuzzleStateChanged(PuzzleStateChangedEvent eventData)
    {
        if (eventData.Puzzle != ladderPuzzle)
        {
            return;
        }

        if (eventData.CurrentState != PuzzleState.Completed && eventData.CurrentState != PuzzleState.Rewarded)
        {
            GameServices.PuzzleProgress?.RemovePlacement(PlacementProgressId, PlacementPieceId);
        }

        RefreshState();
    }

    private void HandleItemUse(InventoryItemUseRequest request)
    {
        if (request.Handled || request.Item != ladderItem ||
            request.Inventory == null || !request.Inventory.HasItem(ladderItem) ||
            !IsPuzzleCompleted ||
            IsPlaced || GameServices.PuzzleProgress == null || !IsPlayerInPlacementRange())
        {
            return;
        }

        CharacterController player = playerTransform != null ? playerTransform.GetComponent<CharacterController>() : null;
        if (placementGuard != null && !placementGuard.TryPrepareActivation(player))
        {
            return;
        }

        if (!request.Inventory.UseItem(ladderItem))
        {
            return;
        }

        GameServices.PuzzleProgress.SavePlacement(PlacementProgressId, PlacementPieceId, PlacementSlotId);
        RefreshState();
        request.MarkHandled();
    }

    private bool IsPlayerInPlacementRange()
    {
        if (placementAnchor == null)
        {
            return false;
        }

        if (playerTransform == null || !playerTransform.gameObject.activeInHierarchy || playerTransform.gameObject.scene != gameObject.scene)
        {
            playerTransform = null;
            ForwardInteractionController[] players = FindObjectsByType<ForwardInteractionController>(FindObjectsSortMode.None);
            for (int i = 0; i < players.Length; i++)
            {
                if (players[i].gameObject.scene == gameObject.scene)
                {
                    playerTransform = players[i].transform;
                    break;
                }
            }
        }

        float range = Mathf.Max(0f, placementRange);
        return playerTransform != null &&
            (playerTransform.position - placementAnchor.position).sqrMagnitude <= range * range;
    }
}
