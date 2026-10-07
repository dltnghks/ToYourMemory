using UnityEngine;

[DisallowMultipleComponent]
public sealed class DeskLockPuzzlePopup : PuzzlePopupBase
{
    [Header("Desk Lock Combination")]
    [SerializeField] private PuzzleKeypad[] keypads;

    protected override void Awake()
    {
        base.Awake();
        RebuildReferences();
        BindKeypads();
    }

    protected override void OnPuzzleInitialized(PuzzleController controller)
    {
        base.OnPuzzleInitialized(controller);

        if (controller == null || controller.State == PuzzleState.Available)
        {
            ResetKeypads();
        }
    }

    private void OnDestroy()
    {
        if (keypads == null)
        {
            return;
        }

        for (int i = 0; i < keypads.Length; i++)
        {
            if (keypads[i] != null)
            {
                keypads[i].ValueChanged -= CheckAnswer;
            }
        }
    }

    private void RebuildReferences()
    {
        if (keypads == null || keypads.Length == 0)
        {
            keypads = GetComponentsInChildren<PuzzleKeypad>(true);
        }
    }

    private void BindKeypads()
    {
        if (keypads == null)
        {
            return;
        }

        for (int i = 0; i < keypads.Length; i++)
        {
            if (keypads[i] != null)
            {
                keypads[i].ValueChanged -= CheckAnswer;
                keypads[i].ValueChanged += CheckAnswer;
            }
        }
    }

    private void ResetKeypads()
    {
        if (keypads == null)
        {
            return;
        }

        for (int i = 0; i < keypads.Length; i++)
        {
            if (keypads[i] != null)
            {
                keypads[i].SetValue(0);
                keypads[i].SetInteractable(true);
            }
        }
    }

    private void CheckAnswer(int _)
    {
        string answerCode = (Controller?.Definition as KeypadPuzzleDefinition)?.AnswerCode;
        if (Controller == null || Controller.State != PuzzleState.InProgress ||
            keypads == null || string.IsNullOrEmpty(answerCode) || answerCode.Length != keypads.Length)
        {
            return;
        }

        for (int i = 0; i < keypads.Length; i++)
        {
            if (keypads[i] == null || keypads[i].Value != answerCode[i] - '0')
            {
                return;
            }
        }

        CompletePuzzle();
        SetKeypadsInteractable(false);
    }

    private void SetKeypadsInteractable(bool interactable)
    {
        if (keypads == null)
        {
            return;
        }

        for (int i = 0; i < keypads.Length; i++)
        {
            keypads[i]?.SetInteractable(interactable);
        }
    }
}
