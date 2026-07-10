using UnityEngine;

[DisallowMultipleComponent]
[RequireComponent(typeof(CharacterController))]
public sealed class PlayerCharacterInteractionController : MonoBehaviour
{
    [SerializeField] private PlayerCharacterInteractionSettings settings;

    [Header("Debug State")]
    [SerializeField] private string currentPrompt;
    [SerializeField] private string currentTargetName;
    [SerializeField] private float currentTargetDistance;

    private readonly RaycastHit[] castResults = new RaycastHit[16];
    private CharacterController characterController;
    private IPlayerCharacterInteractable currentTarget;

    public IPlayerCharacterInteractable CurrentTarget => currentTarget;
    public string CurrentPrompt => currentPrompt;

    private void Awake()
    {
        characterController = GetComponent<CharacterController>();
    }

    private void Update()
    {
        RefreshTarget();

        if (ProcessInputInternally && Input.GetMouseButtonDown(0))
        {
            TryInteract();
        }
    }

    private void OnDrawGizmosSelected()
    {
        if (!DrawDebugGizmos)
        {
            return;
        }

        Vector3 origin = GetDetectionOrigin();
        Vector3 direction = GetForwardDirection();
        Gizmos.color = currentTarget != null ? Color.green : Color.yellow;
        Gizmos.DrawWireSphere(origin, CastRadius);
        Gizmos.DrawLine(origin, origin + direction * InteractionRange);
        Gizmos.DrawWireSphere(origin + direction * InteractionRange, CastRadius);
    }

    private void RefreshTarget()
    {
        if (!CanProcessInteraction())
        {
            SetCurrentTarget(null, 0f);
            return;
        }

        Vector3 origin = GetDetectionOrigin();
        Vector3 direction = GetForwardDirection();
        int hitCount = Physics.SphereCastNonAlloc(origin, CastRadius, direction, castResults, InteractionRange, InteractableLayers, QueryTriggerInteraction.Collide);

        IPlayerCharacterInteractable bestTarget = null;
        float bestDistance = float.MaxValue;

        for (int i = 0; i < hitCount; i++)
        {
            RaycastHit hit = castResults[i];
            Collider hitCollider = hit.collider;
            if (hitCollider == null || !TryGetPlayerInteractable(hitCollider, out IPlayerCharacterInteractable candidate))
            {
                continue;
            }

            if (!candidate.CanPlayerInteract(gameObject))
            {
                continue;
            }

            float distance = hit.distance;
            if (distance >= bestDistance)
            {
                continue;
            }

            bestTarget = candidate;
            bestDistance = distance;
        }

        SetCurrentTarget(bestTarget, bestDistance);
    }

    public void TryInteract()
    {
        if (!CanProcessInteraction() || currentTarget == null)
        {
            return;
        }

        currentTarget.PlayerInteract(gameObject);
        RefreshTarget();
    }

    private bool CanProcessInteraction()
    {
        if (!RequirePlayingState)
        {
            return true;
        }

        GameManager gameManager = GameServices.Manager;
        return gameManager == null || gameManager.CurrentState == GameState.Playing;
    }

    private Vector3 GetDetectionOrigin()
    {
        Vector3 origin = transform.position;
        if (characterController != null)
        {
            Bounds bounds = characterController.bounds;
            origin = new Vector3(bounds.center.x, transform.position.y, bounds.center.z);
        }

        return origin + Vector3.up * DetectionHeight;
    }

    private Vector3 GetForwardDirection()
    {
        Vector3 direction = new Vector3(transform.forward.x, 0f, transform.forward.z);
        return direction.sqrMagnitude > 0.0001f ? direction.normalized : Vector3.forward;
    }

    private void SetCurrentTarget(IPlayerCharacterInteractable target, float distance)
    {
        currentTarget = target;
        currentTargetDistance = target != null ? distance : 0f;
        currentPrompt = target != null ? target.InteractionPrompt : string.Empty;
        currentTargetName = GetTargetName(target);
    }

    private bool TryGetPlayerInteractable(Collider source, out IPlayerCharacterInteractable interactable)
    {
        MonoBehaviour[] behaviours = source.GetComponentsInParent<MonoBehaviour>();
        for (int i = 0; i < behaviours.Length; i++)
        {
            if (behaviours[i] is IPlayerCharacterInteractable candidate)
            {
                interactable = candidate;
                return true;
            }
        }

        interactable = null;
        return false;
    }

    private string GetTargetName(IPlayerCharacterInteractable target)
    {
        if (target == null || target.InteractionTransform == null)
        {
            return string.Empty;
        }

        return target.InteractionTransform.name;
    }

    private float InteractionRange => settings != null ? settings.InteractionRange : 2.5f;
    private float DetectionHeight => settings != null ? settings.DetectionHeight : 0.9f;
    private float CastRadius => settings != null ? settings.CastRadius : 0.28f;
    private LayerMask InteractableLayers => settings != null ? settings.InteractableLayers : ~0;
    private bool RequirePlayingState => settings == null || settings.RequirePlayingState;
    private bool DrawDebugGizmos => settings == null || settings.DrawDebugGizmos;
    private bool ProcessInputInternally => settings != null && settings.ProcessInputInternally;
}
