using System;
using System.Collections;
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
        [SerializeField] private FeatureTestProfile setupProfile;

        public string DisplayName => !string.IsNullOrWhiteSpace(displayName)
            ? displayName
            : puzzleController != null ? puzzleController.DisplayName : "Missing Puzzle";
        public PuzzleInteractable PuzzleInteractable => puzzleInteractable;
        public PuzzleController PuzzleController => puzzleController;
        public Transform PlayerSpawnPoint => playerSpawnPoint;
        public FeatureTestProfile SetupProfile => setupProfile;
        public bool IsConfigured => puzzleInteractable != null && puzzleController != null && playerSpawnPoint != null;
    }

    [Header("Test Areas")]
    [SerializeField] private GameObject movementTestArea;
    [SerializeField] private GameObject puzzleTestPlayer;

    [Header("Movement Profile")]
    [SerializeField] private PlayerMovementProfile defaultMovementProfile;

    [Header("Puzzle Entries")]
    [SerializeField] private PuzzleTestEntry[] puzzleEntries = Array.Empty<PuzzleTestEntry>();

    [Header("Debug UI")]
    [SerializeField] private bool isVisible = true;

    private static int pendingPuzzleIndex = -1;
    private static bool pendingMovementTest;

    private string feedback;

    private IEnumerator Start()
    {
        if (pendingMovementTest)
        {
            pendingMovementTest = false;
            ActivateMovementTest();
            yield break;
        }

        if (pendingPuzzleIndex < 0)
        {
            yield break;
        }

        int puzzleIndex = pendingPuzzleIndex;
        pendingPuzzleIndex = -1;

        yield return null;
        ActivatePuzzleTest(puzzleIndex);
    }

#if UNITY_EDITOR || DEVELOPMENT_BUILD
    private void Update()
    {
        if (Keyboard.current != null && Keyboard.current.f2Key.wasPressedThisFrame)
        {
            isVisible = !isVisible;
        }
    }

    private void OnGUI()
    {
        if (!Application.isPlaying || !isVisible)
        {
            return;
        }

        GUILayout.BeginArea(new Rect(16.0f, 210.0f, 330.0f, 520.0f), GUI.skin.box);
        GUILayout.Label("퍼즐 테스트 런처 (F2)");
        GUILayout.Label("선택하면 상태를 초기화하고 TestScene을 다시 엽니다.");

        if (GUILayout.Button("이동 테스트로 전환", GUILayout.Height(32.0f)))
        {
            LaunchMovementTest();
        }

        GUILayout.Label($"이동 프로필: {GetActiveMovementProfileName()}");
        if (GUILayout.Button("기본 이동 프로필 적용", GUILayout.Height(30.0f)))
        {
            ApplyDefaultMovementProfile();
        }

        GUILayout.Space(6.0f);
        for (int i = 0; i < puzzleEntries.Length; i++)
        {
            PuzzleTestEntry entry = puzzleEntries[i];
            bool isConfigured = entry != null && entry.IsConfigured;

            GUI.enabled = isConfigured;
            if (GUILayout.Button(isConfigured ? entry.DisplayName : "Missing Puzzle Entry", GUILayout.Height(30.0f)))
            {
                LaunchPuzzleTest(i);
            }

            GUI.enabled = true;
        }

        if (!string.IsNullOrWhiteSpace(feedback))
        {
            GUILayout.Space(6.0f);
            GUILayout.Label(feedback);
        }

        GUILayout.EndArea();
    }
#endif

    private void LaunchPuzzleTest(int puzzleIndex)
    {
        if (!TryGetEntry(puzzleIndex, out PuzzleTestEntry entry))
        {
            feedback = "퍼즐 테스트 항목이 올바르게 설정되지 않았습니다.";
            return;
        }

        if (!ApplyTestState(entry))
        {
            feedback = "퍼즐 테스트 상태를 적용하지 못했습니다. Console을 확인하세요.";
            return;
        }

        pendingPuzzleIndex = puzzleIndex;
        pendingMovementTest = false;
        ReloadTestScene();
    }

    private void LaunchMovementTest()
    {
        pendingPuzzleIndex = -1;
        pendingMovementTest = true;
        ReloadTestScene();
    }

    private bool ApplyTestState(PuzzleTestEntry entry)
    {
        InventoryManager inventory = GameServices.Inventory;
        AlbumCollection album = GameServices.Album;
        PuzzleProgressManager puzzleProgress = GameServices.PuzzleProgress;
        if (inventory == null || album == null || puzzleProgress == null)
        {
            Debug.LogError("Puzzle test state could not be applied because a core state service is missing.", this);
            return false;
        }

        if (entry.SetupProfile != null)
        {
            if (!entry.SetupProfile.ApplyTo(inventory, album, puzzleProgress))
            {
                return false;
            }
        }
        else
        {
            inventory.Clear();
            album.Clear();
            puzzleProgress.ClearAll();
        }

        puzzleProgress.SetState(entry.PuzzleController.PuzzleId, PuzzleState.Available);
        return true;
    }

    private void ReloadTestScene()
    {
        SceneFlowManager sceneFlow = GameServices.SceneFlow;
        if (sceneFlow == null)
        {
            feedback = "SceneFlowManager를 찾지 못했습니다.";
            return;
        }

        GameServices.UI?.CloseAllPopups();
        sceneFlow.ReloadActiveScene();
    }

    private void ActivateMovementTest()
    {
        if (puzzleTestPlayer != null)
        {
            puzzleTestPlayer.SetActive(false);
        }

        if (movementTestArea != null)
        {
            movementTestArea.SetActive(true);
        }
    }

    private void ActivatePuzzleTest(int puzzleIndex)
    {
        if (!TryGetEntry(puzzleIndex, out PuzzleTestEntry entry))
        {
            feedback = "퍼즐 테스트 항목이 올바르게 설정되지 않았습니다.";
            return;
        }

        if (movementTestArea != null)
        {
            movementTestArea.SetActive(false);
        }

        if (puzzleTestPlayer != null)
        {
            Vector3 spawnPoint = entry.PlayerSpawnPoint.position;
            spawnPoint.y += 1;
            puzzleTestPlayer.SetActive(true);
            puzzleTestPlayer.transform.position = spawnPoint;
        }

        entry.PuzzleController.SetAvailable();
        entry.PuzzleInteractable.SetPuzzleController(entry.PuzzleController);
        feedback = $"{entry.DisplayName} 퍼즐 테스트를 준비했습니다.";
    }

    private void ApplyDefaultMovementProfile()
    {
        if (defaultMovementProfile == null)
        {
            feedback = "기본 이동 프로필이 지정되지 않았습니다.";
            return;
        }

        StarterAssets.ThirdPersonController movementController = FindActiveMovementController();
        if (movementController == null)
        {
            feedback = "활성 플레이어를 찾지 못했습니다.";
            return;
        }

        movementController.SetMovementProfile(defaultMovementProfile);
        feedback = $"{defaultMovementProfile.name} 프로필을 적용했습니다.";
    }

    private string GetActiveMovementProfileName()
    {
        StarterAssets.ThirdPersonController movementController = FindActiveMovementController();
        if (movementController == null)
        {
            return "Missing Player";
        }

        return movementController.MovementProfile != null
            ? movementController.MovementProfile.name
            : "Legacy";
    }

    private StarterAssets.ThirdPersonController FindActiveMovementController()
    {
        if (movementTestArea != null && movementTestArea.activeInHierarchy)
        {
            return movementTestArea.GetComponentInChildren<StarterAssets.ThirdPersonController>(true);
        }

        if (puzzleTestPlayer != null && puzzleTestPlayer.activeInHierarchy)
        {
            return puzzleTestPlayer.GetComponentInChildren<StarterAssets.ThirdPersonController>(true);
        }

        return null;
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
