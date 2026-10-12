using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.Rendering.Universal;

[DisallowMultipleComponent]
[RequireComponent(typeof(Volume))]
public sealed class PuzzleVignetteState : MonoBehaviour
{
    [SerializeField] private PuzzleController puzzleController;
    [SerializeField] private Volume targetVolume;
    [SerializeField] private Color beforeColor = Color.black;
    [SerializeField] private Color afterColor = new Color(0.2075472f, 0.1915815f, 0.1556604f, 1f);
    [SerializeField, Range(0f, 1f)] private float beforeIntensity = 0.74f;
    [SerializeField, Range(0f, 1f)] private float afterIntensity;

    [Header("Color Adjustment")]
    [SerializeField] private float beforePostExposure = -0.5f;
    [SerializeField] private float afterPostExposure = 1f;
    [SerializeField] private float beforeContrast = -5f;
    [SerializeField] private float afterContrast = -12f;
    [SerializeField] private float beforeSaturation = -12f;
    [SerializeField] private float afterSaturation = -3f;

    private VolumeProfile runtimeProfile;
    private bool ownsRuntimeProfile;
    private bool hasStarted;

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

    private void OnDestroy()
    {
        if (!ownsRuntimeProfile || runtimeProfile == null)
        {
            return;
        }

        if (targetVolume != null && targetVolume.HasInstantiatedProfile() && targetVolume.profile == runtimeProfile)
        {
            targetVolume.profile = null;
        }

        foreach (VolumeComponent component in runtimeProfile.components)
        {
            if (component != null)
            {
                DestroyRuntimeObject(component);
            }
        }

        DestroyRuntimeObject(runtimeProfile);
        runtimeProfile = null;
        ownsRuntimeProfile = false;
    }

    public void RefreshState()
    {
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
        targetVolume = targetVolume != null ? targetVolume : GetComponent<Volume>();
        if (targetVolume == null || (targetVolume.sharedProfile == null && !targetVolume.HasInstantiatedProfile()))
        {
            return;
        }

        if (runtimeProfile == null)
        {
            ownsRuntimeProfile = !targetVolume.HasInstantiatedProfile();
            runtimeProfile = targetVolume.profile;
        }

        if (runtimeProfile.TryGet(out Vignette vignette))
        {
            bool completed = state == PuzzleState.Solved || state == PuzzleState.Completed || state == PuzzleState.Rewarded;
            vignette.active = true;
            vignette.intensity.overrideState = true;
            vignette.intensity.value = completed ? afterIntensity : beforeIntensity;
            vignette.color.overrideState = true;
            vignette.color.value = completed ? afterColor : beforeColor;
        }

        if (runtimeProfile.TryGet(out ColorAdjustments colorAdjustments))
        {
            bool completed = state == PuzzleState.Solved || state == PuzzleState.Completed || state == PuzzleState.Rewarded;
            colorAdjustments.active = true;
            colorAdjustments.postExposure.overrideState = true;
            colorAdjustments.postExposure.value = completed ? afterPostExposure : beforePostExposure;
            colorAdjustments.contrast.overrideState = true;
            colorAdjustments.contrast.value = completed ? afterContrast : beforeContrast;
            colorAdjustments.saturation.overrideState = true;
            colorAdjustments.saturation.value = completed ? afterSaturation : beforeSaturation;
        }
    }

    private static void DestroyRuntimeObject(Object target)
    {
        if (Application.isPlaying)
        {
            Destroy(target);
        }
        else
        {
            DestroyImmediate(target);
        }
    }
}
