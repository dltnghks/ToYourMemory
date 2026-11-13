using StarterAssets;
using UnityEngine;
#if ENABLE_INPUT_SYSTEM
using UnityEngine.InputSystem;
#endif

[DisallowMultipleComponent]
[RequireComponent(typeof(ThirdPersonController))]
[RequireComponent(typeof(CharacterController))]
public sealed class PlayerMovementDebugOverlay : MonoBehaviour
{
    [SerializeField] private bool isVisible = true;

    private ThirdPersonController movementController;
    private CharacterController characterController;
    private StarterAssetsInputs inputs;

    private void Awake()
    {
        movementController = GetComponent<ThirdPersonController>();
        characterController = GetComponent<CharacterController>();
        inputs = GetComponent<StarterAssetsInputs>();
    }

#if UNITY_EDITOR || DEVELOPMENT_BUILD
    private void Update()
    {
        if (Keyboard.current != null && Keyboard.current.f3Key.wasPressedThisFrame)
        {
            isVisible = !isVisible;
        }
    }

    private void OnGUI()
    {
        if (!isVisible || !Application.isPlaying || movementController == null || characterController == null)
        {
            return;
        }

        MovementMotor motor = movementController.Motor;
        Vector3 velocity = motor != null && motor.Controlled ? motor.Velocity : characterController.velocity;
        float horizontalSpeed = new Vector3(velocity.x, 0.0f, velocity.z).magnitude;
        Vector2 moveInput = inputs != null ? inputs.move : Vector2.zero;

        GUILayout.BeginArea(new Rect(16.0f, 16.0f, 300.0f, 180.0f), GUI.skin.box);
        GUILayout.Label("Player Movement Debug (F3)");
        GUILayout.Label($"State: {movementController.CurrentMoveState}");
        GUILayout.Label($"Grounded: {movementController.Grounded}");
        GUILayout.Label($"Input: {moveInput:F2}");
        GUILayout.Label($"Horizontal Speed: {horizontalSpeed:F2} m/s");
        GUILayout.Label($"Vertical Speed: {velocity.y:F2} m/s");
        GUILayout.Label($"Profile: {movementController.MovementProfile?.name ?? "Legacy"}");
        GUILayout.Label($"Move / Jump: {movementController.CurrentMoveSpeed:F2} / {movementController.CurrentJumpHeight:F2}");
        GUILayout.Label($"Gravity: {movementController.CurrentGravity:F2}");
        GUILayout.EndArea();
    }
#endif
}
