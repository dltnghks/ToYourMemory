using System;
using UnityEngine;

[DisallowMultipleComponent]
public sealed class PuzzleWorldState : MonoBehaviour
{
    [Serializable]
    private sealed class TransformState
    {
        [SerializeField] private Transform target;
        [SerializeField] private Vector3 beforeLocalPosition;
        [SerializeField] private Vector3 beforeLocalEulerAngles;
        [SerializeField] private Vector3 afterLocalPosition;
        [SerializeField] private Vector3 afterLocalEulerAngles;

        public void Apply(bool completed)
        {
            if (target != null)
            {
                target.localPosition = completed ? afterLocalPosition : beforeLocalPosition;
                target.localEulerAngles = completed ? afterLocalEulerAngles : beforeLocalEulerAngles;
            }
        }
    }

    [SerializeField] private PuzzleController puzzleController;
    [Tooltip("Keep the world objects until the reward has actually been granted.")]
    [SerializeField] private bool waitForReward;
    [SerializeField] private GameObject[] beforeCompletionObjects = new GameObject[0];
    [SerializeField] private GameObject[] afterCompletionObjects = new GameObject[0];
    [Tooltip("Enabled before completion and disabled afterwards. Keep this component outside the toggled objects.")]
    [SerializeField] private Behaviour[] disableOnCompletion = new Behaviour[0];
    [SerializeField] private TransformState[] transformStates = new TransformState[0];
    [SerializeField] private WorldObjectActivationGuard completionGuard;

    private bool hasStarted;
    private bool pendingActivation;
    private float nextActivationRetry;

    private void OnEnable()
    {
        EventBus.Subscribe<PuzzleStateChangedEvent>(HandleStateChanged);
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
        EventBus.Unsubscribe<PuzzleStateChangedEvent>(HandleStateChanged);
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
        puzzleController = puzzleController != null ? puzzleController : GetComponent<PuzzleController>();
        if (puzzleController != null)
        {
            ApplyState(puzzleController.State);
        }
    }

    private void HandleStateChanged(PuzzleStateChangedEvent eventData)
    {
        if (eventData.Puzzle == puzzleController)
        {
            ApplyState(eventData.CurrentState);
        }
    }

    private void ApplyState(PuzzleState state)
    {
        bool completed = state == PuzzleState.Rewarded ||
            (!waitForReward && (state == PuzzleState.Solved || state == PuzzleState.Completed));
        bool disableInteraction = state == PuzzleState.Rewarded || (!waitForReward && state == PuzzleState.Completed);
        bool canActivate = !completed || completionGuard == null ||
            completionGuard.TryPrepareActivation(null, beforeCompletionObjects);
        pendingActivation = completed && !canActivate;
        bool applyCompletion = completed && canActivate;
        SetObjectsActive(beforeCompletionObjects, !applyCompletion);
        SetObjectsActive(afterCompletionObjects, applyCompletion);

        foreach (Behaviour behaviour in disableOnCompletion)
        {
            if (behaviour != null && behaviour != this)
            {
                behaviour.enabled = !disableInteraction;
            }
        }

        foreach (TransformState transformState in transformStates)
        {
            transformState?.Apply(applyCompletion);
        }
    }

    private void SetObjectsActive(GameObject[] objects, bool active)
    {
        foreach (GameObject target in objects)
        {
            // The observer must stay active to receive later resets and reward events.
            if (target != null && target != gameObject && !transform.IsChildOf(target.transform))
            {
                target.SetActive(active);
            }
        }
    }
}
