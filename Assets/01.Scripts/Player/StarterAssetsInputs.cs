using UnityEngine;
#if ENABLE_INPUT_SYSTEM
using UnityEngine.InputSystem;
#endif

namespace StarterAssets
{
	public class StarterAssetsInputs : MonoBehaviour
	{
		[Header("Character Input Values")]
		public Vector2 move;
		public Vector2 look;
		public bool jump;
		public bool sprint;
        private bool jumpPressed;

		[Header("Movement Settings")]
		public bool analogMovement;

		[Header("Mouse Cursor Settings")]
		public bool cursorLocked;
		public bool cursorInputForLook = true;



#if ENABLE_INPUT_SYSTEM
		

		
		public void OnMove(InputValue value)
		{
			MoveInput(value.Get<Vector2>());
		}

		public void OnLook(InputValue value)
		{
			if(cursorInputForLook)
			{
				LookInput(value.Get<Vector2>());
			}
		}

		public void OnJump(InputValue value)
		{
			JumpInput(value.isPressed);
		}

		public void OnSprint(InputValue value)
		{
			SprintInput(value.isPressed);
		}
#endif

		private void Awake()
		{
			SetCursorState(cursorLocked);
		}

		public void MoveInput(Vector2 newMoveDirection)
		{
			move = newMoveDirection;
		} 

		public void LookInput(Vector2 newLookDirection)
		{
			look = newLookDirection;
		}

		public void JumpInput(bool newJumpState)
		{
			jump = newJumpState;
            // A press and release can both arrive before the next physics tick.
            jumpPressed |= newJumpState;
		}

        public bool ConsumeJumpPress()
        {
            bool pressed = jumpPressed || jump;
            ClearJumpInput();
            return pressed;
        }

        public void ClearJumpInput()
        {
            jump = false;
            jumpPressed = false;
        }

        private void OnDisable()
        {
            ClearJumpInput();
        }

		public void SprintInput(bool newSprintState)
		{
			sprint = newSprintState;
		}

		private void OnApplicationFocus(bool hasFocus)
		{
			if (!hasFocus)
			{
                ClearJumpInput();
				return;
			}

			SetCursorState(cursorLocked);
		}

		private void SetCursorState(bool newState)
		{
            ThirdPersonCameraController cameraController = GetComponent<ThirdPersonCameraController>();
            CursorManager cursorManager = GameServices.Cursor;
            if (cameraController != null && cameraController.isActiveAndEnabled && cursorManager != null)
            {
                cursorManager.RefreshCursorVisibility();
                return;
            }

			Cursor.lockState = newState ? CursorLockMode.Locked : CursorLockMode.None;
			Cursor.visible = !newState;  
			

		}
	}
	
}
