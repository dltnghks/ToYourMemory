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

    private bool hasStarted;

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

    public void RefreshState()
    {
        bool rewarded = ladderPuzzle != null && ladderPuzzle.State == PuzzleState.Rewarded;
        bool placed = rewarded && IsPlaced;

        if (brokenParts != null)
        {
            brokenParts.SetActive(!rewarded);
        }

        if (completeLadder != null)
        {
            completeLadder.SetActive(placed);
        }

    }

    private void HandlePuzzleStateChanged(PuzzleStateChangedEvent eventData)
    {
        if (eventData.Puzzle != ladderPuzzle)
        {
            return;
        }

        if (eventData.CurrentState != PuzzleState.Rewarded)
        {
            GameServices.PuzzleProgress?.RemovePlacement(PlacementProgressId, PlacementPieceId);
        }

        RefreshState();
    }

    private void HandleItemUse(InventoryItemUseRequest request)
    {
        if (request.Handled || request.Item != ladderItem ||
            request.Inventory == null || !request.Inventory.HasItem(ladderItem) ||
            ladderPuzzle == null || ladderPuzzle.State != PuzzleState.Rewarded ||
            IsPlaced || GameServices.PuzzleProgress == null)
        {
            return;
        }

        GameServices.PuzzleProgress.SavePlacement(PlacementProgressId, PlacementPieceId, PlacementSlotId);
        RefreshState();
        request.MarkHandled();
    }
}
