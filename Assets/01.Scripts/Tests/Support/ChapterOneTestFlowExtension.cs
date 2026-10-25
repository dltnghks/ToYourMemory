#if UNITY_EDITOR
using System;
using System.Collections.Generic;
using UnityEngine;

// Replaces tutorial animation and confirmation input while keeping CH1 conditions and actions real.
public sealed class ChapterOneTestFlowExtension : MonoBehaviour, IFlowExtension, IDialogueEffectReceiver
{
    private readonly List<TutorialDefinition> requests = new List<TutorialDefinition>();
    private Action onTutorialClosed;
    private int nextPageIndex;

    public ChapterOneDialogueFlow ChapterFlow { get; set; }
    public TutorialDefinition PendingTutorial { get; private set; }
    public TutorialPopupView PendingPage { get; private set; }
    public IReadOnlyList<TutorialDefinition> Requests => requests;

    public bool EvaluateCondition(FlowConditionKey conditionKey)
    {
        return ChapterFlow.EvaluateCondition(conditionKey);
    }

    public bool ExecuteAction(FlowActionKey actionKey)
    {
        return ChapterFlow.ExecuteAction(actionKey);
    }

    public bool ShowTutorial(TutorialDefinition tutorialDefinition, Action onClosed)
    {
        if (tutorialDefinition == null)
        {
            return false;
        }

        requests.Add(tutorialDefinition);
        PendingTutorial = tutorialDefinition;
        PendingPage = tutorialDefinition.PopupPrefab;
        nextPageIndex = 0;
        onTutorialClosed = onClosed;
        return true;
    }

    public void Execute(DialogueEffectContext context)
    {
        if (context.Event != null && context.Event.EventType == DialogueEventType.ShowTutorial)
        {
            ShowTutorial(context.Event.TutorialDefinition, null);
        }
    }

    public void ConfirmTutorial()
    {
        TutorialDefinition completed = PendingTutorial;
        while (completed != null && nextPageIndex < completed.AdditionalPages.Count)
        {
            TutorialPopupView nextPage = completed.AdditionalPages[nextPageIndex++];
            if (nextPage != null)
            {
                PendingPage = nextPage;
                return;
            }
        }

        Action callback = onTutorialClosed;
        PendingTutorial = null;
        PendingPage = null;
        onTutorialClosed = null;
        if (completed != null)
        {
            EventBus.Publish(new TutorialCompletedEvent(completed));
            callback?.Invoke();
        }
    }
}
#endif
