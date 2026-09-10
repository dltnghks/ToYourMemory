using UnityEngine;
using UnityEngine.Events;

[DisallowMultipleComponent]
public sealed class DialogueUnityEventReceiver : MonoBehaviour, IDialogueEffectReceiver
{
    [SerializeField] private UnityEvent onExecuted = new UnityEvent();

    public UnityEvent OnExecuted => onExecuted;

    public void Execute(DialogueEffectContext context)
    {
        onExecuted?.Invoke();
    }
}