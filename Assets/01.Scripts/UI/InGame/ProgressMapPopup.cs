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

        public ChapterId ChapterId => chapterId;
        public Button SlotButton => slotButton;
        public Button IndexButton => indexButton;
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
        RefreshDestinations();
    }

    private void OnDestroy()
    {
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

            bool canTravel = sceneFlow != null && sceneFlow.CanTravelToChapter(destination.ChapterId);
            if (destination.SlotButton != null)
            {
                destination.SlotButton.interactable = canTravel;
            }

            if (destination.IndexButton != null)
            {
                destination.IndexButton.interactable = canTravel;
            }
        }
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
