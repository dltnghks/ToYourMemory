using System;
using UnityEngine;

public abstract class SequenceStepAsset : ScriptableObject
{
    public abstract void Execute(Action onCompleted);
}
