using UnityEngine;

public sealed class PlayerStateController : MonoBehaviour
{
    [Header("State")]
    [SerializeField] private PlayerMoveState currentState = PlayerMoveState.Idle;
    [SerializeField] private PlayerMoveState baseState = PlayerMoveState.Idle;
    [SerializeField] private PlayerMoveState actionState = PlayerMoveState.Idle;
    [SerializeField] private PlayerMoveState lockState = PlayerMoveState.Idle;
    [SerializeField] private bool hasActionState;
    [SerializeField] private bool hasLockState;

    private MonoBehaviour actionOwner;
    private MonoBehaviour lockOwner;

    public PlayerMoveState CurrentState => currentState;
    public PlayerMoveState BaseState => baseState;
    public PlayerMoveState ActionState => actionState;
    public PlayerMoveState LockState => lockState;
    public bool HasActionState => hasActionState;
    public bool HasLockState => hasLockState;

    private void OnEnable()
    {
        ClearRuntimeState();
    }

    public void SetBaseState(bool grounded, bool hasMoveInput)
    {
        if (!grounded)
        {
            baseState = PlayerMoveState.Jump;
        }
        else
        {
            baseState = hasMoveInput ? PlayerMoveState.Move : PlayerMoveState.Idle;
        }

        ResolveCurrentState();
    }

    public void RequestActionState(PlayerMoveState nextState, MonoBehaviour owner)
    {
        if (owner == null)
        {
            return;
        }

        actionOwner = owner;
        actionState = nextState;
        hasActionState = true;
        ResolveCurrentState();
    }

    public void ClearActionState(MonoBehaviour owner)
    {
        if (!hasActionState || actionOwner != owner)
        {
            return;
        }

        actionOwner = null;
        actionState = PlayerMoveState.Idle;
        hasActionState = false;
        ResolveCurrentState();
    }

    public void RequestLockState(PlayerMoveState nextState, MonoBehaviour owner)
    {
        if (owner == null)
        {
            return;
        }

        lockOwner = owner;
        lockState = nextState;
        hasLockState = true;
        ResolveCurrentState();
    }

    public void ClearLockState(MonoBehaviour owner)
    {
        if (!hasLockState || lockOwner != owner)
        {
            return;
        }

        lockOwner = null;
        lockState = PlayerMoveState.Idle;
        hasLockState = false;
        ResolveCurrentState();
    }

    private void ResolveCurrentState()
    {
        if (hasLockState)
        {
            currentState = lockState;
            return;
        }

        if (baseState == PlayerMoveState.Jump)
        {
            currentState = PlayerMoveState.Jump;
            return;
        }

        currentState = hasActionState ? actionState : baseState;
    }

    private void ClearRuntimeState()
    {
        currentState = PlayerMoveState.Idle;
        baseState = PlayerMoveState.Idle;
        actionState = PlayerMoveState.Idle;
        lockState = PlayerMoveState.Idle;
        hasActionState = false;
        hasLockState = false;
        actionOwner = null;
        lockOwner = null;
    }
}
