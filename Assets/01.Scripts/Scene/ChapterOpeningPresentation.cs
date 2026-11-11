using System.Collections;
using UnityEngine;

public enum ChapterOpeningStage
{
    None,
    Sitting,
    Standing,
    Turning,
    Completed
}

[DisallowMultipleComponent]
public sealed class ChapterOpeningPresentation : MonoBehaviour
{
    [SerializeField] private LoloAnimationController animationController;
    [SerializeField] private ThirdPersonCameraController cameraController;
    [SerializeField, Min(0f)] private float seatedHoldDuration = 0.65f;
    [SerializeField, Min(0.1f)] private float cameraTurnDuration = 1.35f;
    [SerializeField] private float startingYawOffset = 140f;
    [SerializeField] private float startingPitch = 8f;
    [SerializeField, Min(0.1f)] private float startingDistance = 0.9f;
    [SerializeField] private float startingFocusHeightOffset = -0.18f;

    private Vector3 gameplayOrbit;
    private Vector3 openingOrbit;
    private Vector3 gameplayTargetPosition;
    private Vector3 openingTargetPosition;
    private float elapsed;
    private bool attempted;
    private bool isPresenting;
    private bool isPlaying;

    public bool IsPresenting => isPresenting;
    public ChapterOpeningStage Stage { get; private set; }

    public bool Prepare(ChapterEntryMode mode, ChapterId chapter)
    {
        if (mode != ChapterEntryMode.NewGame || chapter != ChapterId.Attic || attempted || !isActiveAndEnabled)
        {
            return false;
        }

        animationController = animationController != null ? animationController : GetComponentInChildren<LoloAnimationController>();
        cameraController = cameraController != null ? cameraController : GetComponent<ThirdPersonCameraController>();
        if (animationController == null || cameraController == null || !cameraController.IsInitialized ||
            !cameraController.isActiveAndEnabled || !animationController.BeginOpening())
        {
            return false;
        }

        attempted = true;
        gameplayOrbit = cameraController.CaptureOrbit();
        Transform target = cameraController.OrbitTarget;
        gameplayTargetPosition = target.localPosition;
        openingTargetPosition = gameplayTargetPosition + target.parent.InverseTransformVector(Vector3.up * startingFocusHeightOffset);
        target.localPosition = openingTargetPosition;
        openingOrbit = new Vector3(startingPitch, gameplayOrbit.y + startingYawOffset, startingDistance);
        cameraController.SetPresentationOrbit(openingOrbit, true);
        isPresenting = true;
        elapsed = 0f;
        Stage = ChapterOpeningStage.Sitting;
        return true;
    }

    public IEnumerator Play()
    {
        if (!isPresenting || isPlaying)
        {
            yield break;
        }

        isPlaying = true;
        try
        {
            while (isPresenting)
            {
                Tick(Time.unscaledDeltaTime);
                yield return null;
            }
        }
        finally
        {
            Cancel();
        }
    }

    public void Cancel()
    {
        if (isPresenting)
        {
            if (cameraController != null)
            {
                cameraController.OrbitTarget.localPosition = gameplayTargetPosition;
                cameraController.SetPresentationOrbit(gameplayOrbit);
            }
            animationController?.EndOpening();
        }

        isPresenting = false;
        isPlaying = false;
        if (Stage != ChapterOpeningStage.Completed)
        {
            Stage = ChapterOpeningStage.None;
        }
    }

    private void OnDisable()
    {
        Cancel();
    }

    private void Tick(float deltaTime)
    {
        if (!isPresenting)
        {
            return;
        }
        if (animationController == null || !animationController.isActiveAndEnabled || !animationController.IsOpening ||
            cameraController == null || !cameraController.isActiveAndEnabled)
        {
            Cancel();
            return;
        }

        elapsed += Mathf.Max(0f, deltaTime);
        switch (Stage)
        {
            case ChapterOpeningStage.Sitting:
                if (elapsed >= seatedHoldDuration)
                {
                    elapsed = 0f;
                    Stage = ChapterOpeningStage.Standing;
                }
                break;
            case ChapterOpeningStage.Standing:
                float standProgress = Mathf.Clamp01(elapsed / Mathf.Max(0.01f, animationController.OpeningStandDuration));
                animationController.SetOpeningPose(1f - standProgress);
                if (standProgress >= 1f)
                {
                    elapsed = 0f;
                    Stage = ChapterOpeningStage.Turning;
                }
                break;
            case ChapterOpeningStage.Turning:
                float turnProgress = Mathf.Clamp01(elapsed / Mathf.Max(0.1f, cameraTurnDuration));
                float eased = Mathf.SmoothStep(0f, 1f, turnProgress);
                Vector3 pose = Vector3.Lerp(openingOrbit, gameplayOrbit, eased);
                pose.y = Mathf.LerpAngle(openingOrbit.y, gameplayOrbit.y, eased);
                cameraController.OrbitTarget.localPosition = Vector3.Lerp(openingTargetPosition, gameplayTargetPosition, eased);
                cameraController.SetPresentationOrbit(pose);
                if (turnProgress >= 1f)
                {
                    Stage = ChapterOpeningStage.Completed;
                    Cancel();
                }
                break;
        }
    }
}
