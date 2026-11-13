using System;
using System.Collections;
using Unity.Cinemachine;
using UnityEngine;
#if ENABLE_INPUT_SYSTEM
using UnityEngine.InputSystem;
#endif

[DisallowMultipleComponent]
public sealed class PuzzleTestLauncher : MonoBehaviour
{
    [Serializable]
    private sealed class PuzzleTestEntry
    {
        [SerializeField] private string displayName;
        [SerializeField] private PuzzleInteractable puzzleInteractable;
        [SerializeField] private PuzzleController puzzleController;
        [SerializeField] private Transform playerSpawnPoint;

        public string DisplayName => !string.IsNullOrWhiteSpace(displayName)
            ? displayName
            : puzzleController != null ? puzzleController.DisplayName : "Missing Puzzle";
        public PuzzleInteractable PuzzleInteractable => puzzleInteractable;
        public PuzzleController PuzzleController => puzzleController;
        public Transform PlayerSpawnPoint => playerSpawnPoint;
        public bool IsConfigured => puzzleInteractable != null && puzzleController != null && playerSpawnPoint != null;
    }

    [Header("Test Areas")]
    [SerializeField] private GameObject movementTestArea;
    [Tooltip("Use the movement test player's rig so puzzle selection keeps the same camera.")]
    [SerializeField] private GameObject puzzleTestPlayer;

    [Header("Movement Profile")]
    [SerializeField] private PlayerMovementProfile defaultMovementProfile;

    [Header("Puzzle Entries")]
    [SerializeField] private PuzzleTestEntry[] puzzleEntries = Array.Empty<PuzzleTestEntry>();
    [SerializeField] private ItemDefinition[] testItems = Array.Empty<ItemDefinition>();

    [Header("Debug UI")]
    [SerializeField] private bool isVisible = true;

    private static InventoryManager initializedInventory;

    private StarterAssets.ThirdPersonController movementController;
    private Vector3 movementStartPosition;
    private Quaternion movementStartRotation;
    private Vector2 scrollPosition;
    private bool isReady;
    private bool isSwitching;
    private string feedback;

    private IEnumerator Start()
    {
        if (movementTestArea != null)
        {
            movementTestArea.SetActive(true);
        }

        movementController = puzzleTestPlayer != null
            ? puzzleTestPlayer.GetComponentInChildren<StarterAssets.ThirdPersonController>(true)
            : null;
        if (movementController == null)
        {
            feedback = "테스트 플레이어가 지정되지 않았습니다.";
            yield break;
        }

        movementStartPosition = movementController.transform.position;
        movementStartRotation = movementController.transform.rotation;

        // Allow the core services and puzzle world observers to finish their Start methods.
        yield return null;
        if (GameServices.Inventory == null || GameServices.Album == null || GameServices.PuzzleProgress == null)
        {
            feedback = "퍼즐 테스트에 필요한 서비스를 찾지 못했습니다.";
            yield break;
        }

        InitializeTestState(GameServices.Inventory, GameServices.Album, GameServices.PuzzleProgress);
        for (int i = 0; i < puzzleEntries.Length; i++)
        {
            if (TryGetEntry(i, out PuzzleTestEntry entry))
            {
                ResetPuzzle(entry);
            }
        }

        isReady = true;
        feedback = "모든 퍼즐을 준비했습니다. 원하는 퍼즐을 선택하세요.";
    }

#if UNITY_EDITOR || DEVELOPMENT_BUILD
    private void Update()
    {
#if ENABLE_INPUT_SYSTEM
        if (Keyboard.current != null && Keyboard.current.f2Key.wasPressedThisFrame)
        {
            isVisible = !isVisible;
        }
#endif
    }

    private void OnGUI()
    {
        if (!Application.isPlaying || !isVisible)
        {
            return;
        }

        float top = Mathf.Min(210.0f, Screen.height * 0.25f);
        GUILayout.BeginArea(new Rect(16.0f, top, 420.0f, Screen.height - top - 16.0f), GUI.skin.box);
        GUILayout.Label("퍼즐 자유 플레이 (F2)");
        GUILayout.Label("이동: 퍼즐 앞으로 / 플레이: 퍼즐만 초기화해서 열기");
        GUILayout.Label("도구는 플레이 세션에서 처음 한 번만 지급합니다.");

        bool wasEnabled = GUI.enabled;
        GUI.enabled = wasEnabled && isReady && !isSwitching;
        if (GUILayout.Button("이동 테스트 시작 위치로 돌아가기", GUILayout.Height(30.0f)))
        {
            ReturnToMovementTest();
        }

        GUILayout.Label($"이동 프로필: {GetActiveMovementProfileName()}");
        if (GUILayout.Button("기본 이동 프로필 적용", GUILayout.Height(28.0f)))
        {
            ApplyDefaultMovementProfile();
        }

        scrollPosition = GUILayout.BeginScrollView(scrollPosition);
        for (int i = 0; i < puzzleEntries.Length; i++)
        {
            PuzzleTestEntry entry = puzzleEntries[i];
            bool isConfigured = entry != null && entry.IsConfigured;
            GUI.enabled = wasEnabled && isReady && !isSwitching && isConfigured;
            GUILayout.BeginHorizontal();
            GUILayout.Label(isConfigured ? entry.DisplayName : "Missing Puzzle Entry", GUILayout.Width(240.0f));
            if (GUILayout.Button("이동", GUILayout.Height(30.0f)))
            {
                LaunchPuzzleTest(i);
            }
            if (GUILayout.Button("플레이", GUILayout.Height(30.0f)))
            {
                LaunchPuzzleTest(i, true);
            }
            GUILayout.EndHorizontal();
        }
        GUILayout.EndScrollView();

        GUI.enabled = wasEnabled;
        if (!string.IsNullOrWhiteSpace(feedback))
        {
            GUILayout.Label(feedback);
        }
        GUILayout.EndArea();
    }
#endif

    public void LaunchPuzzleTest(int puzzleIndex, bool openImmediately = false)
    {
        if (!isReady || isSwitching || !TryGetEntry(puzzleIndex, out _))
        {
            return;
        }

        StartCoroutine(SwitchTest(puzzleIndex, openImmediately));
    }

    public void ReturnToMovementTest()
    {
        if (isReady && !isSwitching)
        {
            StartCoroutine(SwitchTest(-1, false));
        }
    }

    private IEnumerator SwitchTest(int puzzleIndex, bool openImmediately)
    {
        isSwitching = true;
        try
        {
            GameServices.UI?.CloseAllPopups();
            for (int i = 0; i < puzzleEntries.Length; i++)
            {
                if (TryGetEntry(i, out PuzzleTestEntry openEntry) && openEntry.PuzzleController.IsPuzzleOpen)
                {
                    openEntry.PuzzleController.ClosePuzzle();
                }
            }

            // Closing a popup is animated; wait for its runner to release the actor and game state.
            while (HasOpenPuzzle())
            {
                yield return null;
            }

            if (puzzleIndex < 0)
            {
                TeleportPlayer(movementStartPosition);
                movementController.transform.rotation = movementStartRotation;
                feedback = "이동 테스트 시작 위치로 돌아왔습니다.";
                yield break;
            }

            if (!TryGetEntry(puzzleIndex, out PuzzleTestEntry entry))
            {
                feedback = "퍼즐 테스트 항목이 올바르게 설정되지 않았습니다.";
                yield break;
            }

            ResetPuzzle(entry);
            entry.PuzzleInteractable.SetPuzzleController(entry.PuzzleController);
            TeleportPlayer(entry.PlayerSpawnPoint.position + Vector3.up);

            if (openImmediately && !entry.PuzzleController.OpenPuzzle(movementController.gameObject))
            {
                feedback = $"{entry.DisplayName} 퍼즐을 열지 못했습니다.";
                yield break;
            }

            feedback = openImmediately
                ? $"{entry.DisplayName} 퍼즐을 시작했습니다."
                : $"{entry.DisplayName} 앞으로 이동했습니다. 상호작용하거나 플레이 버튼을 누르세요.";
        }
        finally
        {
            isSwitching = false;
        }
    }

    private bool HasOpenPuzzle()
    {
        for (int i = 0; i < puzzleEntries.Length; i++)
        {
            if (TryGetEntry(i, out PuzzleTestEntry entry) && entry.PuzzleController.IsPuzzleOpen)
            {
                return true;
            }
        }
        return false;
    }

    private void InitializeTestState(InventoryManager inventory, AlbumCollection album, PuzzleProgressManager puzzleProgress)
    {
        // Core services survive scene changes, so another launcher must not reset the same inventory.
        if (initializedInventory == inventory)
        {
            return;
        }

        initializedInventory = inventory;
        inventory.Clear();
        album.Clear();
        puzzleProgress.ClearAll();
        for (int i = 0; i < testItems.Length; i++)
        {
            if (testItems[i] != null && !inventory.HasItem(testItems[i]))
            {
                inventory.AddItem(testItems[i]);
            }
        }
    }

    private static void ResetPuzzle(PuzzleTestEntry entry)
    {
        entry.PuzzleController.enabled = true;
        entry.PuzzleController.ResetProgressToAvailable();
    }

    private void TeleportPlayer(Vector3 position)
    {
        Transform actor = movementController.transform;
        Vector3 delta = position - actor.position;
        CharacterController characterController = movementController.GetComponent<CharacterController>();
        MovementMotor motor = movementController.Motor;
        if (motor != null && motor.Controlled)
        {
            motor.Teleport(position, actor.rotation);
        }
        else
        {
            bool wasEnabled = characterController != null && characterController.enabled;
            if (wasEnabled)
            {
                characterController.enabled = false;
            }
            actor.position = position;
            if (wasEnabled)
            {
                characterController.enabled = true;
            }
        }
        movementController.ResetVerticalVelocity();

        // Move the follow history with the actor instead of blending from the old location.
        CinemachineCamera[] cameras = puzzleTestPlayer.GetComponentsInChildren<CinemachineCamera>(true);
        for (int i = 0; i < cameras.Length; i++)
        {
            Transform follow = cameras[i].Follow;
            if (follow != null && (follow == actor || follow.IsChildOf(actor)))
            {
                cameras[i].OnTargetObjectWarped(follow, delta);
            }
        }

        Camera[] outputCameras = puzzleTestPlayer.GetComponentsInChildren<Camera>(true);
        for (int i = 0; i < outputCameras.Length; i++)
        {
            if (!outputCameras[i].transform.IsChildOf(actor))
            {
                outputCameras[i].transform.position += delta;
            }
        }
    }

    private void ApplyDefaultMovementProfile()
    {
        if (defaultMovementProfile == null || movementController == null)
        {
            feedback = "기본 이동 프로필 또는 테스트 플레이어가 지정되지 않았습니다.";
            return;
        }

        movementController.SetMovementProfile(defaultMovementProfile);
        feedback = $"{defaultMovementProfile.name} 프로필을 적용했습니다.";
    }

    private string GetActiveMovementProfileName()
    {
        return movementController != null && movementController.MovementProfile != null
            ? movementController.MovementProfile.name
            : "Legacy";
    }

    private bool TryGetEntry(int puzzleIndex, out PuzzleTestEntry entry)
    {
        entry = null;
        if (puzzleEntries == null || puzzleIndex < 0 || puzzleIndex >= puzzleEntries.Length)
        {
            return false;
        }

        entry = puzzleEntries[puzzleIndex];
        return entry != null && entry.IsConfigured;
    }
}
