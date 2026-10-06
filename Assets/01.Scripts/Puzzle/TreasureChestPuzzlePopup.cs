using UnityEngine;

[DisallowMultipleComponent]
public sealed class TreasureChestPuzzlePopup : PuzzlePopupBase
{
    [Header("Treasure Chest Combination")]
    [SerializeField] private PuzzleKeypad[] keypads;
    [SerializeField] private string answerCode = "1234";

    public string AnswerCode => answerCode;

    protected override void Awake()
    {
        base.Awake();
        RebuildReferences();
        BindKeypads();
    }

    protected override void OnPuzzleInitialized(PuzzleController controller)
    {
        base.OnPuzzleInitialized(controller);
        ResetKeypads();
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
        if (keypads != null && keypads.Length > 0)
        {
            return;
        }

        PuzzleKeypad[] candidates = GetComponentsInChildren<PuzzleKeypad>(true);
        if (candidates.Length == 0)
        {
            return;
        }

        keypads = candidates;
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
        if (Controller == null || Controller.State != PuzzleState.InProgress ||
            keypads == null || keypads.Length != 4 || string.IsNullOrEmpty(answerCode) || answerCode.Length != 4)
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

        if (Controller.CompletePuzzle())
        {
            GameServices.Audio?.Play(SoundId.BoxOpen);
            RefreshCommonState();
            SetKeypadsInteractable(false);
        }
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
