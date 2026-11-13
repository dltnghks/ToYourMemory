using UnityEngine;

namespace StarterAssets
{
    [RequireComponent(typeof(CharacterController))]
    [RequireComponent(typeof(ThirdPersonController))]
    public class RespawnPlayer : MonoBehaviour
    {
        [Tooltip("The Y position threshold at which the player will respawn.")]
        public float yThreshold = -5f;

        [SerializeField] private SoundId respawnSoundId = SoundId.PlayerRespawn;

        private Vector3 startingPosition;
        private CharacterController characterController;
        private ThirdPersonController movement;

        private void Awake()
        {
            characterController = GetComponent<CharacterController>();
            movement = GetComponent<ThirdPersonController>();
        }

        private void Start()
        {
            startingPosition = transform.position;
        }

        private void Update()
        {
            if (transform.position.y < yThreshold)
            {
                Respawn();
            }
        }

        private void Respawn()
        {
            MovementMotor motor = movement.Motor;
            if (motor != null && motor.Controlled)
            {
                motor.Teleport(startingPosition, Quaternion.Euler(0f, 90f, 0f));
            }
            else
            {
                characterController.enabled = false;
                transform.SetPositionAndRotation(startingPosition, Quaternion.Euler(0f, 90f, 0f));
                characterController.enabled = true;
            }
            movement.ResetVerticalVelocity();

            if (respawnSoundId != SoundId.None)
            {
                GameServices.Audio?.PlayAt(respawnSoundId, transform.position);
            }
        }
    }
}
