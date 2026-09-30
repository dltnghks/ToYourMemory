using System;

public interface IFlowExtension
{
    bool EvaluateCondition(FlowConditionKey conditionKey);
    bool ExecuteAction(FlowActionKey actionKey);
    bool ShowTutorial(TutorialDefinition tutorialDefinition, Action onClosed);
}
