using UnityEngine;

public abstract class DialoguePresenterBase : MonoBehaviour
{
    public abstract bool IsVisible { get; }

    public abstract void ShowLine(DialogueLineDefinition line, string text);

    public abstract void Hide();
}
