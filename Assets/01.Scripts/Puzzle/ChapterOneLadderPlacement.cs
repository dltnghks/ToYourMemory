using UnityEngine;
using UnityEngine.SceneManagement;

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

    public bool IsPlayerOnTop
    {
        get
        {
            ResolvePlayerTransform();
            return IsStandingOnTop(playerTransform != null ? playerTransform.gameObject : null);
        }
    }

    public bool IsStandingOnTop(GameObject actor)
    {
        if (!isActiveAndEnabled || !IsPuzzleCompleted || !IsPlaced ||
            completeLadder == null || !completeLadder.activeInHierarchy ||
            actor == null || !actor.activeInHierarchy || actor.scene != gameObject.scene)
        {
            return false;
        }

        CharacterController character = actor.GetComponent<CharacterController>();
        MovementMotor motor = actor.GetComponent<StarterAssets.ThirdPersonController>()?.Motor;
        bool controlled = motor != null && motor.Controlled;
        if (character == null || !(controlled ? !motor.Suspended && motor.Grounded : character.enabled && character.isGrounded))
        {
            return false;
        }

        Collider[] surfaces = completeLadder.GetComponentsInChildren<Collider>();
        float top = float.NegativeInfinity;
        for (int i = 0; i < surfaces.Length; i++)
        {
            if (surfaces[i].enabled && !surfaces[i].isTrigger)
            {
                top = Mathf.Max(top, surfaces[i].bounds.max.y);
            }
        }

        Vector3 scale = character.transform.lossyScale;
        float radius = (controlled ? motor.CapsuleRadius : character.radius) * Mathf.Max(Mathf.Abs(scale.x), Mathf.Abs(scale.z));
        float lift = Mathf.Max(0.01f, radius * 0.5f);
        Bounds bounds = controlled ? motor.Bounds : character.bounds;
        Vector3 origin = new Vector3(bounds.center.x, bounds.min.y + lift, bounds.center.z);
        float distance = lift + Mathf.Max(0.001f, controlled ? motor.SkinWidth : character.skinWidth) + radius * 0.1f;
        float minimumNormalY = Mathf.Cos((controlled ? motor.SlopeLimit : character.slopeLimit) * Mathf.Deg2Rad);
        PhysicsScene physics = gameObject.scene.GetPhysicsScene();
        for (int i = 0; i < 9; i++)
        {
            float angle = i * Mathf.PI * 0.25f;
            Vector3 offset = i == 8 ? Vector3.zero : new Vector3(Mathf.Cos(angle), 0f, Mathf.Sin(angle)) * radius * 0.55f;
            if (physics.Raycast(origin + offset, Vector3.down, out RaycastHit hit, distance,
                Physics.DefaultRaycastLayers, QueryTriggerInteraction.Ignore) &&
                hit.collider.transform.IsChildOf(completeLadder.transform) &&
                hit.normal.y >= minimumNormalY && hit.point.y >= top - 0.01f)
            {
                return true;
            }
        }

        return false;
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

        ResolvePlayerTransform();
        float range = Mathf.Max(0f, placementRange);
        return playerTransform != null &&
            (playerTransform.position - placementAnchor.position).sqrMagnitude <= range * range;
    }

    private void ResolvePlayerTransform()
    {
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
    }
}
