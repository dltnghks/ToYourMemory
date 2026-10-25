using System.Collections;
using UnityEngine;

public abstract class PuzzleClearPresentationBase : MonoBehaviour
{
    public abstract IEnumerator Play();
    public abstract void ShowCompleted();
    public abstract void ResetPresentation();
}
