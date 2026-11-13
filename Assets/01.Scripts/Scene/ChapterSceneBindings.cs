using System.Collections.Generic;
using StarterAssets;
using UnityEngine;
using UnityEngine.SceneManagement;

[DefaultExecutionOrder(-9000)]
[DisallowMultipleComponent]
[RequireComponent(typeof(ChapterStateRestorer))]
public sealed class ChapterSceneBindings : MonoBehaviour
{
    [SerializeField]
    private ChapterId chapterId;
    [SerializeField]
    private SceneId sceneId;
    [SerializeField]
    private CharacterController player;
    [SerializeField]
    private Transform fallbackSpawn;
    [SerializeField]
    private SaveableWorldTransform[] movableObjects = new SaveableWorldTransform[0];
    private readonly Dictionary<Behaviour, bool> frozenBehaviours = new Dictionary<Behaviour, bool>();
    private bool playerWasEnabled;
    private bool frozen;
    public ChapterId ChapterId => chapterId;
    public SceneId SceneId => sceneId;
    public CharacterController Player => player;
    public MovementMotor PlayerMotor => player != null ? player.GetComponent<ThirdPersonController>()?.Motor : null;
    public Transform FallbackSpawn => fallbackSpawn;
    public IReadOnlyList<SaveableWorldTransform> MovableObjects => movableObjects;
    public bool IsReady { get; internal set; }

    public string RestoreError { get; internal set; }

    public bool IsStable
    {
        get
        {
            if (!IsReady || player == null || frozen)
            {
                return false;
            }

            ThirdPersonController movement = player.GetComponent<ThirdPersonController>();
            ForwardInteractionController interaction = player.GetComponent<ForwardInteractionController>();
            if (movement != null && !movement.Grounded || interaction != null && interaction.IsGrabbing)
            {
                return false;
            }

            foreach (SaveableWorldTransform target in movableObjects)
            {
                if (target != null && !target.IsStable)
                {
                    return false;
                }
            }

            return true;
        }
    }

    private void Awake()
    {
        // Freeze before ordinary world Start callbacks can activate colliders or teleport the player.
        if (GameServices.SceneFlow != null && GameServices.SceneFlow.IsLoading)
        {
            SetFrozen(true);
        }
    }

    public void SetFrozen(bool value)
    {
        if (frozen == value)
        {
            return;
        }

        frozen = value;
        if (value && player != null)
        {
            // Release a held object before recording its rigidbody state for freezing.
            Freeze(player.GetComponent<ForwardInteractionController>());
        }

        foreach (SaveableWorldTransform target in movableObjects)
        {
            target?.SetFrozen(value);
        }

        if (player == null)
        {
            return;
        }

        if (value)
        {
            PlayerMotor?.SetSuspended(true);
            playerWasEnabled = player.enabled;
            player.enabled = false;
            Freeze(player.GetComponent<ThirdPersonController>());
        }
        else
        {
            player.GetComponent<ThirdPersonController>()?.ResetVerticalVelocity();
            StarterAssetsInputs inputs = player.GetComponent<StarterAssetsInputs>();
            if (inputs != null)
            {
                inputs.MoveInput(Vector2.zero);
                inputs.JumpInput(false);
                inputs.SprintInput(false);
            }

            player.enabled = PlayerMotor != null && PlayerMotor.Controlled ? false : playerWasEnabled;
            foreach (KeyValuePair<Behaviour, bool> pair in frozenBehaviours)
            {
                if (pair.Key != null)
                {
                    pair.Key.enabled = pair.Value;
                }
            }

            frozenBehaviours.Clear();
            ThirdPersonController movement = player.GetComponent<ThirdPersonController>();
            PlayerMotor?.SetSuspended(movement == null || !movement.isActiveAndEnabled);
        }
    }

    private void Freeze(Behaviour behaviour)
    {
        if (behaviour == null || frozenBehaviours.ContainsKey(behaviour))
        {
            return;
        }

        frozenBehaviours.Add(behaviour, behaviour.enabled);
        behaviour.enabled = false;
    }

    public GameSaveData.ChapterWorld CaptureWorld()
    {
        GameSaveData.ChapterWorld result = new GameSaveData.ChapterWorld{chapterId = chapterId, sceneId = sceneId};
        foreach (SaveableWorldTransform target in movableObjects)
        {
            if (target != null)
            {
                result.objects.Add(target.CaptureState());
            }
        }

        return result;
    }

    public GameSaveData.PlayerPose CapturePlayer()
    {
        return player != null ? new GameSaveData.PlayerPose{sceneId = sceneId, position = player.transform.position, rotation = player.transform.rotation} : null;
    }

    public static ChapterSceneBindings FindIn(Scene scene)
    {
        if (!scene.IsValid() || !scene.isLoaded)
        {
            return null;
        }

        foreach (GameObject root in scene.GetRootGameObjects())
        {
            ChapterSceneBindings bindings = root.GetComponentInChildren<ChapterSceneBindings>(true);
            if (bindings != null)
            {
                return bindings;
            }
        }

        return null;
    }
}
