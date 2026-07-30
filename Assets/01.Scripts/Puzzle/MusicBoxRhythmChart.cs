using System.Collections.Generic;
using UnityEngine;

[CreateAssetMenu(menuName = "ToYourMemory/Puzzle/Music Box Rhythm Chart", fileName = "MusicBoxRhythmChart")]
public sealed class MusicBoxRhythmChart : ScriptableObject
{
    [SerializeField] private AudioClip musicClip;
    [SerializeField] private List<float> noteTimes = new List<float>();

    public AudioClip MusicClip => musicClip;
    public IReadOnlyList<float> NoteTimes => noteTimes;
}
