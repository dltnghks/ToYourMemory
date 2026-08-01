using System.Collections.Generic;
using UnityEngine;

[CreateAssetMenu(menuName = "ToYourMemory/Sequence/Event Sequence", fileName = "EventSequence")]
public sealed class EventSequenceAsset : ScriptableObject
{
    [SerializeField] private List<SequenceStepAsset> steps = new List<SequenceStepAsset>();

    public IReadOnlyList<SequenceStepAsset> Steps => steps;
}
