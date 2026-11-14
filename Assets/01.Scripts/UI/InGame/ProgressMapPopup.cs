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
        [SerializeField] private Sprite currentImage;

        public ChapterId ChapterId => chapterId;
        public Button SlotButton => slotButton;
        public Button IndexButton => indexButton;

        public void Refresh(bool unlocked, bool canTravel, bool isCurrent)
        {
            if (slotButton != null)
            {
                slotButton.interactable = canTravel;
                UIButtonMotion motion = slotButton.GetComponent<UIButtonMotion>();
                if (motion != null)
                {
                    motion.enabled = canTravel;
                }
            }
            if (indexButton != null)
            {
                indexButton.interactable = canTravel;
            }
            if (progressImage != null)
            {
                progressImage.sprite = isCurrent && currentImage != null ? currentImage : unlocked ? afterImage : beforeImage;
            }
            if (lockedOverlay != null)
            {
                lockedOverlay.SetActive(!unlocked);
            }
        }
    }

    [SerializeField] private Destination[] destinations = new Destination[0];
    [SerializeField] private ChapterTravelConfirmationPopup travelConfirmationPrefab;

    private readonly Dictionary<Button, UnityAction> navigationActions = new Dictionary<Button, UnityAction>();
    private ChapterTravelConfirmationPopup pendingConfirmation;
    private int confirmationClosedFrame = -1;

    protected override bool CanHandleBackInput => base.CanHandleBackInput && pendingConfirmation == null &&
        confirmationClosedFrame != Time.frameCount;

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
        CancelTravelConfirmation();
        EventBus.Unsubscribe<ChapterCompletedEvent>(HandleChapterCompleted);
        base.OnHide();
    }

    private void OnDisable()
    {
        CancelTravelConfirmation();
    }

    private void OnDestroy()
    {
        CancelTravelConfirmation();
        EventBus.Unsubscribe<ChapterCompletedEvent>(HandleChapterCompleted);
        UnbindDestinations();
    }

    public bool TryTravelTo(ChapterId chapterId)
    {
        SceneFlowManager sceneFlow = GameServices.SceneFlow;
        if (!IsOpen || PresentationState != UIPresentationState.Visible || Manager == null || Manager.TopPopup != this ||
            pendingConfirmation != null || !CanSelectDestination(sceneFlow, chapterId) ||
            travelConfirmationPrefab == null)
        {
            return false;
        }

        ChapterTravelConfirmationPopup confirmation = Manager.GetPopup(travelConfirmationPrefab);
        if (confirmation == null || !confirmation.Prepare(this, chapterId))
        {
            return false;
        }

        pendingConfirmation = confirmation;
        Manager.OpenPopup((UIPopupBase)confirmation);
        return true;
    }

    internal bool ConfirmTravelTo(ChapterTravelConfirmationPopup confirmation, ChapterId chapterId)
    {
        SceneFlowManager sceneFlow = GameServices.SceneFlow;
        return IsOpen && PresentationState == UIPresentationState.Visible && pendingConfirmation == confirmation &&
            Manager != null && Manager.TopPopup == confirmation && CanSelectDestination(sceneFlow, chapterId) &&
            sceneFlow.TryTravelToChapter(chapterId);
    }

    private static bool CanSelectDestination(SceneFlowManager sceneFlow, ChapterId chapterId)
    {
        return sceneFlow != null && sceneFlow.IsChapterCompleted(chapterId) && sceneFlow.CanTravelToChapter(chapterId);
    }

    internal void ReleaseTravelConfirmation(ChapterTravelConfirmationPopup confirmation)
    {
        if (pendingConfirmation == confirmation)
        {
            pendingConfirmation = null;
            confirmationClosedFrame = Time.frameCount;
            RefreshDestinations();
        }
    }

    private void CancelTravelConfirmation()
    {
        if (pendingConfirmation != null)
        {
            pendingConfirmation.CancelFor(this);
        }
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
            bool canTravel = CanSelectDestination(sceneFlow, destination.ChapterId);
            bool isCurrent = sceneFlow != null && sceneFlow.CurrentChapterId == destination.ChapterId;
            destination.Refresh(unlocked, canTravel, isCurrent);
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
