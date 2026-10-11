using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Events;
using UnityEngine.UI;

[DisallowMultipleComponent]
public sealed class ProgressMapPopup : InGameMenuPopup
{
    [System.Serializable]
    private sealed class Destination
    {
        [SerializeField] private ChapterId chapterId;
        [SerializeField] private Button slotButton;
        [SerializeField] private Button indexButton;
        [SerializeField] private UnityEngine.UI.Image progressImage;
        [SerializeField] private GameObject lockedOverlay;
        [SerializeField] private Sprite beforeImage;
        [SerializeField] private Sprite afterImage;

        public ChapterId ChapterId => chapterId;
        public Button SlotButton => slotButton;
        public Button IndexButton => indexButton;

        public void Refresh(bool unlocked, bool canTravel)
        {
            if (slotButton != null)
            {
                slotButton.interactable = canTravel;
            }
            if (indexButton != null)
            {
                indexButton.interactable = canTravel;
            }
            if (progressImage != null)
            {
                progressImage.sprite = unlocked ? afterImage : beforeImage;
            }
            if (lockedOverlay != null)
            {
                lockedOverlay.SetActive(!unlocked);
            }
        }
    }

    [SerializeField] private Destination[] destinations = new Destination[0];

    private readonly Dictionary<Button, UnityAction> navigationActions = new Dictionary<Button, UnityAction>();

    protected override void Awake()
    {
        base.Awake();
        BindDestinations();
    }

    protected override void OnShow()
    {
        base.OnShow();
        BindDestinations();
        EventBus.Unsubscribe<ChapterCompletedEvent>(HandleChapterCompleted);
        EventBus.Subscribe<ChapterCompletedEvent>(HandleChapterCompleted);
        RefreshDestinations();
    }

    protected override void OnHide()
    {
        EventBus.Unsubscribe<ChapterCompletedEvent>(HandleChapterCompleted);
        base.OnHide();
    }

    private void OnDestroy()
    {
        EventBus.Unsubscribe<ChapterCompletedEvent>(HandleChapterCompleted);
        UnbindDestinations();
    }

    public bool TryTravelTo(ChapterId chapterId)
    {
        SceneFlowManager sceneFlow = GameServices.SceneFlow;
        if (!IsOpen || sceneFlow == null || !sceneFlow.TryTravelToChapter(chapterId))
        {
            return false;
        }

        RefreshDestinations();
        return true;
    }

    public void RefreshDestinations()
    {
        SceneFlowManager sceneFlow = GameServices.SceneFlow;
        foreach (Destination destination in destinations)
        {
            if (destination == null)
            {
                continue;
            }

            bool unlocked = sceneFlow != null
                ? sceneFlow.IsChapterUnlocked(destination.ChapterId)
                : destination.ChapterId == ChapterId.Attic;
            bool canTravel = sceneFlow != null && sceneFlow.CanTravelToChapter(destination.ChapterId);
            destination.Refresh(unlocked, canTravel);
        }
    }

    private void HandleChapterCompleted(ChapterCompletedEvent eventData)
    {
        RefreshDestinations();
    }

    private void BindDestinations()
    {
        UnbindDestinations();
        foreach (Destination destination in destinations)
        {
            if (destination == null)
            {
                continue;
            }

            ChapterId chapterId = destination.ChapterId;
            UnityAction navigate = () => TryTravelTo(chapterId);
            BindButton(destination.SlotButton, navigate);
            BindButton(destination.IndexButton, navigate);
        }
    }

    private void BindButton(Button button, UnityAction navigate)
    {
        if (button == null || navigationActions.ContainsKey(button))
        {
            return;
        }

        button.onClick.AddListener(navigate);
        navigationActions.Add(button, navigate);
    }

    private void UnbindDestinations()
    {
        foreach (KeyValuePair<Button, UnityAction> action in navigationActions)
        {
            if (action.Key != null)
            {
                action.Key.onClick.RemoveListener(action.Value);
            }
        }

        navigationActions.Clear();
    }
}
