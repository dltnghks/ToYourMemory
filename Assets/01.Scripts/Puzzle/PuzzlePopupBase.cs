using TMPro;
using UnityEngine;
using UnityEngine.UI;

public abstract class PuzzlePopupBase : UIPopupBase
{
    [Header("Puzzle Common UI")]
    [SerializeField] private TMP_Text titleText;
    [SerializeField] private Button rewardButton;
    [SerializeField] private Button closeButton;

    protected PuzzleController Controller { get; private set; }

    protected override void Awake()
    {
        base.Awake();
        RebuildCommonReferences();
        BindCommonButtons();
    }

    public void InitializePuzzle(PuzzleController controller)
    {
        Controller = controller;
        RefreshCommonState();
        OnPuzzleInitialized(controller);
    }

    protected override void OnShow()
    {
        base.OnShow();
        RefreshCommonState();
    }

    protected override void OnHide()
    {
        PuzzleController controller = Controller;
        base.OnHide();

        if (controller != null)
        {
            controller.NotifyPopupHidden(this);
        }
    }

    protected virtual void OnPuzzleInitialized(PuzzleController controller)
    {
    }

    protected void CompletePuzzle()
    {
        if (Controller != null && Controller.CompletePuzzle())
        {
            RefreshCommonState();
        }
    }

    protected void ClaimReward()
    {
        if (Controller != null)
        {
            Controller.ClaimReward();
            RefreshCommonState();
        }
    }

    protected void RefreshCommonState()
    {
        RebuildCommonReferences();

        if (titleText != null)
        {
            titleText.text = Controller != null ? Controller.DisplayName : string.Empty;
        }

        if (rewardButton != null)
        {
            rewardButton.gameObject.SetActive(Controller != null && Controller.State == PuzzleState.Completed);
            rewardButton.interactable = Controller != null && Controller.State == PuzzleState.Completed;
        }
    }

    private void BindCommonButtons()
    {
        if (rewardButton != null)
        {
            rewardButton.onClick.RemoveListener(ClaimReward);
            rewardButton.onClick.AddListener(ClaimReward);
        }

        if (closeButton != null)
        {
            closeButton.onClick.RemoveListener(Close);
            closeButton.onClick.AddListener(Close);
        }
    }

    private void RebuildCommonReferences()
    {
        titleText = titleText != null ? titleText : FindChildComponent<TMP_Text>("TitleText");
        rewardButton = rewardButton != null ? rewardButton : FindChildComponent<Button>("RewardButton");
        closeButton = closeButton != null ? closeButton : FindChildComponent<Button>("CloseButton");
    }

    private T FindChildComponent<T>(string childName) where T : Component
    {
        Transform[] children = GetComponentsInChildren<Transform>(true);
        for (int i = 0; i < children.Length; i++)
        {
            Transform child = children[i];
            if (child.name == childName && child.TryGetComponent(out T component))
            {
                return component;
            }
        }

        return null;
    }
}
